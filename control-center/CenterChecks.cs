using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
class CenterChecks {
 [STAThread] static void Main(string[] args){try{if(args.Length==1&&args[0]=="--quick-actions"){new Application();QuickActionChecks.Run();return;}if(args.Length==1&&args[0]=="--media"){DisplayCadence.Initialize();BarAppearance.AutoSync=false;new Application();MediaVisualChecks.Run();LyricsChecks.Run();return;}if(args.Length==1&&args[0]=="--fonts"){BarAppearance.AutoSync=false;new Application();GoogleFontsChecks.Run();return;}if(args.Length==1&&args[0]=="--lyrics"){DisplayCadence.Initialize();BarAppearance.AutoSync=false;new Application();LyricsChecks.Run();return;}Run();}catch(Exception e){Console.Error.WriteLine("FAIL: "+e);Environment.ExitCode=1;}}
 static void RenderSettings(FrameworkElement content,RimeControlCenter win,string name,int width){var border=new Border{Child=content,Width=width,Padding=new Thickness(16),Background=ControlCenterTheme.Current.Brush("Surface"),Resources=win.Resources};System.Windows.Documents.TextElement.SetForeground(border,ControlCenterTheme.Current.Brush("Text"));System.Windows.Documents.TextElement.SetFontFamily(border,win.FontFamily);border.Measure(new Size(width,Double.PositiveInfinity));border.Arrange(new Rect(border.DesiredSize));border.UpdateLayout();var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(width*2,(int)Math.Ceiling(border.ActualHeight)*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(border);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name)))png.Save(file);border.Child=null;}
 static void CheckNotchShadow(StackPanel preview){
  var saved=BarAppearance.Settings.Copy();Func<string,Slider> slider=name=>Nodes(preview).OfType<Slider>().Single(s=>s.Name=="RiceNotchShadow"+name);var group=(FrameworkElement)LogicalTreeHelper.GetParent(LogicalTreeHelper.GetParent(LogicalTreeHelper.GetParent(slider("Drop"))));
  try{foreach(var look in AppearanceSettings.BarLooks){Nodes(preview).OfType<Button>().Single(b=>b.Name=="RiceBarLook_"+look).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if((group.Visibility==Visibility.Visible)!=(look=="notch"))throw new Exception("The icon shadow belongs to the notch style only: "+look);}
   slider("Strength").Value=80;slider("Blur").Value=9;slider("Drop").Value=4;slider("Side").Value=-6;var snapshot=BarAppearance.Snapshot();
   foreach(var part in new[]{"\"notchShadowStrength\":80","\"notchShadowBlur\":9","\"notchShadowDrop\":4","\"notchShadowSide\":-6"})if(!snapshot.Contains(part))throw new Exception("The bar does not receive "+part);
   var bad=new AppearanceSettings{notchShadowStrength=500,notchShadowBlur=-1,notchShadowDrop=99,notchShadowSide=-99};bad.Normalize();if(bad.notchShadowStrength!=100||bad.notchShadowBlur!=0||bad.notchShadowDrop!=10||bad.notchShadowSide!=-10)throw new Exception("Icon shadow limits failed");
  }finally{slider("Strength").Value=saved.notchShadowStrength;slider("Blur").Value=saved.notchShadowBlur;slider("Drop").Value=saved.notchShadowDrop;slider("Side").Value=saved.notchShadowSide;Nodes(preview).OfType<Button>().Single(b=>b.Name=="RiceBarLook_frost").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
  Console.WriteLine("PASS: the notch style's icon shadow shows only for a notch and its strength, blur, drop and side offset reach the bar.");
 }
 static void CheckSections(RimeControlCenter win){
  if(new AppearanceSettings().guiScale!=100||new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<AppearanceSettings>("{}").guiScale!=100)throw new Exception("Old appearance files must default to 100% GUI scale");
  foreach(var value in new[]{Int32.MinValue,0,74,75,78,100,123,125,Int32.MaxValue}){var setting=new AppearanceSettings{guiScale=value};setting.Normalize();if(setting.guiScale<75||setting.guiScale>125||setting.guiScale%5!=0)throw new Exception("GUI scale not bounded/snapped");}
  foreach(var scaleValue in new[]{75,80,85,90,95,100,105,110,115,120,125})foreach(var dpi in new[]{1.0,1.25,1.5,2.0,3.0}){int height=AppearanceSettings.BarHeightForScale(scaleValue);var monitor=new System.Drawing.Rectangle(-2560,-120,2560,1440);var bar=ScreenFrame.StartupBarBounds(monitor,dpi,height);if(bar.Height!=(int)Math.Floor(height*dpi+1e-6)||ScreenFrame.DrawableBarBounds(bar,dpi,height)!=bar)throw new Exception("Configured bar height must match startup and observed frame bounds at every DPI");}
  var section=new SectionExpander{Header=RiceLayout.SectionHeader("Animation check","Content stays within its section."),Content=RiceLayout.Pair(new Border{Height=60},new Border{Height=60}),Resources=win.Resources};var host=new Border{Child=section,Width=480};var sectionWindow=new Window{Content=host};Action layout=()=>{host.Measure(new Size(480,Double.PositiveInfinity));host.Arrange(new Rect(host.DesiredSize));host.UpdateLayout();};layout();
  var details=(Border)section.Template.FindName("Details",section);if(details.Visibility!=Visibility.Collapsed)throw new Exception("Closed settings body must be hidden");
  section.IsExpanded=true;section.Transition(true);if(SystemParameters.ClientAreaAnimation&&Motion.Ms(190)>0&&!SectionExpander.Animating(sectionWindow))throw new Exception("CC must follow the section clock without a second animation");layout();if(details.HasAnimatedProperties&&Math.Abs((double)details.GetAnimationBaseValue(FrameworkElement.HeightProperty)-details.Child.DesiredSize.Height)>1)throw new Exception("Section animation target must include narrow responsive stacking");section.IsExpanded=false;section.Transition(true);layout();section.IsExpanded=true;section.Transition(true);layout();
  var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(Math.Min(4000,Motion.Ms(190)+100))};timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);layout();
  if(!Double.IsNaN(details.Height)||details.Visibility!=Visibility.Visible||!details.IsHitTestVisible||details.HasAnimatedProperties)throw new Exception("Interrupted section animation did not settle open with responsive auto height");
  section.IsExpanded=false;section.Transition(true);section.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));if(details.HasAnimatedProperties||details.Visibility!=Visibility.Collapsed||details.IsHitTestVisible||SectionExpander.Animating(sectionWindow))throw new Exception("Section unload must clear clocks and hide closed content");
  Console.WriteLine("PASS: old settings retain 100% GUI scale/50px height; bounded height and DPI frame geometry; interruptible section animation, responsive height and clock cleanup.");
 }
 static IEnumerable<DependencyObject> Nodes(DependencyObject root){yield return root;foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())foreach(var node in Nodes(child))yield return node;}
 static void Run(){
  DisplayCadence.Initialize();
  var previewSource=WallpaperSource.Current();if(previewSource!=null)WallpaperPalette.Save(WallpaperTheme.From(previewSource));
  BarAppearance.AutoSync=false;CalendarView.SourceFactory=()=>CalendarChecks.Fixture();
  File.Delete(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rice-widgets.json"));
  var sample="window_effects:\n  focused_window:\n    border:\n      color: '#123456'\nkeybindings:\n  - commands: ['focus --workspace 6']\n    bindings: ['alt+6']\n  - commands: ['focus --workspace 60']\n";
  var focusState=new FocusState{endsUtc=DateTime.UtcNow.AddMinutes(1).ToString("o")};FocusMode.Validate(focusState.settings);
  var patched=FocusMode.Patch(sample,focusState);
  if(!patched.Contains("focus --workspace 1")||!patched.Contains("focus --workspace 60")||!patched.Contains("#315C45")||!focusState.Active)throw new Exception("Focus policy patch failed");
  if(FocusMode.Restore(patched+"# unrelated edit\n",focusState)!=sample+"# unrelated edit\n")throw new Exception("Focus restoration discarded edits");
  focusState.endsUtc=DateTime.UtcNow.AddSeconds(-1).ToString("o");if(focusState.Active)throw new Exception("Focus expiration failed");
  Console.WriteLine("PASS: focus config patch, exact workspace matching, restoration preserves edits, timer expiry.");
  var app=new Application();var monitorSource=new PanelPlacementChecks.Monitors{Bounds=System.Windows.Forms.Screen.PrimaryScreen.Bounds};var positionTarget=new PanelPlacementChecks.Target();var win=new RimeControlCenter(monitorSource,positionTarget);
  BarLayoutChecks.Run();BarDockingChecks.Run();PaletteOptionsChecks.Run();AppWindowTintChecks.Run();GlazeExclusionChecks.Run();AppServicesChecks.Run();AudioPeakSamplerChecks.Run();NotificationChecks.Run(win);PanelPlacementChecks.Run();PanelAnimationChecks.Run();
  var placement=(PanelPlacementController)typeof(RimeControlCenter).GetField("placement",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win);
  ((CalendarView)typeof(RimeControlCenter).GetField("calendar",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win)).ShowSnapshot(CalendarChecks.Fixture().Data);CalendarChecks.Run(win);
  FocusChecks.Run(win);
  WallpaperChecks.Run(win);
  WallpaperCategoryChecks.Run();
  WallpaperFadeChecks.Run();
  FocusBorderChecks.Run();
  ThemeTransitionChecks.Run();ThemeCoordinatorChecks.Run();
  QuickActionChecks.Run();
  TaskPinChecks.Run();WorkspaceLaunchChecks.Run();
  MediaVisualChecks.Run();LyricsChecks.Run();
  LockScreenChecks.Run();
  BridgeOrderingChecks.Run();BridgeProtocolChecks.Run();
  AudioControllerChecks.Run();StereoBalanceChecks.Run();
  var basePalette=new ControlCenterPalette(new FocusState());var liftedPalette=new ControlCenterPalette(new FocusState());
  ControlCenterTheme.SurfaceContrast(liftedPalette,30);
  if(liftedPalette.Colors["Raised"]==basePalette.Colors["Raised"]||liftedPalette.Colors["Surface"]!=basePalette.Colors["Surface"]||liftedPalette.Colors["Accent"]!=basePalette.Colors["Accent"]||liftedPalette.Colors["Text"]!=basePalette.Colors["Text"])throw new Exception("Surface contrast must separate controls while preserving base, text and accent");
  Console.WriteLine("PASS: surface contrast separates controls while preserving palette hues and base/text roles.");
  FrameGlowChecks.Run();
  if(RiceFont.Names.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=RiceFont.Names.Length||!RiceFont.Names.SequenceEqual(RiceFont.Names.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)))throw new Exception("Available fonts must be unique and alphabetically sorted");
  foreach(var name in RiceFont.Names){var data=RiceFont.WebData(name);if(data==null||!data.StartsWith("data:font/ttf;base64,"))throw new Exception("Archive font cannot be loaded: "+name);}
  Console.WriteLine("PASS: portable font loading; unique alphabetically sorted families: "+RiceFont.Names.Length);
  var menuContents=(FrameworkElement[])typeof(RimeControlCenter).GetField("contents",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win);
  var menuPanel=(StackPanel)menuContents[RimeControlCenter.MenuTab];var audioPanel=(StackPanel)menuContents[RimeControlCenter.AudioTab];
  if(menuContents.Length!=ControlCenterTabDefinition.All.Length||!(audioPanel.Children[0] is MediaCard)||menuPanel.Children.OfType<MediaCard>().Any()||menuPanel.Children.OfType<VolumeMixer>().Any()||audioPanel.Children.OfType<VolumeMixer>().Count()!=1)throw new Exception("Audio controls must live together in the Audio tab, with media first");
  var mic=audioPanel.Children.OfType<Grid>().SelectMany(g=>g.Children.OfType<MicControl>()).Single();mic.Show(new MicState{Id="test-input",Name="Desk microphone",Muted=false});if((string)mic.Content!="Mic on")throw new Exception("Mic on state missing");mic.Show(new MicState{Id="test-input",Name="Desk microphone",Muted=true});if((string)mic.Content!="Mic muted")throw new Exception("Mic mute state missing");mic.Show(new MicState{Id="test-input",Name="Desk microphone",Muted=false});
  var pin=(Button)typeof(RimeControlCenter).GetField("pinCenter",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win);win.SetPinned(true);if((string)pin.Content!="Pinned")throw new Exception("Pin state not reflected");pin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if((string)pin.Content!="Pin")throw new Exception("Unpin did not work");
  var states=new System.Collections.Generic.Dictionary<string,string>();if(!BarState.Changed(states,"audio","one")||BarState.Changed(states,"audio","one")||!BarState.Changed(states,"audio","two")||!BarState.Changed(states,"widgets","one"))throw new Exception("Shared status change suppression failed");
  var floatingBar=new AppearanceSettings{barStyle="floating",barMarginTop=10,frame=8};floatingBar.Normalize();var attachedBar=new AppearanceSettings{barMarginTop=10,frame=8};attachedBar.Normalize();
  if(floatingBar.BarHeight!=60||floatingBar.FrameWidth!=0||floatingBar.frame!=8||attachedBar.BarHeight!=50||attachedBar.FrameWidth!=8)throw new Exception("A floating bar must add its top margin to the bar window and hide, not forget, the screen frame");
  var islandsBar=new AppearanceSettings{barLook="islands",barMarginTop=10,frame=8};islandsBar.Normalize();var notchBar=new AppearanceSettings{barLook="notch",barMarginTop=10,frame=8};notchBar.Normalize();var oddStyle=new AppearanceSettings{barLook="wave"};oddStyle.Normalize();
  if(attachedBar.barLook!="frost"||oddStyle.barLook!="frost"||islandsBar.BarHeight!=52||notchBar.BarHeight!=44||islandsBar.FrameWidth!=0||notchBar.FrameWidth!=0||notchBar.frame!=8||notchBar.barMarginTop!=10)throw new Exception("Islands floats with its margins, a notch sits at the top edge, and neither has a screen frame");
  var badBar=new AppearanceSettings{barStyle="round",barMarginLeft=-5,barMarginRight=99};badBar.Normalize();if(badBar.barStyle!="attached"||badBar.barMarginLeft!=0||badBar.barMarginRight!=32)throw new Exception("Invalid bar style settings were kept");
  foreach(var width in new[]{-3,0,1,4,6,40}){var outline=new AppearanceSettings{edgeWidth=width};outline.Normalize();if(outline.edgeWidth<1||outline.edgeWidth>6)throw new Exception("Outline thickness not bounded");foreach(var dpi in new[]{1.0,1.25,1.5,1.75,2.0,3.0}){double rows=outline.EdgeLine(dpi)*dpi;if(Math.Abs(rows-Math.Round(rows))>1e-6||rows<1||rows>ScreenFrame.Overlap||outline.EdgeLine(dpi)>RimeControlCenter.Edge||outline.EdgeLine(dpi)>NotificationStripGeometry.Join)throw new Exception("Outline must be whole pixels and fit every surface that draws it");}}
  if(new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<AppearanceSettings>("{}").edgeWidth!=3)throw new Exception("Old appearance files must keep the 3px outline");
  Console.WriteLine("PASS: floating bar margins size the bar window, hide the screen frame and stay in range.");
  var workspaceLook=BarAppearance.Settings.Copy();BarAppearance.Update(s=>{s.workspaceShape="underline";s.workspaceShow="all";s.workspaceSize=120;s.workspaceGap=8;s.edgeWidth=5;});
  var workspaceSnapshot=BarAppearance.Snapshot();BarAppearance.Update(s=>{s.workspaceShape=workspaceLook.workspaceShape;s.workspaceShow=workspaceLook.workspaceShow;s.workspaceSize=workspaceLook.workspaceSize;s.workspaceGap=workspaceLook.workspaceGap;s.edgeWidth=workspaceLook.edgeWidth;});
  foreach(var part in new[]{"\"workspaceShape\":\"underline\"","\"workspaceShow\":\"all\"","\"workspaceSize\":120","\"workspaceGap\":8","\"edgeWidth\":5"})if(!workspaceSnapshot.Contains(part))throw new Exception("The bar does not receive "+part);
  var badLook=new AppearanceSettings{workspaceShape="star",workspaceShow="none",workspaceSize=900,workspaceGap=-3};badLook.Normalize();if(badLook.workspaceShape!="circle"||badLook.workspaceShow!="standard"||badLook.workspaceSize!=140||badLook.workspaceGap!=0)throw new Exception("Invalid workspace appearance settings were kept");
  Console.WriteLine("PASS: workspace number shape, shown workspaces, size and spacing reach the bar; invalid values fall back.");
  var fontBefore=BarAppearance.FontSnapshot();var appearanceBefore=BarAppearance.Snapshot();int oldTransparency=BarAppearance.Settings.transparency;BarAppearance.Update(s=>s.transparency=(oldTransparency+1)%100);
  if(!Object.ReferenceEquals(fontBefore,BarAppearance.FontSnapshot())||BarAppearance.Snapshot().Contains("base64,")||BarAppearance.Snapshot()==appearanceBefore)throw new Exception("Ordinary appearance changes resend font data");BarAppearance.Update(s=>s.transparency=oldTransparency);
  Console.WriteLine("PASS: separate Audio tab with media first, independent mic state, pin/unpin, shared status change suppression and separate cached font channel.");
  if(ControlCenterTabDefinition.All.Length!=5||ControlCenterTabDefinition.All[RimeControlCenter.RiceTab].Title!="Configure"||ControlCenterTabDefinition.All.Any(t=>t.Title=="Glaze"||t.Title=="Notifications"))throw new Exception("Configure tab rename/removal of separate Glaze tab failed");
  var rice=(StackPanel)typeof(RimeControlCenter).GetMethod("BuildRice",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(win,null);
  var appearance=(StackPanel)((StackPanel)menuContents[RimeControlCenter.AppearanceTab]).Children[0];var fontRow=Nodes(appearance).OfType<Grid>().First(g=>g.Children.OfType<ComboBox>().Any(c=>c.Name=="RiceFont"));var fontPicker=fontRow.Children.OfType<ComboBox>().Single();
  var appearanceSections=appearance.Children.OfType<Expander>().ToArray();var configureSections=rice.Children.OfType<Expander>().ToArray();
  if(appearanceSections.Length!=9||configureSections.Length!=7||appearanceSections.Concat(configureSections).Any(section=>section.IsExpanded))throw new Exception("Settings sections/default expansion are missing");
  var mediaSection=appearanceSections.Single(e=>e.Name=="AppearanceMedia");
  if(Nodes(appearance).OfType<Slider>().Any(slider=>slider.Name=="RiceBarHeight"))throw new Exception("Independent bar height control must be removed");
  foreach(var name in new[]{"AudioRibbonSensitivity","AudioPlayerHeight"})if(Nodes(mediaSection).OfType<Slider>().Count(s=>s.Name==name)!=1||Nodes(audioPanel).OfType<Slider>().Any(s=>s.Name==name)||Nodes(rice).OfType<Slider>().Any(s=>s.Name==name))throw new Exception("Media styling must live once in Appearance, outside Audio and Configure: "+name);
  if(!(audioPanel.Children[1] is LyricsView))throw new Exception("Expandable lyrics must follow media");
  foreach(var name in new[]{"AppearanceTypography","AppearanceSurfaces","AppearanceMotion","AppearancePanels","AppearanceBar","AppearanceApps","AppearanceLockScreen"})if(!appearanceSections.Any(e=>e.Name==name))throw new Exception("Missing appearance category: "+name);
  var barAndCorners=appearanceSections.Single(e=>e.Name=="AppearanceBar");foreach(var name in new[]{"RiceBarstyle_floating","RiceBarMarginLeft","RiceBarMarginTop","RiceBarMarginRight","RiceEdge_none","RiceEdgeWidth","RiceRadius","RiceFrame","RiceWorkspaceshape_circle","RiceWorkspaceSize"})if(!Nodes(barAndCorners).OfType<FrameworkElement>().Any(e=>e.Name==name))throw new Exception("Bar & Corners must hold "+name);
  foreach(var name in new[]{"ConfigureWindows","ConfigureWallpapers","ConfigureApps","ConfigureShortcuts"})if(!configureSections.Any(e=>e.Name==name))throw new Exception("Missing behavior category: "+name);
  if(Nodes(appearance).OfType<Button>().Any(b=>b.Name=="WallpaperChooseFolder")||!Nodes(configureSections.Single(e=>e.Name=="ConfigureWallpapers")).OfType<Button>().Any(b=>b.Name=="WallpaperChooseFolder"))throw new Exception("Wallpaper library must live in Configure");
  var appStyles=appearanceSections.Single(e=>e.Name=="AppearanceApps");var windowBehavior=configureSections.Single(e=>e.Name=="ConfigureWindows");
  if(!Nodes(appStyles).OfType<Slider>().Any(s=>s.Name=="GlazeGapbetweenwindows")||Nodes(rice).OfType<Slider>().Any(s=>s.Name=="GlazeGapbetweenwindows")||!Nodes(windowBehavior).OfType<Button>().Any(b=>b.Name=="GlazeHiddenworkspaces_Cloak")||Nodes(appearance).OfType<Button>().Any(b=>b.Name=="GlazeHiddenworkspaces_Cloak"))throw new Exception("Window styling and workspace visibility must be separated");
  Console.WriteLine("PASS: semantic settings sections; media styling only in Appearance; Audio retains playback/lyrics; wallpaper library in Configure.");
  Action drain=()=>{var pairFrame=new System.Windows.Threading.DispatcherFrame();System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>pairFrame.Continue=false));System.Windows.Threading.Dispatcher.PushFrame(pairFrame);};var pair=RiceLayout.Pair(new StackPanel(),new StackPanel());pair.Measure(new Size(680,100));pair.Arrange(new Rect(0,0,680,100));drain();if(Grid.GetColumn(pair.Children[1])!=2)throw new Exception("Wide slider pairing failed");pair.Measure(new Size(400,100));pair.Arrange(new Rect(0,0,400,100));drain();if(Grid.GetRow(pair.Children[1])!=1)throw new Exception("Narrow slider stacking failed");
  var typed=fontPicker.Text; fontPicker.ItemsSource=new[]{"stale"};fontRow.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(!((System.Collections.IEnumerable)fontPicker.ItemsSource).Cast<string>().SequenceEqual(RiceFont.Names)||fontPicker.Text!=typed)throw new Exception("Refresh failed to rescan or preserve font text");
  Console.WriteLine("PASS: font refresh rescans archive and preserves current text.");
  var savedIndicatorStyle=BarAppearance.Settings.indicatorStyle;try{foreach(var name in AppearanceSettings.IndicatorStyles){var button=Nodes(appearance).OfType<Button>().Single(b=>b.Name=="RiceWorkspaceindicator_"+name);button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(BarAppearance.Settings.indicatorStyle!=name||AppearanceSettings.Load().indicatorStyle!=name)throw new Exception("Workspace indicator selection did not persist");}}finally{BarAppearance.Update(s=>s.indicatorStyle=savedIndicatorStyle);}
  Console.WriteLine("PASS: Rice selector switches and persists Classic, Gallery and Ribbon workspace indicator styles.");
  var savedWallpaperStyle=BarAppearance.Settings.wallpaperIndicatorStyle;try{foreach(var name in AppearanceSettings.WallpaperIndicatorStyles){var button=Nodes(appearance).OfType<Button>().Single(b=>b.Name=="RiceWallpaperindicator_"+name);button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(BarAppearance.Settings.wallpaperIndicatorStyle!=name||AppearanceSettings.Load().wallpaperIndicatorStyle!=name)throw new Exception("Wallpaper indicator selection did not persist");}}finally{BarAppearance.Update(s=>s.wallpaperIndicatorStyle=savedWallpaperStyle);}
  Console.WriteLine("PASS: Rice selector switches and persists Classic, Showcase and Filmstrip wallpaper indicator styles.");
  var savedMediaStyle=BarAppearance.Settings.mediaStyle;try{foreach(var name in AppearanceSettings.MediaStyles){var button=Nodes(mediaSection).OfType<Button>().Single(b=>b.Name=="RicePlayerstyle_"+name);button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(BarAppearance.Settings.mediaStyle!=name||AppearanceSettings.Load().mediaStyle!=name)throw new Exception("Player style selection did not persist");}}finally{BarAppearance.Update(s=>s.mediaStyle=savedMediaStyle);}
  Console.WriteLine("PASS: Rice selector switches and persists Ribbons, Spectrum and Halo player styles.");
  var layout=(StackPanel)typeof(RimeControlCenter).GetMethod("BuildLayout",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(win,null);
  // Render the section overview and a focused media section without opening native windows.
  CheckSections(win);
  var preview=RiceLayout.BuildAppearance();var previewRoot=(StackPanel)preview.Children[0];var sections=previewRoot.Children.OfType<Expander>().ToArray();
  foreach(var section in sections)section.IsExpanded=false;
  RenderSettings(preview,win,"appearance-sections.png",680);
  // Exclusions: GlazeWM tiling and complete exclusions beside the wallpaper-tint list (checks\configure-exclusions.png).
  var exclusionsPreview=RiceLayout.BuildConfigure();foreach(var expander in exclusionsPreview.Children.OfType<Expander>())expander.IsExpanded=expander.Name=="ConfigureApps";
  var exclusionBoxes=Nodes(exclusionsPreview.Children.OfType<Expander>().Single(e=>e.Name=="ConfigureApps")).OfType<TextBox>().Select(t=>t.Name).ToArray();
  foreach(var name in new[]{"ConfigureGlazeTilingExcluded","ConfigureGlazeCompleteExcluded","ConfigureAppWindowTintExcluded"})if(!exclusionBoxes.Contains(name))throw new Exception("Exclusions must hold "+name);
  RenderSettings(exclusionsPreview,win,"configure-exclusions.png",680);
  // Live type-ahead: a real focused field lists this PC's running apps (checks\app-suggestions.png).
  {
   var field=new TextBox{Width=420,Padding=new Thickness(9,6,9,6)};var awayLabel=new TextBlock{Text="Elsewhere in Control Center",Height=40};var suggestRoot=new StackPanel();suggestRoot.Children.Add(field);suggestRoot.Children.Add(awayLabel);var suggestHost=new Window{Content=suggestRoot,Width=460,Height=120,Left=40,Top=40,WindowStyle=WindowStyle.None,ShowActivated=true,Resources=win.Resources};
   var suggestPopup=Suggestions.AttachApps(field);suggestHost.Show();suggestHost.Activate();System.Windows.Input.Keyboard.Focus(field);
   var until=DateTime.UtcNow.AddSeconds(8);
   while(DateTime.UtcNow<until&&!suggestPopup.IsOpen){var wait=new System.Windows.Threading.DispatcherFrame();var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};tick.Tick+=delegate{tick.Stop();wait.Continue=false;};tick.Start();System.Windows.Threading.Dispatcher.PushFrame(wait);if(field.Text.Length==0&&Suggestions.Apps(null).Count>0)field.Text="e";}
   if(!field.IsKeyboardFocused)Console.WriteLine("SKIP: app suggestions need keyboard focus, which this session could not give a window.");
   else{
    if(!suggestPopup.IsOpen)throw new Exception("Typing an app name must open suggestions");
    var listed=(ListBox)((Border)suggestPopup.Child).Child;if(listed.Items.Count==0||listed.SelectedIndex!=0)throw new Exception("Suggestions must list matches with the first selected");
    var firstPick=(AppSuggestion)((FrameworkElement)listed.Items[0]).Tag;
    field.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(field),0,System.Windows.Input.Key.Enter){RoutedEvent=UIElement.PreviewKeyDownEvent});
    if(field.Text!=firstPick.Exe+", ")throw new Exception("Enter must insert the selected app: "+field.Text);
    field.Text="e";if(!suggestPopup.IsOpen)throw new Exception("Typing again must reopen suggestions");
    Func<UIElement,System.Windows.Input.MouseButtonEventArgs> press=target=>new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.PreviewMouseDownEvent,Source=target};
    field.RaiseEvent(press(field));if(!suggestPopup.IsOpen)throw new Exception("Clicking inside the field must keep suggestions open");
    awayLabel.RaiseEvent(press(awayLabel));if(suggestPopup.IsOpen)throw new Exception("Clicking elsewhere in the window must close suggestions");
    field.Text="";field.Text="e";var shown=(Border)suggestPopup.Child;suggestPopup.IsOpen=false;suggestPopup.Child=null;
    var frameBorder=new Border{Child=shown,Width=440,Background=ControlCenterTheme.Current.Brush("Surface"),Padding=new Thickness(8)};frameBorder.Measure(new Size(440,Double.PositiveInfinity));frameBorder.Arrange(new Rect(frameBorder.DesiredSize));frameBorder.UpdateLayout();
    var shot=new System.Windows.Media.Imaging.RenderTargetBitmap(880,(int)Math.Ceiling(frameBorder.ActualHeight)*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);shot.Render(frameBorder);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(shot));
    using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app-suggestions.png")))encoder.Save(file);
    Console.WriteLine("PASS: typing in an app field lists "+listed.Items.Count+" matching apps; Enter inserts "+firstPick.Exe+"; clicking elsewhere closes the list.");
   }
   suggestHost.Close();
  }
  sections.Single(e=>e.Name=="AppearanceMedia").IsExpanded=true;
  RenderSettings(preview,win,"appearance-media.png",480);
  var discordSection=Nodes(preview).OfType<SectionExpander>().Single(e=>e.Name=="AppearanceDiscord");var discordParent=(Panel)LogicalTreeHelper.GetParent(discordSection);discordParent.Children.Remove(discordSection);discordSection.IsExpanded=true;var materialPicker=Nodes(discordSection).OfType<ComboBox>().Single(c=>c.Name=="DiscordMaterial");var materialBefore=BarAppearance.Settings.discordMaterial;materialPicker.SelectedIndex=2;
  if(BarAppearance.Settings.discordMaterial!=materialBefore||Nodes(discordSection).OfType<Slider>().Count(slider=>slider.Name.StartsWith("DiscordGlass"))!=3)throw new Exception("Discord material controls must be complete and staged until Apply");
  RenderSettings(discordSection,win,"discord-material-controls.png",680);
  var spotlightSection=(SectionExpander)BatchAppsView.Build();spotlightSection.IsExpanded=true;RenderSettings(spotlightSection,win,"spotlight-controls.png",680);
  foreach(var expander in previewRoot.Children.OfType<Expander>())expander.IsExpanded=expander.Name=="AppearanceTypography";RenderSettings(preview,win,"appearance-scale-height.png",680);
  foreach(var expander in previewRoot.Children.OfType<Expander>())expander.IsExpanded=expander.Name=="AppearanceBar";RenderSettings(preview,win,"appearance-bar-corners.png",680);
  // The settings new installs start with must survive validation unchanged (presets\appearance.json).
  {var json=new System.Web.Script.Serialization.JavaScriptSerializer();var text=File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","presets","appearance.json"));var preset=json.Deserialize<Dictionary<string,object>>(text);var loaded=json.Deserialize<AppearanceSettings>(text);loaded.Normalize();var kept=json.Deserialize<Dictionary<string,object>>(json.Serialize(loaded));
   foreach(var entry in preset)if(!kept.ContainsKey(entry.Key)||!Object.Equals(kept[entry.Key],entry.Value))throw new Exception("Default appearance has an unknown or invalid value: "+entry.Key);
   if(!loaded.Floating||loaded.barLook!="frost"||loaded.edgeStyle!="none"||loaded.discordColorSync)throw new Exception("New installs must start with the floating frosted bar, no outline and Discord sync off");Console.WriteLine("PASS: default appearance is valid: floating frosted bar, no outline, Discord sync off.");}
  BarAppearance.Update(s=>s.barLook="frost");Nodes(preview).OfType<Button>().Single(b=>b.Name=="RiceBarLook_frost").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var savedBarStyle=BarAppearance.Settings.barStyle;var savedFrame=BarAppearance.Settings.frame;try{
   var frameSlider=Nodes(preview).OfType<Slider>().Single(s=>s.Name=="RiceFrame");var frameHint=Nodes(preview).OfType<TextBlock>().Single(t=>t.Name=="RiceFrameHint");Action<string> pick=style=>Nodes(preview).OfType<Button>().Single(b=>b.Name=="RiceBarstyle_"+style).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   pick("attached");frameSlider.Value=5;pick("floating");if(frameSlider.IsEnabled||!frameHint.Text.StartsWith("Not available with a floating bar")||BarAppearance.Settings.frame!=5)throw new Exception("A floating bar must disable the screen frame control and keep its thickness");
   RenderSettings(preview,win,"appearance-bar-floating.png",680);
   foreach(var side in new[]{"Left","Top","Right"}){var margin=Nodes(preview).OfType<Slider>().Single(s=>s.Name=="RiceBarMargin"+side);double kept=margin.Value;Action<string> press=suffix=>Nodes(preview).OfType<Button>().Single(b=>b.Name=="RiceBarMargin"+side+suffix).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Func<int> stored=()=>side=="Left"?BarAppearance.Settings.barMarginLeft:side=="Top"?BarAppearance.Settings.barMarginTop:BarAppearance.Settings.barMarginRight;
    margin.Value=31;press("Plus");press("Plus");if(stored()!=32)throw new Exception(side+" margin + must step one pixel and stop at the maximum");margin.Value=1;press("Minus");press("Minus");if(stored()!=0)throw new Exception(side+" margin - must step one pixel and stop at zero");margin.Value=kept;}
   pick("attached");if(!frameSlider.IsEnabled||frameSlider.Value!=5)throw new Exception("The attached bar must bring the screen frame control back");
   // The style picker: one card per style, each keeping every other setting.
   Action<string> look=name=>Nodes(preview).OfType<Button>().Single(b=>b.Name=="RiceBarLook_"+name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Func<string,bool> shown=name=>{for(DependencyObject node=Nodes(preview).OfType<FrameworkElement>().Single(e=>e.Name==name);node!=null;node=LogicalTreeHelper.GetParent(node))if(node is StackPanel&&((StackPanel)node).Visibility!=Visibility.Visible&&((StackPanel)node).Children.OfType<Button>().Count()==0&&node!=preview)return false;return true;};
   Func<string,Slider> marginOf=end=>Nodes(preview).OfType<Slider>().Single(s=>s.Name=="RiceBarMargin"+end);
   int radiusBefore=BarAppearance.Settings.radius;foreach(var name in AppearanceSettings.BarLooks){look(name);if(BarAppearance.Settings.barLook!=name||BarAppearance.Settings.barStyle!="attached"||BarAppearance.Settings.radius!=radiusBefore||frameSlider.IsEnabled!=(name=="frost")||shown("RiceBarstyle_floating")!=(name=="frost")||!shown("RiceBarMarginLeft")||marginOf("Left").IsEnabled!=(name!="frost")||marginOf("Top").IsEnabled!=(name=="islands"))throw new Exception("The "+name+" bar style must apply alone and show only its own controls");RenderSettings(preview,win,"appearance-bar-"+name+".png",760);}
   look("frost");Console.WriteLine("PASS: bar styles switch without changing other settings and show only the controls they use.");
  }finally{BarAppearance.Update(s=>{s.barStyle=savedBarStyle;s.frame=savedFrame;s.barLook="frost";});}
  Console.WriteLine("PASS: a floating bar disables the screen frame control, says why and keeps the thickness.");
  CheckNotchShadow(preview);SectionOrderChecks.Run(win);SetupChecks.Run(win);

  // Preview of the Rice tab (checks\rice.png) for visual review.
  var frame=new Border{Child=rice,Width=430,Padding=new Thickness(16),Background=ControlCenterTheme.Current.Brush("Surface"),Resources=win.Resources};
  System.Windows.Documents.TextElement.SetForeground(frame,ControlCenterTheme.Current.Brush("Text"));System.Windows.Documents.TextElement.SetFontFamily(frame,win.FontFamily);
  frame.Measure(new Size(430,double.PositiveInfinity));frame.Arrange(new Rect(frame.DesiredSize));frame.UpdateLayout();
  var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)frame.ActualWidth*2,(int)frame.ActualHeight*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(frame);
  var ricePng=new System.Windows.Media.Imaging.PngBitmapEncoder();ricePng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rice.png")))ricePng.Save(file);
  // Same preview with the current wallpaper's palette (checks\rice-wallpaper.png).
  var wallpaperPath=WallpaperSource.Current();
  if(wallpaperPath!=null){
   BarAppearance.Update(s=>s.wallpaperColors=true);
   ControlCenterTheme.Current.Apply(new FocusState());frame.Background=ControlCenterTheme.Current.Brush("Surface");frame.UpdateLayout();
   var themed=new System.Windows.Media.Imaging.RenderTargetBitmap((int)frame.ActualWidth*2,(int)frame.ActualHeight*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);themed.Render(frame);
   var themedPng=new System.Windows.Media.Imaging.PngBitmapEncoder();themedPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(themed));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rice-wallpaper.png")))themedPng.Save(file);
   BarAppearance.Update(s=>s.wallpaperColors=false);ControlCenterTheme.Current.Apply(new FocusState());
  }
  frame.Child=null;
  Func<DependencyObject,string,Button> find=null;find=(node,name)=>{var button=node as Button;if(button!=null&&button.Name==name)return button;foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()){var found=find(child,name);if(found!=null)return found;}return null;};
  var apply=find(layout,"RiceApply");var first=find(layout,"RiceWidget_volume");
  if(apply==null||first==null||apply.IsEnabled)throw new Exception("Initial widget controls incorrect");
  first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rice-widgets.json");
  if(File.Exists(path)||!apply.IsEnabled)throw new Exception("Toggle applied before Apply");
  apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var actual=RiceSettings.Load();if(actual.Enabled["volume"]||!actual.right.Contains("volume")||apply.IsEnabled)throw new Exception("Apply did not persist layout and visibility together");
  find(layout,"RiceWidget_volume").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  find(layout,"RiceDiscard").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(apply.IsEnabled||RiceSettings.Load().Enabled["volume"])throw new Exception("Discard leaked a draft");
  find(layout,"RiceWidget_volume").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  find(layout,"RiceReset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  actual=RiceSettings.Load();if(!actual.Enabled["volume"]||!actual.right.SequenceEqual(RiceSettings.Right))throw new Exception("Reset layout or re-enable failed");
  var repaired=RiceSettings.Parse("{\"volume\":false,\"layout\":{\"left\":[\"search\",\"search\",\"bad\"],\"right\":[\"search\",\"cpu\"]}}");
  if(repaired.left.Concat(repaired.Layout.center).Concat(repaired.right).Distinct().Count()!=RiceSettings.Keys.Length||repaired.left.Concat(repaired.Layout.center).Concat(repaired.right).Count()!=RiceSettings.Keys.Length||repaired.Enabled["volume"])throw new Exception("Layout validation/migration failed");
  Console.WriteLine("PASS: staged visibility + placement, atomic Apply, discard, reset, deduplication, legacy settings migration.");
  MediaBridge.Receive("{\"url\":\"https://open.spotify.com/track/test\",\"title\":\"Test song\"}");
  if(MediaBridge.Current("Test song")!="https://open.spotify.com/track/test"||MediaBridge.Current("Other song")!=null)throw new Exception("Track matching failed");
  MediaBridge.Receive("{\"url\":\"https://open.spotify.com/track/test\",\"title\":\"Test song\",\"album\":\"Test album\",\"playlist\":\"Test playlist\"}");
  var context=MediaBridge.Context("Test song");if(context[0]!="Test album"||context[1]!="Test playlist")throw new Exception("Spotify context failed");
  var surface=(Border)typeof(RimeControlCenter).GetField("surface",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win);
  var tabs=(Grid)((StackPanel)surface.Child).Children[0];var menuTab=(Button)tabs.Children[0];var riceTab=(Button)tabs.Children[RimeControlCenter.RiceTab];
  for(int i=0;i<10;i++){riceTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(win.Height!=win.RiceHeight+RimeControlCenter.Edge||surface.Height!=win.RiceHeight)throw new Exception("Rice height incorrect");menuTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(win.Height!=win.MenuHeight+RimeControlCenter.Edge||surface.Height!=win.MenuHeight)throw new Exception("Menu height incorrect");}
  surface.BeginAnimation(FrameworkElement.HeightProperty,new System.Windows.Media.Animation.DoubleAnimation(514,288,TimeSpan.FromSeconds(1)));riceTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  typeof(RimeControlCenter).GetMethod("FitPanel",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(win,new object[]{false});
  if(win.Height!=win.RiceHeight+RimeControlCenter.Edge||surface.Height!=win.RiceHeight)throw new Exception("Interrupted transition/reopen height incorrect");
  foreach(var monitor in System.Windows.Forms.Screen.AllScreens)foreach(var scale in new[]{1.0,1.25,1.5,2.0}){
   monitorSource.Bounds=monitor.Bounds;placement.Place(monitor.Bounds.Left+20,monitor.Bounds.Top+20,scale,759);
   for(int tab=0;tab<menuContents.Length;tab++){var height=(double)typeof(RimeControlCenter).GetMethod("Fit",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(win,new object[]{tab});if((height+RimeControlCenter.Edge)*scale>monitor.Bounds.Height/2.0+.01)throw new Exception("Tab exceeds half-monitor height: "+monitor.DeviceName);}
  }
  monitorSource.Bounds=System.Windows.Forms.Screen.PrimaryScreen.Bounds;placement.Place(monitorSource.Bounds.Left+20,monitorSource.Bounds.Top+20,1,759);
  Console.WriteLine("PASS: all configured tabs fit half of each detected monitor at 100/125/150/200% scaling ("+System.Windows.Forms.Screen.AllScreens.Length+" monitors).");
  Console.WriteLine("PASS: repeated tab switching, separate target heights, interrupted animation reset.");
  if(PowerMenu.Actions.Length!=5||!File.Exists(PowerMenu.SaverPath()))throw new Exception("Power actions/screensaver configuration incorrect");
  var background=System.Windows.Media.Imaging.BitmapSource.Create(2,2,96,96,System.Windows.Media.PixelFormats.Bgra32,null,new byte[]{80,65,50,255,95,85,65,255,55,60,70,255,100,100,80,255},8);
  var frameEvent=typeof(ThemeTransition).GetField("Frame",BindingFlags.Static|BindingFlags.NonPublic);var previousFrames=frameEvent.GetValue(null) as Delegate;int frameListeners=previousFrames==null?0:previousFrames.GetInvocationList().Length;
  PowerActionChecks.Run();var powerActions=new PowerActionChecks.Fake();var powerOwner=new PowerMenuController(powerActions);var power=powerOwner.Create(powerOwner.Displays()[0],background,true);
  var scaleBeforePower=BarAppearance.Settings.guiScale;
  var powerRoot=(Grid)power.Content;var fit=(Viewbox)powerRoot.Children[3];var row=(StackPanel)fit.Child;
  var firstPowerRow=(StackPanel)row.Children[0];var secondPowerRow=(StackPanel)row.Children[1];if(row.Children.Count!=2||firstPowerRow.Children.Count!=3||secondPowerRow.Children.Count!=2||row.Children.Cast<StackPanel>().SelectMany(p=>p.Children.Cast<Button>()).Any(button=>button.Width!=button.Height)||System.Windows.Automation.AutomationProperties.GetName((Button)secondPowerRow.Children[0])!="Screensaver"||System.Windows.Automation.AutomationProperties.GetName((Button)secondPowerRow.Children[1])!="Lock")throw new Exception("Power menu must have three square actions above centered Screensaver/Lock");powerOwner.RunAction("Lock",true);if(powerActions.Calls.Count!=0)throw new Exception("Preview lock executed");powerOwner.RunAction("Lock",false);if(powerActions.Calls.Count!=1||powerActions.Calls[0]!="Lock")throw new Exception("Lock action not routed to injected adapter");
  ((Border)powerRoot.Children[2]).Opacity=1;fit.Opacity=1;powerRoot.Measure(new Size(1200,700));powerRoot.Arrange(new Rect(0,0,1200,700));powerRoot.UpdateLayout();var topCenter=firstPowerRow.TranslatePoint(new Point(firstPowerRow.ActualWidth/2,0),row).X;var bottomCenter=secondPowerRow.TranslatePoint(new Point(secondPowerRow.ActualWidth/2,0),row).X;if(Math.Abs(topCenter-bottomCenter)>.5)throw new Exception("Power menu second row is not centered");
  var render=new System.Windows.Media.Imaging.RenderTargetBitmap(1200,700,96,96,System.Windows.Media.PixelFormats.Pbgra32);render.Render(powerRoot);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(render));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"power-menu-preview.png")))png.Save(output);
  var menuScale=(System.Windows.Media.ScaleTransform)row.LayoutTransform;if(Math.Abs(menuScale.ScaleX-scaleBeforePower/100.0)>.0001)throw new Exception("Power controls must use shared GUI scale");
  foreach(var percent in new[]{75,125}){BarAppearance.Update(s=>s.guiScale=percent);var scaledPower=powerOwner.Create(powerOwner.Displays()[0],background,true);var scaledRoot=(Grid)scaledPower.Content;var scaledFit=(Viewbox)scaledRoot.Children[3];var controls=(FrameworkElement)scaledFit.Child;var transform=(System.Windows.Media.ScaleTransform)controls.LayoutTransform;if(transform.ScaleX!=percent/100.0||scaledFit.StretchDirection!=System.Windows.Controls.StretchDirection.DownOnly)throw new Exception("Power menu GUI scaling must retain small-screen fit");scaledRoot.Measure(new Size(360,520));scaledRoot.Arrange(new Rect(0,0,360,520));scaledRoot.UpdateLayout();if(scaledFit.ActualWidth>360||scaledFit.ActualHeight>520)throw new Exception("Scaled power controls escaped a small monitor");}BarAppearance.Update(s=>s.guiScale=scaleBeforePower);
  powerOwner.Dispose();bool powerClosed=false;try{powerOwner.Create(powerOwner.Displays()[0],background,true);}catch(ObjectDisposedException){powerClosed=true;}if(!powerClosed)throw new Exception("Disposed power owner created an overlay");powerOwner.RunAction("Lock",false);var remainingFrames=frameEvent.GetValue(null) as Delegate;if((remainingFrames==null?0:remainingFrames.GetInvocationList().Length)!=frameListeners||powerActions.Calls.Count!=1)throw new Exception("Power owner retained frame subscription or ran an action after disposal");
  Console.WriteLine("PASS: five square power actions in centered 3+2 rows, Screensaver path and mocked Lock dispatch; synthetic preview rendered. No real power or lock actions executed.");
  menuTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  typeof(RimeControlCenter).GetMethod("UpdateClock",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(win,null);
  var visual=(FrameworkElement)win.Content;visual.Measure(new Size(win.Width,win.MenuHeight+RimeControlCenter.Edge));visual.Arrange(new Rect(0,0,win.Width,win.MenuHeight+RimeControlCenter.Edge));visual.UpdateLayout();
  var centerImage=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)(win.MenuHeight+RimeControlCenter.Edge),96,96,System.Windows.Media.PixelFormats.Pbgra32);centerImage.Render(visual);var centerPng=new System.Windows.Media.Imaging.PngBitmapEncoder();centerPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(centerImage));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"focus-control-preview.png")))centerPng.Save(output);
  var theme=ControlCenterTheme.Current;var originalText=theme.Color("Text");var originalSurface=theme.Color("Surface");
  var focusField=typeof(FocusMode).GetField("state",BindingFlags.NonPublic|BindingFlags.Static);var oldFocus=focusField.GetValue(null);
  var activeTheme=new FocusState{endsUtc=DateTime.UtcNow.AddMinutes(10).ToString("o"),settings=new FocusSettings()};
  focusField.SetValue(null,activeTheme);typeof(RimeControlCenter).GetMethod("UpdateClock",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(win,null);
  if(theme.Color("Surface")!=ControlCenterPalette.Parse(activeTheme.settings.background)||theme.Color("Border")!=ControlCenterPalette.Parse(activeTheme.settings.edge))throw new Exception("Focus palette settings not applied");
  visual.UpdateLayout();centerImage=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)(win.MenuHeight+RimeControlCenter.Edge),96,96,System.Windows.Media.PixelFormats.Pbgra32);centerImage.Render(visual);centerPng=new System.Windows.Media.Imaging.PngBitmapEncoder();centerPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(centerImage));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"focus-theme-preview.png")))centerPng.Save(output);
  activeTheme.settings.accent="#C8A080";theme.Apply(activeTheme);if(theme.Color("Accent")!=ControlCenterPalette.Parse("#C8A080"))throw new Exception("Custom accent ignored");
  focusField.SetValue(null,oldFocus);theme.Apply(new FocusState());if(theme.Color("Surface")!=originalSurface||theme.Color("Text")!=originalText)throw new Exception("Rime theme restoration failed");
  Console.WriteLine("PASS: live palette mutation after template rendering, configured colors, custom accent, Rime restoration.");
  riceTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var rv=(FrameworkElement)win.Content;rv.Measure(new Size(win.Width,win.RiceHeight+RimeControlCenter.Edge));rv.Arrange(new Rect(0,0,win.Width,win.RiceHeight+RimeControlCenter.Edge));rv.UpdateLayout();
  var ri=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)(win.RiceHeight+RimeControlCenter.Edge),96,96,System.Windows.Media.PixelFormats.Pbgra32);ri.Render(rv);var rp=new System.Windows.Media.Imaging.PngBitmapEncoder();rp.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(ri));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rice-layout-preview.png")))rp.Save(output);
  // The glow outline follows the panel's shoulders, sides and bottom corners, inside the panel (checks\center-glow-*.png).
  {var look=BarAppearance.Settings;foreach(var width in new[]{1,3}){BarAppearance.Update(s=>{s.edgeStyle="glow";s.edgeWidth=width;});typeof(RimeControlCenter).GetMethod("ApplyRoundness",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(win,null);rv.UpdateLayout();
   var glowImage=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)(win.RiceHeight+RimeControlCenter.Edge),96,96,System.Windows.Media.PixelFormats.Pbgra32);glowImage.Render(rv);var glowPng=new System.Windows.Media.Imaging.PngBitmapEncoder();glowPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(glowImage));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"center-glow-"+width+".png")))glowPng.Save(output);
   var glowLayer=(FrameworkElement)typeof(RimeControlCenter).GetField("glow",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win);var only=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)(win.RiceHeight+RimeControlCenter.Edge),96,96,System.Windows.Media.PixelFormats.Pbgra32);only.Render(glowLayer);var pixel=new byte[4];Func<int,int,int> alpha=(x,y)=>{only.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);return pixel[3];};
   int side=(int)RimeControlCenter.Wing+width+2,middle=only.PixelHeight/2;if(alpha(side,middle)==0||alpha(only.PixelWidth-1-side,middle)==0||alpha(only.PixelWidth/2,only.PixelHeight-width-5)==0||alpha(only.PixelWidth/2,middle)!=0||alpha(4,middle)!=0)throw new Exception("Control Center's glow must run along its own edges, inside the panel");}
   BarAppearance.Update(s=>{s.edgeStyle=look.edgeStyle;s.edgeWidth=look.edgeWidth;});typeof(RimeControlCenter).GetMethod("ApplyRoundness",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(win,null);rv.UpdateLayout();Console.WriteLine("PASS: Control Center's glow runs along its sides and bottom, inside the panel.");}
  // Islands and notch panels, part open and open (checks\center-islands-*.png, center-notch-*.png).
  {var kept=BarAppearance.Settings;var slide=(System.Windows.Media.TranslateTransform)typeof(RimeControlCenter).GetField("slide",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win);var round=typeof(RimeControlCenter).GetMethod("ApplyRoundness",BindingFlags.NonPublic|BindingFlags.Instance);
   foreach(var look in new[]{"islands","notch"})foreach(var edge in new[]{"gradient","glow","none"})foreach(var open in new[]{0,30,60,85,95,100}){BarAppearance.Update(s=>{s.barLook=look;s.edgeStyle=edge;s.edgeWidth=3;});slide.Y=-((FrameworkElement)typeof(RimeControlCenter).GetField("surface",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win)).Height*(100-open)/100;round.Invoke(win,null);double tall=win.RiceHeight+win.Inset;rv.Measure(new Size(win.Width,tall));rv.Arrange(new Rect(0,0,win.Width,tall));rv.UpdateLayout();
    var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)tall,96,96,System.Windows.Media.PixelFormats.Pbgra32);image.Render(rv);var shot=new System.Windows.Media.Imaging.PngBitmapEncoder();shot.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"center-"+look+"-"+edge+"-"+open+".png")))shot.Save(output);
    var dot=new byte[4];Func<int,int,int> at=(x,y)=>{image.CopyPixels(new Int32Rect(x,y,1,1),dot,4,0);return dot[3];};int half=image.PixelWidth/2;
    if(look=="islands"&&(at(half,1)!=0||open==100&&at(half,image.PixelHeight-4)==0))throw new Exception("The islands panel must leave a gap under the bar");
    int foot=(int)win.Head;if(look=="notch"&&(at(half,20)!=0||at(half-60,20)!=0||at(half-150,20)!=0||at(60,20)!=0||at(half,foot+2)!=0!=(open!=0&&open!=100)||open==100&&(at(60,image.PixelHeight/2)==0||at(half,image.PixelHeight-4)==0)))throw new Exception("The notch panel must hang from the notch, part from it and leave the bar beside it clear: "+open+"%");}
   {BarAppearance.Update(s=>s.barLook="notch");var update=typeof(RimeControlCenter).GetMethod("UpdateShape",BindingFlags.NonPublic|BindingFlags.Instance);double height=((FrameworkElement)typeof(RimeControlCenter).GetField("surface",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win)).Height;var step=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<1000;i++){slide.Y=-height*(i%100)/100;update.Invoke(win,new object[]{false});}Console.WriteLine("Notch shape step: "+(step.Elapsed.TotalMilliseconds/1000).ToString("0.000")+" ms");if(step.ElapsedMilliseconds>2000)throw new Exception("The notch's shape is too slow to animate");}
   slide.Y=0;BarAppearance.Update(s=>{s.barLook=kept.barLook;s.edgeStyle=kept.edgeStyle;s.edgeWidth=kept.edgeWidth;});round.Invoke(win,null);rv.Measure(new Size(win.Width,win.RiceHeight+RimeControlCenter.Edge));rv.Arrange(new Rect(0,0,win.Width,win.RiceHeight+RimeControlCenter.Edge));rv.UpdateLayout();Console.WriteLine("PASS: Control Center is its own island under Islands and pours out of the notch and parts from it under Notch.");}
  // Layout tab preview (checks\layout-tab.png): must fit its height without clipping the Apply row.
  var layoutTab=(Button)tabs.Children[RimeControlCenter.RiceTab];layoutTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  rv.Measure(new Size(win.Width,win.RiceHeight+RimeControlCenter.Edge));rv.Arrange(new Rect(0,0,win.Width,win.RiceHeight+RimeControlCenter.Edge));rv.UpdateLayout();
  var li=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)(win.RiceHeight+RimeControlCenter.Edge),96,96,System.Windows.Media.PixelFormats.Pbgra32);li.Render(rv);var lp=new System.Windows.Media.Imaging.PngBitmapEncoder();lp.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(li));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"layout-tab.png")))lp.Save(output);
  // Glaze tab preview (checks\glaze-tab.png).
  ((Button)tabs.Children[RimeControlCenter.RiceTab]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));double gh=win.Height;
  rv.Measure(new Size(win.Width,gh));rv.Arrange(new Rect(0,0,win.Width,gh));rv.UpdateLayout();
  var gi=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)gh,96,96,System.Windows.Media.PixelFormats.Pbgra32);gi.Render(rv);var gp=new System.Windows.Media.Imaging.PngBitmapEncoder();gp.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(gi));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"glaze-tab.png")))gp.Save(output);
  menuTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var stamp=DateTime.UtcNow;if(!MixerAudio.Retain(true,null,stamp)||!MixerAudio.Retain(false,stamp.AddSeconds(-30),stamp)||MixerAudio.Retain(false,stamp.AddMinutes(-3),stamp)||MixerAudio.Retain(false,null,stamp))throw new Exception("Mixer activity retention failed");
  var samples=new[]{new MixerApp{Key="spotify",Name="Spotify",Device="test-device",Sessions=new[]{"music-a","music-b"},Volume=68,Active=true},new MixerApp{Key="helium",Name="Helium",Device="test-device",Sessions=new[]{"browser"},Volume=32,Active=true},new MixerApp{Key="discord",Name="Discord",Device="test-device",Sessions=new[]{"call"},Volume=80,Muted=true}};
  var commands=new System.Collections.Generic.List<MixerChange>();var mixer=new VolumeMixer(()=>samples,command=>commands.Add(command));mixer.Resources=win.Resources;mixer.Render(samples);
  var mixerRows=(StackPanel)mixer.Children[1];var music=(Grid)mixerRows.Children[0];var musicSlider=music.Children.OfType<Slider>().Single();musicSlider.Value=60;musicSlider.Value=45;music.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  foreach(var command in mixer.TakeChanges())commands.Add(command);
  if(commands.Count!=1||commands[0].Volume!=45||commands[0].Muted!=true||commands[0].App.Device!="test-device"||commands[0].App.Sessions.Length!=2)throw new Exception("Mixer commands were not coalesced/scoped correctly");
  mixer.Render(samples.Take(1).ToArray());if(mixerRows.Children.Count!=1)throw new Exception("Ended mixer rows not removed");mixer.Render(new MixerApp[0]);if(((TextBlock)mixer.Children[2]).Visibility!=Visibility.Visible)throw new Exception("Mixer empty state missing");
  samples[0].Muted=false;mixer.Render(samples);var mixerFrame=new Border{Width=420,Padding=new Thickness(18),Background=theme.Brush("Surface"),Child=mixer,Resources=win.Resources};System.Windows.Documents.TextElement.SetForeground(mixerFrame,theme.Brush("Text"));System.Windows.Documents.TextElement.SetFontFamily(mixerFrame,win.FontFamily);mixerFrame.Measure(new Size(420,double.PositiveInfinity));mixerFrame.Arrange(new Rect(mixerFrame.DesiredSize));mixerFrame.UpdateLayout();
  var mi=new System.Windows.Media.Imaging.RenderTargetBitmap(420,(int)Math.Ceiling(mixerFrame.ActualHeight),96,96,System.Windows.Media.PixelFormats.Pbgra32);mi.Render(mixerFrame);var mp=new System.Windows.Media.Imaging.PngBitmapEncoder();mp.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(mi));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"volume-mixer.png")))mp.Save(output);
  Console.WriteLine("PASS: mixer activity retention, coalesced volume/mute, exact device/session targeting, removal and empty state. No live audio changes made.");
  // Synthetic audio preview: no endpoint objects or audio writes are used.
  typeof(AudioPage).GetField("updating",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(audioPanel,true);
  var outputPicker=(ComboBox)typeof(AudioPage).GetField("outputs",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(audioPanel);outputPicker.ItemsSource=new[]{new{FriendlyName="Headphones"}};outputPicker.SelectedIndex=0;
  var inputPicker=(ComboBox)typeof(AudioPage).GetField("inputs",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(audioPanel);inputPicker.ItemsSource=new[]{new{FriendlyName="Desk microphone"}};inputPicker.SelectedIndex=0;
  ((Slider)typeof(AudioPage).GetField("volume",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(audioPanel)).Value=68;
  typeof(AudioPage).GetField("updating",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(audioPanel,false);
  audioPanel.Children.OfType<VolumeMixer>().Single().Render(samples);
  ((Button)tabs.Children[RimeControlCenter.AudioTab]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  rv.Measure(new Size(win.Width,win.AudioHeight+RimeControlCenter.Edge));rv.Arrange(new Rect(0,0,win.Width,win.AudioHeight+RimeControlCenter.Edge));rv.UpdateLayout();
  var ai=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)(win.AudioHeight+RimeControlCenter.Edge),96,96,System.Windows.Media.PixelFormats.Pbgra32);ai.Render(rv);var ap=new System.Windows.Media.Imaging.PngBitmapEncoder();ap.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(ai));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"audio-tab.png")))ap.Save(output);
  // Force overflow so this check exercises the scrollbar, even on large monitors.
  var checkPages=(FrameworkElement[])typeof(RimeControlCenter).GetField("pages",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win);
  var checkContents=(FrameworkElement[])typeof(RimeControlCenter).GetField("contents",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(win);

  for(int tab=0;tab<menuContents.Length;tab++){
   ((Button)tabs.Children[tab]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   var viewer=(ScrollViewer)checkPages[tab];var oldHeight=checkContents[tab].Height;checkContents[tab].Height=100;viewer.Height=220;surface.Height=300;win.Height=304;
   rv.Measure(new Size(win.Width,304));rv.Arrange(new Rect(0,0,win.Width,304));rv.UpdateLayout();
   double restingWidth=checkContents[tab].ActualWidth;double restingX=checkContents[tab].TransformToAncestor(surface).Transform(new Point(0,0)).X;
   if(viewer.ScrollableHeight>0)throw new Exception("Non-overflow baseline should not scroll");
   checkContents[tab].Height=1200;
   rv.Measure(new Size(win.Width,304));rv.Arrange(new Rect(0,0,win.Width,304));rv.UpdateLayout();
   var scrollbar=viewer.Template.FindName("PART_VerticalScrollBar",viewer) as System.Windows.Controls.Primitives.ScrollBar;if(scrollbar==null||scrollbar.Visibility!=Visibility.Visible||scrollbar.ActualWidth<1||scrollbar.ActualHeight<1||viewer.ScrollableHeight<=0)throw new Exception("Overflow scrollbar missing in tab "+tab+": "+(scrollbar==null?"null":scrollbar.Visibility+" "+scrollbar.ActualWidth+"x"+scrollbar.ActualHeight)+" scroll="+viewer.ScrollableHeight+" viewport="+viewer.ViewportHeight+" extent="+viewer.ExtentHeight);
   var bounds=scrollbar.TransformToAncestor(surface).TransformBounds(new Rect(scrollbar.RenderSize));double inset=surface.ActualWidth-bounds.Right;
   if(Math.Abs(checkContents[tab].ActualWidth-restingWidth)>.1||Math.Abs(checkContents[tab].TransformToAncestor(surface).Transform(new Point(0,0)).X-restingX)>.1)throw new Exception("Scrollbar appearance shifts tab content");
   if(Math.Abs(scrollbar.ActualWidth-6)>.1)throw new Exception("Tab scrollbar should be six pixels wide: "+scrollbar.ActualWidth+" width="+scrollbar.Width+" min="+scrollbar.MinWidth);
   if(inset<6||inset>10)throw new Exception("Scrollbar clipped or outside right gutter: "+inset);
   for(DependencyObject ancestor=scrollbar;ancestor!=surface;ancestor=System.Windows.Media.VisualTreeHelper.GetParent(ancestor)){
    var element=ancestor as FrameworkElement;if(element!=null&&element.ClipToBounds){var clipped=scrollbar.TransformToAncestor(element).TransformBounds(new Rect(scrollbar.RenderSize));if(clipped.Right>element.ActualWidth+.1||clipped.Left<-.1)throw new Exception("Ancestor clips tab scrollbar");}
   }
   System.Windows.Controls.Primitives.ScrollBar.ScrollToVerticalOffsetCommand.Execute(80.0,viewer);rv.UpdateLayout();if(viewer.VerticalOffset<=0)throw new Exception("Tab scrollbar offset command cannot scroll");
   viewer.ScrollToEnd();rv.UpdateLayout();if(viewer.VerticalOffset<=0)throw new Exception("Tab scrollbar cannot scroll");
   if(tab==RimeControlCenter.RiceTab){var si=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,304,96,96,System.Windows.Media.PixelFormats.Pbgra32);si.Render(rv);var sp=new System.Windows.Media.Imaging.PngBitmapEncoder();sp.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(si));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"scrollbar-preview.png")))sp.Save(output);}
   checkContents[tab].Height=oldHeight;viewer.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;viewer.ScrollToHome();
  }
  Console.WriteLine("PASS: stable content width/position with and without overflow in all configured tabs; thin scrollbars stay inside clips, 8 px from the edge, with working thumb scrolling.");
  Console.WriteLine("PASS: context metadata; source routing; configurable widgets; changes staged; Apply persists; re-enable; exact Spotify title matching.");
 }
}
