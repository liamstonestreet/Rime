using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;
using Windows.Media.Control;

/// <summary>Sound as 48 kHz stereo 16-bit bytes, whatever the device uses. Read never waits; it returns the bytes that were ready.</summary>
interface IPcmSource:IDisposable {bool Current {get;}int Read(byte[] buffer);}
/// <summary>What the PC is playing, or the default microphone. Windows does the conversion.</summary>
sealed class PcmCapture:IPcmSource {
 public static readonly WaveFormat Format=new WaveFormat(48000,16,2);public const int Second=48000*4;
 readonly DataFlow flow;readonly MMDeviceEnumerator devices;readonly MMDevice device;readonly AudioClient client;readonly AudioCaptureClient capture;
 public PcmCapture(DataFlow flow){this.flow=flow;devices=new MMDeviceEnumerator();try{device=devices.GetDefaultAudioEndpoint(flow,Role.Multimedia);client=device.AudioClient;
   var flags=(AudioClientStreamFlags)unchecked((int)0x88000000);if(flow==DataFlow.Render)flags|=AudioClientStreamFlags.Loopback; // convert to the asked format, in good quality
   client.Initialize(AudioClientShareMode.Shared,flags,10000000,0,Format,Guid.Empty);capture=client.AudioCaptureClient;client.Start();}catch{Dispose();throw;}}
 public bool Current {get{using(var now=devices.GetDefaultAudioEndpoint(flow,Role.Multimedia))return now.ID==device.ID;}}
 public int Read(byte[] buffer){int total=0;while(capture.GetNextPacketSize()>0){int frames;AudioClientBufferFlags flags;if(total+capture.GetNextPacketSize()*4>buffer.Length)break;var data=capture.GetBuffer(out frames,out flags);try{int size=Math.Min(frames*4,buffer.Length-total);if((flags&AudioClientBufferFlags.Silent)!=0)Array.Clear(buffer,total,size);else Marshal.Copy(data,buffer,total,size);total+=size;}finally{capture.ReleaseBuffer(frames);}}return total;}
 public void Dispose(){try{if(client!=null){try{client.Stop();}catch{}client.Dispose();}}finally{try{if(device!=null)device.Dispose();}finally{devices.Dispose();}}}
}

/// <summary>Records what the PC is playing. Silence before the first and after the last sound is left out.</summary>
sealed class SoundRecorder {
 internal static readonly SoundRecorder Shared=new SoundRecorder(()=>new PcmCapture(DataFlow.Render),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rime","Recording"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"Rime"));
 internal static readonly TimeSpan Longest=TimeSpan.FromHours(2);
 readonly Func<IPcmSource> create;readonly string drafts,folder;readonly object gate=new object();Thread worker;volatile bool stop;long written,pending;volatile bool heard,saving;
 string message,saved;
 internal SoundRecorder(Func<IPcmSource> create,string drafts,string folder){this.create=create;this.drafts=drafts;this.folder=folder;}
 public bool Active {get{lock(gate)return worker!=null&&!stop;}}public bool Saving {get{return saving;}}public bool Heard {get{return heard;}}
 public TimeSpan Length {get{return TimeSpan.FromSeconds((Interlocked.Read(ref written)+Interlocked.Read(ref pending))/(double)PcmCapture.Second);}}
 /// <summary>What happened to the last recording, once. File is null when nothing was saved.</summary>
 public bool TakeResult(out string text,out string file){lock(gate){text=message;file=saved;message=saved=null;return text!=null;}}
 void Finish(string text,string file){lock(gate){message=text;saved=file;}}
 public void Start(){lock(gate){if(worker!=null)return;stop=heard=false;written=pending=0;message=saved=null;worker=new Thread(Run){IsBackground=true,Name="Rime sound recorder"};worker.SetApartmentState(ApartmentState.MTA);worker.Start();}}
 public void Stop(){stop=true;}
 /// <summary>Ends a recording as Rime closes. If there is no time to convert it, the next start does.</summary>
 public void Shutdown(){Stop();Thread running;lock(gate)running=worker;if(running!=null)running.Join(4000);}
 void Run(){
  string draft=null;try{Directory.CreateDirectory(drafts);draft=Path.Combine(drafts,"Sound "+DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss")+".wav");string problem=Capture(draft);
   if(!heard){Remove(draft);Finish(problem??"Nothing was playing, so nothing was saved",null);return;}
   saving=true;var file=Save(draft);Finish(problem!=null?"Saved, but it ended early: "+problem:Length>=Longest?"Saved. It stopped at 2 hours":"Saved to Music > Rime",file);
  }catch(Exception e){Finish(e is IOException||e is UnauthorizedAccessException?"Could not save: "+e.Message:"Could not record this sound output",null);}
  finally{saving=false;lock(gate)worker=null;}
 }
 string Capture(string draft){
  IPcmSource source=null;var buffer=new byte[PcmCapture.Second*2];var clock=System.Diagnostics.Stopwatch.StartNew();double last=0,checkedAt=0,flushed=0,lost=-1;
  try{using(var file=new WaveFileWriter(draft,PcmCapture.Format)){while(!stop&&Length<Longest){
   double now=clock.Elapsed.TotalSeconds;int count=0;
   try{if(source==null){source=create();checkedAt=now;lost=-1;}else if(now-checkedAt>1){checkedAt=now;if(!source.Current){source.Dispose();source=null;continue;}}count=source.Read(buffer);}
   catch(Exception){if(source!=null){try{source.Dispose();}catch{}source=null;}if(lost<0)lost=now;else if(now-lost>10)return "the sound output went away";Thread.Sleep(200);} // switching headphones takes a moment
   if(count>0){Append(file,buffer,count);last=now;}
   // Windows sends nothing at all while nothing plays; keep the pause in the recording.
   else if(heard&&now-last>.15){Interlocked.Add(ref pending,(long)((now-last)*48000)*4);last=now;}
   if(now-flushed>5){flushed=now;file.Flush();} // a draft stays readable if the PC turns off
   Thread.Sleep(20);}}
  }finally{if(source!=null)try{source.Dispose();}catch{}}return null;
 }
 void Append(WaveFileWriter file,byte[] data,int count){
  int first=0,end=count;while(end>0&&data[end-1]==0)end--;end=(end+3)/4*4;if(end==0){if(heard)Interlocked.Add(ref pending,count);return;}
  if(!heard){while(data[first]==0)first++;first=first/4*4;heard=true;}
  var quiet=new byte[8192];while(pending>0){int part=(int)Math.Min(quiet.Length,pending);file.Write(quiet,0,part);Interlocked.Add(ref pending,-part);Interlocked.Add(ref written,part);}
  file.Write(data,first,end-first);Interlocked.Add(ref written,end-first);Interlocked.Exchange(ref pending,count-end);
 }
 string Save(string draft){
  Directory.CreateDirectory(folder);var name=Path.GetFileNameWithoutExtension(draft);string kind=".mp3",ready=Path.ChangeExtension(draft,".mp3");
  try{NAudio.MediaFoundation.MediaFoundationApi.Startup();using(var reader=new WaveFileReader(draft))MediaFoundationEncoder.EncodeToMp3(reader,ready,192000);}
  catch(Exception){Remove(ready);ready=draft;kind=".wav";} // some Windows editions have no MP3 encoder
  var target=Path.Combine(folder,name+kind);for(int i=2;File.Exists(target);i++)target=Path.Combine(folder,name+" ("+i+")"+kind);File.Move(ready,target);if(ready!=draft)Remove(draft);return target;
 }
 static void Remove(string file){try{if(File.Exists(file))File.Delete(file);}catch{}}
 /// <summary>Finishes recordings that were running when the PC or Rime stopped.</summary>
 public void Recover(){ThreadPool.QueueUserWorkItem(delegate{try{if(!Directory.Exists(drafts))return;foreach(var draft in Directory.GetFiles(drafts,"Sound *.wav")){lock(gate)if(worker!=null)return;if(new FileInfo(draft).Length>PcmCapture.Second/2)Save(draft);else Remove(draft);}}catch{}});}
}

sealed class AppSound {public string Id,Key;public bool Muted,Playing;}
/// <summary>Mutes every app but the one playing music, and puts each one back afterwards.</summary>
sealed class OnlyThis {
 internal static readonly OnlyThis Shared=new OnlyThis(Sounds,Mute,Running,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rime","only-this.txt"));
 readonly Func<AppSound[]> read;readonly Action<string,bool> mute;readonly Func<string,bool> running;readonly string file;readonly object gate=new object();Timer timer;
 // Windows remembers a mute for each app even after it closes, so what is still owed an unmute is kept in a file.
 readonly HashSet<string> ids=new HashSet<string>(),muted=new HashSet<string>(),spared=new HashSet<string>(),owed=new HashSet<string>();volatile string keep;
 internal OnlyThis(Func<AppSound[]> read,Action<string,bool> mute,Func<string,bool> running,string file){this.read=read;this.mute=mute;this.running=running;this.file=file;}
 public bool On {get{return keep!=null;}}internal bool Owes {get{lock(gate)return owed.Count>0;}}
 /// <summary>The app behind a media session. Its id is a program or package name that contains the app's own.</summary>
 internal static string Match(string source,AppSound[] sounds){source=(source??"").ToLowerInvariant();var keys=sounds.Select(s=>s.Key).Distinct().Where(Counts).ToArray();var found=keys.Where(k=>k.Length>2&&source.Contains(k)).OrderByDescending(k=>k.Length).FirstOrDefault();if(found!=null)return found;var playing=sounds.Where(s=>s.Playing&&Counts(s.Key)).Select(s=>s.Key).Distinct().ToArray();return playing.Length==1?playing[0]:null;}
 static bool Counts(string key){return key!="system"&&!Own(key);}static bool Own(string key){return key.StartsWith("rime",StringComparison.Ordinal);}
 /// <summary>False when the music's app could not be told apart from the others.</summary>
 public bool Start(string source){lock(gate){if(keep!=null)return true;var sounds=read();var app=Match(source,sounds);if(app==null)return false;ids.Clear();spared.Clear();keep=app;Repay(sounds);Pass(read());Tick(1000);return true;}}
 public void Stop(){lock(gate){if(keep==null)return;keep=null;owed.UnionWith(muted);muted.Clear();ids.Clear();spared.Clear();try{Repay(read());}catch{}Save();Tick(owed.Count>0?5000:0);}}
 /// <summary>Picks up apps left muted by a crash or a restart.</summary>
 public void Recover(){lock(gate){try{if(File.Exists(file))owed.UnionWith(File.ReadAllLines(file).Where(l=>l.Length>0));}catch{}if(owed.Count>0)Tick(5000,0);}}
 void Tick(int every,int first=-1){if(timer!=null){timer.Dispose();timer=null;}if(every>0)timer=new Timer(delegate{if(!Monitor.TryEnter(gate))return;try{Step();}catch{}finally{Monitor.Exit(gate);}},null,first<0?every:first,every);}
 internal void Step(){lock(gate){if(keep!=null){if(!running(keep)){Stop();return;}Pass(read());}else{Repay(read());if(owed.Count==0)Tick(0);}}}
 void Pass(AppSound[] sounds){bool changed=false;foreach(var sound in sounds){if(sound.Key==keep||Own(sound.Key)||sound.Muted)continue;
   if(ids.Contains(sound.Id)){spared.Add(sound.Key);muted.Remove(sound.Key);changed=true;} // unmuted by hand: leave it alone
   if(spared.Contains(sound.Key))continue;if(muted.Add(sound.Key)){changed=true;Save();}mute(sound.Id,true);ids.Add(sound.Id);}if(changed)Save();}
 void Repay(AppSound[] sounds){bool changed=false;foreach(var group in sounds.Where(s=>owed.Contains(s.Key)).GroupBy(s=>s.Key).ToArray()){foreach(var sound in group)if(sound.Muted)mute(sound.Id,false);owed.Remove(group.Key);changed=true;}if(changed)Save();}
 void Save(){try{var keys=owed.Union(muted).ToArray();if(keys.Length==0){if(File.Exists(file))File.Delete(file);return;}Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllLines(file,keys);}catch{}}
 static void Each(Action<string,AudioSessionControl> visit){using(var devices=new MMDeviceEnumerator())foreach(var device in devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active))using(device){var sessions=device.AudioSessionManager.Sessions;for(int i=0;i<sessions.Count;i++)using(var session=sessions[i])try{if(session.State!=AudioSessionState.AudioSessionStateExpired)visit(device.ID+"|"+session.GetSessionInstanceIdentifier,session);}catch{}}}
 static AppSound[] Sounds(){var found=new List<AppSound>();Each((id,session)=>found.Add(new AppSound{Id=id,Key=MixerAudio.Key(session),Muted=session.SimpleAudioVolume.Mute,Playing=session.State==AudioSessionState.AudioSessionStateActive}));return found.ToArray();}
 static void Mute(string id,bool value){Each((at,session)=>{if(at==id)session.SimpleAudioVolume.Mute=value;});}
 static bool Running(string key){var found=System.Diagnostics.Process.GetProcessesByName(key);foreach(var process in found)process.Dispose();return found.Length>0;}
}

/// <summary>Records five seconds of the microphone and plays them back. The sound stays in memory and is dropped after.</summary>
sealed class MicTest {
 internal static readonly MicTest Shared=new MicTest(()=>new PcmCapture(DataFlow.Capture),Play,PauseMusic,MicMuted);
 public const int Seconds=5;readonly Func<IPcmSource> create;readonly Action<byte[],Func<bool>> play;readonly Func<Action> pause;readonly Func<bool> isMuted;readonly object gate=new object();
 Thread worker;volatile bool stop;volatile string stage="idle",message="";volatile float level;double left;long finished;
 /// <summary>Seconds since the last test ended. The button and /mictest both read the result, so it stays a moment.</summary>
 public double Age {get{return (DateTime.UtcNow.Ticks-Interlocked.Read(ref finished))/(double)TimeSpan.TicksPerSecond;}}
 internal MicTest(Func<IPcmSource> create,Action<byte[],Func<bool>> play,Func<Action> pause,Func<bool> isMuted){this.create=create;this.play=play;this.pause=pause;this.isMuted=isMuted;}
 /// <summary>idle, wait, speak, play or done.</summary>
 public string Stage {get{return stage;}}public string Message {get{return message;}}public float Level {get{return level;}}public int Left {get{return (int)Math.Ceiling(Volatile.Read(ref left));}}public bool Busy {get{lock(gate)return worker!=null;}}
 public string Snapshot(){return "{\"type\":\"mic-test\",\"stage\":\""+stage+"\",\"left\":"+Left+",\"level\":"+((int)(Math.Min(1,level)*100))+",\"message\":"+new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(message)+"}";}
 public string Receive(string value){if(value=="start")Start();else if(value=="stop")Stop();return Snapshot();}
 public void Start(){lock(gate){if(worker!=null)return;stop=false;message="";level=0;left=Seconds;stage="wait";worker=new Thread(Run){IsBackground=true,Name="Rime mic test"};worker.SetApartmentState(ApartmentState.MTA);worker.Start();}}
 public void Stop(){stop=true;}
 internal void Clear(){if(!Busy&&stage=="done"){stage="idle";message="";}}
 void Run(){
  Action resume=null;string result="";try{
   if(isMuted()){result="Your microphone is muted. Turn it on and try again";return;}
   resume=pause();var sound=Listen();if(stop)return;if(sound==null){result="The microphone sent no sound";return;}
   double peak=0;for(int i=0;i<sound.Length;i+=2)peak=Math.Max(peak,Math.Abs(BitConverter.ToInt16(sound,i)/32768.0));
   if(peak<.004){result="Didn't hear anything. Check which microphone is selected";return;}
   stage="play";play(sound,()=>stop);result=peak>.985?"Too loud, it distorts. Lower your mic volume":peak<.06?"You sound quiet. Raise your mic volume":"Your mic level is good";
  }catch(UnauthorizedAccessException){result="Windows is blocking the microphone. Allow it in Settings > Privacy";}
  catch(Exception){result=stage=="play"?"Could not play it back":"Could not open the microphone";}
  finally{level=0;if(resume!=null)try{resume();}catch{}message=stop?"":result;Interlocked.Exchange(ref finished,DateTime.UtcNow.Ticks);stage=stop?"idle":"done";lock(gate)worker=null;}
 }
 byte[] Listen(){using(var source=create()){var all=new byte[Seconds*PcmCapture.Second];var buffer=new byte[PcmCapture.Second*2];int have=0;var idle=System.Diagnostics.Stopwatch.StartNew();
  // Wireless headsets need a moment to switch on; the countdown starts with their first sound.
  while(!stop&&have<all.Length){int count=source.Read(buffer);if(count==0){if(idle.ElapsedMilliseconds>4000)return null;Thread.Sleep(15);continue;}idle.Restart();if(stage=="wait")stage="speak";
   count=Math.Min(count,all.Length-have);Buffer.BlockCopy(buffer,0,all,have,count);have+=count;float loud=0;for(int i=0;i+1<count;i+=2)loud=Math.Max(loud,Math.Abs(BitConverter.ToInt16(buffer,i)/32768f));level=Math.Max(loud,level*.8f);Volatile.Write(ref left,Seconds-have/(double)PcmCapture.Second);}
  level=0;return stop?null:all;}}
 static void Play(byte[] sound,Func<bool> cancelled){using(var stream=new RawSourceWaveStream(new MemoryStream(sound),PcmCapture.Format))using(var output=new WaveOutEvent()){output.Init(stream);output.Play();while(output.PlaybackState==PlaybackState.Playing&&!cancelled())Thread.Sleep(30);output.Stop();}}
 static bool MicMuted(){return MicrophoneAudio.Read().Muted;}
 // Music would drown out the playback, so it waits.
 static Action PauseMusic(){var paused=new List<GlobalSystemMediaTransportControlsSession>();try{var request=WinRT.Await(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());if(request.Wait(2000))foreach(var session in request.Result.GetSessions())if(session.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing&&WinRT.Await(session.TryPauseAsync()).Wait(1500))paused.Add(session);}catch{}return ()=>{foreach(var session in paused)WinRT.Await(session.TryPlayAsync()).Wait(1500);};}
}

static class AudioTools {
 public static void Recover(){SoundRecorder.Shared.Recover();ThreadPool.QueueUserWorkItem(delegate{OnlyThis.Shared.Recover();});}
 public static void Shutdown(){try{MicTest.Shared.Stop();OnlyThis.Shared.Stop();}catch{}SoundRecorder.Shared.Shutdown();}
}
