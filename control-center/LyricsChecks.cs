using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

static class LyricsChecks {
 static void Pause(int milliseconds){var frame=new DispatcherFrame();var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};wait.Tick+=delegate{wait.Stop();frame.Continue=false;};wait.Start();Dispatcher.PushFrame(frame);}
 // The player and its open lyrics must read as one card in every style.
 static void Joined(){
  var resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(System.Xml.XmlReader.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"control-center-styles.xaml")));ScrollChrome.Install(resources);ControlCenterTheme.Current.Install(resources);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var lines=new[]{"Soft light across the glass","Footsteps fading down the hall","A little room to breathe","The morning opens slowly","We find a quiet moment","And let the world move on","Clouds drift beyond the rooftops"}.Select((text,i)=>new LyricLine{Seconds=i*2,Text=text}).ToArray();
  var card=new MediaCard();var view=new LyricsView(s=>{},(q,token,refresh)=>Task.FromResult(new LyricsDocument{Lines=lines}));card.Attach(view);var page=new StackPanel{Margin=new Thickness(20,10,20,20)};page.Children.Add(card);page.Children.Add(view);
  var root=new Border{Background=ControlCenterTheme.Current.Brush("Surface"),Child=page};Action arrange=()=>{for(int pass=0;pass<2;pass++){root.Measure(new Size(780,560));root.Arrange(new Rect(0,0,780,560));root.UpdateLayout();}};var host=new Window{Content=root,Resources=resources,Width=780,Height=560,Left=-32000,Top=-32000,ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,Background=ControlCenterTheme.Current.Brush("Surface")};host.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,ControlCenterTheme.Current.Brush("Text"));host.Show();
  try{Func<string,object> field=name=>typeof(MediaCard).GetField(name,flags).GetValue(card);((TextBlock)field("title")).Text="Dancing in the Dark";card.ShowDetails("Mondo Loops","Nature's Beauty","Lofi Study 2026");card.UpdateLinkButtons(true,new MediaLinks("song","playlist","album","https://open.spotify.com/artist/fixture"));((SeekBar)field("seek")).Set(83,214,false,1,true);
   var toggle=(Button)Field(view,"toggle");view.Update(new LyricsQuery{Title="Joined",Artist="Fixture"},8,false);
   foreach(var look in AppearanceSettings.MediaStyles){card.ApplyLook(look);card.SetPlayerHeight(MediaCard.PlayerHeight(true,75));arrange();Pause(30);double still=toggle.ActualWidth;Click(view,"toggle");arrange();Pause(450);arrange();var extension=view.Children.OfType<PlayerExtension>().Single();double bottom=card.TranslatePoint(new Point(0,card.ActualHeight),page).Y,top=extension.TranslatePoint(new Point(),page).Y;
    if(!card.Joined||Math.Abs(bottom-1-top)>.01||extension.ActualWidth!=card.ActualWidth)throw new Exception(look+": the lyrics must continue the player without a gap: "+bottom+" / "+top+", "+card.ActualWidth+" / "+extension.ActualWidth);if(((Button[])Field(view,"buttons")).Length!=lines.Length)throw new Exception(look+": lyrics must load inside the card");if(toggle.ActualWidth!=still)throw new Exception(look+": opening lyrics must not move the controls");
    var shot=new RenderTargetBitmap(780,560,96,96,PixelFormats.Pbgra32);shot.Render(root);var pixels=new byte[780*560*4];shot.CopyPixels(pixels,780*4,0);int x=20+40;Func<int,int> at=y=>(y*780+x)*4;int seam=(int)(top+page.Margin.Top);for(int c=0;c<3;c++)if(Math.Abs(pixels[at(seam-3)+c]-pixels[at(seam+5)+c])>6)throw new Exception(look+": the join must not show as a line");foreach(int side in new[]{20,759})for(int c=0;c<3;c++)if(Math.Abs(pixels[((seam+4)*780+side)*4+c]-pixels[((seam+60)*780+side)*4+c])>6)throw new Exception(look+": the outline must stay even past the join");
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"lyrics-joined-"+look+".png")))png.Save(output);
    Click(view,"toggle");arrange();Pause(20);if(card.Joined||view.ActualHeight>1||card.Margin.Bottom!=12)throw new Exception(look+": closing lyrics must round the player off again");}
  }finally{view.Dispose();card.Dispose();host.Close();}
  Console.WriteLine("PASS: open lyrics continue the player as one card in Ribbons, Spectrum and Halo, without moving its controls.");
 }
 static object Field(LyricsView view,string name){return typeof(LyricsView).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);}
 static void Click(LyricsView view,string name){((Button)Field(view,name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 static void Drain(){var frame=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);}
 public static void Run(){
  var parsed=LyricsDocument.Parse("[offset:-500]\n[00:05.25][00:10.5]An invented refrain\n[00:02.000][Chorus] Quiet morning\n[00:xx]invalid");
  var doc=new LyricsDocument{Lines=parsed};
  if(parsed.Length!=3||parsed[0].Seconds!=1.5||parsed[0].Text!="[Chorus] Quiet morning"||parsed[1].Seconds!=4.75||doc.Active(1)!=-1||doc.Active(4.8)!=1||doc.Active(500)!=2)throw new Exception("LRC ordering, offsets, repeated stamps or active-line selection failed");
  LyricsDocument.Parse("[offset:"+new String('9',400)+"]\n[00:01]Safe");
  var query=new LyricsQuery{Title="Rain & Sun?",Artist="An Artist",Album="Test / Album",Duration=123.4};
  if(!query.Url().AbsoluteUri.Contains("Rain%20%26%20Sun%3F")||!query.Url().Query.Contains("duration=123"))throw new Exception("Lyrics metadata must be URL encoded with duration matching");
  var plain=LyricsDocument.FromJson("{\"plainLyrics\":\"An invented line\",\"syncedLyrics\":null,\"instrumental\":false}");
  if(plain.Plain!="An invented line"||plain.Lines.Length!=0||!LyricsDocument.FromJson("{\"instrumental\":true}").Instrumental)throw new Exception("Plain/instrumental fallback failed");
  int calls=0;CancellationToken lastToken=CancellationToken.None;var pending=new TaskCompletionSource<LyricsDocument>();double sought=-1;
  var view=new LyricsView(value=>sought=value,(q,token,refresh)=>{calls++;lastToken=token;return pending.Task;});
  view.Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(System.Xml.XmlReader.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"control-center-styles.xaml")));
  ScrollChrome.Install(view.Resources);ControlCenterTheme.Current.Install(view.Resources);view.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,ControlCenterTheme.Current.Brush("Text"));
  var host=new Window{Content=view,Width=680,Height=430,Left=-32000,Top=-32000,ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,Background=ControlCenterTheme.Current.Brush("Surface")};host.Show();
  try{
   view.Update(query,5,false);if(calls!=0)throw new Exception("Closed lyrics must not fetch");
   Click(view,"toggle");if(calls!=1)throw new Exception("Opening lyrics must fetch once");
   Click(view,"toggle");if(!lastToken.IsCancellationRequested)throw new Exception("Closing lyrics must cancel the request");
   pending.SetResult(new LyricsDocument{Plain="Stale result"});Drain();
   if(((StackPanel)Field(view,"lines")).Children.Count!=0)throw new Exception("Cancelled response reached the UI");
   pending=new TaskCompletionSource<LyricsDocument>();Click(view,"toggle");
   pending.SetResult(doc);Drain();
   var buttons=(Button[])Field(view,"buttons");if(buttons.Length!=3||(int)Field(view,"active")!=1)throw new Exception("Timed lyrics did not highlight the current line");
   buttons[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(((TextBlock)buttons[1].Content).FontWeight!=FontWeights.Normal)throw new Exception("Seeking left two lyrics highlighted");if(sought!=10)throw new Exception("Lyric click did not seek to its timestamp");
   view.Measure(new Size(660,430));view.Arrange(new Rect(0,0,660,430));view.UpdateLayout();
   var bitmap=new RenderTargetBitmap(660,430,96,96,PixelFormats.Pbgra32);bitmap.Render(view);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"lyrics-preview.png")))encoder.Save(output);
   view.Update(null,0,false);if(((Button)Field(view,"follow")).IsEnabled||((Button)Field(view,"retry")).IsEnabled)throw new Exception("No Spotify session must clear lyric actions");
   // A previous track must never replace the next track, even if cancellation is ignored by a provider.
   pending=new TaskCompletionSource<LyricsDocument>();view.Update(query,0,false);var previous=pending;pending=new TaskCompletionSource<LyricsDocument>();view.Update(new LyricsQuery{Title="Next",Artist="Fixture"},0,false);
   previous.SetResult(doc);Drain();if(((StackPanel)Field(view,"lines")).Children.Count!=0)throw new Exception("Previous track response replaced the next track");
   pending.SetResult(plain);Drain();if(((StackPanel)Field(view,"lines")).Children.Count!=1)throw new Exception("Plain lyrics fallback did not render");
   if(LyricsView.Depth(110,220)!=0||LyricsView.Depth(0,220)!=1||LyricsView.Depth(35,220)!=LyricsView.Depth(185,220))throw new Exception("Lyric depth must be symmetric around the viewport center");
   var visualQuery=new LyricsQuery{Title="Synthetic preview",Artist="Fixture"};pending=new TaskCompletionSource<LyricsDocument>();view.Update(visualQuery,8,false);
   var phrases=new[]{"Soft light across the glass","Footsteps fading down the hall","A little room to breathe","The morning opens slowly","We find a quiet moment","And let the world move on","Clouds drift beyond the rooftops","A paper boat upon the rain","The city hums beneath us","We leave the windows open"};
   pending.SetResult(new LyricsDocument{Lines=phrases.Select((text,i)=>new LyricLine{Seconds=i*2,Text=text}).ToArray()});Drain();view.UpdateLayout();Drain();var settle=new DispatcherFrame();var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};wait.Tick+=delegate{wait.Stop();settle.Continue=false;};wait.Start();Dispatcher.PushFrame(settle);
    var focused=(Button[])Field(view,"buttons");var focusScroll=(ScrollViewer)Field(view,"scroll");var selected=focused[4];double y=selected.TransformToAncestor(focusScroll).Transform(new Point(0,selected.ActualHeight*.5)).Y;
    if(Math.Abs(y-focusScroll.ViewportHeight*.5)>1||selected.Opacity!=1||((TextBlock)selected.Content).Effect!=null)throw new Exception("Current lyric must be centered, fully opaque and unblurred: y="+y+" height="+focusScroll.ViewportHeight+" offset="+focusScroll.VerticalOffset+" opacity="+selected.Opacity+" effect="+((TextBlock)selected.Content).Effect+" active="+Field(view,"active")+" follow="+Field(view,"following")+" visible="+view.IsVisible+" scrollable="+focusScroll.ScrollableHeight+" firstHeight="+focused[0].ActualHeight+" status="+((TextBlock)Field(view,"status")).Text);
    if(!focused.Any(b=>((TextBlock)b.Content).Effect!=null&&b.Opacity<1))throw new Exception("Peripheral visible lyrics must soften toward the viewport edges");
    var preview=new RenderTargetBitmap(660,430,96,96,PixelFormats.Pbgra32);preview.Render(view);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(preview));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"lyrics-depth-preview.png")))png.Save(output);
   Joined(); // while a window is still open, or the app would shut down first
  }finally{view.Dispose();host.Close();}
  Console.WriteLine("PASS: lyrics parsing, metadata encoding, on-demand loading, cancellation, stale track protection, timed highlighting, seeking, plain fallback and centered depth blur with a fully sharp active line; fixture data only.");
 }
}
