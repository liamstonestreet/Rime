using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;

/// <summary>Turns a moment of sound into the heights of the visualizer's bars, bass first.</summary>
sealed class SpectrumAnalyzer {
 public const int Bands=56,Size=2048;
 const double Lowest=45,Highest=15000,Range=44,Quietest=-66,Softest=-46; // dB: the range the bars show, what counts as silence, and the softest sound that still fills them
 readonly float[] recent=new float[Size];int at;readonly double[] window=new double[Size],re=new double[Size],im=new double[Size];double reference=Softest;
 public SpectrumAnalyzer(){for(int i=0;i<Size;i++)window[i]=.5-.5*Math.Cos(2*Math.PI*i/(Size-1));}
 public void Add(float[] mono,int count){for(int i=Math.Max(0,count-Size);i<count;i++){recent[at]=mono[i];at=(at+1)%Size;}}
 public void Silence(){Array.Clear(recent,0,Size);}
 /// <summary>0-1 for each band. Loudness is judged against the recent past, so quiet and loud playback both fill the bars.</summary>
 public float[] Read(int rate,int sensitivity,double seconds){
  for(int i=0;i<Size;i++){re[i]=recent[(at+i)%Size]*window[i];im[i]=0;}Transform(re,im);
  var levels=new double[Bands];double top=-200,limit=Math.Min(Highest,rate*.46);
  for(int b=0;b<Bands;b++){double from=Edge(b,limit)*Size/rate,to=Edge(b+1,limit)*Size/rate,peak=0;
   // Bass bands are narrower than one step of the transform, so read between the steps.
   if(to-from<1)peak=Between((from+to)/2);else for(int k=(int)Math.Ceiling(from);k<=(int)to&&k<Size/2;k++)peak=Math.Max(peak,Power(k));
   // Music carries less energy the higher it goes; tilt it so treble shows too.
   levels[b]=10*Math.Log10(peak+1e-20)+3.2*Math.Log(Edge(b,limit)/1000,2);top=Math.Max(top,levels[b]);}
  reference=Math.Max(Softest,Math.Max(top,reference-seconds*7));
  double boost=6*Math.Log(Math.Max(25,Math.Min(400,sensitivity))/150.0,2);var result=new float[Bands];
  for(int b=0;b<Bands;b++){double v=levels[b]<Quietest?0:Math.Max(0,Math.Min(1,(levels[b]+boost-reference+Range)/Range));result[b]=(float)Math.Pow(v,1.5);}return result;
 }
 static double Edge(int band,double limit){return Lowest*Math.Pow(limit/Lowest,band/(double)Bands);}
 // A full-scale tone reads as 1 (0 dB) after the window.
 double Power(int k){double scale=4.0/Size;return (re[k]*re[k]+im[k]*im[k])*scale*scale;}
 double Between(double k){int low=Math.Max(1,(int)k);double part=k-(int)k;return Power(low)*(1-part)+Power(low+1)*part;}
 internal static void Transform(double[] re,double[] im){int n=re.Length;
  for(int i=1,j=0;i<n;i++){int bit=n>>1;for(;(j&bit)!=0;bit>>=1)j^=bit;j^=bit;if(i<j){double t=re[i];re[i]=re[j];re[j]=t;t=im[i];im[i]=im[j];im[j]=t;}}
  for(int length=2;length<=n;length<<=1){double angle=-2*Math.PI/length,wr=Math.Cos(angle),wi=Math.Sin(angle);
   for(int i=0;i<n;i+=length){double cr=1,ci=0;for(int k=0;k<length/2;k++){int a=i+k,b=a+length/2;double xr=re[b]*cr-im[b]*ci,xi=re[b]*ci+im[b]*cr;re[b]=re[a]-xr;im[b]=im[a]-xi;re[a]+=xr;im[a]+=xi;double next=cr*wr-ci*wi;ci=cr*wi+ci*wr;cr=next;}}}
 }
}
/// <summary>Sound as mono samples. Read never waits; it returns how many samples were ready.</summary>
interface ISoundSource:IDisposable {int Rate {get;}bool Current {get;}int Read(float[] mono);}
/// <summary>What Windows is playing on the default output. Samples are only looked at, never kept.</summary>
sealed class WindowsSoundSource:ISoundSource {
 readonly MMDeviceEnumerator devices;readonly MMDevice device;readonly AudioClient client;readonly AudioCaptureClient capture;readonly int channels,bytes;float[] floats=new float[0];short[] shorts=new short[0];
 public int Rate {get;private set;}
 public WindowsSoundSource(){devices=new MMDeviceEnumerator();try{device=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);client=device.AudioClient;var format=client.MixFormat;Rate=format.SampleRate;channels=format.Channels;bytes=format.BitsPerSample/8;if(bytes!=4&&bytes!=2||channels<1)throw new NotSupportedException("Unknown mix format");
   client.Initialize(AudioClientShareMode.Shared,AudioClientStreamFlags.Loopback,2000000,0,format,Guid.Empty);capture=client.AudioCaptureClient;client.Start();}catch{Dispose();throw;}}
 /// <summary>False once another output became the default.</summary>
 public bool Current {get{using(var now=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia))return now.ID==device.ID;}}
 public int Read(float[] mono){int total=0;while(capture.GetNextPacketSize()>0){int frames;AudioClientBufferFlags flags;var data=capture.GetBuffer(out frames,out flags);try{
   int values=frames*channels;bool silent=(flags&AudioClientBufferFlags.Silent)!=0;
   if(!silent&&bytes==4){if(floats.Length<values)floats=new float[values];Marshal.Copy(data,floats,0,values);}else if(!silent){if(shorts.Length<values)shorts=new short[values];Marshal.Copy(data,shorts,0,values);}
   for(int f=0;f<frames&&total<mono.Length;f++){float sum=0;if(!silent)for(int c=0;c<channels;c++)sum+=bytes==4?floats[f*channels+c]:shorts[f*channels+c]/32768f;mono[total++]=sum/channels;}
  }finally{capture.ReleaseBuffer(frames);}}return total;}
 public void Dispose(){try{if(client!=null){try{client.Stop();}catch{}client.Dispose();}}finally{try{if(device!=null)device.Dispose();}finally{devices.Dispose();}}}
}
/// <summary>Listens on its own thread while a visualizer is on screen, and stops completely when it is not.</summary>
sealed class SpectrumListener:IDisposable {
 readonly ManualResetEvent stop=new ManualResetEvent(false);readonly Func<ISoundSource> create;readonly TaskCompletionSource<bool> stopped=new TaskCompletionSource<bool>();
 volatile float[] latest=new float[SpectrumAnalyzer.Bands];volatile int sensitivity=150;int disposed;
 public float[] Latest {get{return latest;}}public int Sensitivity {set{sensitivity=value;}}internal Task Stopped {get{return stopped.Task;}}
 public SpectrumListener():this(()=>new WindowsSoundSource()){}
 internal SpectrumListener(Func<ISoundSource> create){this.create=create;var worker=new Thread(Run){IsBackground=true,Name="Rime visualizer"};worker.SetApartmentState(ApartmentState.MTA);worker.Start();}
 void Run(){
  ISoundSource source=null;var analyzer=new SpectrumAnalyzer();var mono=new float[24000];var clock=System.Diagnostics.Stopwatch.StartNew();double last=0,heard=0,checkedAt=0;
  try{while(!stop.WaitOne(source==null&&last>0?1000:15)){
   try{double now=clock.Elapsed.TotalSeconds;if(source==null){source=create();checkedAt=heard=now;}
    if(now-checkedAt>2){checkedAt=now;if(!source.Current){source.Dispose();source=null;last=0;continue;}}
    int count=source.Read(mono);if(count>0){analyzer.Add(mono,count);heard=now;}
    // Windows sends nothing at all while nothing plays.
    else if(now-heard>.12)analyzer.Silence();
    latest=analyzer.Read(source.Rate,sensitivity,Math.Min(.2,now-last));last=now;
   }catch{latest=new float[SpectrumAnalyzer.Bands];last=1;if(source!=null){try{source.Dispose();}catch{}source=null;}} // the output went away or is busy; try again
  }}finally{if(source!=null)try{source.Dispose();}catch{}stopped.TrySetResult(true);stop.Dispose();}
 }
 public void Dispose(){if(Interlocked.Exchange(ref disposed,1)==0)try{stop.Set();}catch(ObjectDisposedException){}}
}
