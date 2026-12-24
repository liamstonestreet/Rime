using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

/// <summary>One download. It belongs to no window, so closing the window leaves it running.</summary>
sealed class VideoJob {
 public static readonly List<VideoJob> Active=new List<VideoJob>();
 public readonly VideoPlan Plan;public readonly VideoProgress Progress;public string Title;public string Failure;public bool SuggestUpdate,Done,Cancelled;public event Action Changed;public FetchWindow Window;ToolProcess run;
 public VideoJob(VideoPlan plan,string title){Plan=plan;Title=String.IsNullOrEmpty(title)?BrowserPage.Host(plan.Url):title;Progress=new VideoProgress(plan.Audio);}
 void Tell(){if(Changed!=null)Changed();}
 public async void Start(){
  Active.Add(this);var ui=System.Windows.Threading.Dispatcher.CurrentDispatcher;Plan.Temp=Path.Combine(Path.GetTempPath(),"Rime","fetch-"+Guid.NewGuid().ToString("N"));int code=-1;DateTime told=DateTime.MinValue;
  try{Directory.CreateDirectory(Plan.Folder);Directory.CreateDirectory(Plan.Temp);
   run=new ToolProcess(MediaTools.YtDlp,Plan.Arguments(MediaTools.Ffmpeg),line=>{bool read;lock(Progress)read=Progress.Read(line);if(read&&(DateTime.UtcNow-told).TotalMilliseconds>90){told=DateTime.UtcNow;ui.BeginInvoke(new Action(Tell));}},Plan.Temp);
   code=await run.Finished;if(!Cancelled&&code!=0)Failure=VideoPlan.Explain(run.Errors,out SuggestUpdate);
  }catch(Exception e){Failure=e.Message;}
  var folder=Plan.Temp;await Task.Run(()=>{for(int i=0;i<6;i++)try{if(Directory.Exists(folder))Directory.Delete(folder,true);break;}catch{Thread.Sleep(250);}});
  Active.Remove(this);Done=!Cancelled&&Failure==null;Tell();
  if(Cancelled||Window!=null&&Window.IsVisible&&!Window.Leaving)return;
  if(Done){var file=Progress.File;var words=file==null?Title:Path.GetFileName(file);if(file!=null&&File.Exists(file)&&Progress.Files.Count<2)ToolToast.Show(Glyph.Check,"Video saved",words,null,8,new ToastAction("Open",()=>Ui.Open(file)),new ToastAction("Show in folder",()=>Ui.Reveal(file)));else ToolToast.Show(Glyph.Check,"Download finished",Progress.Files.Count>1?Progress.Files.Count+" files saved":words,null,8,new ToastAction("Open folder",()=>Ui.Open(Plan.Folder)));}
  else ToolToast.Show(Glyph.Warning,"Download stopped",Failure,null,12,new ToastAction("Try again",()=>FetchWindow.Open(Plan.Url,null)));
 }
 public void Cancel(){Cancelled=true;if(run!=null)run.Cancel();Tell();}
}

/// <summary>/fetchvid: pick a format while the video's details load, then download with live progress.</summary>
sealed class FetchWindow:ToolWindow {
 static FetchWindow current;readonly CancellationTokenSource stop=new CancellationTokenSource();readonly ToolSettings settings=ToolSettings.Current;
 string url,source="",quick;VideoInfo info;VideoJob job;bool playlist,more;TextBox start,end;readonly StackPanel options=new StackPanel(),quality=new StackPanel();
 readonly Image picture=new Image{Stretch=Stretch.UniformToFill};readonly TextBlock title=Ui.Text("",14,Paint.Bright,true),meta=Ui.Text("",12,Paint.Muted),summary=Ui.Text("",12,Paint.Muted);int[] heights={1080,720,480};string note;

 /// <summary>Opens for a link, a format such as "mp3" to download straight away, both, or neither.</summary>
 public static void Open(string link,string format){if(current!=null&&!current.Leaving){if(link==null&&format==null){current.Activate();ForegroundWindow.Take(current.Handle);return;}current.Close();}current=new FetchWindow();current.quick=format;current.OpenCentered();current.Begin(link);}
 public static void Show(VideoJob running){if(running.Window!=null&&running.Window.IsVisible&&!running.Window.Leaving){running.Window.Activate();return;}if(current!=null)current.Close();current=new FetchWindow{url=running.Plan.Url};current.title.Text=running.Title;current.OpenCentered();current.Watch(running);current.LoadPicture(BrowserPage.YouTubeId(current.url));}
 internal FetchWindow():base(Glyph.Video,"Fetch video",580){Closed+=delegate{stop.Cancel();if(current==this)current=null;};title.TextTrimming=meta.TextTrimming=TextTrimming.CharacterEllipsis;title.MaxHeight=40;}
 /// <summary>Splits "/fetchvid mp3 link" in any order.</summary>
 public static bool Parse(string text,out string link,out string format){link=format=null;foreach(var word in (text??"").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)){var name=word.ToLowerInvariant();if(format==null&&(VideoPlan.VideoFormats.Contains(name)||VideoPlan.AudioFormats.Contains(name)))format=name;else if(link==null&&BrowserPage.Clean(word)!=null)link=BrowserPage.Clean(word);else return false;}return true;}

 async void Begin(string link){
  if(!MediaTools.Ready(true)){Step(MediaSetup.Build(true,"Fetching videos uses a few well-known tools that Rime doesn't include.",()=>{if(!Leaving)Begin(link);}));return;}
  if(link==null){Step(Waiting("Looking for a video in your browser\u2026"));
   var pages=await BrowserPage.Open();if(stop.IsCancellationRequested)return;string copied=null;try{if(Clipboard.ContainsText()){var text=Clipboard.GetText();if(text.Length<2000)copied=BrowserPage.Clean(text);}}catch{}
   var tab=pages.OrderByDescending(BrowserPage.Rank).FirstOrDefault();int best=BrowserPage.Rank(tab),held=copied!=null&&copied.IndexOf("://",StringComparison.Ordinal)>0?BrowserPage.Rank(copied):0;
   if(best>=2&&best>=held){link=tab;source="From your browser tab";}else if(held>=2){link=copied;source="From your clipboard";}else{Ask(best==1?tab:"",best==1?"This page is open in your browser. Fetch from it, or paste another link.":"Paste the link of a video. Background tabs can't be read, so open the video's tab first to have it filled in.");return;}
  }Load(link);
 }
 UIElement Waiting(string words){var panel=new StackPanel{Margin=new Thickness(0,6,0,6)};panel.Children.Add(Ui.Text(words,13,Paint.Text));var bar=new ProgressLine{Margin=new Thickness(0,14,0,0)};bar.Unknown();panel.Children.Add(bar);return panel;}
 void Ask(string value,string words){
  var panel=new StackPanel();var hint=Ui.Text(words,13,Paint.Text);hint.Margin=new Thickness(0,0,0,12);panel.Children.Add(hint);var field=Ui.Field("https://www.youtube.com/watch?v=\u2026",value);panel.Children.Add(field);var wrong=Ui.Text("",12,Paint.Danger);
  Action go=()=>{var link=BrowserPage.Clean(field.Text);if(link==null){wrong.Text="That doesn't look like a link.";field.Focus();field.SelectAll();return;}source="";Load(link);};
  // A pasted link needs no further step.
  DataObject.AddPastingHandler(field,(s,e)=>{var text=e.DataObject.GetData(DataFormats.UnicodeText) as string;if(field.Text.Trim().Length==0&&BrowserPage.Rank(BrowserPage.Clean(text))>=2)Dispatcher.BeginInvoke(go);});
  panel.Children.Add(Ui.Footer(wrong,Ui.Button("Continue","Primary",go)));Primary=go;Step(panel);field.Focus();field.SelectAll();
 }
 async void Load(string link){
  url=link;info=null;var id=BrowserPage.YouTubeId(link);playlist=false;title.Text=id==null?BrowserPage.Host(link):"YouTube video";meta.Text="Reading the details\u2026";Choose();LoadPicture(id);if(id!=null)Preview(link);
  if(quick!=null){if(VideoPlan.AudioFormats.Contains(quick)){settings.audioOnly=true;settings.audioFormat=quick;}else{settings.audioOnly=false;settings.videoFormat=quick;}quick=null;Download();return;}
  try{
   var arguments=new List<string>{"--ignore-config","--no-warnings","--no-playlist","--flat-playlist","-J","--",link};string json=await ToolProcess.Output(MediaTools.YtDlp,arguments,stop.Token);var read=await Task.Run(()=>VideoInfo.Parse(json));if(stop.IsCancellationRequested||url!=link)return;
   info=read;if(info.Title.Length>0)title.Text=info.Title;Describe();if(id==null&&info.Picture!=null)LoadPicture(info.Picture,true);var have=info.Heights();if(have.Length>0)heights=have;if(info.Playlist)playlist=true;if(job==null)Choose(false);else job.Title=title.Text;
  }catch(OperationCanceledException){}catch(Exception e){if(stop.IsCancellationRequested||url!=link||job!=null)return;bool update;Fail(VideoPlan.Explain(e.Message,out update),update);}
 }
 void Describe(){var parts=new List<string>();if(info.Channel.Length>0)parts.Add(info.Channel);if(info.Playlist)parts.Add(info.Count+" videos");else if(info.Live)parts.Add("Live now");else if(info.Duration>0)parts.Add(Ui.Clock(info.Duration));if(source.Length>0)parts.Add(source);meta.Text=String.Join("  \u00b7  ",parts);}
 /// <summary>YouTube's own preview service answers long before yt-dlp, so the title appears at once.</summary>
 async void Preview(string link){try{var text=await Fetch("https://www.youtube.com/oembed?format=json&url="+Uri.EscapeDataString("https://www.youtube.com/watch?v="+BrowserPage.YouTubeId(link)));var data=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(System.Text.Encoding.UTF8.GetString(text));if(info==null&&url==link){title.Text=Convert.ToString(data["title"]);meta.Text=Convert.ToString(data["author_name"])+(source.Length>0?"  \u00b7  "+source:"");}}catch{}}
 static Task<byte[]> Fetch(string address){ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;return Task.Run(()=>{var request=(HttpWebRequest)WebRequest.Create(address);request.Timeout=request.ReadWriteTimeout=8000;request.UserAgent="Mozilla/5.0";using(var response=request.GetResponse())using(var stream=response.GetResponseStream())using(var memory=new MemoryStream()){var buffer=new byte[16384];int n;while((n=stream.Read(buffer,0,buffer.Length))>0){memory.Write(buffer,0,n);if(memory.Length>6000000)throw new IOException();}return memory.ToArray();}});}
 async void LoadPicture(string id,bool address=false){if(id==null)return;try{var data=await Fetch(address?id:"https://i.ytimg.com/vi/"+id+"/mqdefault.jpg");var image=await Task.Run(()=>{var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=352;b.StreamSource=new MemoryStream(data);b.EndInit();b.Freeze();return b;});picture.Source=image;Ui.FadeIn(picture,260);}catch{}}

 Grid Card(bool change){
  Release(picture);Release(title);Release(meta);var grid=new Grid{Margin=new Thickness(0,0,0,16)};grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(150)});grid.ColumnDefinitions.Add(new ColumnDefinition());
  var frame=new Border{Width=136,Height=76.5,CornerRadius=new CornerRadius(8),Background=Paint.Raised,HorizontalAlignment=HorizontalAlignment.Left};var inner=new Grid();var glyph=Ui.Icon(Glyph.Video,20,Paint.Muted);inner.Children.Add(glyph);inner.Children.Add(picture);inner.Clip=new RectangleGeometry(new Rect(0,0,136,76.5),8,8);frame.Child=inner;grid.Children.Add(frame);
  var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};words.Children.Add(title);meta.Margin=new Thickness(0,4,0,0);words.Children.Add(meta);if(change){var other=Ui.Button("Use another link","Quiet",()=>Ask("","Paste the link of another video."));other.HorizontalAlignment=HorizontalAlignment.Left;other.Margin=new Thickness(-9,3,0,0);words.Children.Add(other);}Grid.SetColumn(words,1);grid.Children.Add(words);return grid;
 }
 static void Release(FrameworkElement element){var parent=element.Parent as Panel;if(parent!=null)parent.Children.Remove(element);}
 string Format {get{return settings.audioOnly?settings.audioFormat:settings.videoFormat;}}
 VideoPlan Plan(){return new VideoPlan{Url=url,Folder=settings.Folder,Format=Format,Height=settings.quality,AudioQuality=settings.audioQuality,Subtitles=settings.subtitles,Details=settings.details,Thumbnail=settings.thumbnail,SkipSponsors=settings.skipSponsors&&Rank3,Playlist=playlist,Start=start==null?null:VideoPlan.Time(start.Text),End=end==null?null:VideoPlan.Time(end.Text)};}
 bool Rank3 {get{return BrowserPage.YouTubeId(url)!=null;}}
 void Summarize(){
  note=null;if(start!=null){double? from=VideoPlan.Time(start.Text),to=VideoPlan.Time(end.Text);if(start.Text.Trim().Length>0&&!from.HasValue||end.Text.Trim().Length>0&&!to.HasValue)note="Write trim times like 1:30";else if(to.HasValue&&to.Value<=(from??0))note="The end must be after the start";else if(info!=null&&info.Duration>0&&(from??0)>=info.Duration)note="The start is after the video ends";}
  if(note!=null){summary.Text=note;summary.Foreground=Paint.Danger;return;}summary.Foreground=Paint.Muted;var plan=Plan();var parts=new List<string>{VideoPlan.Label(plan.Format)};if(!plan.Audio)parts.Add(plan.Height==0?"best quality":Math.Min(plan.Height,heights.Length>0?heights[0]:plan.Height)+"p");else if(VideoPlan.Lossless(plan.Format))parts.Add("as good as the source");
  var size=Ui.Size(plan.Estimate(info));if(size.Length>0)parts.Add("about "+size);if(playlist)parts.Add("whole playlist");summary.Text=String.Join("  \u00b7  ",parts);
 }
 void Choose(bool fade=true){
  var body=new StackPanel();body.Children.Add(Card(true));options.Children.Clear();Release(options);Release(summary);Kind();body.Children.Add(options);
  Primary=Download;var go=Ui.Button("Download","Primary",Download);body.Children.Add(Ui.Footer(summary,go));bool typing=start!=null&&(start.IsKeyboardFocused||end.IsKeyboardFocused);var had=start!=null&&start.IsKeyboardFocused?start:end;
  if(fade)Step(body);else{Body.Content=body;Roundness.Apply(this,Math.Min(1,Roundness.Scale));}Summarize();if(typing&&had!=null)had.Focus();else if(IsVisible)go.Focus();
 }
 void Kind(){
  options.Children.Clear();quality.Children.Clear();Release(quality);
  options.Children.Add(Ui.Chips("Type",new[]{"Video","Audio only"},settings.audioOnly?1:0,i=>{settings.audioOnly=i==1;Dispatcher.BeginInvoke(new Action(()=>{Kind();Summarize();((UIElement)((Panel)options.Children[0]).Children[i]).Focus();}));}));
  var formats=settings.audioOnly?VideoPlan.AudioFormats:VideoPlan.VideoFormats;var line=Ui.Section("Format",Ui.Chips("Format",formats.Select(VideoPlan.Label).ToArray(),Array.IndexOf(formats,Format),i=>{if(settings.audioOnly)settings.audioFormat=formats[i];else settings.videoFormat=formats[i];Quality();Summarize();}));line.Margin=new Thickness(0,8,0,4);options.Children.Add(line);
  options.Children.Add(quality);Quality();Extras();
 }
 void Quality(){
  quality.Children.Clear();
  if(settings.audioOnly){if(VideoPlan.Lossless(settings.audioFormat)){quality.Children.Add(Ui.Section("Quality",Ui.Text(VideoPlan.Label(settings.audioFormat)+" keeps the source sound exactly. It makes a bigger file, not a better one.",12,Paint.Muted)));return;}
   quality.Children.Add(Ui.Section("Quality",Ui.Chips("Quality",new[]{"Best","320 kbps","192 kbps","128 kbps"},Array.IndexOf(VideoPlan.AudioQualities,settings.audioQuality),i=>{settings.audioQuality=VideoPlan.AudioQualities[i];Summarize();})));return;}
  var labels=new List<string>{"Best"};labels.AddRange(heights.Select(h=>h==2160?"4K":h==4320?"8K":h+"p"));int chosen=settings.quality==0?0:1+Math.Max(0,Array.FindIndex(heights,h=>h<=settings.quality));quality.Children.Add(Ui.Section("Quality",Ui.Chips("Quality",labels.ToArray(),chosen,i=>{settings.quality=i==0?0:heights[i-1];Summarize();})));
 }
 void Extras(){
  string from=start==null?"":start.Text,to=end==null?"":end.Text;var body=new StackPanel{Visibility=more?Visibility.Visible:Visibility.Collapsed,Margin=new Thickness(0,4,0,0)};Button toggle=null;Action label=()=>toggle.Content=Ui.Row(7,Ui.Text(more?"Fewer options":"More options",12,Paint.Muted),new TextBlock{Text=more?Glyph.Up:Glyph.Down,FontFamily=Glyph.Font,FontSize=9,Foreground=Paint.Muted,VerticalAlignment=VerticalAlignment.Center});
  toggle=Ui.Button("More options","Quiet",()=>{more=!more;body.Visibility=more?Visibility.Visible:Visibility.Collapsed;label();if(more)Ui.FadeIn(body);});label();toggle.HorizontalAlignment=HorizontalAlignment.Left;toggle.Margin=new Thickness(-9,0,0,0);options.Children.Add(toggle);options.Children.Add(body);
  start=Ui.Field("Start, like 0:30",from);end=Ui.Field("End, like 1:45",to);start.TextChanged+=delegate{Summarize();};end.TextChanged+=delegate{Summarize();};
  var times=new Grid();times.ColumnDefinitions.Add(new ColumnDefinition());times.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});times.ColumnDefinitions.Add(new ColumnDefinition());times.Children.Add(start);Grid.SetColumn(end,2);times.Children.Add(end);body.Children.Add(Ui.Section("Trim (optional)",times));
  if(!settings.audioOnly)body.Children.Add(Ui.Switch("Subtitles","English, added to the video when available",settings.subtitles,v=>settings.subtitles=v));
  body.Children.Add(Ui.Switch("Chapters and details","Title, channel and chapter marks",settings.details,v=>settings.details=v));body.Children.Add(Ui.Switch("Cover picture","Not available for WAV and WebM",settings.thumbnail,v=>settings.thumbnail=v));
  if(Rank3)body.Children.Add(Ui.Switch("Skip sponsor segments","Uses SponsorBlock's community data; ignored when trimming",settings.skipSponsors,v=>settings.skipSponsors=v));
  if(info!=null&&info.Playlist||url!=null&&url.Contains("list="))body.Children.Add(Ui.Switch("Whole playlist","Saved in its own folder",playlist,v=>{playlist=v;Summarize();}));
  var place=Ui.Text(settings.Folder,12,Paint.Text);place.TextWrapping=TextWrapping.NoWrap;place.TextTrimming=TextTrimming.CharacterEllipsis;var pick=Ui.Button("Change\u2026","Button",()=>{var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="Save videos to",SelectedPath=settings.Folder};if(dialog.ShowDialog(new DialogOwner(Handle))==System.Windows.Forms.DialogResult.OK){settings.videoFolder=dialog.SelectedPath;place.Text=settings.Folder;}});pick.Padding=new Thickness(11,6,11,6);pick.FontSize=12;var row=Ui.Footer(place,pick);row.Margin=new Thickness(0);var save=Ui.Section("Save to",row);save.Margin=new Thickness(0,8,0,0);body.Children.Add(save);
 }
 internal sealed class DialogOwner:System.Windows.Forms.IWin32Window{public IntPtr Handle {get;private set;}public DialogOwner(IntPtr handle){Handle=handle;}}
 void Download(){Summarize();if(note!=null){more=true;return;}settings.Save();var next=new VideoJob(Plan(),title.Text);next.Start();Watch(next);}

 void Watch(VideoJob running){
  job=running;job.Window=this;var body=new StackPanel();body.Children.Add(Card(false));var bar=new ProgressLine();bar.Unknown();body.Children.Add(bar);var stage=Ui.Text("Starting\u2026",12.5,Paint.Text);stage.Margin=new Thickness(0,10,0,0);body.Children.Add(stage);var hint=Ui.Text("Closing this window keeps the download going.",11.5,Paint.Muted);
  body.Children.Add(Ui.Footer(hint,Ui.Button("Cancel","Button",()=>{job.Cancel();}),Ui.Button("Run in background","Button",()=>Leave())));Primary=null;Step(body);
  Action update=null;update=()=>{
   if(Leaving||job!=running){running.Changed-=update;return;}if(running.Cancelled){running.Changed-=update;job=null;Choose();return;}if(running.Failure!=null){running.Changed-=update;job=null;Fail(running.Failure,running.SuggestUpdate);return;}if(running.Done){running.Changed-=update;Finish(running);return;}
   lock(running.Progress){var p=running.Progress;if(p.Value<0||p.Value>=1&&p.Speed<=0)bar.Unknown();else bar.Set(p.Value);var parts=new List<string>{p.Stage};if(p.Value>=0&&p.Value<1)parts.Add(Math.Floor(p.Value*100)+"%");if(p.Speed>0)parts.Add(Ui.Size(p.Speed)+"/s");if(p.Left>0)parts.Add(Ui.Clock(p.Left)+" left");stage.Text=String.Join("  \u00b7  ",parts);}
  };running.Changed+=update;update();
 }
 void Finish(VideoJob done){
  var file=done.Progress.File;bool one=file!=null&&File.Exists(file)&&done.Progress.Files.Count<2;var body=new StackPanel();body.Children.Add(Card(false));var state=Ui.Row(10,Ui.Icon(Glyph.Check,15,Paint.Good),Ui.Text(one?"Saved  \u00b7  "+Ui.Size(new FileInfo(file).Length):done.Progress.Files.Count>1?done.Progress.Files.Count+" files saved":"Saved",13,Paint.Bright,true));body.Children.Add(state);
  var name=Ui.Text(one?Path.GetFileName(file):done.Plan.Folder,12,Paint.Muted);name.Margin=new Thickness(0,6,0,0);body.Children.Add(name);var again=Ui.Button("Another format","Quiet",()=>{job=null;Choose();});again.HorizontalAlignment=HorizontalAlignment.Left;again.Margin=new Thickness(-9,0,0,0);
  if(one){Button copy=null;copy=Ui.Button("Copy file","Button",()=>{copy.Content=Ui.CopyFile(file)?"Copied":"Clipboard is busy";});var open=Ui.Button("Open","Primary",()=>{Ui.Open(file);Dismiss();});body.Children.Add(Ui.Footer(again,copy,Ui.Button("Show in folder","Button",()=>{Ui.Reveal(file);Dismiss();}),open));Step(body);open.Focus();}
  else{var folder=file==null?done.Plan.Folder:Path.GetDirectoryName(file);body.Children.Add(Ui.Footer(again,Ui.Button("Open folder","Primary",()=>{Ui.Open(folder);Dismiss();})));Step(body);}Primary=null;
 }
 void Fail(string message,bool update){
  var body=new StackPanel();body.Children.Add(Card(true));var words=Ui.Row(10,Ui.Icon(Glyph.Warning,15,Paint.Danger),Ui.Text(message,13,Paint.Text));((TextBlock)words.Children[1]).MaxWidth=490;body.Children.Add(words);var state=Ui.Text("",12,Paint.Muted);Button renew=null;var buttons=new List<FrameworkElement>();
  if(update){renew=Ui.Button("Update yt-dlp","Button",async()=>{renew.IsEnabled=false;state.Text="Updating yt-dlp\u2026";try{await MediaTools.Install(new[]{"yt-dlp.yt-dlp"},true,stop.Token);if(!stop.IsCancellationRequested)Load(url);}catch(OperationCanceledException){}catch(Exception e){state.Text=e.Message;renew.IsEnabled=true;}});buttons.Add(renew);}
  var retry=Ui.Button("Try again","Primary",()=>Load(url));buttons.Add(retry);body.Children.Add(Ui.Footer(state,buttons.ToArray()));Primary=null;Step(body);retry.Focus();
 }
 protected override void Leave(){settings.Save();base.Leave();if(job!=null&&!job.Done&&job.Failure==null&&!job.Cancelled)ToolToast.Show(Glyph.Download,"Downloading in the background",job.Title,new ToastAction("Show",()=>Show(job)));}

 /// <summary>Fills the window with sample data for previews and checks. Nothing is downloaded.</summary>
 internal static FetchWindow Sample(string step){
  var w=new FetchWindow();w.url="https://www.youtube.com/watch?v=aaaaaaaaaaa";w.source="From your browser tab";w.heights=new[]{2160,1440,1080,720,480,360};w.title.Text="Building a Windows desktop that feels like home";w.info=new VideoInfo{Title=w.title.Text,Channel="Sample Channel",Duration=754};w.info.Streams.Add(new VideoInfo.Stream{Height=1080,Bytes=184e6,Ext="mp4",Video=true,Codec="avc1"});w.info.Streams.Add(new VideoInfo.Stream{Bytes=12.2e6,Ext="m4a",Audio=true});w.Describe();
  if(step=="more")w.more=true;if(step=="audio")w.settings.audioOnly=true;if(step=="ask")w.Ask("","Paste the link of a video. Background tabs can't be read, so open the video's tab first to have it filled in.");else if(step=="fail")w.Fail("The site has changed since this version of yt-dlp. Updating it usually fixes this.",true);else if(step=="setup")w.Step(MediaSetup.Build(true,"Fetching videos uses a few well-known tools that Rime doesn't include.",()=>{}));else w.Choose(false);
  if(step=="run"){var plan=w.Plan();var j=new VideoJob(plan,w.title.Text);j.Progress.Read("RIME|downloading|77280000|184000000|NA|8100000|13|NA|NA|avc1");w.Watch(j);}return w;
 }
}
