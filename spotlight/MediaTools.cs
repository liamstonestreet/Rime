using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

/// <summary>The choices the tools remember between uses (tool-settings.json beside the helpers).</summary>
sealed class ToolSettings {
 public string videoFolder="",videoFormat="mp4",audioFormat="mp3",audioQuality="best",recordFormat="mp4";
 public bool audioOnly,subtitles,details=true,thumbnail=true,skipSponsors;
 public int quality;      // Tallest picture to download; 0 is the best available.
 public double compressTarget=10;
 static ToolSettings current;static string FileName {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tool-settings.json");}}
 public static ToolSettings Current {get{if(current==null){try{current=new JavaScriptSerializer().Deserialize<ToolSettings>(File.ReadAllText(FileName));}catch{}if(current==null)current=new ToolSettings();current.Normalize();}return current;}}
 public void Normalize(){if(!VideoPlan.VideoFormats.Contains(videoFormat))videoFormat="mp4";if(!VideoPlan.AudioFormats.Contains(audioFormat))audioFormat="mp3";if(!VideoPlan.AudioQualities.Contains(audioQuality))audioQuality="best";if(recordFormat!="gif")recordFormat="mp4";quality=quality<=0?0:Math.Max(144,Math.Min(4320,quality));if(Double.IsNaN(compressTarget)||compressTarget<1||compressTarget>4000)compressTarget=10;}
 public string Folder {get{try{if(!String.IsNullOrWhiteSpace(videoFolder)&&Directory.Exists(videoFolder))return videoFolder;}catch{}return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");}}
 public void Save(){try{JsonFile.Write(FileName,new JavaScriptSerializer().Serialize(this));}catch{}}
}

static class JsonFile {
 public static void Write(string path,string text){File.WriteAllText(path+".tmp",text);if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);}
}

/// <summary>Runs yt-dlp, ffmpeg and WinGet without a console. Children belong to one job, so none outlives Rime.</summary>
sealed class ToolProcess {
 readonly Process process;readonly StringBuilder errors=new StringBuilder();volatile bool cancelled;public bool Cancelled {get{return cancelled;}}
 public string Errors {get{lock(errors)return errors.ToString();}}
 public Task<int> Finished {get;private set;}
 public ToolProcess(string file,IEnumerable<string> arguments,Action<string> line,string folder=null){
  var info=new ProcessStartInfo(file,Join(arguments)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  if(folder!=null)info.WorkingDirectory=folder;info.EnvironmentVariables["PATH"]=MediaTools.SearchPath();info.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";info.EnvironmentVariables["PYTHONUTF8"]="1";
  process=new Process{StartInfo=info,EnableRaisingEvents=true};var done=new TaskCompletionSource<int>();Finished=done.Task;int open=3;Action finish=()=>{if(Interlocked.Decrement(ref open)==0){int code=-1;try{code=process.ExitCode;}catch{}done.TrySetResult(code);}};
  process.OutputDataReceived+=(s,e)=>{if(e.Data==null)finish();else if(line!=null)try{line(e.Data);}catch{}};
  process.ErrorDataReceived+=(s,e)=>{if(e.Data==null)finish();else{lock(errors){if(errors.Length>60000)errors.Remove(0,30000);errors.AppendLine(e.Data);}}};process.Exited+=delegate{finish();};
  process.Start();ToolJob.Add(process);process.BeginOutputReadLine();process.BeginErrorReadLine();
 }
 /// <summary>Asks ffmpeg to finish its file, the way pressing Q in its console does.</summary>
 public void Quit(){try{process.StandardInput.Write("q");process.StandardInput.Flush();process.StandardInput.Close();}catch{}}
 public void Cancel(){cancelled=true;Task.Run(()=>{try{foreach(var id in Tree((uint)process.Id))try{Process.GetProcessById((int)id).Kill();}catch{}}catch{}});}
 // yt-dlp starts ffmpeg as its own child, so cancelling ends the whole tree, children first.
 static List<uint> Tree(uint root){var all=ProcessList.Snapshot();var found=new List<uint>{root};for(int i=0;i<found.Count&&found.Count<200;i++)foreach(var entry in all)if(entry.Parent==found[i]&&!found.Contains(entry.Pid))found.Add(entry.Pid);found.Reverse();return found;}
 public static async Task<string> Output(string file,IEnumerable<string> arguments,CancellationToken stop){
  var text=new StringBuilder();var run=new ToolProcess(file,arguments,l=>{lock(text)text.AppendLine(l);});using(stop.Register(run.Cancel)){int code=await run.Finished;stop.ThrowIfCancellationRequested();if(code!=0)throw new ToolException(run.Errors);lock(text)return text.ToString();}
 }
 /// <summary>Windows argument quoting (CommandLineToArgvW rules), so names and links are always passed as plain text.</summary>
 public static string Join(IEnumerable<string> arguments){return String.Join(" ",arguments.Select(Quote));}
 internal static string Quote(string value){
  if(value.Length>0&&value.IndexOfAny(new[]{' ','\t','\n','\v','"'})<0)return value;var text=new StringBuilder("\"");int slashes=0;
  foreach(char c in value){if(c=='\\'){slashes++;continue;}if(c=='"')text.Append('\\',slashes*2+1);else text.Append('\\',slashes);slashes=0;text.Append(c);}
  return text.Append('\\',slashes*2).Append('"').ToString();
 }
}
sealed class ToolException:Exception{public ToolException(string message):base(message){}}

static class ToolJob {
 static readonly IntPtr job=Create();
 static IntPtr Create(){var handle=CreateJobObject(IntPtr.Zero,null);var info=new LIMITS();info.Basic.Flags=0x2000;int size=Marshal.SizeOf(typeof(LIMITS));var memory=Marshal.AllocHGlobal(size);try{Marshal.StructureToPtr(info,memory,false);SetInformationJobObject(handle,9,memory,(uint)size);}finally{Marshal.FreeHGlobal(memory);}return handle;}
 public static void Add(Process process){try{AssignProcessToJobObject(job,process.Handle);}catch{}}
 [StructLayout(LayoutKind.Sequential)] struct BASIC{public long ProcessTime,JobTime;public uint Flags;public UIntPtr Min,Max;public uint Active;public UIntPtr Affinity;public uint Priority,Scheduling;}
 [StructLayout(LayoutKind.Sequential)] struct LIMITS{public BASIC Basic;public ulong A,B,C,D,E,F;public UIntPtr G,H,I,J;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr security,string name);
 [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job,int kind,IntPtr info,uint size);
 [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
}

/// <summary>Finds yt-dlp and ffmpeg. Rime does not ship them; WinGet installs them when you choose to.</summary>
static class MediaTools {
 public static string YtDlp {get{return Find("yt-dlp.exe","yt-dlp.yt-dlp");}}
 public static string Ffmpeg {get{return Find("ffmpeg.exe","yt-dlp.FFmpeg","Gyan.FFmpeg","BtbN.FFmpeg");}}
 static readonly string winget=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WinGet");static readonly Dictionary<string,string> found=new Dictionary<string,string>();
 /// <summary>The current PATH. A resident program keeps the one it started with, which misses anything installed since.</summary>
 public static string SearchPath(){
  var parts=new List<string>();foreach(var target in new[]{EnvironmentVariableTarget.Process,EnvironmentVariableTarget.User,EnvironmentVariableTarget.Machine})try{parts.AddRange((Environment.GetEnvironmentVariable("PATH",target)??"").Split(';'));}catch{}
  parts.Add(Path.Combine(winget,"Links"));foreach(var tool in new[]{Find("deno.exe","DenoLand.Deno"),Find("ffmpeg.exe","yt-dlp.FFmpeg","Gyan.FFmpeg","BtbN.FFmpeg")})if(tool!=null)parts.Insert(0,Path.GetDirectoryName(tool));
  return String.Join(";",parts.Select(p=>Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'))).Where(p=>p.Length>0).Distinct(StringComparer.OrdinalIgnoreCase));
 }
 internal static void Use(string file,string path){lock(found)found[file]=path;}
 static string Find(string file,params string[] packages){
  string known;lock(found)if(found.TryGetValue(file,out known)&&File.Exists(known))return known;string hit=null;
  try{foreach(var package in packages){var root=Path.Combine(winget,"Packages");if(!Directory.Exists(root))break;hit=Directory.GetDirectories(root,package+"*").SelectMany(d=>Directory.GetFiles(d,file,SearchOption.AllDirectories)).FirstOrDefault();if(hit!=null)break;}}catch{}
  if(hit==null)foreach(var target in new[]{EnvironmentVariableTarget.User,EnvironmentVariableTarget.Machine,EnvironmentVariableTarget.Process})try{hit=(Environment.GetEnvironmentVariable("PATH",target)??"").Split(';').Select(p=>Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'))).Where(p=>p.Length>2&&Path.IsPathRooted(p)).Select(p=>Path.Combine(p,file)).FirstOrDefault(File.Exists);if(hit!=null)break;}catch{}
  if(hit!=null)lock(found)found[file]=hit;return hit;
 }
 /// <summary>What WinGet has to install: yt-dlp brings ffmpeg and Deno with it.</summary>
 public static string[] Missing(bool downloader){var list=new List<string>();if(downloader&&YtDlp==null)list.Add("yt-dlp.yt-dlp");if(Ffmpeg==null&&!(downloader&&YtDlp==null))list.Add("yt-dlp.FFmpeg");return list.ToArray();}
 public static bool Ready(bool downloader){return Ffmpeg!=null&&(!downloader||YtDlp!=null);}
 public static async Task Install(string[] packages,bool upgrade,CancellationToken stop){
  foreach(var id in packages){
   ToolProcess run;try{run=new ToolProcess("winget.exe",new[]{upgrade?"upgrade":"install","--id",id,"--exact","--source","winget","--accept-source-agreements","--accept-package-agreements","--silent","--disable-interactivity"},null);}catch(System.ComponentModel.Win32Exception){throw new ToolException("WinGet is missing. Install \u201cApp Installer\u201d from the Microsoft Store, then try again.");}
   using(stop.Register(run.Cancel)){int code=await run.Finished;stop.ThrowIfCancellationRequested();
    // 0x8A15002B: no newer version. 0x8A150061: already installed.
    if(code!=0&&code!=unchecked((int)0x8A15002B)&&code!=unchecked((int)0x8A150061))throw new ToolException(String.Format("WinGet could not finish (0x{0:X8}). Check your connection and try again.",code));}
  }
 }
}

/// <summary>The one-time setup step shown when a tool needs yt-dlp or ffmpeg.</summary>
static class MediaSetup {
 public static UIElement Build(bool downloader,string reason,Action ready){
  var stop=new CancellationTokenSource();var body=new StackPanel();body.Children.Add(Ui.Text("One quick setup first",16,Paint.Bright,true));var words=Ui.Text(reason,13,Paint.Text);words.Margin=new Thickness(0,6,0,12);body.Children.Add(words);
  var parts=downloader?new[]{Tuple.Create("yt-dlp","finds and downloads the video"),Tuple.Create("ffmpeg","converts, trims and joins it"),Tuple.Create("Deno","lets yt-dlp read YouTube pages")}:new[]{Tuple.Create("ffmpeg","records, converts and compresses video")};
  foreach(var part in parts){var line=Ui.Text("",13,Paint.Text);line.Inlines.Add(new System.Windows.Documents.Run(part.Item1){FontWeight=FontWeights.SemiBold});line.Inlines.Add(new System.Windows.Documents.Run("  "+part.Item2){Foreground=Paint.Muted});line.Margin=new Thickness(0,0,0,6);body.Children.Add(line);}
  var bar=new ProgressLine{Margin=new Thickness(0,8,0,0),Visibility=Visibility.Collapsed};body.Children.Add(bar);var note=Ui.Text("Free and open source, installed with WinGet for your account. No administrator approval.",11.5,Paint.Muted);Button install=null;
  install=Ui.Button("Install","Primary",async()=>{install.IsEnabled=false;install.Content="Installing\u2026";bar.Visibility=Visibility.Visible;bar.Unknown();note.Foreground=Paint.Muted;note.Text="This can take a few minutes. You can keep working.";
   try{await MediaTools.Install(MediaTools.Missing(downloader),false,stop.Token);if(!MediaTools.Ready(downloader))throw new ToolException("WinGet finished, but the tools could not be found. Reload Rime with /reload and try again.");ready();}
   catch(OperationCanceledException){}catch(Exception e){bar.Visibility=Visibility.Collapsed;note.Text=e.Message;note.Foreground=Paint.Danger;install.Content="Try again";install.IsEnabled=true;}});
  body.Children.Add(Ui.Footer(note,install));body.Loaded+=delegate{install.Focus();};return body;
 }
}
