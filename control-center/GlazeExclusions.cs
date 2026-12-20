using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

/// <summary>glaze-exclusions.json beside the helper: apps GlazeWM keeps out of tiling, or out entirely.</summary>
sealed class GlazeExclusionSettings {
 /// <summary>Stay on their workspace, never tiled or resized (how games are handled).</summary>
 public List<string> tiling {get;set;}
 /// <summary>GlazeWM ignores them completely: no tiling, workspaces, borders or focus handling.</summary>
 public List<string> complete {get;set;}
}

/// <summary>
/// Tiling exclusions are applied by the workspace launch router, like games: a window is floated only
/// when GlazeWM tiles it. A config rule would also float full-screen windows, which GlazeWM then shrinks
/// to fit the gaps. Complete exclusions are an 'ignore' rule in GlazeWM's config, plus 'ignore' sent to
/// windows that are already open.
/// </summary>
static class GlazeExclusions {
 const string Begin="  # BEGIN RIME GLAZEWM EXCLUSIONS (Control Center > Configure > Exclusions)",End="  # END RIME GLAZEWM EXCLUSIONS";
 internal static string Path {get{return System.IO.Path.Combine(AppCatalog.Folder,"glaze-exclusions.json");}}
 static string ConfigPath {get{return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".glzr\glazewm\config.yaml");}}
 static readonly object gate=new object();static DateTime loadedStamp=DateTime.MinValue;static GlazeExclusionSettings cached=new GlazeExclusionSettings{tiling=new List<string>(),complete=new List<string>()};

 /// <summary>Process names without ".exe", trimmed, de-duplicated; separators are commas, semicolons or new lines.</summary>
 internal static List<string> Names(string text){
  return (text??"").Split(new[]{',',';','\r','\n','|'},StringSplitOptions.RemoveEmptyEntries).Select(Name).Where(s=>s.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
 }
 internal static string Name(string value){value=(value??"").Trim().Trim('"','\'');if(value.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))value=value.Substring(0,value.Length-4);return value.Trim();}

 public static GlazeExclusionSettings Load(){
  lock(gate){
   DateTime stamp;try{stamp=File.Exists(Path)?File.GetLastWriteTimeUtc(Path):DateTime.MinValue;}catch{stamp=DateTime.MinValue;}
   if(stamp!=loadedStamp){
    GlazeExclusionSettings value=null;try{if(stamp!=DateTime.MinValue)value=new JavaScriptSerializer().Deserialize<GlazeExclusionSettings>(File.ReadAllText(Path));}catch{}
    value=value??new GlazeExclusionSettings();
    value.tiling=Names(String.Join(",",value.tiling??new List<string>()));value.complete=Names(String.Join(",",value.complete??new List<string>()));
    cached=value;loadedStamp=stamp;
   }
   return new GlazeExclusionSettings{tiling=cached.tiling.ToList(),complete=cached.complete.ToList()};
  }
 }
 /// <summary>Called by the router for every window GlazeWM reports; reads the file only when it changed.</summary>
 public static bool ExcludesTiling(string process){var name=Name(process);return name.Length>0&&Load().tiling.Contains(name,StringComparer.OrdinalIgnoreCase);}

 /// <summary>Saves both lists, updates GlazeWM's config and the windows already open. Returns a status line.</summary>
 public static string Save(string tilingText,string completeText){
  var value=new GlazeExclusionSettings{tiling=Names(tilingText),complete=Names(completeText)};
  // An app ignored completely is never tiled either; listing it twice would only confuse.
  value.tiling=value.tiling.Where(n=>!value.complete.Contains(n,StringComparer.OrdinalIgnoreCase)).ToList();
  var temp=Path+".tmp";File.WriteAllText(temp,new JavaScriptSerializer().Serialize(value),new UTF8Encoding(false));
  if(File.Exists(Path))File.Replace(temp,Path,null);else File.Move(temp,Path);
  bool reloaded=Sync();int changed=ApplyToOpenWindows(value);
  return "Saved."+(reloaded?" GlazeWM's config was updated.":"")+(changed>0?" "+changed+" open window"+(changed==1?" was":"s were")+" updated.":"")+(value.complete.Count>0?" Apps removed from the complete list are managed again once reopened.":"");
 }

 /// <summary>Puts the complete-exclusion rule in GlazeWM's config. Returns whether the config changed.</summary>
 public static bool Sync(){
  var names=Load().complete;
  using(var mutex=new Mutex(false,"Local\\LiamRimeWorkspaceRules")){
   bool held=false;
   try{
    try{held=mutex.WaitOne(5000);}catch(AbandonedMutexException){held=true;}
    if(!held)throw new Exception("GlazeWM's config is being updated. Try again.");
    string original=File.ReadAllText(ConfigPath);string next=Generate(original,names);
    if(next==original)return false;
    var utf8=new UTF8Encoding(false);File.WriteAllText(ConfigPath+".before-exclusions.bak",original,utf8);File.WriteAllText(ConfigPath,next,utf8);
    try{GlazeCommand.ReloadConfig();}
    catch{File.WriteAllText(ConfigPath,original,utf8);try{GlazeCommand.Command("wm-reload-config");}catch{}throw new Exception("GlazeWM rejected the exclusion rule; the previous config was restored.");}
    return true;
   }finally{if(held)mutex.ReleaseMutex();}
  }
 }
 /// <summary>Replaces Rime's owned exclusion block (or removes it when the list is empty). Everything else is kept.</summary>
 internal static string Generate(string config,IList<string> complete){
  string nl=config.Contains("\r\n")?"\r\n":"\n";
  var owned=new Regex("(?ms)^"+Regex.Escape(Begin.Substring(0,Begin.IndexOf('(')))+".*?^"+Regex.Escape(End)+"[^\\r\\n]*(\\r?\\n)?");
  string block=complete.Count==0?"":Begin+nl+"  - commands: ['ignore']"+nl+"    match:"+nl+"      - window_process: { regex: '(?i)^("+String.Join("|",complete.Select(n=>Regex.Escape(n).Replace("'","''").Replace("\\ "," ")))+")$' }"+nl+End+nl;
  var match=owned.Match(config);
  if(match.Success)return config.Remove(match.Index,match.Length).Insert(match.Index,block);
  if(block.Length==0)return config;
  var header=new Regex(@"(?m)^window_rules:[ \t]*\r?\n").Match(config);
  if(!header.Success)throw new Exception("No window_rules section in GlazeWM's config.");
  return config.Insert(header.Index+header.Length,block);
 }

 /// <summary>The CLI rejects state flags such as --centered=false after a targeted command; the socket takes the whole line.</summary>
 static void Socket(string command){
  using(var socket=new System.Net.WebSockets.ClientWebSocket()){
   socket.Options.Proxy=null;var token=new CancellationTokenSource(3000).Token;
   socket.ConnectAsync(new Uri("ws://127.0.0.1:6123"),token).Wait();
   socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(command)),System.Net.WebSockets.WebSocketMessageType.Text,true,token).Wait();
   var buffer=new byte[65536];System.Net.WebSockets.WebSocketReceiveResult part;do{part=socket.ReceiveAsync(new ArraySegment<byte>(buffer),token).Result;}while(!part.EndOfMessage);
  }
 }
 /// <summary>Floats tiled windows of tiling-excluded apps and ignores open windows of completely excluded ones.</summary>
 static int ApplyToOpenWindows(GlazeExclusionSettings value){
  int changed=0;
  try{
   var root=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<Dictionary<string,object>>(GlazeCommand.Run("query windows"));
   foreach(Dictionary<string,object> w in (IEnumerable)((Dictionary<string,object>)root["data"])["windows"]){
    string process=Name(Convert.ToString(w["processName"])),id=Convert.ToString(w["id"]);Guid guid;if(!Guid.TryParse(id,out guid))continue;
    object raw;var state=w.TryGetValue("state",out raw)?raw as Dictionary<string,object>:null;string type=state==null?"":Convert.ToString(state["type"]);
    if(value.complete.Contains(process,StringComparer.OrdinalIgnoreCase)){GlazeCommand.Command("--id "+guid+" ignore");changed++;}
    else if(value.tiling.Contains(process,StringComparer.OrdinalIgnoreCase)&&GameWorkspacePolicy.ShouldFloat(type)){Socket("command --id "+guid+" "+GameWorkspacePolicy.FloatingCommand);changed++;}
   }
  }catch{}
  return changed;
 }
}
