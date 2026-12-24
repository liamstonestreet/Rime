using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.Wave;

/// <summary>Checks the player's extras with made-up sound and made-up apps. No device, app volume or clipboard is touched.</summary>
static class AudioToolChecks {
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 static void Until(Func<bool> done,int limit,string message){var clock=System.Diagnostics.Stopwatch.StartNew();while(!done()){if(clock.ElapsedMilliseconds>limit)throw new Exception(message);Thread.Sleep(15);}}
 /// <summary>Hands out the queued blocks, then nothing, like Windows does.</summary>
 sealed class FakePcm:IPcmSource {public readonly Queue<byte[]> Blocks=new Queue<byte[]>();public bool Fail;public volatile bool Disposed;public bool Current {get{return true;}}public int Read(byte[] buffer){if(Fail)throw new Exception("unplugged");lock(Blocks){if(Blocks.Count==0)return 0;var block=Blocks.Dequeue();block.CopyTo(buffer,0);return block.Length;}}public void Dispose(){Disposed=true;}}
 static byte[] Tone(double seconds,double loudness){var data=new byte[(int)(seconds*48000)*4];for(int i=0;i<data.Length/4;i++){short v=(short)(loudness*32000*Math.Sin(2*Math.PI*440*i/48000+.3));if(v==0)v=1;BitConverter.GetBytes(v).CopyTo(data,i*4);BitConverter.GetBytes(v).CopyTo(data,i*4+2);}return data;}
 public static void Run(){Recording();Only();Mic();Card();Clock();}
 static void Recording(){
  string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sound-check-"+Guid.NewGuid().ToString("N")),drafts=Path.Combine(root,"drafts"),folder=Path.Combine(root,"out");
  try{var source=new FakePcm();var recorder=new SoundRecorder(()=>source,drafts,folder);string text,file;
   source.Blocks.Enqueue(new byte[96000]);source.Blocks.Enqueue(Tone(.6,.5));source.Blocks.Enqueue(new byte[PcmCapture.Second/2]);source.Blocks.Enqueue(Tone(.4,.5));source.Blocks.Enqueue(new byte[PcmCapture.Second]);
   recorder.Start();Until(()=>{lock(source.Blocks)return source.Blocks.Count==0;},3000,"Recording never read the sound");Thread.Sleep(60);Check(recorder.Active&&recorder.Heard,"Recording must run until stopped");recorder.Stop();text=file=null;Until(()=>recorder.TakeResult(out text,out file),15000,"Recording was not saved");
   Check(file!=null&&File.Exists(file)&&Path.GetDirectoryName(file)==folder&&text.StartsWith("Saved"),"Saved file: "+text);using(var reader=new AudioFileReader(file))Check(Math.Abs(reader.TotalTime.TotalSeconds-1.5)<.12,"Silence before and after must go, the pause between must stay: "+reader.TotalTime.TotalSeconds);Check(Directory.GetFiles(drafts).Length==0,"No draft may be left");Check(source.Disposed&&!recorder.TakeResult(out text,out file),"One result per recording");
   Until(()=>!recorder.Active,2000,"Recorder must be free again");source=new FakePcm();source.Blocks.Enqueue(new byte[96000]);recorder.Start();Thread.Sleep(80);recorder.Stop();Until(()=>recorder.TakeResult(out text,out file),3000,"Silent recording must end");Check(file==null&&text.Contains("Nothing was playing")&&Directory.GetFiles(folder).Length==1,"Silence must not make a file");
   int opened=0;FakePcm broken=new FakePcm{Fail=true};source=new FakePcm();source.Blocks.Enqueue(Tone(.5,.3));Until(()=>{recorder.Start();return recorder.Active;},2000,"Restart");recorder.Stop();Until(()=>recorder.TakeResult(out text,out file),6000,"Restarted recording ends");
   var moving=new SoundRecorder(()=>opened++==0?broken:source,drafts,folder);source.Blocks.Enqueue(Tone(.5,.3));moving.Start();Until(()=>moving.Heard,3000,"A lost output must be opened again");Check(broken.Disposed&&opened==2,"The lost output must be closed");moving.Stop();Until(()=>moving.TakeResult(out text,out file),15000,"Recording after a switch must save");Check(file!=null,"Saved after a switch");
   int before=Directory.GetFiles(folder).Length;using(var draft=new WaveFileWriter(Path.Combine(drafts,"Sound 2026-12-24 08.00.00.wav"),PcmCapture.Format)){var tone=Tone(1.2,.4);draft.Write(tone,0,tone.Length);}new SoundRecorder(()=>source,drafts,folder).Recover();Until(()=>Directory.GetFiles(folder).Length==before+1&&Directory.GetFiles(drafts).Length==0,15000,"A recording cut off by a restart must be finished");
  }finally{for(int i=0;i<20&&Directory.Exists(root);i++)try{Directory.Delete(root,true);}catch(IOException){Thread.Sleep(100);}}
  Console.WriteLine("PASS: recordings drop outer silence, keep pauses, survive an output change and a restart, and never save silence.");
 }
 static void Only(){
  var apps=new[]{new AppSound{Id="1",Key="spotify",Playing=true},new AppSound{Id="2",Key="chrome",Playing=true},new AppSound{Id="3",Key="discord",Muted=true},new AppSound{Id="4",Key="system"},new AppSound{Id="5",Key="rimecontrolcenter"}}.ToList();var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"only-check-"+Guid.NewGuid().ToString("N")+".txt");bool alive=true;Action<string,bool> mute=(id,value)=>apps.Single(a=>a.Id==id).Muted=value;Func<string> quiet=()=>String.Join(",",apps.Where(a=>a.Muted).Select(a=>a.Id));Func<AppSound[]> read=()=>apps.Select(a=>new AppSound{Id=a.Id,Key=a.Key,Muted=a.Muted,Playing=a.Playing}).ToArray();
  try{Check(OnlyThis.Match("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",read())=="spotify"&&OnlyThis.Match("Chrome",read())=="chrome"&&OnlyThis.Match("308046B0AF4A39CB",read())==null&&OnlyThis.Match("308046B0AF4A39CB",new[]{apps[1],apps[4],apps[3]})=="chrome","The music's app");
   var only=new OnlyThis(read,mute,k=>alive,file);Check(!only.Start("nobody")&&!only.On&&quiet()=="3","An unknown player must change nothing");Check(only.Start("Spotify.exe")&&only.On&&quiet()=="2,3,4","Everything but the music and Rime: "+quiet());Check(File.ReadAllLines(file).OrderBy(x=>x).SequenceEqual(new[]{"chrome","system"}),"Muted apps are written down");
   apps.Add(new AppSound{Id="6",Key="game"});only.Step();Check(quiet()=="2,3,4,6","An app that starts later is muted too");mute("2",false);only.Step();only.Step();Check(quiet()=="3,4,6","An app unmuted by hand stays on");apps.RemoveAll(a=>a.Id=="6");only.Stop();Check(quiet()=="3"&&!only.On&&only.Owes&&File.ReadAllText(file).Trim()=="game","Only what it muted comes back; a closed app is still owed: "+quiet());
   apps.Add(new AppSound{Id="7",Key="game",Muted=true});var next=new OnlyThis(read,mute,k=>alive,file);next.Recover();Until(()=>!apps.Last().Muted,3000,"A muted app must come back after a restart");Until(()=>!File.Exists(file),2000,"Nothing is owed any more");Check(quiet()=="3","Apps you muted stay muted");
   Check(only.Start("spotify"),"Again");alive=false;only.Step();Check(!only.On&&quiet()=="3","Closing the music app brings the others back: "+quiet());
  }finally{if(File.Exists(file))File.Delete(file);}
  Console.WriteLine("PASS: Only this mutes and restores the right apps, including late, closed and hand-unmuted ones. Made-up apps only.");
 }
 static void Mic(){
  int played=0,resumed=0;bool muted=false;FakePcm source=null;Func<double,FakePcm> talk=loud=>{var pcm=new FakePcm();for(int i=0;i<11;i++)pcm.Blocks.Enqueue(Tone(.5,loud));return pcm;};var test=new MicTest(()=>source,(sound,stop)=>{played=sound.Length;},()=>()=>resumed++,()=>muted);
  foreach(var loud in new[]{Tuple.Create(.4,"good"),Tuple.Create(.03,"quiet"),Tuple.Create(1.03,"Too loud"),Tuple.Create(.001,"Didn't hear")}){played=0;source=talk(loud.Item1);test.Start();Until(()=>test.Stage=="done"&&!test.Busy,4000,"Mic test must end");Check(test.Message.Contains(loud.Item2),"Level "+loud.Item1+" said: "+test.Message);Check(source.Disposed&&(loud.Item2.StartsWith("Didn't")?played==0:played==5*PcmCapture.Second),"Five seconds are played back");}
  Check(resumed==4,"Music continues after each test");muted=true;test.Start();Until(()=>test.Stage=="done"&&!test.Busy,2000,"Muted");Check(test.Message.Contains("muted")&&test.Snapshot().StartsWith("{\"type\":\"mic-test\",\"stage\":\"done\"")&&BridgeCommand.Parse("mic-test:start").Kind==BridgeCommandKind.MicTest,"Muted microphone and bridge reply");test.Clear();Check(test.Stage=="idle","Clear");
  muted=false;source=new FakePcm();source.Blocks.Enqueue(Tone(.5,.4));test.Start();Until(()=>test.Stage=="speak",2000,"Speaking");test.Stop();Until(()=>!test.Busy,2000,"Stop");Check(test.Stage=="idle"&&test.Message==""&&source.Disposed&&resumed==5,"Stopping closes the microphone and resumes the music");
  Console.WriteLine("PASS: mic test records five seconds, plays them back, rates the level and always resumes music. Made-up voice only.");
 }
 static void Card(){
  var paint=new DrawingVisual();using(var dc=paint.RenderOpen()){dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(236,150,96),Color.FromRgb(60,70,160),50),null,new System.Windows.Rect(0,0,300,300));dc.DrawEllipse(Brushes.Gold,null,new System.Windows.Point(200,110),46,46);}var cover=new RenderTargetBitmap(300,300,96,96,PixelFormats.Pbgra32);cover.Render(paint);int at=0;
  foreach(var picture in new[]{SongCard.Draw(cover,"Dancing in the Dark","Mondo Loops","Nature's Beauty","https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC"),SongCard.Draw(null,"A very long song title that keeps on going well past the edge of any reasonable picture, live","An artist","","https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC"),SongCard.Draw(cover,"No link here","Someone",null,null)}){Check(picture.PixelWidth==1200&&picture.PixelHeight==440&&picture.Format==PixelFormats.Bgr24,"Card size");var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(picture));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"song-card-"+(++at)+".png")))png.Save(file);}
  Console.WriteLine("PASS: song cards draw with and without a cover and a link.");
 }
 static void Clock(){
  Check(SeekBar.Clock(0)=="0:00"&&SeekBar.Clock(65.9)=="1:05"&&SeekBar.Clock(3725)=="1:02:05","Clock");var bar=new SeekBar();double asked=-1;bar.Seek+=s=>asked=s;bar.Set(30,200,false,1,true);Check(bar.Visibility==System.Windows.Visibility.Visible&&bar.Now==30,"Paused position");bar.Set(30,200,true,1,true);Thread.Sleep(120);Check(bar.Now>30.08&&bar.Now<31,"It moves while playing");
  bar.Move(90,false);Check(asked<0&&bar.Now==90,"Dragging only previews");bar.Move(500,true);Check(asked==200,"Past the end stops at the end");bar.Move(90,true);bar.Set(31,200,false,1,true);Check(asked==90&&bar.Now>=90,"An old report must not pull it back");bar.Set(90.5,200,false,1,true);Check(bar.Now==90.5,"The new report is used");bar.Set(5,0,true,1,true);Check(bar.Visibility==System.Windows.Visibility.Collapsed,"Live streams have no line");
  Console.WriteLine("PASS: seek bar follows playback, drags, and hides for live streams.");
 }
}
