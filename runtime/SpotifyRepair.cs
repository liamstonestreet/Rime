using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Text.RegularExpressions;
using System.Collections.Generic;

// Optional integration: only runs if the user already installed our extension and Spicetify.
sealed class SpotifyRepair {
 readonly Func<bool> blocked;readonly Action<string> log;int busy;volatile bool stopped;DateTime due;string observed;DateTime observedAt;
 public SpotifyRepair(Func<bool> blocked,Action<string> log){this.blocked=blocked;this.log=log;}
 public void Stop(){stopped=true;}
 public void Tick(){if(stopped||DateTime.UtcNow<due||Interlocked.CompareExchange(ref busy,1,0)!=0)return;ThreadPool.QueueUserWorkItem(o=>{try{Check();}catch(Exception e){log("Spotify repair: "+e.Message);due=DateTime.UtcNow.AddMinutes(5);}finally{Interlocked.Exchange(ref busy,0);}});}
 void Check(){if(stopped||blocked())return;due=DateTime.UtcNow.AddSeconds(30);
  var state=SpotifyRepairState.Read();if(state==null)return;
  if(!state.NeedsRepair){observed=null;return;}
  // Give Spotify's updater time to finish writing; require a stable install signature.
  var now=DateTime.UtcNow;if(observed!=state.Signature){observed=state.Signature;observedAt=now;due=now.AddSeconds(5);return;}
  if(now-observedAt<TimeSpan.FromSeconds(5)){due=now.AddSeconds(5);return;}
  using(var mutex=new Mutex(false,"Local\\RimeSpotifyRepair")){bool held=false;try{
   try{held=mutex.WaitOne(0);}catch(AbandonedMutexException){held=true;}if(!held||stopped||blocked()||RunningInSession("spicetify"))return;
   log("Spotify repair required: "+state.Reason);
   bool wasRunning=RunningSpotify();
   if(!state.Registered&&!Run(state.Command,"config extensions rime-media-link.js")){due=now.AddMinutes(5);return;}
   // No implicit launch/restart: closed Spotify stays closed. A running client reloads once after success.
   if(!Run(state.Command,"backup apply --no-restart")){due=DateTime.UtcNow.AddMinutes(5);return;}
   var verified=SpotifyRepairState.Read();if(verified==null||verified.NeedsRepair){log("Spotify repair did not verify; retrying in five minutes. Check Spicetify/Spotify compatibility.");due=DateTime.UtcNow.AddMinutes(5);return;}
   observed=null;log("Spotify patch and Rime link extension verified.");
   if(wasRunning&&!stopped&&!blocked()&&RunningSpotify())Run(state.Command,"restart");
  }finally{if(held)mutex.ReleaseMutex();}}
 }
 bool Run(string command,string arguments){if(stopped||blocked())return false;
  var output=new System.Text.StringBuilder();object gate=new object();
  using(var process=new Process{StartInfo=new ProcessStartInfo(command,arguments){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Path.GetDirectoryName(command),RedirectStandardOutput=true,RedirectStandardError=true}}){
   DataReceivedEventHandler read=(o,e)=>{if(e.Data!=null)lock(gate){if(output.Length<12000)output.AppendLine(e.Data);}};process.OutputDataReceived+=read;process.ErrorDataReceived+=read;process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
   var deadline=DateTime.UtcNow.AddSeconds(120);while(!process.WaitForExit(500)){if(stopped||DateTime.UtcNow>deadline){try{process.Kill();}catch{}log("Spotify repair interrupted/timed out; will retry later.");return false;}}
   process.WaitForExit();if(process.ExitCode!=0){lock(gate)log("Spicetify "+arguments+" failed ("+process.ExitCode+"): "+Regex.Replace(output.ToString(),@"\x1B\[[0-9;]*[A-Za-z]","").Trim());return false;}return true;
  }
 }
 static bool RunningSpotify(){return RunningInSession("Spotify");}
 static bool RunningInSession(string name){int session;using(var current=Process.GetCurrentProcess())session=current.SessionId;foreach(var process in Process.GetProcessesByName(name))using(process){try{if(process.SessionId==session)return true;}catch{}}return false;}
}
sealed class SpotifyRepairState {
 public string Command,Signature,Reason;public bool Registered,NeedsRepair;
 internal static string VersionNumber(string value){var match=Regex.Match(value??"",@"\d+\.\d+\.\d+\.\d+");return match.Success?match.Value:"";}
 internal static bool Healthy(string actualVersion,string backupVersion,string html,bool extensionMatches,bool registered){return registered&&extensionMatches&&VersionNumber(actualVersion)!=""&&VersionNumber(actualVersion)==VersionNumber(backupVersion)&&(html??"").Contains("spicetify")&&html.Contains("rime-media-link.js");}
 internal static Dictionary<string,string> Ini(string text){var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);string section="";foreach(var raw in text.Split('\n')){var line=raw.Trim();if(line.StartsWith("[")&&line.EndsWith("]")){section=line.Substring(1,line.Length-2);continue;}if(line.StartsWith(";")||line.StartsWith("#"))continue;int at=line.IndexOf('=');if(at<0)continue;string key=line.Substring(0,at).Trim(),value=line.Substring(at+1).Trim();values[section+"/"+key]=value;values[key]=value;}return values;}
 public static SpotifyRepairState Read(){
  string roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),root=Path.Combine(roaming,"spicetify"),config=Path.Combine(root,"config-xpui.ini"),extension=Path.Combine(root,@"Extensions\rime-media-link.js");if(!File.Exists(config)||!File.Exists(extension))return null;
  string command=Path.Combine(local,@"spicetify\spicetify.exe");if(!File.Exists(command)){command=(Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator).Select(p=>Path.Combine(p.Trim('"'),"spicetify.exe")).FirstOrDefault(File.Exists);if(command==null)return null;}
  var ini=Ini(File.ReadAllText(config));string spotify,backup,extensions;if(!ini.TryGetValue("spotify_path",out spotify)||String.IsNullOrWhiteSpace(spotify))spotify=Path.Combine(roaming,"Spotify");if(!ini.TryGetValue("Backup/version",out backup))backup="";if(!ini.TryGetValue("extensions",out extensions))extensions="";
  string exe=Path.Combine(spotify,"Spotify.exe"),htmlPath=Path.Combine(spotify,@"Apps\xpui\index.html"),patched=Path.Combine(spotify,@"Apps\xpui\extensions\rime-media-link.js");if(!File.Exists(exe))return null;
  string version=FileVersionInfo.GetVersionInfo(exe).FileVersion,html=File.Exists(htmlPath)?File.ReadAllText(htmlPath):"";bool registered=extensions.Split('|').Any(e=>e.Trim()=="rime-media-link.js"),matches=File.Exists(patched)&&File.ReadAllText(patched)==File.ReadAllText(extension);
  return new SpotifyRepairState{Command=command,Registered=registered,NeedsRepair=!Healthy(version,backup,html,matches,registered),Reason="Spotify "+version+", Spicetify backup "+backup+", extension registered="+registered+", copied="+matches,Signature=version+"/"+backup+"/"+File.GetLastWriteTimeUtc(exe).Ticks+"/"+File.GetLastWriteTimeUtc(Path.Combine(spotify,@"Apps\xpui.spa")).Ticks+"/"+File.GetLastWriteTimeUtc(extension).Ticks+"/"+File.GetLastWriteTimeUtc(htmlPath).Ticks+"/"+File.GetLastWriteTimeUtc(config).Ticks};
 }
}
