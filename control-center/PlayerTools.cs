using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

/// <summary>Where the song is, and a line to move within it.</summary>
sealed class SeekBar:Grid {
 static Brush B(string role){return ControlCenterTheme.Current.Brush(role);}
 readonly TextBlock passed=Time(),total=Time();readonly Track track;double at,length,rate=1;DateTime stamp;bool playing;DateTime held;double? dragging;
 /// <summary>Asked to move to a second of the song.</summary>
 public event Action<double> Seek;
 static TextBlock Time(){return new TextBlock{FontSize=11,Foreground=B("Muted"),VerticalAlignment=VerticalAlignment.Center,MinWidth=28};}
 public SeekBar(){Height=18;Visibility=Visibility.Collapsed;ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});ColumnDefinitions.Add(new ColumnDefinition());ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  track=new Track(this){Margin=new Thickness(8,0,8,0)};SetColumn(track,1);total.TextAlignment=TextAlignment.Right;SetColumn(total,2);Children.Add(passed);Children.Add(track);Children.Add(total);}
 internal static string Clock(double seconds){var t=TimeSpan.FromSeconds(Math.Max(0,Math.Floor(seconds)));return t.TotalHours>=1?((int)t.TotalHours)+t.ToString("\\:mm\\:ss"):t.ToString("m\\:ss");}
 internal double Now {get{if(dragging.HasValue)return dragging.Value;double value=at+(playing?(DateTime.UtcNow-stamp).TotalSeconds*rate:0);return Math.Max(0,Math.Min(length,value));}}
 internal double Length {get{return length;}}
 /// <summary>The player's own report. Streams without a length have no line.</summary>
 public void Set(double position,double duration,bool isPlaying,double speed,bool canSeek){
  bool live=duration<1||duration>359999;Visibility=live?Visibility.Collapsed:Visibility.Visible;length=live?0:duration;playing=isPlaying;rate=speed>0?speed:1;track.IsEnabled=canSeek;
  // Players take a moment to report a move; until then keep showing where it was sent.
  if(DateTime.UtcNow>held||Math.Abs(position-Now)<2){at=position;stamp=DateTime.UtcNow;}Paint();}
 public void Paint(){if(length<=0)return;var now=Now;var text=Clock(now);if(passed.Text!=text){passed.Text=text;AutomationProperties.SetHelpText(track,text+" of "+Clock(length));}text=Clock(length);if(total.Text!=text)total.Text=text;track.Show(now/length);}
 internal void Move(double seconds,bool finished){seconds=Math.Max(0,Math.Min(length,seconds));if(!finished){dragging=seconds;Paint();return;}dragging=null;at=seconds;stamp=DateTime.UtcNow;held=stamp.AddSeconds(2.5);Paint();if(Seek!=null)Seek(seconds);}
 void Cancel(){dragging=null;Paint();}
 sealed class Track:FrameworkElement {
  readonly SeekBar owner;double part;public Track(SeekBar owner){this.owner=owner;Focusable=true;FocusVisualStyle=null;Cursor=Cursors.Hand;AutomationProperties.SetName(this,"Song position");
   MouseEnter+=delegate{InvalidateVisual();};MouseLeave+=delegate{InvalidateVisual();};GotKeyboardFocus+=delegate{InvalidateVisual();};LostKeyboardFocus+=delegate{InvalidateVisual();};IsEnabledChanged+=delegate{InvalidateVisual();};}
  public void Show(double value){if(Math.Abs(value-part)*Math.Max(1,ActualWidth)<.3)return;part=value;InvalidateVisual();}
  double At(MouseEventArgs e){return Math.Max(0,Math.Min(1,e.GetPosition(this).X/Math.Max(1,ActualWidth)))*owner.length;}
  protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){if(CaptureMouse()){owner.Move(At(e),false);e.Handled=true;}}
  protected override void OnMouseMove(MouseEventArgs e){if(IsMouseCaptured)owner.Move(At(e),false);}
  protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){if(!IsMouseCaptured)return;var to=At(e);owner.dragging=to;ReleaseMouseCapture();owner.Move(to,true);e.Handled=true;}
  protected override void OnLostMouseCapture(MouseEventArgs e){base.OnLostMouseCapture(e);if(owner.dragging.HasValue)owner.Cancel();InvalidateVisual();}
  protected override void OnKeyDown(KeyEventArgs e){double step=e.Key==Key.Left||e.Key==Key.Down?-5:e.Key==Key.Right||e.Key==Key.Up?5:0;if(step!=0&&owner.length>0){owner.Move(owner.Now+step,true);e.Handled=true;}else base.OnKeyDown(e);}
  protected override void OnRender(DrawingContext dc){double w=ActualWidth,h=ActualHeight,y=h/2;if(w<=0)return;dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));bool near=IsEnabled&&(IsMouseOver||IsMouseCaptured||IsKeyboardFocused);double x=part*w,thick=near?5:4;
   dc.PushOpacity(.28);dc.DrawRoundedRectangle(B("Text"),null,new Rect(0,y-thick/2,w,thick),thick/2,thick/2);dc.Pop();if(x>0)dc.DrawRoundedRectangle(B("Accent"),null,new Rect(0,y-thick/2,Math.Max(thick,x),thick),thick/2,thick/2);if(near)dc.DrawEllipse(B("Text"),null,new Point(Math.Max(6,Math.Min(w-6,x)),y),6,6);}
 }
}

/// <summary>The player's four extras: record, only this, mic test and song card, with one line for what they are doing.</summary>
sealed class PlayerActions:StackPanel,IDisposable {
 public const double TilesWide=248,IconsWide=80,RowHeight=36;
 static Brush B(string role){return ControlCenterTheme.Current.Brush(role);}
 sealed class Tool {public Button Button;public TextBlock Icon,Label;public string Name;}
 readonly UniformGrid grid=new UniformGrid();readonly Tool record,only,mic,card;readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
 public readonly Button Status=new Button{Name="MediaToolStatus",Visibility=Visibility.Collapsed,Padding=new Thickness(0),BorderThickness=new Thickness(0),Background=Brushes.Transparent,HorizontalContentAlignment=HorizontalAlignment.Left,FontSize=11.5};readonly TextBlock words=new TextBlock{TextTrimming=TextTrimming.CharacterEllipsis,LineHeight=14,LineStackingStrategy=LineStackingStrategy.BlockLineHeight};
 readonly SoundRecorder recorder;readonly OnlyThis focus;readonly MicTest test;string mode="",notice,file;DateTime noticeUntil;bool busy,disposed,hasSong;
 /// <summary>The app the music comes from, and the card for the current song.</summary>
 public Func<string> Source;public Func<Task<string>> CopyCard;public event Action StatusChanged;
 public bool HasStatus {get{return Status.Visibility==Visibility.Visible;}}
 internal static readonly ControlTemplate Face=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='Fill' Background='{TemplateBinding Background}' CornerRadius='9' BorderThickness='1' BorderBrush='Transparent'><Border x:Name='Over' CornerRadius='8' Background='Transparent'><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Over' Property='Background' Value='{DynamicResource ThemeHover}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Fill' Property='BorderBrush' Value='{DynamicResource ThemeAccent}'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='Fill' Property='Opacity' Value='.75'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='Fill' Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 public PlayerActions():this(SoundRecorder.Shared,OnlyThis.Shared,MicTest.Shared){}
 internal PlayerActions(SoundRecorder recorder,OnlyThis focus,MicTest test){this.recorder=recorder;this.focus=focus;this.test=test;
  record=Make("MediaRecordSound","\uE7C8","Record sound",()=>{if(recorder.Active)recorder.Stop();else recorder.Start();});
  only=Make("MediaOnlyThis","\uE7F6","Only this",ToggleOnly);
  mic=Make("MediaMicTest","\uE720","Mic test",()=>{if(test.Busy)test.Stop();else test.Start();});
  card=Make("MediaSongCard","\uED14","Song card",CopySong);
  words.SetResourceReference(TextBlock.ForegroundProperty,"ThemeMuted");Status.Content=words;Status.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"Button\"><Border Background=\"Transparent\"><ContentPresenter/></Border></ControlTemplate>");AutomationProperties.SetLiveSetting(words,AutomationLiveSetting.Polite);
  Status.Click+=delegate{if(file==null)return;try{System.Diagnostics.Process.Start("explorer.exe","/select,\""+file+"\"");}catch{Say("Could not open the folder",null);}};
  Children.Add(grid);timer.Tick+=delegate{Paint();};IsVisibleChanged+=delegate{if(!disposed&&IsVisible){Paint();timer.Start();}else timer.Stop();};}
 Tool Make(string name,string icon,string label,Action click){var tool=new Tool{Name=label,Icon=new TextBlock{Text=icon,FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=15,VerticalAlignment=VerticalAlignment.Center},Label=new TextBlock{Text=label,FontSize=12,Margin=new Thickness(9,0,0,0),VerticalAlignment=VerticalAlignment.Center}};
  var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(tool.Icon);row.Children.Add(tool.Label);tool.Button=new Button{Name=name,Content=row,Template=Face,BorderThickness=new Thickness(0),Height=34,Margin=new Thickness(2),Cursor=Cursors.Hand};tool.Button.Click+=delegate{if(!disposed){click();Paint();}};grid.Children.Add(tool.Button);return tool;}
 /// <summary>tiles: two by two with names; icons: two by two; row: one line of icons.</summary>
 public void Arrange(string next){if(mode==next)return;mode=next;bool tiles=mode=="tiles";words.TextWrapping=tiles?TextWrapping.Wrap:TextWrapping.NoWrap;words.MaxHeight=tiles?28:15;grid.Columns=mode=="row"?4:2;foreach(var tool in new[]{record,only,mic,card}){tool.Label.Visibility=tiles?Visibility.Visible:Visibility.Collapsed;tool.Button.Width=tiles?120:36;tool.Button.Height=mode=="row"?32:34;tool.Button.Padding=new Thickness(tiles?12:0,0,tiles?6:0,0);tool.Button.HorizontalContentAlignment=tiles?HorizontalAlignment.Left:HorizontalAlignment.Center;}Paint();}
 public void SetSong(bool available){hasSong=available;Paint();}
 void Say(string text,string saved,double seconds=6){notice=text;file=saved;noticeUntil=DateTime.UtcNow.AddSeconds(seconds);}
 async void ToggleOnly(){if(busy)return;busy=true;try{if(focus.On){await Task.Run(()=>focus.Stop());Say("Other apps are back",null,3);}else{var source=Source==null?null:Source();bool found=await Task.Run(()=>focus.Start(source));Say(found?"Every other app is muted":"Couldn't tell which app is playing",null,4);}}catch{Say("Could not change the app volumes",null);}finally{busy=false;}if(!disposed)Paint();}
 async void CopySong(){if(busy||CopyCard==null)return;busy=true;try{Say(await CopyCard(),null,4);}catch{Say("Could not make the song card",null);}finally{busy=false;}if(!disposed)Paint();}
 static void Look(Tool tool,bool on,string color,string label,string tip,bool enabled){tool.Button.SetResourceReference(Control.BackgroundProperty,on?"ThemeSelected":"ThemeRaised");tool.Button.SetResourceReference(Control.ForegroundProperty,"ThemeText");tool.Icon.Foreground=B(on?color:"Text");tool.Label.Foreground=B("Text");if(tool.Label.Text!=label)tool.Label.Text=label;if(!Equals(tool.Button.ToolTip,tip)){tool.Button.ToolTip=tip;AutomationProperties.SetName(tool.Button,tip);}tool.Button.IsEnabled=enabled;}
 internal void Paint(){if(disposed)return;string text,saved;
  if(recorder.TakeResult(out text,out saved))Say(saved!=null?text+". Show file":text,saved,9);if(test.Stage=="done"){if(test.Age<3)Say(test.Message,null,7);if(test.Age>1)test.Clear();}
  bool recording=recorder.Active;string length=SeekBar.Clock(recorder.Length.TotalSeconds);
  record.Icon.Text=recording?"\uE71A":"\uE7C8";Look(record,recording,"Error",recording?length:recorder.Saving?"Saving\u2026":"Record sound",recording?"Stop and save the recording":"Record what your PC is playing. Saves an MP3 to Music > Rime",!recorder.Saving);
  Look(only,focus.On,"Accent","Only this",focus.On?"Bring the other apps back":"Mute every other app",focus.On||hasSong);
  var stage=test.Stage;bool testing=test.Busy;mic.Icon.Text=testing?"\uE71A":"\uE720";Look(mic,testing,"Accent",!testing?"Mic test":stage=="speak"?"Speak\u2026 "+test.Left:stage=="play"?"Listen\u2026":"Starting\u2026",testing?"Stop the mic test":"Record five seconds of your microphone and hear it back",true);
  Look(card,false,"Accent","Song card","Copy a picture of this song to share",hasSong);
  string line=testing?(stage=="speak"?"Say something. Playing it back in "+test.Left:stage=="play"?"This is how you sound":"Starting the microphone\u2026"):notice!=null&&DateTime.UtcNow<noticeUntil?notice:recording?(recorder.Heard?"Recording "+length:"Waiting for sound to record"):recorder.Saving?"Saving\u2026":null;
  bool shows=line!=null,link=shows&&line==notice&&file!=null;if(!shows){notice=file=null;}if(shows&&words.Text!=line)words.Text=line;words.TextDecorations=link?TextDecorations.Underline:null;Status.Focusable=link;Status.Cursor=link?Cursors.Hand:Cursors.Arrow;Status.ToolTip=link?file:line;
  if(shows!=HasStatus){Status.Visibility=shows?Visibility.Visible:Visibility.Collapsed;if(StatusChanged!=null)StatusChanged();}}
 public void Dispose(){disposed=true;timer.Stop();}
}
