using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// A single per-session owner. No shell polling processes, screenshot work, or UI focus changes.
sealed class RimeRuntime : ApplicationContext {
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=5000};
 readonly string folder=AppDomain.CurrentDomain.BaseDirectory;
 readonly SpotifyRepair spotifyRepair;
 readonly string zebar;
 volatile bool suspended,ending;DateTime ready=DateTime.MinValue;
 public RimeRuntime(){
  var config=Path.Combine(folder,"runtime-zebar.txt");zebar=File.Exists(config)?File.ReadAllText(config).Trim():Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"glzr.io","Zebar","zebar.exe");
  SystemEvents.PowerModeChanged+=Power;SystemEvents.SessionEnding+=Ending;
  spotifyRepair=new SpotifyRepair(()=>ending||suspended||Installing(),Log);
  timer.Tick+=delegate{Ensure();spotifyRepair.Tick();};timer.Start();Ensure();spotifyRepair.Tick();
 }
 void Power(object sender,PowerModeChangedEventArgs e){suspended=e.Mode==PowerModes.Suspend;if(e.Mode==PowerModes.Resume)ready=DateTime.UtcNow.AddSeconds(3);}
 void Ending(object sender,SessionEndingEventArgs e){ending=true;timer.Stop();spotifyRepair.Stop();}
 // One watch per program: while the process it found is alive, a check is an id lookup, not a snapshot.
 readonly System.Collections.Generic.Dictionary<string,ProcessWatch> watches=new System.Collections.Generic.Dictionary<string,ProcessWatch>(StringComparer.OrdinalIgnoreCase);
 bool Running(string name){ProcessWatch watch;if(!watches.TryGetValue(name,out watch))watches[name]=watch=new ProcessWatch(TimeSpan.Zero,true,name);return watch.Running;}
 void Start(string path,string args){string name=Path.GetFileNameWithoutExtension(path);if(Running(name)||!File.Exists(path))return;try{
  Process.Start(new ProcessStartInfo(path,args){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=folder}).Dispose();Log("Started "+name);
 }catch(Exception e){Log(name+": "+e.Message);}}
 bool Installing(){using(var mutex=new Mutex(false,"Local\\RimeInstall")){bool acquired=false;try{try{acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}return !acquired;}finally{if(acquired)mutex.ReleaseMutex();}}}
 void Ensure(){if(ending||suspended||DateTime.UtcNow<ready||Installing())return;try{
  // Exiting the window manager intentionally also disables recovery.
  if(!Running("glazewm"))return;
  Start(Path.Combine(folder,"RimeControlCenter.exe"),"--register");Start(zebar,"");
  Start(Path.Combine(folder,"RimeSpotlight.exe"),"--background");
  Start(Path.Combine(folder,"RimeWorkspaceIndicator.exe"),"");
 }catch(Exception e){Log(e.Message);}finally{ready=DateTime.UtcNow.AddSeconds(5);}}
 void Log(string text){try{var path=Path.Combine(folder,"runtime.log");if(File.Exists(path)&&new FileInfo(path).Length>65536)File.Move(path,path+"."+DateTime.UtcNow.Ticks+".old");File.AppendAllText(path,DateTime.UtcNow.ToString("o")+" "+text+Environment.NewLine);}catch{}}
 protected override void Dispose(bool disposing){if(disposing){ending=true;spotifyRepair.Stop();timer.Stop();timer.Dispose();SystemEvents.PowerModeChanged-=Power;SystemEvents.SessionEnding-=Ending;}base.Dispose(disposing);}
 [STAThread]static void Main(string[] args){bool created;using(var mutex=new Mutex(true,"Local\\RimeRuntime",out created)){if(!created)return;Application.Run(new RimeRuntime());}}
}
