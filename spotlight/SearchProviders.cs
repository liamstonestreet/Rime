using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;

sealed class SpotlightResult:System.ComponentModel.INotifyPropertyChanged {
 public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;string name,detail;void Tell(string property){if(PropertyChanged!=null)PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs(property));}
 public string Name {get{return name;}set{if(name==value)return;name=value;Tell("Name");}} public string Detail {get{return detail;}set{if(detail==value)return;detail=value;Tell("Detail");}} public string Kind {get;set;} public string Value {get;set;}
 public AppEntry App {get;set;} public long Handle {get;set;} public uint ProcessId {get;set;}
 public ImageSource Icon {get{return Thumb!=null?Thumb:App==null?null:App.Icon;}}
 public ImageSource Thumb {get;set;}
 public string Glyph {get;set;}
 // Only tool icons live in the icon font; the plain symbols need the text font.
 public System.Windows.Media.FontFamily SymbolFont {get{return Glyph==null?null:global::Glyph.Font;}}
 public string Symbol {get{return App!=null||Thumb!=null?"":Glyph!=null?Glyph:Kind=="copy"?"=":Kind=="window"?"\u25a3":Kind=="path"?"\u25a1":Kind=="uri"?"\u2197":"/";}}
 public string Key {get{return Kind+"|"+Value;}}
}

static class SpotlightSearch {
 public static SpotlightResult Result(string name,string detail,string kind,string value){return new SpotlightResult{Name=name,Detail=detail,Kind=kind,Value=value};}
 static readonly string[][] commands=ToolCommands.All.Concat(new[]{
  new[]{"/apps","Find installed apps","Spotify"},new[]{"/calc","Calculate or convert units","sqrt(144) + 8"},new[]{"/files","Find files in your personal folders","report"},new[]{"/folders","Find folders","projects"},new[]{"/windows","Switch to a running window","Discord"},new[]{"/web","Search the web","your search"},new[]{"/settings","Open a Windows settings page","sound"},new[]{"/copy","Copy text to the clipboard","text"},
  new[]{"/home","Open your home folder",""},new[]{"/desktop","Open Desktop",""},new[]{"/documents","Open Documents",""},new[]{"/downloads","Open Downloads",""},new[]{"/recycle","Open Recycle Bin",""},new[]{"/date","Copy today's date",""},new[]{"/time","Copy the current time",""},new[]{"/openall","Open your configured apps",""},new[]{"/closeall","Force-close apps across all workspaces",""},new[]{"/refresh","Refresh installed apps and search caches",""},new[]{"/reload","Reload all of Rime, like running setup again",""},new[]{"/lock","Lock Windows",""},new[]{"/help","Browse commands",""}
 }).ToArray();
 // Microsoft documents these ms-settings targets at learn.microsoft.com/windows/apps/develop/launch/launch-settings.
 static readonly string[][] settings={new[]{"Display","display"},new[]{"Sound","sound"},new[]{"Bluetooth","bluetooth"},new[]{"Wi-Fi","network-wifi"},new[]{"Network","network-status"},new[]{"VPN","network-vpn"},new[]{"Installed apps","appsfeatures"},new[]{"Default apps","defaultapps"},new[]{"Notifications","notifications"},new[]{"Storage","storagesense"},new[]{"Power","powersleep"},new[]{"Windows Update","windowsupdate"},new[]{"Personalization","personalization"},new[]{"Fonts","fonts"},new[]{"Microphone privacy","privacy-microphone"}};
 static SpotlightResult Shortcut(string name){
  switch(name){
   case "/home":return Result(name,"Open your home folder","path",Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
   case "/desktop":return Result(name,"Open your Desktop folder","path",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
   case "/documents":return Result(name,"Open your Documents folder","path",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
   case "/downloads":return Result(name,"Open your Downloads folder","path",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"));
   case "/recycle":return Result(name,"Open the Recycle Bin","recycle","");
   case "/date":return Result(name,"Copy today's date  \u00b7  "+DateTime.Now.ToString("yyyy-MM-dd"),"copy",DateTime.Now.ToString("yyyy-MM-dd"));
   case "/time":return Result(name,"Copy the current time  \u00b7  "+DateTime.Now.ToString("HH:mm:ss"),"copy",DateTime.Now.ToString("HH:mm:ss"));
   case "/openall":return Result(name,"Open your chosen apps, set in Control Center > Configure > Spotlight","openall","");
   case "/closeall":return Result(name,"Force-close apps on every workspace. Unsaved work is lost.","closeall","");
   case "/refresh":return Result(name,"Refresh the list of apps, windows and files","refresh","");
   case "/reload":return Result(name,"Reload all of Rime, like running setup again","reload","");
   case "/lock":return Result(name,"Lock Windows","lock","");
   default:return Result("/help","Browse every command","query","/");
  }
 }
 public static SpotlightResult Web(string query){return Result("Search web for \u201c"+query+"\u201d","Open in your default browser","uri",(SpotlightSettings.Current.webEngine=="bing"?"https://www.bing.com/search?q=":SpotlightSettings.Current.webEngine=="duckduckgo"?"https://duckduckgo.com/?q=":"https://www.google.com/search?q=")+Uri.EscapeDataString(query));}
 public static string WebAddress(string query){Uri uri;if(Uri.TryCreate(query,UriKind.Absolute,out uri)&&(uri.Scheme=="https"||uri.Scheme=="http"))return uri.AbsoluteUri;if(Regex.IsMatch(query,@"^(?:localhost(?::\d+)?|(?:[a-z0-9-]+\.)+[a-z]{2,})(?::\d+)?(?:/\S*)?$",RegexOptions.IgnoreCase))return "https://"+query;return null;}
 static bool MathLike(string text){return Regex.IsMatch(text,@"^(?:[=+\-]?[\d.(]|(?:sqrt|abs|round|floor|ceil|sin|cos|tan|log|ln|exp|min|max|pow)\s*\(|pi\b|e\b|\u03c0)",RegexOptions.IgnoreCase);}
 static SpotlightResult Calculate(string text,bool explicitMode){
  if(text.StartsWith("="))text=text.Substring(1).Trim();if(!explicitMode&&!MathLike(text))return null;
  try{string answer;if(!SpotlightCalculator.Convert(text,out answer))answer=SpotlightCalculator.Format(SpotlightCalculator.Evaluate(text));return Result(answer,text+"  \u00b7  Enter to copy","copy",answer);}
  catch(FormatException e){return explicitMode||Regex.IsMatch(text,@"[+*/^%()]|\s+(?:to|in)\s+")?Result("Check your calculation",e.Message,"hint",""):null;}
 }
 static SpotlightResult[] Apps(AppEntry[] apps,string text){return RimeSpotlight.RankApps(apps,text).Select(app=>new SpotlightResult{Name=app.Name,Detail="Application",Kind="app",Value=app.Key,App=app}).ToArray();}
 static IEnumerable<SpotlightResult> Windows(SpotlightResult[] windows,string text){return windows.Where(w=>RimeSpotlight.Score(w.Name+" "+w.Detail,text)>0).Take(SpotlightSettings.Current.maxResults);}
 public static SpotlightResult[] Quick(string query,AppEntry[] apps,SpotlightResult[] windows){
  var rows=Find(query,apps,windows);string typed=query.Trim();if(!typed.StartsWith("/"))return rows;int space=typed.IndexOf(' ');var icon=ToolCommands.Icon((space<0?typed:typed.Substring(0,space)).ToLowerInvariant());
  if(icon!=null)foreach(var row in rows)if(row.Glyph==null&&row.App==null&&row.Kind!="window")row.Glyph=icon;return rows;
 }
 static SpotlightResult[] Find(string query,AppEntry[] apps,SpotlightResult[] windows){
  string text=query.Trim();if(text.Length==0)return SpotlightSettings.Current.searchApps?Apps(apps,""):new SpotlightResult[0];if(text=="~")return new[]{Shortcut("/home")};
  if(text.StartsWith("/")){
   int split=text.IndexOf(' ');string command=split<0?text:text.Substring(0,split);string arg=split<0?"":text.Substring(split+1).Trim();command=command.ToLowerInvariant();if(command=="/launch")command="/openall";
   var tool=ToolCommands.Rows(command,arg);if(tool!=null)return tool;
   if(command=="/help")return commands.Where(c=>c[0]!="/help"&&(arg.Length==0||c[0].IndexOf(arg,StringComparison.OrdinalIgnoreCase)>=0||c[1].IndexOf(arg,StringComparison.OrdinalIgnoreCase)>=0)).Select(c=>Command(c)).ToArray();
   if(command=="/apps")return Apps(apps,arg);
   if(command=="/settings")return settings.Where(s=>arg.Length==0||RimeSpotlight.Score(s[0],arg)>0).Select(s=>Result(s[0],"Windows settings","uri","ms-settings:"+s[1])).ToArray();
   if(command=="/windows")return Windows(windows,arg).ToArray();
   if(command=="/calc")return new[]{arg.Length==0?Result(command,"Calculate or convert, like 20% of 150, sqrt(144) or 5 km to mi","query","/calc "):Calculate(arg,true)};
   if(command=="/web")return new[]{arg.Length==0?Result(command,"Search the web. Type what to look for.","query","/web "):Web(arg)};
   if(command=="/copy")return new[]{arg.Length==0?Result(command,"Copy text to the clipboard. Type the text.","query","/copy "):Result(arg,"Enter to copy","copy",arg)};
   if(command=="/files"||command=="/folders")return arg.Length==0?new[]{Result(command,(command=="/files"?"Find a file":"Find a folder")+" in Desktop, Documents and Downloads","query",command+" ")}:new SpotlightResult[0];
   var exact=commands.FirstOrDefault(c=>c[0]==command);if(exact!=null)return new[]{Command(exact)};
   return commands.Where(c=>c[0].StartsWith(command,StringComparison.OrdinalIgnoreCase)).Select(c=>Command(c)).ToArray();
  }
  var result=new List<SpotlightResult>();var calculation=SpotlightSettings.Current.calculator?Calculate(text,false):null;if(calculation!=null){result.Add(calculation);return result.ToArray();}
  string address=WebAddress(text);if(address!=null){result.Add(Result(address,"Open website","uri",address));return result.ToArray();}
  if(SpotlightSettings.Current.searchApps)result.AddRange(Apps(apps,text).Take(5));if(SpotlightSettings.Current.searchWindows)result.AddRange(Windows(windows,text).Take(2));if(SpotlightSettings.Current.webFallback)result.Add(Web(text));return result.ToArray();
 }
 static SpotlightResult Command(string[] command){if(ToolCommands.All.Contains(command)){if(command[2].Length==0){var ready=ToolCommands.Rows(command[0],"")[0];if(command[0]!="/record"||!ScreenRecorder.Recording)ready.Detail=command[1];return ready;}var row=Result(command[0],command[1]+(command[2].Length>0?" \u00b7 "+command[2]:""),"query",command[0]+(command[2].Length>0?" ":""));row.Glyph=ToolCommands.Icon(command[0]);return row;}var other=command[2].Length==0?Shortcut(command[0]):Result(command[0],command[1]+" \u00b7 "+command[2],"query",command[0]+" ");other.Glyph=ToolCommands.Icon(command[0]);return other;}
 public static bool FileQuery(string query,out string term,out bool folders){
  term=query.Trim();folders=false;if(!SpotlightSettings.Current.automaticFiles&&!term.StartsWith("/files ",StringComparison.OrdinalIgnoreCase)&&!term.StartsWith("/folders ",StringComparison.OrdinalIgnoreCase))return false;if(term.StartsWith("/files ",StringComparison.OrdinalIgnoreCase))term=term.Substring(7).Trim();else if(term.StartsWith("/folders ",StringComparison.OrdinalIgnoreCase)){term=term.Substring(9).Trim();folders=true;}else if(term.StartsWith("/")||term.StartsWith("=")||WebAddress(term)!=null)return false;
  return term.Length>=2;
 }
 public static SpotlightResult[] MergeFiles(SpotlightResult[] quick,SpotlightResult[] files){return quick.Where(r=>r.Kind!="uri").Concat(files).Concat(quick.Where(r=>r.Kind=="uri")).Take(SpotlightSettings.Current.maxResults).ToArray();}
}

static class SpotlightFiles {
 sealed class Entry {public string Path,Name;public bool Folder;}
 static readonly object gate=new object();static Entry[] entries;static DateTime built;static Task<Entry[]> building;static int revision;
 static readonly HashSet<string> skip=new HashSet<string>(new[]{"node_modules",".git",".svn",".cache","AppData","bin","obj"},StringComparer.OrdinalIgnoreCase);
 public static void Invalidate(){lock(gate){entries=null;building=null;revision++;}}
 static Entry[] Build(int generation){
  var roots=SpotlightSettings.Current.Roots();
  var result=Scan(roots,50000,TimeSpan.FromSeconds(2));lock(gate){if(generation==revision){entries=result;built=DateTime.UtcNow;}}return result;
 }
 internal static EntryProxy[] CheckScan(string root){return Scan(new[]{root},100,TimeSpan.FromSeconds(1)).Select(e=>new EntryProxy{Path=e.Path,Folder=e.Folder}).ToArray();}
 internal sealed class EntryProxy {public string Path;public bool Folder;}
 static Entry[] Scan(string[] roots,int limit,TimeSpan budget){
  var result=new List<Entry>();var queue=new Queue<Tuple<string,int>>(roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).Select(r=>Tuple.Create(r,0)));var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var clock=System.Diagnostics.Stopwatch.StartNew();
  while(queue.Count>0&&result.Count<limit&&clock.Elapsed<budget){var current=queue.Dequeue();if(!seen.Add(current.Item1))continue;
   try{foreach(var path in Directory.EnumerateFileSystemEntries(current.Item1)){
    if(result.Count>=limit||clock.Elapsed>=budget)break;
    try{var attributes=File.GetAttributes(path);if((attributes&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))!=0)continue;bool folder=(attributes&FileAttributes.Directory)!=0;var name=Path.GetFileName(path);if(folder&&skip.Contains(name))continue;
     result.Add(new Entry{Path=path,Name=name,Folder=folder});if(folder&&current.Item2<8)queue.Enqueue(Tuple.Create(path,current.Item2+1));
    }catch{}
   }}catch{}
  }return result.ToArray();
 }
 public static async Task<SpotlightResult[]> Search(string term,bool folders,CancellationToken token){
  // Direct local paths support ~ and environment variables without launching a command interpreter.
  var direct=await Task.Run(()=>{
   var path=Environment.ExpandEnvironmentVariables(term.Trim('"'));if(path=="~"||path.StartsWith("~\\")||path.StartsWith("~/"))path=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)+path.Substring(1);
   if(path.StartsWith(@"\\")||!Path.IsPathRooted(path))return null;
   return Directory.Exists(path)||!folders&&File.Exists(path)?SpotlightSearch.Result(Path.GetFileName(path.TrimEnd('\\','/')),path,"path",path):null;
  }).ConfigureAwait(false);
  token.ThrowIfCancellationRequested();if(direct!=null)return new[]{direct};
  Task<Entry[]> task;lock(gate){if(entries!=null&&DateTime.UtcNow-built<TimeSpan.FromMinutes(2))task=Task.FromResult(entries);else{if(building==null||building.IsCompleted){int generation=revision;building=Task.Run(()=>Build(generation));}task=building;}}
  var data=await task.ConfigureAwait(false);token.ThrowIfCancellationRequested();
  return data.Where(e=>!folders||e.Folder).Select(e=>new{Entry=e,Score=RimeSpotlight.Score(e.Name,term)}).Where(e=>e.Score>0).OrderByDescending(e=>e.Score).ThenBy(e=>e.Entry.Name.Length).ThenBy(e=>e.Entry.Name,StringComparer.OrdinalIgnoreCase).Take(SpotlightSettings.Current.maxResults).Select(e=>SpotlightSearch.Result(e.Entry.Name,(e.Entry.Folder?"Folder \u00b7 ":"File \u00b7 ")+e.Entry.Path,"path",e.Entry.Path)).ToArray();
 }
}
