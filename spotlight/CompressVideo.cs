using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

/// <summary>Length, size and frame rate of a video, read from ffmpeg's own report.</summary>
sealed class ClipInfo {
 public double Duration,Rate=30;public int Width,Height;public bool Sound;public long Bytes;
 public static ClipInfo Parse(string text){
  var info=new ClipInfo();var time=Regex.Match(text,@"Duration:\s*(\d+):(\d\d):(\d\d(?:\.\d+)?)");if(time.Success)info.Duration=Int32.Parse(time.Groups[1].Value)*3600+Int32.Parse(time.Groups[2].Value)*60+Double.Parse(time.Groups[3].Value,CultureInfo.InvariantCulture);
  foreach(Match line in Regex.Matches(text,@"Stream #[^\r\n]*Video:[^\r\n]*")){if(line.Value.Contains("(attached pic)"))continue;var size=Regex.Match(line.Value,@"[ ,](\d{2,5})x(\d{2,5})");if(!size.Success)continue;info.Width=Int32.Parse(size.Groups[1].Value);info.Height=Int32.Parse(size.Groups[2].Value);var rate=Regex.Match(line.Value,@"(\d+(?:\.\d+)?) fps");double fps;if(rate.Success&&Double.TryParse(rate.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out fps)&&fps>1&&fps<=240)info.Rate=fps;break;}
  info.Sound=Regex.IsMatch(text,@"Stream #[^\r\n]*Audio:");return info;
 }
 public static async Task<ClipInfo> Read(string file){var run=new ToolProcess(MediaTools.Ffmpeg,new[]{"-hide_banner","-i",file},null);await run.Finished;var info=Parse(run.Errors);info.Bytes=new FileInfo(file).Length;return info;}
}

/// <summary>Chooses a bitrate, picture size and frame rate that fit a target size, preferring a smaller picture to a blocky one.</summary>
sealed class SqueezePlan {
 public int VideoKbps,AudioKbps,Height;public double Rate;public bool Possible;
 static readonly int[] steps={2160,1440,1080,720,540,480,360,240};
 public static SqueezePlan For(ClipInfo clip,double megabytes,double safety=.96){
  var plan=new SqueezePlan{Rate=clip.Rate};if(clip.Duration<=0||clip.Height<=0)return plan;double total=megabytes*8000*safety/clip.Duration;plan.AudioKbps=!clip.Sound?0:total>1200?160:total>500?128:total>220?96:total>110?64:48;double video=total-plan.AudioKbps-total*.01;
  plan.VideoKbps=(int)Math.Min(video,40000);int side=Math.Min(clip.Width,clip.Height);double shape=(double)Math.Max(clip.Width,clip.Height)/side;Func<int,double,double> detail=(h,fps)=>video*1000/(h*h*shape*fps);
  plan.Height=side;if(detail(side,plan.Rate)<.045&&plan.Rate>31)plan.Rate=30;if(detail(side,plan.Rate)<.045)plan.Height=steps.Where(h=>h<side).Cast<int?>().FirstOrDefault(h=>detail(h.Value,plan.Rate)>=.045)??Math.Min(side,240);
  plan.Possible=video>=60;return plan;
 }
 public string Quality(ClipInfo clip){int side=Math.Min(clip.Width,clip.Height);return !Possible?"":Height==side&&Rate>=clip.Rate-.1?"Keeps "+side+"p":"Resizes to "+Height+"p"+(Rate<clip.Rate-.1?" at 30 fps":"");}
 public List<string> Arguments(ClipInfo clip,string input,string output,string log,int pass){
  var filters=new List<string>();int side=Math.Min(clip.Width,clip.Height);filters.Add(Height<side?clip.Width>=clip.Height?"scale=-2:"+Height/2*2:"scale="+Height/2*2+":-2":"scale=trunc(iw/2)*2:trunc(ih/2)*2");if(Rate<clip.Rate-.1)filters.Add("fps=30");
  var a=new List<string>{"-hide_banner","-nostdin","-y","-i",input,"-map","0:v:0","-map","0:a:0?","-vf",String.Join(",",filters),"-c:v","libx264","-preset","medium","-pix_fmt","yuv420p","-b:v",VideoKbps+"k","-maxrate",VideoKbps*2+"k","-bufsize",VideoKbps*4+"k","-pass",pass.ToString(),"-passlogfile",log,"-progress","pipe:1","-nostats"};
  if(pass==1)a.AddRange(new[]{"-an","-f","null","NUL"});else{if(clip.Sound)a.AddRange(new[]{"-c:a","aac","-b:a",AudioKbps+"k","-ac","2"});a.AddRange(new[]{"-map_metadata","0","-movflags","+faststart",output});}return a;
 }
}

/// <summary>/compress: make a video fit a size limit. The original is never changed.</summary>
sealed class CompressWindow:ToolWindow {
 static CompressWindow current;static readonly double[] sizes={10,25,50,100};static readonly string[] kinds={".mp4",".mov",".mkv",".webm",".avi",".wmv",".m4v",".flv",".ts",".mpg",".mpeg",".3gp",".gif"};
 readonly ToolSettings settings=ToolSettings.Current;string file;ClipInfo clip;double target;ToolProcess run;bool cancelled,working;readonly TextBlock summary=Ui.Text("",12,Paint.Muted);
 internal CompressWindow():base(Glyph.Compress,"Compress video",520){target=settings.compressTarget;AllowDrop=true;Closed+=delegate{if(current==this)current=null;};DragOver+=(s,e)=>{e.Effects=!working&&Dropped(e.Data)!=null?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};Drop+=(s,e)=>{var path=Dropped(e.Data);if(path!=null&&!working)Load(path);};}
 public static bool IsVideo(string path){return path!=null&&kinds.Contains(Path.GetExtension(path).ToLowerInvariant());}
 static string Dropped(IDataObject data){var files=data.GetData(DataFormats.FileDrop) as string[];return files==null?null:files.FirstOrDefault(f=>IsVideo(f)&&File.Exists(f));}
 /// <summary>"10mb", "8 MB", "1.5gb" or "25" as megabytes.</summary>
 public static double? ParseSize(string text){var m=Regex.Match((text??"").Trim(),@"^(\d+(?:\.\d+)?)\s*(k|m|g)?i?b?$",RegexOptions.IgnoreCase);if(!m.Success)return null;double value=Double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);var unit=m.Groups[2].Value.ToLowerInvariant();if(unit=="g")value*=1000;if(unit=="k")value/=1000;return value>=.5&&value<=4000?value:(double?)null;}
 public static void Open(double? size,string path){if(current!=null&&current.working){if(!current.IsVisible)current.Reappear();current.Activate();ForegroundWindow.Take(current.Handle);return;}if(current!=null)current.Close();current=new CompressWindow();if(size.HasValue)current.target=size.Value;current.OpenCentered();current.Begin(path);}
 async void Begin(string path){
  if(!MediaTools.Ready(false)){Step(MediaSetup.Build(false,"Compressing videos uses ffmpeg, a well-known tool that Rime doesn't include.",()=>{if(!Leaving)Begin(path);}));return;}
  if(path==null){var selected=await ExplorerSelection.Files();if(Leaving)return;path=selected.FirstOrDefault(IsVideo);if(path==null)try{if(Clipboard.ContainsFileDropList())path=Clipboard.GetFileDropList().Cast<string>().FirstOrDefault(f=>IsVideo(f)&&File.Exists(f));}catch{}}
  if(path!=null)Load(path);else Pick();
 }
 void Pick(){
  var body=new StackPanel();var zone=new Border{CornerRadius=new CornerRadius(10),Background=Paint.Raised,BorderBrush=Paint.Line,BorderThickness=new Thickness(1),Padding=new Thickness(20,30,20,30),Cursor=Cursors.Hand};var words=new StackPanel();var icon=Ui.Icon(Glyph.Video,26,Paint.Accent);words.Children.Add(icon);var head=Ui.Text("Drop a video here, or click to choose one",14,Paint.Bright,true);head.TextAlignment=TextAlignment.Center;head.Margin=new Thickness(0,12,0,4);words.Children.Add(head);var small=Ui.Text("Next time, select the video in File Explorer first and it opens here.",12,Paint.Muted);small.TextAlignment=TextAlignment.Center;words.Children.Add(small);zone.Child=words;body.Children.Add(zone);
  Action browse=()=>{var dialog=new Microsoft.Win32.OpenFileDialog{Title="Choose a video",Filter="Videos|"+String.Join(";",kinds.Select(k=>"*"+k))};if(dialog.ShowDialog(this)==true)Load(dialog.FileName);};zone.MouseLeftButtonUp+=delegate{browse();};Primary=browse;Step(body);
 }
 async void Load(string path){
  file=path;clip=null;var wait=new StackPanel();wait.Children.Add(Ui.Text("Reading "+Path.GetFileName(path)+"\u2026",13,Paint.Text));var bar=new ProgressLine{Margin=new Thickness(0,14,0,4)};bar.Unknown();wait.Children.Add(bar);Primary=null;Step(wait);
  try{var read=await ClipInfo.Read(path);if(Leaving||file!=path)return;if(read.Duration<=0||read.Height<=0)throw new ToolException("This file has no video that ffmpeg can read.");clip=read;Choose();}catch(Exception e){if(!Leaving)Fail(e.Message);}
 }
 FrameworkElement Card(){var words=new StackPanel{Margin=new Thickness(0,0,0,16)};var name=Ui.Text(Path.GetFileName(file),14,Paint.Bright,true);name.TextTrimming=TextTrimming.CharacterEllipsis;name.MaxHeight=40;words.Children.Add(name);var detail=Ui.Text(String.Format("{0}  \u00b7  {1}  \u00b7  {2}p",Ui.Size(clip.Bytes),Ui.Clock(clip.Duration),Math.Min(clip.Width,clip.Height)),12,Paint.Muted);detail.Margin=new Thickness(0,4,0,0);words.Children.Add(detail);return words;}
 void Choose(){
  var body=new StackPanel();body.Children.Add(Card());int index=Array.IndexOf(sizes,target);TextBox custom=null;WrapPanel chips=null;Button go=null;
  Action show=()=>{var plan=SqueezePlan.For(clip,target);bool small=clip.Bytes<=target*1e6;go.IsEnabled=plan.Possible&&!small;summary.Foreground=plan.Possible||small?Paint.Muted:Paint.Danger;summary.Text=small?"Already smaller than "+Label(target):plan.Possible?plan.Quality(clip):"Too long for this size. Try "+Label(Math.Ceiling(clip.Duration*130/8000/.96))+" or more";};
  chips=Ui.Chips("Target size",new[]{"10 MB","25 MB","50 MB","100 MB"},index,i=>{target=sizes[i];custom.Text="";show();});custom=Ui.Field("Other, in MB",index<0?target.ToString("0.##",CultureInfo.InvariantCulture):"");custom.Width=120;custom.HorizontalAlignment=HorizontalAlignment.Left;custom.Margin=new Thickness(0,0,0,6);chips.Children.Add(custom);
  custom.TextChanged+=delegate{if(custom.Text.Trim().Length==0)return;var value=ParseSize(custom.Text);if(value.HasValue){foreach(var chip in chips.Children.OfType<RadioButton>())chip.IsChecked=false;target=value.Value;show();}else{go.IsEnabled=false;summary.Foreground=Paint.Danger;summary.Text="Write a size like 8 or 20 MB";}};
  body.Children.Add(Ui.Section("Make it smaller than",chips));body.Children.Add(Ui.Text("Discord's free upload limit is 10 MB.",11.5,Paint.Muted));Release(summary);go=Ui.Button("Compress","Primary",()=>Work());Primary=()=>{if(go.IsEnabled)Work();};body.Children.Add(Ui.Footer(summary,go));Step(body);show();go.Focus();
 }
 static void Release(FrameworkElement element){var parent=element.Parent as Panel;if(parent!=null)parent.Children.Remove(element);}
 static string Label(double size){return size.ToString("0.##")+" MB";}
 internal static string OutputName(string input,double size){string folder=Path.GetDirectoryName(input),name=Path.GetFileNameWithoutExtension(input)+" ("+size.ToString("0.##",CultureInfo.InvariantCulture)+"MB";string path=Path.Combine(folder,name+").mp4");for(int i=2;File.Exists(path);i++)path=Path.Combine(folder,name+" "+i+").mp4");return path;}
 async void Work(){
  working=true;cancelled=false;settings.compressTarget=target;settings.Save();var body=new StackPanel();body.Children.Add(Card());var bar=new ProgressLine();bar.Set(0);body.Children.Add(bar);var stage=Ui.Text("Starting\u2026",12.5,Paint.Text);stage.Margin=new Thickness(0,10,0,0);body.Children.Add(stage);body.Children.Add(Ui.Footer(Ui.Text("Your original stays as it is.",11.5,Paint.Muted),Ui.Button("Cancel","Button",Stop),Ui.Button("Run in background","Button",()=>Leave())));Primary=null;Step(body);
  string temp=Path.Combine(Path.GetTempPath(),"Rime","squeeze-"+Guid.NewGuid().ToString("N")),result=null,problem=null;double aim=.96;
  try{Directory.CreateDirectory(temp);var made=Path.Combine(temp,"out.mp4");var watch=System.Diagnostics.Stopwatch.StartNew();
   // Encoders can miss a target slightly; a second try aims a little lower instead of handing back a file that is too big.
   for(int attempt=0;attempt<3&&!cancelled;attempt++){var plan=SqueezePlan.For(clip,target,aim);if(!plan.Possible)break;
    for(int pass=1;pass<=2&&!cancelled;pass++){int step=pass;var arguments=plan.Arguments(clip,file,made,Path.Combine(temp,"pass"),pass);watch.Restart();
     run=new ToolProcess(MediaTools.Ffmpeg,arguments,line=>{if(!line.StartsWith("out_time_us="))return;double us;if(!Double.TryParse(line.Substring(12),NumberStyles.Float,CultureInfo.InvariantCulture,out us))return;double share=Math.Max(0,Math.Min(1,us/1e6/clip.Duration)),spent=watch.Elapsed.TotalSeconds;Dispatcher.BeginInvoke(new Action(()=>{if(!working)return;bar.Set(step==1?share*.35:.35+share*.65);stage.Text=(step==1?"Studying the video":"Compressing")+"  \u00b7  "+Math.Floor((step==1?share*.35:.35+share*.65)*100)+"%"+(step==2&&share>.04?"  \u00b7  "+Ui.Clock(spent/share*(1-share))+" left":"");}));},temp);
     int code=await run.Finished;if(!cancelled&&code!=0)throw new ToolException(LastLine(run.Errors));}
    if(cancelled)break;long size=new FileInfo(made).Length;if(size<=target*1e6){result=OutputName(file,target);File.Move(made,result);break;}aim*=target*1e6/size*.97;stage.Text="Slightly too big. Trying again\u2026";}
   if(result==null&&!cancelled)problem="Could not make it fit "+Label(target)+". Try a larger size.";
  }catch(Exception e){if(!cancelled)problem=e is UnauthorizedAccessException?"Windows did not allow saving next to the original.":e.Message;}
  working=false;await Task.Run(()=>{try{Directory.Delete(temp,true);}catch{}});if(Leaving)return;if(!IsVisible){if(problem!=null)ToolToast.Show(Glyph.Warning,"Compressing stopped",problem);else if(result!=null){var made=result;ToolToast.Show(Glyph.Check,"Video compressed",Path.GetFileName(made)+"  \u00b7  "+Ui.Size(new FileInfo(made).Length),null,8,new ToastAction("Copy file",()=>Ui.CopyFile(made)),new ToastAction("Show in folder",()=>Ui.Reveal(made)));}Close();return;}if(cancelled){Choose();return;}if(problem!=null){Fail(problem);return;}Finish(result);
 }
 static string LastLine(string errors){return (errors??"").Split('\n').Select(l=>l.Trim()).LastOrDefault(l=>l.Length>0)??"ffmpeg could not finish.";}
 void Stop(){cancelled=true;if(run!=null)run.Cancel();}
 void Finish(string path){
  long size=new FileInfo(path).Length;var body=new StackPanel();body.Children.Add(Ui.Row(10,Ui.Icon(Glyph.Check,15,Paint.Good),Ui.Text(Ui.Size(clip.Bytes)+"  \u2192  "+Ui.Size(size),15,Paint.Bright,true)));var name=Ui.Text(Path.GetFileName(path),12,Paint.Muted);name.Margin=new Thickness(0,8,0,0);body.Children.Add(name);
  Button copy=null;copy=Ui.Button("Copy file","Primary",()=>{copy.Content=Ui.CopyFile(path)?"Copied":"Clipboard is busy";});body.Children.Add(Ui.Footer(Ui.Text("Copy it to paste into Discord.",11.5,Paint.Muted),Ui.Button("Open","Button",()=>{Ui.Open(path);}),Ui.Button("Show in folder","Button",()=>{Ui.Reveal(path);Dismiss();}),copy));Step(body);copy.Focus();
 }
 void Fail(string message){var body=new StackPanel();var words=Ui.Row(10,Ui.Icon(Glyph.Warning,15,Paint.Danger),Ui.Text(message,13,Paint.Text));((TextBlock)words.Children[1]).MaxWidth=440;body.Children.Add(words);body.Children.Add(Ui.Footer(null,Ui.Button("Choose another video","Button",Pick),Ui.Button("Back","Primary",()=>{if(clip!=null)Choose();else Pick();})));Primary=null;Step(body);}
 protected override void Leave(){if(!working){base.Leave();return;}Hide();ToolToast.Show(Glyph.Compress,"Compressing in the background",Path.GetFileName(file),new ToastAction("Show",()=>{if(working)Reappear();}));}
 void Reappear(){Present();}
 internal static CompressWindow Sample(string step){var w=new CompressWindow{file=@"C:\Videos\Overwatch highlight.mp4",clip=new ClipInfo{Duration=74,Width=1920,Height=1080,Rate=60,Sound=true,Bytes=128400000}};w.target=10;if(step=="pick")w.Pick();else w.Choose();return w;}
}

/// <summary>Files selected in the File Explorer window in front.</summary>
static class ExplorerSelection {
 public static Task<string[]> Files(){
  var done=new TaskCompletionSource<string[]>();var thread=new Thread(()=>{var files=new List<string>();try{var type=Type.GetTypeFromProgID("Shell.Application");dynamic shell=Activator.CreateInstance(type);var order=Order();var found=new List<Tuple<int,List<string>>>();
    foreach(dynamic window in shell.Windows())try{long handle=Convert.ToInt64(window.HWND);int place=order.IndexOf(new IntPtr(handle));if(place<0)continue;var picked=new List<string>();foreach(dynamic item in window.Document.SelectedItems())picked.Add((string)item.Path);if(picked.Count>0)found.Add(Tuple.Create(place,picked));}catch{}
    var front=found.OrderBy(f=>f.Item1).FirstOrDefault();if(front!=null)files=front.Item2;}catch{}done.TrySetResult(files.Where(File.Exists).ToArray());});
  thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();return Task.WhenAny(done.Task,Task.Delay(1500)).ContinueWith(t=>done.Task.IsCompleted?done.Task.Result:new string[0]);
 }
 static List<IntPtr> Order(){var list=new List<IntPtr>();EnumWindows((h,l)=>{if(IsWindowVisible(h)&&!IsIconic(h))list.Add(h);return true;},IntPtr.Zero);return list;}
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr l);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
}
