using System;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using Windows.Media.Control;

sealed class MediaCard : Grid,IDisposable {
 public event Action<LyricsQuery,double,bool> LyricsChanged;
 bool disposed;readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)},noticeTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
 GlobalSystemMediaTransportControlsSessionManager manager;
 GlobalSystemMediaTransportControlsSession session;
 readonly Image art=new Image {Width=112,Height=112};
 readonly Grid artSlot=new Grid();readonly Grid foreground=new Grid();
 readonly TextBlock copyNotice=new TextBlock{FontSize=11,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,Foreground=ControlCenterTheme.Current.Brush("Text")};
 readonly Border noticeBadge=new Border{Visibility=Visibility.Collapsed,IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(4),Padding=new Thickness(6,3,6,3),CornerRadius=new CornerRadius(6),Background=ControlCenterTheme.Current.Brush("Surface")};
 readonly TextBlock title=new TextBlock {Text="No active media",FontSize=22,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Left,HorizontalAlignment=HorizontalAlignment.Stretch,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,0,5)};
 readonly Button play=new Button {Content="\uE768",Width=44,ToolTip="Play / pause"};
 bool busy; string lastKey;
 readonly TextBlock albumText=new TextBlock {FontSize=13,LineHeight=18,TextAlignment=TextAlignment.Left,HorizontalAlignment=HorizontalAlignment.Stretch,Foreground=ControlCenterTheme.Current.Brush("Muted"),TextTrimming=TextTrimming.CharacterEllipsis};
 readonly TextBlock playlistText=new TextBlock {FontSize=13,LineHeight=18,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=ControlCenterTheme.Current.Brush("Muted")};
 readonly TextBlock artist=new TextBlock {FontSize=13,LineHeight=19,TextAlignment=TextAlignment.Left,HorizontalAlignment=HorizontalAlignment.Stretch,Foreground=ControlCenterTheme.Current.Brush("Muted"),TextTrimming=TextTrimming.CharacterEllipsis};
 readonly Button copy=new Button {Content="↗",ToolTip="Copy link unavailable: Windows media does not expose the source URL",IsEnabled=false,Width=28};
 readonly Button[] linkButtons;readonly Button artistButton,shuffleButton=new Button{Name="MediaShuffle",Content="\uE8B1",ToolTip="Shuffle"};bool copyBusy,shuffleBusy;string artistUrl;
 readonly StackPanel playbackGroup=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 readonly MediaAtmosphere pulse=new MediaAtmosphere();
 readonly MediaVisualizer visual=new MediaVisualizer{Visibility=Visibility.Collapsed};SpectrumListener listener;string look="ribbons",artistName="",albumName="",playlistName="";
 readonly StackPanel details=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};readonly Grid origin=new Grid();readonly TextBlock dot=new TextBlock{Text="\u00b7",Margin=new Thickness(6,0,6,0),Foreground=ControlCenterTheme.Current.Brush("Muted")};readonly StackPanel transport=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};Button lyricsButton;Thickness lyricsPadding;
 readonly SeekBar seek=new SeekBar();readonly PlayerActions actions;readonly StackPanel side=new StackPanel{VerticalAlignment=VerticalAlignment.Center},sideTop=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right},below=new StackPanel{VerticalAlignment=VerticalAlignment.Top};readonly Grid belowRow=new Grid(),statusRoom=new Grid{Height=31};string placed="";double playerHeight=204;
 AudioPeakSampler meter;bool meterBusy;
 internal static double PlayerHeight(bool active,int percent){int p=Math.Max(75,Math.Min(175,percent));return active&&p<100?140+64*(p-75)/25.0:Math.Max(140,(active?204:140)*p/100.0);}
 internal static double SpectrumArt(double height){return Math.Max(72,Math.Min(112,height*.52));}
 void ApplyPlayerHeight(){playerHeight=PlayerHeight(session!=null,BarAppearance.Settings.mediaPlayerHeight);if(look=="ribbons")Height=playerHeight;ApplyLook(BarAppearance.Settings.mediaStyle);LayoutArtwork();}
 /// <summary>Moves the same controls into the chosen style, so every button keeps working the same way in each.</summary>
 internal void ApplyLook(string next){
  if(next==null||next==look||linkButtons==null)return;look=next;bool ribbons=look=="ribbons",halo=look=="halo";if(ribbons)albumText.MaxWidth=Double.PositiveInfinity;
  pulse.Visibility=ribbons?Visibility.Visible:Visibility.Collapsed;visual.Visibility=ribbons?Visibility.Collapsed:Visibility.Visible;visual.Look=look;if(ribbons)StopListening();else{pulse.Target=0;ResetMeter();}
  var album=linkButtons[3];var playlist=linkButtons[2];details.Children.Remove(album);details.Children.Remove(playlist);origin.Children.Clear();details.Children.Remove(origin);
  if(ribbons){details.Children.Insert(2,album);details.Children.Insert(3,playlist);}else{origin.Children.Add(album);origin.Children.Add(dot);origin.Children.Add(playlist);SetColumn(dot,1);SetColumn(playlist,2);details.Children.Insert(2,origin);}
  if(ribbons){Height=playerHeight;Place("ribbons");}
  playbackGroup.HorizontalAlignment=halo?HorizontalAlignment.Left:HorizontalAlignment.Center;playbackGroup.Margin=new Thickness(halo?-9:0,halo?5:0,0,0);
  foreach(Button control in transport.Children){control.Width=ribbons?44:38;control.Height=ribbons?48:36;control.FontSize=ribbons?27:20;control.Margin=new Thickness(ribbons?3:2,0,ribbons?3:2,0);}
  title.FontSize=ribbons?22:20;title.Margin=new Thickness(0,0,0,ribbons?5:2);albumText.FontSize=playlistText.FontSize=ribbons?13:12;noticeBadge.VerticalAlignment=halo?VerticalAlignment.Center:VerticalAlignment.Bottom;PaintDetails();LayoutArtwork();
  foreach(FrameworkElement part in new FrameworkElement[]{transport,playbackGroup,origin,details,foreground})part.InvalidateMeasure();
 }
 // Beside the other controls where there is room, below them where there is not.
 void PlaceLyrics(){bool ribbons=look=="ribbons",beside=look=="halo"||!ribbons&&ActualWidth>=640;playbackGroup.Orientation=beside?Orientation.Horizontal:Orientation.Vertical;if(lyricsButton==null)return;lyricsButton.HorizontalAlignment=HorizontalAlignment.Center;lyricsButton.VerticalAlignment=VerticalAlignment.Center;
  lyricsButton.Height=ribbons?Double.NaN:28;lyricsButton.Padding=ribbons?lyricsPadding:new Thickness(10,3,10,3);lyricsButton.Margin=beside?new Thickness(8,0,0,0):new Thickness(0,ribbons?6:4,0,0);}
 bool joined;
 /// <summary>While lyrics are open the player leaves its bottom open, and they continue the same surface.</summary>
 internal bool Joined {get{return joined;}set{if(joined==value)return;joined=value;pulse.Joined=visual.Joined=value;}}
 void PaintDetails(){bool labels=look=="ribbons";Func<string,string,string> line=(label,value)=>String.IsNullOrWhiteSpace(value)?"":labels?label+": "+value:value;artist.Text=line("Artist",artistName);albumText.Text=line("Album",albumName);playlistText.Text=line("Playlist",playlistName);dot.Visibility=albumText.Text.Length>0&&playlistText.Text.Length>0?Visibility.Visible:Visibility.Collapsed;}
 internal void ShowDetails(string by,string on,string from){artistName=by??"";albumName=on??"";playlistName=from??"";PaintDetails();}
 void Listen(){bool wanted=!disposed&&IsVisible&&look!="ribbons"&&pulse.Playing&&BarAppearance.Settings.motion>0;if(!wanted){StopListening();return;}if(listener==null){var next=listener=new SpectrumListener();visual.Source=()=>next.Latest;}listener.Sensitivity=BarAppearance.Settings.ribbonSensitivity;}
 void StopListening(){visual.Source=null;var previous=listener;listener=null;if(previous!=null)previous.Dispose();}
 void LayoutArtwork(){if(look!="ribbons"){LayoutLook();return;}if(foreground.ColumnDefinitions.Count>0)Place("ribbons");seek.Margin=new Thickness(0,Height>=170?6:0,4,0);PlaceLyrics();double size=Math.Min(112,Math.Max(80,Height-32));if(ActualWidth>0)size=Math.Max(80,Math.Min(size,2*(ActualWidth-228)-Height));double gap=Math.Max(16,(Height-size)/2);art.Width=art.Height=copy.Width=copy.Height=artSlot.Width=artSlot.Height=size;art.Clip=new RectangleGeometry(new Rect(0,0,size,size),14,14);if(artSlot.Children.Count>0)((Border)artSlot.Children[0]).CornerRadius=new CornerRadius(14);foreground.Margin=new Thickness(gap,16,12,16);if(foreground.ColumnDefinitions.Count>0)foreground.ColumnDefinitions[0].Width=new GridLength(size+16);}
 /// <summary>Puts the seek bar and the extra buttons where this style and width have room for them.</summary>
 void Place(string next){if(placed==next)return;placed=next;Move(next);foreach(var part in new FrameworkElement[]{playbackGroup,seek,actions,side,below,details,foreground})Fresh(part);}
 // Parts keep their old size when they move between panels, so measure them again.
 static void Fresh(FrameworkElement part){part.InvalidateMeasure();foreach(var child in LogicalTreeHelper.GetChildren(part)){var element=child as FrameworkElement;if(element!=null)Fresh(element);}}
 void Move(string next){
  foreach(var part in new FrameworkElement[]{playbackGroup,seek,actions,actions.Status,side,sideTop,below,belowRow}){var home=part.Parent as Panel;if(home!=null)home.Children.Remove(part);}
  statusRoom.Children.Clear();side.Children.Clear();sideTop.Children.Clear();below.Children.Clear();belowRow.Children.Clear();bool halo=next.StartsWith("halo"),narrow=next.EndsWith("narrow");
  foreground.RowDefinitions.Clear();
  if(next=="ribbons"){ // the seek bar runs under both the song and its controls, and the three stay centered together
   foreach(var tall in new[]{new GridLength(1,GridUnitType.Star),GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star)})foreground.RowDefinitions.Add(new RowDefinition{Height=tall});
   SetRowSpan(copy,4);SetRow(details,1);SetRow(playbackGroup,1);SetRow(seek,2);SetColumn(seek,1);SetColumnSpan(seek,2);SetColumn(playbackGroup,2);foreground.Children.Add(playbackGroup);foreground.Children.Add(seek);return;}
  seek.Margin=new Thickness(0,halo?4:0,0,0);actions.Margin=actions.Status.Margin=new Thickness(0);actions.Status.VerticalAlignment=VerticalAlignment.Center;actions.VerticalAlignment=VerticalAlignment.Center;SetColumn(actions,0);SetColumn(actions.Status,0);
  if(halo){details.Children.Add(seek);details.Children.Add(playbackGroup);}
  if(narrow){ // no room beside the song, so the player grows a row
   if(halo)actions.Arrange("row");else{SetColumn(playbackGroup,2);foreground.Children.Add(playbackGroup);below.Children.Add(seek);actions.Arrange("row");}
   belowRow.Children.Add(actions);actions.Status.Margin=new Thickness(10,0,0,0);actions.Status.VerticalAlignment=VerticalAlignment.Center;SetColumn(actions.Status,1);belowRow.Children.Add(actions.Status);belowRow.Margin=new Thickness(-2,2,0,0);below.Children.Add(belowRow);Children.Add(below);return;}
  if(halo){actions.Arrange(next=="halo-tiles"?"tiles":"icons");side.Margin=new Thickness(16,0,0,0);if(next=="halo-tiles"){statusRoom.Children.Add(actions.Status);actions.Status.Margin=new Thickness(4,4,4,0);actions.Status.VerticalAlignment=VerticalAlignment.Top;actions.Margin=new Thickness(0,statusRoom.Height,0,0);}side.Children.Add(actions);if(next=="halo-tiles")side.Children.Add(statusRoom);else details.Children.Insert(details.Children.IndexOf(origin)+1,actions.Status);}
  else{actions.Arrange("row");actions.Margin=new Thickness(0,0,10,0);sideTop.Children.Add(actions);sideTop.Children.Add(playbackGroup);side.Margin=new Thickness(0);side.Children.Add(sideTop);side.Children.Add(seek);details.Children.Add(actions.Status);}
  SetColumn(side,2);foreground.Children.Add(side);PlaceStatus();
 }
 // Without room of its own, what a button is doing takes the place of the album line.
 void PlaceStatus(){bool swap=(placed=="spectrum-wide"||placed=="halo-icons")&&actions.HasStatus;origin.Visibility=swap?Visibility.Collapsed:Visibility.Visible;}
 internal void SetPlayerHeight(double height){playerHeight=height;if(look=="ribbons")Height=height;LayoutArtwork();}
 void LayoutLook(){bool halo=look=="halo";double width=ActualWidth>0?ActualWidth:600,size,left,gap;Thickness margin;double Height=playerHeight;string fit;double extra=0;
  if(halo){double free=width-MediaVisualizer.HaloCenter(width,Height).X-MediaVisualizer.HaloRadius(width,Height)-20-248-32;fit=free>=PlayerActions.TilesWide?"halo-tiles":free>=PlayerActions.IconsWide?"halo-icons":"halo-narrow";}else fit=width>=640?"spectrum-wide":"spectrum-narrow";
  if(fit.EndsWith("narrow"))extra=PlayerActions.RowHeight+(halo?0:20);Place(fit);visual.Reserved=extra;this.Height=Height+extra;PlaceLyrics();
  if(halo){double radius=MediaVisualizer.HaloRadius(width,Height);var center=MediaVisualizer.HaloCenter(width,Height);size=2*MediaVisualizer.HaloCover(radius);left=center.X-size/2;gap=radius-size/2+20;margin=new Thickness(left,0,16,0);}
  else{size=Math.Max(72,Math.Min(SpectrumArt(Height),width*.17));left=16;gap=14;margin=new Thickness(left,14,14,Math.Max(0,Height-14-size));}
  art.Width=art.Height=copy.Width=copy.Height=artSlot.Width=artSlot.Height=size;double corner=halo?size/2:12;art.Clip=new RectangleGeometry(new Rect(0,0,size,size),corner,corner);if(artSlot.Children.Count>0)((Border)artSlot.Children[0]).CornerRadius=new CornerRadius(corner);
  margin.Bottom+=extra;foreground.Margin=margin;below.Margin=new Thickness(halo?left+size+gap:left,halo?Height-6:14+size+4,14,0);if(foreground.ColumnDefinitions.Count>0)foreground.ColumnDefinitions[0].Width=new GridLength(size+gap);}
 public MediaCard():this(new PlayerActions()){}
 internal MediaCard(PlayerActions actions){this.actions=actions;belowRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});belowRow.ColumnDefinitions.Add(new ColumnDefinition());actions.StatusChanged+=PlaceStatus;actions.Source=()=>session==null?null:session.SourceAppUserModelId;actions.CopyCard=CopySongCard;seek.Seek+=seconds=>{var pending=MoveTo(seconds);};Margin=new Thickness(0,10,0,2);ApplyPlayerHeight();Loaded+=delegate{if(!disposed){BarAppearance.Changed-=ApplyPlayerHeight;BarAppearance.Changed+=ApplyPlayerHeight;ApplyPlayerHeight();}};Unloaded+=delegate{BarAppearance.Changed-=ApplyPlayerHeight;timer.Stop();CopyNotice("");ResetMeter();StopListening();};
  ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(96)});ColumnDefinitions.Add(new ColumnDefinition());ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
  art.Stretch=Stretch.UniformToFill;art.Clip=new RectangleGeometry(new Rect(0,0,112,112),14,14);
  SetColumnSpan(pulse,2);Children.Add(pulse);
  artSlot.Name="MediaArtwork";artSlot.Children.Add(new Border{CornerRadius=new CornerRadius(14),Background=ControlCenterTheme.Current.Brush("Raised"),Opacity=.45});artSlot.Children.Add(new TextBlock{Text="\uE8D6",FontFamily=new FontFamily("Segoe Fluent Icons"),FontSize=26,Foreground=ControlCenterTheme.Current.Brush("Muted"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});artSlot.Children.Add(art);noticeBadge.Child=copyNotice;artSlot.Children.Add(noticeBadge);copy.Name="MediaCopyArtwork";copy.Content=artSlot;copy.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"Button\"><ContentPresenter Content=\"{TemplateBinding Content}\" HorizontalAlignment=\"Stretch\" VerticalAlignment=\"Stretch\"/></ControlTemplate>");copy.Padding=new Thickness(0);copy.Margin=new Thickness(0);copy.BorderThickness=new Thickness(0);copy.VerticalAlignment=VerticalAlignment.Center;copy.HorizontalAlignment=HorizontalAlignment.Left;copy.Click+=async delegate{await CopyComponent(0);};Children.Add(copy);var text=details;foreach(var wide in new[]{GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star)})origin.ColumnDefinitions.Add(new ColumnDefinition{Width=wide});origin.SizeChanged+=delegate{albumText.MaxWidth=look=="ribbons"?Double.PositiveInfinity:playlistText.Text.Length>0?Math.Max(40,origin.ActualWidth*.6):Double.PositiveInfinity;};text.HorizontalAlignment=HorizontalAlignment.Stretch;var songCopy=TextCopy(title,1,"MediaCopySong");var albumCopy=TextCopy(albumText,3,"MediaCopyAlbum");var playlistCopy=TextCopy(playlistText,2,"MediaCopyPlaylist");artistButton=new Button{Name="MediaArtist",Content=artist,Template=textCopyTemplate,Padding=new Thickness(0),BorderThickness=new Thickness(0),Background=Brushes.Transparent,HorizontalContentAlignment=HorizontalAlignment.Stretch};artistButton.Click+=async delegate{await CopyComponent(4);};text.Children.Add(songCopy);text.Children.Add(artistButton);text.Children.Add(albumCopy);text.Children.Add(playlistCopy);SetColumn(text,1);Children.Add(text);
  timer.Tick+=async delegate{if(disposed||!IsVisible)return;seek.Paint();if(meterBusy)return;Listen();if(look!="ribbons")return;if(!pulse.Playing||BarAppearance.Settings.motion==0){pulse.Target=0;return;}meterBusy=true;try{var reader=meter??(meter=new AudioPeakSampler());float peak=await reader.Read();if(!disposed&&IsVisible)pulse.Target=peak;}catch{if(!disposed)pulse.Target=0;}finally{meterBusy=false;}};IsVisibleChanged+=delegate{if(!disposed&&IsVisible)timer.Start();else{timer.Stop();ResetMeter();StopListening();}};
  var buttons=transport;SetColumn(playbackGroup,2);Children.Add(playbackGroup);playbackGroup.Children.Add(buttons);
  var prev=new Button{Content="\uE892",Width=36,ToolTip="Previous"};var next=new Button{Content="\uE893",Width=36,ToolTip="Next"};foreach(var control in new[]{prev,play,next,shuffleButton}){control.BorderThickness=new Thickness(0);control.Margin=new Thickness(3,0,3,0);control.Width=44;control.Height=48;control.VerticalContentAlignment=VerticalAlignment.Center;control.HorizontalContentAlignment=HorizontalAlignment.Center;control.FontSize=27;control.Padding=new Thickness(4);}
  prev.FontFamily=play.FontFamily=next.FontFamily=shuffleButton.FontFamily=new FontFamily("Segoe Fluent Icons");
  buttons.Children.Add(prev);buttons.Children.Add(play);buttons.Children.Add(next);buttons.Children.Add(shuffleButton);shuffleButton.Click+=async delegate{await ToggleShuffle();};
  linkButtons=new[]{copy,songCopy,playlistCopy,albumCopy};
  noticeTimer.Tick+=delegate{CopyNotice("");noticeTimer.Stop();};
  prev.Click+=async delegate {try{if(session!=null)await WinRT.Await(session.TrySkipPreviousAsync());}catch{}};
  next.Click+=async delegate {try{if(session!=null)await WinRT.Await(session.TrySkipNextAsync());}catch{}};
  play.Click+=async delegate {try{if(session!=null)await WinRT.Await(session.TryTogglePlayPauseAsync());await Refresh();}catch{}};
  // Keep the animated surface separate from foreground layout and hit testing.
  Children.Remove(pulse);
  var columns=ColumnDefinitions.ToArray();ColumnDefinitions.Clear();foreach(var column in columns)foreground.ColumnDefinitions.Add(column);
  var elements=Children.Cast<UIElement>().ToArray();Children.Clear();foreach(var element in elements)foreground.Children.Add(element);
  SetColumnSpan(pulse,1);Children.Add(pulse);Children.Add(visual);Children.Add(foreground);ApplyLook(BarAppearance.Settings.mediaStyle);SizeChanged+=delegate{LayoutArtwork();};LayoutArtwork();
 }
 /// <summary>Lyrics open directly under the player, as part of its card.</summary>
 internal void Attach(LyricsView lyrics){LyricsChanged+=lyrics.Update;SetLyricsButton(lyrics.DetachToggle());lyrics.OpenChanged+=open=>{Joined=open;Margin=new Thickness(Margin.Left,Margin.Top,Margin.Right,open?0:12);};}
 internal void SetLyricsButton(Button button){lyricsButton=button;lyricsPadding=button.Padding;playbackGroup.Children.Add(button);PlaceLyrics();}
 static readonly ControlTemplate textCopyTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='Face' Background='{TemplateBinding Background}' CornerRadius='4'><ContentPresenter HorizontalAlignment='Stretch'/></Border><ControlTemplate.Triggers><MultiTrigger><MultiTrigger.Conditions><Condition Property='IsMouseOver' Value='True'/><Condition Property='IsEnabled' Value='True'/></MultiTrigger.Conditions><Setter TargetName='Face' Property='Background' Value='{DynamicResource ThemeHover}'/></MultiTrigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Face' Property='Background' Value='{DynamicResource ThemeSelected}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 Button TextCopy(TextBlock label,int component,string name){var button=new Button{Name=name,Content=label,Template=textCopyTemplate,Padding=new Thickness(0),BorderThickness=new Thickness(0),Background=Brushes.Transparent,HorizontalContentAlignment=HorizontalAlignment.Stretch};button.Click+=async delegate{await CopyComponent(component);};return button;}
 internal void UpdateLinkButtons(bool spotify,MediaLinks links){var names=new[]{"all links (song | artist | playlist | album)","song link","playlist link","album link"};for(int i=0;i<linkButtons.Length;i++){var button=linkButtons[i];bool available=spotify&&(i==0?links.Song!=null:links.Component(i)!=null);button.IsEnabled=!copyBusy&&available;button.Cursor=available?System.Windows.Input.Cursors.Hand:System.Windows.Input.Cursors.Arrow;button.ToolTip=(i>0?((TextBlock)button.Content).Text+"\n":"")+(available?"Click to copy "+names[i]+(i==0?" (NA for missing links)":""):"No "+names[i]+" available"+(spotify&&links.Song==null?". Spotify metadata is disconnected. After a Spotify update, run spicetify backup apply and reopen Spotify.":""));System.Windows.Automation.AutomationProperties.SetName(button,button.ToolTip.ToString());}
  artistUrl=spotify?links.Artist:null;artistButton.IsEnabled=!copyBusy&&ArtistPage(artistUrl)!=null;artistButton.Cursor=artistButton.IsEnabled?System.Windows.Input.Cursors.Hand:System.Windows.Input.Cursors.Arrow;artistButton.ToolTip=artist.Text+(artistButton.IsEnabled?"\nClick to copy artist link":"");
  copy.Visibility=Visibility.Visible;linkButtons[3].Visibility=String.IsNullOrWhiteSpace(albumText.Text)?Visibility.Collapsed:Visibility.Visible;linkButtons[2].Visibility=String.IsNullOrWhiteSpace(playlistText.Text)?Visibility.Collapsed:Visibility.Visible;
 }
 internal static string ArtistPage(string url){return MediaMetadataStore.ContextUrl(url,"artist");}
 void CopyNotice(string message){noticeTimer.Stop();copyNotice.Text=message??"";noticeBadge.Visibility=String.IsNullOrEmpty(message)?Visibility.Collapsed:Visibility.Visible;if(!String.IsNullOrEmpty(message))noticeTimer.Start();}
 void PaintShuffle(){if(session==null){shuffleButton.IsEnabled=false;return;}var state=session.GetPlaybackInfo();bool? reported=IsSpotify(session.SourceAppUserModelId)?MediaBridge.ShuffleState(title.Text):null;bool active=reported??state.IsShuffleActive??false;shuffleButton.IsEnabled=!shuffleBusy&&(state.Controls.IsShuffleEnabled||reported.HasValue);shuffleButton.Foreground=ControlCenterTheme.Current.Brush(active?"Accent":"Text");shuffleButton.Background=active?ControlCenterTheme.Current.Brush("Selected"):Brushes.Transparent;shuffleButton.ToolTip=shuffleButton.IsEnabled?(active?"Turn shuffle off":"Turn shuffle on"):"Shuffle is unavailable for this player";System.Windows.Automation.AutomationProperties.SetName(shuffleButton,shuffleButton.ToolTip.ToString());}
 async Task ToggleShuffle(){if(disposed||shuffleBusy||session==null)return;var target=session;var info=target.GetPlaybackInfo();bool? reported=IsSpotify(target.SourceAppUserModelId)?MediaBridge.ShuffleState(title.Text):null;bool value=!(reported??info.IsShuffleActive??false);shuffleBusy=true;PaintShuffle();try{if(reported.HasValue&&MediaBridge.Shuffle(title.Text,value))await Task.Delay(950);else if(info.Controls.IsShuffleEnabled){bool changed=await WinRT.Await(target.TryChangeShuffleActiveAsync(value));if(!changed&&!disposed){CopyNotice("Unavailable");noticeTimer.Start();}}}catch{if(!disposed){CopyNotice("Shuffle failed");noticeTimer.Start();}}finally{shuffleBusy=false;}if(!disposed)await Refresh();}
 internal static string CopyText(MediaLinks links,int component){return links.Component(component)??"NA";}
 async Task CopyComponent(int component){if(disposed||copyBusy||session==null||!IsSpotify(session.SourceAppUserModelId))return;var links=MediaBridge.Links(title.Text);if(links.Song==null){CopyNotice("Unavailable");return;}string value=CopyText(links,component);copyBusy=true;UpdateLinkButtons(true,links);noticeTimer.Stop();CopyNotice("");
  try{bool success=false;for(int attempt=0;attempt<4&&!disposed;attempt++){try{Clipboard.SetText(value);success=true;break;}catch(System.Runtime.InteropServices.COMException){}await Task.Delay(50);}if(!disposed)CopyNotice(success?"Link copied!":"Try again");}
  catch{if(!disposed)CopyNotice("Copy failed");}finally{copyBusy=false;if(!disposed){UpdateLinkButtons(session!=null&&IsSpotify(session.SourceAppUserModelId),MediaBridge.Links(title.Text));noticeTimer.Start();}}
 }
 // Track links come only from Spotify (the Spicetify extension reports them to MediaBridge).
 static bool IsSpotify(string source){return (source??"").IndexOf("spotify",StringComparison.OrdinalIgnoreCase)>=0;}
 public async System.Threading.Tasks.Task Refresh(){if(disposed||busy)return;busy=true;try{
  if(manager==null){var available=await WinRT.Await(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());if(disposed)return;manager=available;}
  var current=manager.GetCurrentSession();
  session=current!=null&&current.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing?current:manager.GetSessions().FirstOrDefault(s=>s.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)??current;
  ApplyPlayerHeight();transport.IsEnabled=session!=null;if(lyricsButton!=null)lyricsButton.IsEnabled=session!=null||joined;actions.SetSong(session!=null);if(session==null)seek.Set(0,0,false,1,false);pulse.Playing=session!=null&&session.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;if(session==null){if(LyricsChanged!=null)LyricsChanged(null,0,false);title.Text="No active media";ShowDetails("","","");art.Source=null;lastKey=null;UpdateLinkButtons(false,new MediaLinks(null,null,null));PaintShuffle();return;}
  var props=await WinRT.Await(session.TryGetMediaPropertiesAsync());if(disposed)return;var key=session.SourceAppUserModelId+props.Title+props.Artist;
  bool spotify=IsSpotify(session.SourceAppUserModelId);
  title.Text=props.Title;artist.ToolTip=null;title.ToolTip=null;
  var context=spotify?MediaBridge.Context(props.Title):new[]{"",""};var album=String.IsNullOrWhiteSpace(context[0])?props.AlbumTitle:context[0];ShowDetails(props.Artist,album,context[1]);albumText.Visibility=Visibility.Visible;UpdateLinkButtons(spotify,MediaBridge.Links(props.Title));PaintShuffle();
  PaintSeek();
  if(LyricsChanged!=null){var timeline=session.GetTimelineProperties();bool playing=session.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;double elapsed=playing?Math.Max(0,(DateTimeOffset.UtcNow-timeline.LastUpdatedTime).TotalSeconds):0;double duration=(timeline.EndTime-timeline.StartTime).TotalSeconds;LyricsChanged(spotify?new LyricsQuery{Title=props.Title,Artist=props.Artist,Album=album,Duration=duration}:null,Math.Max(0,Math.Min(duration>0?duration:Double.MaxValue,timeline.Position.TotalSeconds+elapsed)),playing);}
  play.Content=session.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing?"\uE769":"\uE768";
  if(key!=lastKey){lastKey=key;art.Source=null;if(props.Thumbnail!=null){using(var stream=await WinRT.Await(props.Thumbnail.OpenReadAsync())){var size=stream.Size;if(size>0&&size<8388608){var bytes=new byte[size];using(var reader=new Windows.Storage.Streams.DataReader(stream)){await WinRT.Await(reader.LoadAsync((uint)size));reader.ReadBytes(bytes);}using(var source=new MemoryStream(bytes)){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=384;image.StreamSource=source;image.EndInit();image.Freeze();if(!disposed)art.Source=image;}}}}}
 }catch{if(!disposed)title.Text="Media unavailable";}finally{busy=false;}}
 public async Task SeekLyrics(double seconds){var target=session;if(disposed||target==null||!IsSpotify(target.SourceAppUserModelId))return;try{await WinRT.Await(target.TryChangePlaybackPositionAsync((long)(Math.Max(0,seconds)*TimeSpan.TicksPerSecond)));await Refresh();}catch{}}
 void PaintSeek(){var timeline=session.GetTimelineProperties();var info=session.GetPlaybackInfo();bool playing=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;double speed=info.PlaybackRate??1;seek.Set((timeline.Position-timeline.StartTime).TotalSeconds+(playing?Math.Max(0,(DateTimeOffset.UtcNow-timeline.LastUpdatedTime).TotalSeconds)*speed:0),(timeline.EndTime-timeline.StartTime).TotalSeconds,playing,speed,info.Controls.IsPlaybackPositionEnabled);}
 async Task MoveTo(double seconds){var target=session;if(disposed||target==null)return;try{await WinRT.Await(target.TryChangePlaybackPositionAsync(target.GetTimelineProperties().StartTime.Ticks+(long)(seconds*TimeSpan.TicksPerSecond)));}catch{}}
 async Task<string> CopySongCard(){if(session==null)return "Nothing is playing";string song=title.Text,link=IsSpotify(session.SourceAppUserModelId)?MediaBridge.Links(song).Song:null;var picture=SongCard.Draw(art.Source as BitmapSource,song,artistName,albumName,link);return await SongCard.Copy(picture)?"Song card copied. Paste it anywhere":"The clipboard is busy. Try again";}
 internal void ResetMeter(){var previous=meter;meter=null;if(previous!=null)previous.Dispose();}
 public void Dispose(){if(disposed)return;disposed=true;BarAppearance.Changed-=ApplyPlayerHeight;timer.Stop();noticeTimer.Stop();ResetMeter();StopListening();pulse.Dispose();visual.Dispose();actions.Dispose();LyricsChanged=null;art.Source=null;session=null;manager=null;}

}

// Flowing aurora ribbons. Real output peak drives energy;
// the decorative strands are deliberately not presented as a frequency spectrum.
sealed class MediaAtmosphere : FrameworkElement,IDisposable {
 bool disposed;
 public double Target;public bool Playing;bool joined;public bool Joined {get{return joined;}set{joined=value;InvalidateVisual();}}readonly LinearGradientBrush melt=new LinearGradientBrush(Colors.Transparent,Colors.Transparent,90);
 double level,reference=.08,phase;DateTime last;int motion=-1;

 readonly SolidColorBrush backdrop=new SolidColorBrush();
 readonly RadialGradientBrush[] halos={Glow(),Glow(),Glow()};
 readonly SolidColorBrush[] strands={new SolidColorBrush(),new SolidColorBrush(),new SolidColorBrush()};
 readonly Pen[] lines={new Pen(null,1.2),new Pen(null,1.1),new Pen(null,.8)};
 readonly Pen edge=new Pen(new SolidColorBrush(),1);
 readonly LinearGradientBrush veil=new LinearGradientBrush();
 RectangleGeometry clip;int themeRevision=-1;bool themeWasActive,hooked;
 static RadialGradientBrush Glow(){return new RadialGradientBrush(new GradientStopCollection{new GradientStop(Colors.Transparent,0),new GradientStop(Colors.Transparent,1)}){RadiusX=.65,RadiusY=1};}
 public MediaAtmosphere(){IsHitTestVisible=false;
  for(int i=0;i<3;i++)lines[i].Brush=strands[i];
  veil.StartPoint=new Point(0,0);veil.EndPoint=new Point(0,1);veil.GradientStops.Add(new GradientStop(Colors.Transparent,0));veil.GradientStops.Add(new GradientStop(Colors.Transparent,.5));veil.GradientStops.Add(new GradientStop(Colors.Transparent,1));
  SizeChanged+=delegate{clip=new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),16,16);clip.Freeze();};
  IsVisibleChanged+=delegate{if(!disposed&&IsVisible&&!hooked){last=DateTime.UtcNow;hooked=true;CompositionTarget.Rendering+=Frame;InvalidateVisual();}else if(!IsVisible&&hooked){hooked=false;CompositionTarget.Rendering-=Frame;}};
 }
 void UpdateTheme(){var theme=ControlCenterTheme.Current;if(themeRevision==theme.Revision&&!ThemeTransition.Active&&!themeWasActive)return;themeWasActive=ThemeTransition.Active;themeRevision=theme.Revision;
  backdrop.Color=theme.Color("MediaBase");
  for(int i=0;i<3;i++){var c=theme.Color("Glow"+(i+1));halos[i].GradientStops[0].Color=c;halos[i].GradientStops[1].Color=Color.FromArgb(0,c.R,c.G,c.B);strands[i].Color=theme.Color(i==0?"Accent":i==1?"Bright":"Edge");}
  var bg=backdrop.Color;veil.GradientStops[0].Color=Color.FromArgb(220,bg.R,bg.G,bg.B);veil.GradientStops[1].Color=Color.FromArgb(125,bg.R,bg.G,bg.B);veil.GradientStops[2].Color=Color.FromArgb(15,bg.R,bg.G,bg.B);
  var e=theme.Color("Accent");((SolidColorBrush)edge.Brush).Color=Color.FromArgb(55,e.R,e.G,e.B);
 }
 public void Dispose(){disposed=true;if(hooked){CompositionTarget.Rendering-=Frame;hooked=false;}Target=0;Playing=false;}
 void Frame(object sender,EventArgs args){if(disposed)return;var now=DateTime.UtcNow;double dt=Math.Min(.1,(now-last).TotalSeconds);last=now;
  int next=BarAppearance.Settings.motion;bool changed=motion!=next;motion=next;
  if(motion==0){if(changed||ThemeTransition.Active||themeWasActive||themeRevision!=ControlCenterTheme.Current.Revision){level=0;InvalidateVisual();}return;}
  if(!Playing&&level<.002&&!ThemeTransition.Active&&!themeWasActive&&themeRevision==ControlCenterTheme.Current.Revision&&!changed)return;
  double peak=Playing?Math.Max(0,Math.Min(1,Target)):0;reference=Math.Max(.025,Math.Max(peak,reference*Math.Exp(-dt*.6)));double target=Response(peak,reference,BarAppearance.Settings.ribbonSensitivity);
  level+=(target-level)*(1-Math.Exp(-dt*(target>level?18:4)));
  phase+=dt*(.55+1.65*level)*Math.Min(1.5,motion/100.0);InvalidateVisual();
 }
 internal static double Response(double peak,double reference,int sensitivity){if(peak<.00002)return 0;double gain=Math.Max(25,Math.Min(400,sensitivity))/100.0;return Math.Min(1,Math.Pow(Math.Max(0,peak)/Math.Max(.01,reference)*gain,.48));}
 internal static double Ribbon(double x,double phase,int layer,double energy){return Math.Sin(x*8+phase*(1+layer*.13)+layer*1.7)*(.30+.26*energy)+Math.Sin(x*17-phase*.8+layer)*.19+Math.Cos(x*4-phase*.4)*.21;}
 protected override void OnRender(DrawingContext dc){base.OnRender(dc);UpdateTheme();double w=ActualWidth,h=ActualHeight;if(w<=0||h<=0)return;var bounds=new Rect(0,0,w,h);if(clip==null){clip=new RectangleGeometry(bounds,16,16);clip.Freeze();}if(joined)PlayerSurface.Clip(dc,w,h,true,false);else dc.PushClip(clip);dc.DrawRectangle(backdrop,null,bounds);
  for(int i=0;i<3;i++){halos[i].Center=halos[i].GradientOrigin=new Point(.2+i*.3+.12*Math.Sin(phase*.4+i),.75+.15*Math.Cos(phase*.6+i));halos[i].Opacity=.18+level*.22;dc.DrawRectangle(halos[i],null,bounds);}
  // Three translucent, interwoven aurora sheets, kept in the lower landscape behind the controls.
  for(int layer=2;layer>=0;layer--){var shape=new StreamGeometry();using(var g=shape.Open()){
   for(int i=0;i<=64;i++){double x=i/64.0,y=h*.76+Ribbon(x,phase,layer,level)*(15+level*48)+layer*4;var p=new Point(x*w,y);if(i==0)g.BeginFigure(p,true,true);else g.LineTo(p,true,false);}
   g.LineTo(new Point(w,h+10),false,false);g.LineTo(new Point(0,h+10),false,false);
  }shape.Freeze();dc.PushOpacity(.09+level*.07);dc.DrawGeometry(strands[layer],null,shape);dc.Pop();dc.PushOpacity(.38+level*.28);dc.DrawGeometry(null,lines[layer],shape);dc.Pop();}
  dc.DrawRectangle(veil,null,bounds);
  if(joined){var bg=backdrop.Color;melt.GradientStops[0].Color=Color.FromArgb(0,bg.R,bg.G,bg.B);melt.GradientStops[1].Color=bg;dc.DrawRectangle(melt,null,new Rect(0,h*.55,w,h*.45));} // the ribbons sink into the lyrics
  dc.Pop();PlayerSurface.Outline(dc,null,edge,w,h,true,!joined);
 }
}
// Awaits a WinRT async operation without System.Runtime.WindowsRuntime's GetAwaiter, whose types only
// match the Windows SDK's Windows.winmd. This lets the helper build against the WinRT metadata that
// ships with Windows (System32\WinMetadata), so no Windows SDK install is needed.
static class WinRT {
 public static System.Threading.Tasks.Task Await(Windows.Foundation.IAsyncAction operation){var done=new System.Threading.Tasks.TaskCompletionSource<bool>();operation.Completed=(op,status)=>{try{if(status==Windows.Foundation.AsyncStatus.Completed){op.GetResults();done.TrySetResult(true);}else if(status==Windows.Foundation.AsyncStatus.Canceled)done.TrySetCanceled();else done.TrySetException(op.ErrorCode??new Exception("Windows operation failed"));}catch(Exception ex){done.TrySetException(ex);}};return done.Task;}
 public static System.Threading.Tasks.Task<T> Await<T>(Windows.Foundation.IAsyncOperation<T> operation){
  var done=new System.Threading.Tasks.TaskCompletionSource<T>();
  operation.Completed=(op,status)=>{try{
   if(status==Windows.Foundation.AsyncStatus.Completed)done.TrySetResult(op.GetResults());
   else if(status==Windows.Foundation.AsyncStatus.Canceled)done.TrySetCanceled();
   else done.TrySetException(op.ErrorCode??new Exception("WinRT operation failed"));
  }catch(Exception e){done.TrySetException(e);}};
  return done.Task;
 }
}
