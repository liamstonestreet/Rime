using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class RiceSettings {
 public static readonly string[] Left={"notifications","workspaces","direction","search","rules"};
 public static readonly string[] Right={"quickActions","volume","spotify","helium","tray","memory","cpu","vpn","power"};
 public static readonly string[] Keys=Left.Concat(Right).Concat(new[]{"clock","tasks"}).ToArray();
 public static readonly Dictionary<string,string> Labels=new Dictionary<string,string>{{"clock","Clock / Control Center"},{"tasks","Workspace apps"},{"notifications","Notifications"},{"quickActions","Quick actions"},{"workspaces","Workspaces"},{"direction","Tiling direction"},{"search","Search bar"},{"rules","App rules"},{"volume","Volume"},{"spotify","Spotify"},{"helium","Browser media"},{"tray","Tray"},{"memory","Memory"},{"cpu","CPU"},{"vpn","VPN"},{"power","Power"}};
 public Dictionary<string,bool> Enabled=new Dictionary<string,bool>();public List<string> left=new List<string>(Left),right=new List<string>(Right);
 public BarLayoutDocument Layout;
 Dictionary<string,object> extras=new Dictionary<string,object>();
 public RiceSettings(){foreach(var key in Keys)Enabled[key]=true;}
 public static RiceSettings Parse(string text){var result=new RiceSettings();try{var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(text);result.extras=data;foreach(var key in Keys)if(data.ContainsKey(key)&&data[key] is bool)result.Enabled[key]=(bool)data[key];
  object raw;result.Enabled["clock"]=true;if(data.TryGetValue("layout",out raw)){result.Layout=BarLayoutDocument.Parse(raw);result.left=result.Layout.left;result.right=result.Layout.right;} }catch{}return result;}
 public static RiceSettings Load(){try{return Parse(File.ReadAllText(Path.Combine(AppCatalog.Folder,"rice-widgets.json")));}catch{return new RiceSettings();}}
 public string Json(){var data=new Dictionary<string,object>(extras);data.Remove("battery");foreach(var pair in Enabled)data[pair.Key]=pair.Value;if(Layout==null){Layout=new BarLayoutDocument{left=left,right=right};Layout=BarLayoutDocument.Parse(Layout);left=Layout.left;right=Layout.right;}Layout.left=left;Layout.right=right;data["layout"]=Layout;return new JavaScriptSerializer().Serialize(data);}
 public RiceSettings Clone(){return Parse(Json());}
 public void Move(string key,bool toRight,int delta){var source=left.Contains(key)?left:right;int index=source.IndexOf(key);if(index<0)return;var destination=toRight?right:left;if(source!=destination){source.RemoveAt(index);destination.Add(key);}else{int next=Math.Max(0,Math.Min(source.Count-1,index+delta));source.RemoveAt(index);source.Insert(next,key);}}
 public void Save(){var path=Path.Combine(AppCatalog.Folder,"rice-widgets.json");var text=Json();File.WriteAllText(path+".tmp",text);if(File.Exists(path))File.Replace(path+".tmp",path,path+".previous");else File.Move(path+".tmp",path);}
}
static class RiceLayout {
 public static TextBlock Hint(string text){return new TextBlock{Text=text,FontSize=10,Foreground=B("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,9)};}
 public static string Explain(string text){switch(text){
  case "Transparency":return "Higher values reveal more wallpaper behind the panel and bar.";
  case "Surface contrast":return "Separates buttons and fields from their background.";
  case "Frost blur":return "Softens the wallpaper visible through frosted surfaces.";
  case "Frost brightness":return "50% preserves brightness; lower darkens and higher lightens the frost.";
  case "Grain":return "Adds subtle texture to the bar and panels. 0% removes it.";
  case "Corner radius":return "Rounds panel, widget and indicator corners. 0% makes them square.";
  case "Animation speed":return "Changes animation timing. 0% disables motion.";
  case "Edge":return "Chooses the outline style around the bar and Control Center.";
  case "Motion":return "Smooth uses gentle easing; Springy adds a small bounce.";
  case "Fade unfocused windows":return "Dims windows that are not focused. 0% keeps them fully opaque.";
  case "Gap between windows":return "Space between tiled windows, in pixels.";
  case "Gap at screen edges":return "Space between windows and the sides/bottom of the screen frame.";
  case "Gap below the bar":return "Space between the top bar and tiled windows.";
  case "Window borders":return "Shows or hides Windows' thin window outlines.";
  case "Title bars":return "Shows or hides the app's Windows title bar; some apps draw their own.";
  case "Window corners":return "Uses Windows' default, square, small-rounded or rounded window corners.";
  case "Hidden workspaces":return "Cloak keeps windows managed but invisible; Hide uses Windows' normal hiding behavior.";
  default:return "Choose how "+text.ToLowerInvariant()+" behaves. Changes apply immediately.";
 }}
 static StackPanel LockScreenControl(bool heading=true){var panel=new StackPanel{Margin=new Thickness(0,14,0,0)};if(heading)panel.Children.Add(new TextBlock{Text="Lock screen",FontSize=19,FontWeight=FontWeights.Medium});var toggle=Button("","RiceLockScreenSync");Action paint=()=>toggle.Content=BarAppearance.Settings.lockScreenSync?"Sync wallpaper: On":"Sync wallpaper: Off";paint();var settle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};settle.Tick+=delegate{settle.Stop();LockScreenWallpaper.Queue(WallpaperSource.Windows());};toggle.Click+=delegate{BarAppearance.Update(s=>s.lockScreenSync=!s.lockScreenSync);paint();settle.Stop();settle.Start();};panel.Children.Add(toggle);panel.Children.Add(Hint("After a wallpaper change, sets a blurred copy as your Windows lock-screen picture. Your desktop image stays sharp."));var label=new TextBlock{FontSize=12,Margin=new Thickness(0,4,0,4)};var blur=new Slider{Name="RiceLockScreenBlur",Minimum=0,Maximum=100,TickFrequency=5,IsSnapToTickEnabled=true,Value=BarAppearance.Settings.lockScreenBlur};Action show=()=>label.Text="Lock-screen blur  "+(int)blur.Value+"%";show();blur.ValueChanged+=delegate{show();BarAppearance.Update(s=>s.lockScreenBlur=(int)blur.Value);settle.Stop();settle.Start();};panel.Children.Add(label);panel.Children.Add(blur);panel.Children.Add(Hint("0% keeps the picture sharp. Higher values soften details. Changing this also updates the current lock-screen copy."));var status=Hint(LockScreenWallpaper.Status);panel.Children.Add(status);Action update=()=>status.Text=LockScreenWallpaper.Status;panel.Loaded+=delegate{LockScreenWallpaper.Changed+=update;update();};panel.Unloaded+=delegate{LockScreenWallpaper.Changed-=update;settle.Stop();};return panel;}
 public static Grid Pair(FrameworkElement left,FrameworkElement right){
  var rightMargin=right.Margin;left.VerticalAlignment=right.VerticalAlignment=VerticalAlignment.Top;
  var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});row.ColumnDefinitions.Add(new ColumnDefinition());row.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});row.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});row.Children.Add(left);row.Children.Add(right);Grid.SetColumn(right,2);
  row.SizeChanged+=delegate{bool compact=row.ActualWidth<500;row.ColumnDefinitions[1].Width=new GridLength(compact?0:16);row.ColumnDefinitions[2].Width=compact?new GridLength(0):new GridLength(1,GridUnitType.Star);Grid.SetColumn(right,compact?0:2);Grid.SetRow(right,compact?1:0);right.Margin=new Thickness(rightMargin.Left,rightMargin.Top+(compact?8:0),rightMargin.Right,rightMargin.Bottom);};return row;
 }
 public static StackPanel RibbonControl(){var panel=new StackPanel{Margin=new Thickness(0,0,0,12)};var label=new TextBlock{FontSize=12,Margin=new Thickness(0,0,0,4)};var slider=new Slider{Name="AudioRibbonSensitivity",Minimum=25,Maximum=400,TickFrequency=5,IsSnapToTickEnabled=true,Value=BarAppearance.Settings.ribbonSensitivity};Action show=()=>label.Text="Visualizer sensitivity  "+(int)slider.Value+"%";show();slider.ValueChanged+=delegate{show();BarAppearance.Update(s=>s.ribbonSensitivity=(int)slider.Value);};panel.Children.Add(label);panel.Children.Add(slider);panel.Children.Add(new TextBlock{Text="Higher sensitivity makes the visualizer rise and move more with quiet audio.",FontSize=10,Foreground=B("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)});var heightPanel=new StackPanel();var heightLabel=new TextBlock{FontSize=12,Margin=new Thickness(0,0,0,4)};var heightSlider=new Slider{Name="AudioPlayerHeight",Minimum=75,Maximum=175,TickFrequency=5,IsSnapToTickEnabled=true,Value=BarAppearance.Settings.mediaPlayerHeight};Action showHeight=()=>heightLabel.Text="Media player height  "+(int)heightSlider.Value+"%";showHeight();heightSlider.ValueChanged+=delegate{showHeight();BarAppearance.Update(s=>s.mediaPlayerHeight=(int)heightSlider.Value);};heightPanel.Children.Add(heightLabel);heightPanel.Children.Add(heightSlider);heightPanel.Children.Add(new TextBlock{Text="100% is the designed height. Artwork and controls stay aligned.",FontSize=10,Foreground=B("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)});var controls=new StackPanel{Margin=new Thickness(0,0,0,12)};panel.Margin=new Thickness(0);controls.Children.Add(Pair(panel,heightPanel));return controls;}
 internal static bool FontPickerOpen;
 sealed class FontPreviewConverter:System.Windows.Data.IValueConverter {
  public object Convert(object value,Type type,object parameter,System.Globalization.CultureInfo culture){return RiceFont.PreviewFamily(value as string);}
  public object ConvertBack(object value,Type type,object parameter,System.Globalization.CultureInfo culture){return System.Windows.Data.Binding.DoNothing;}
 }
 static Brush B(string role){return ControlCenterTheme.Current.Brush(role);}
 // Bar appearance applies immediately (no Apply step), separately from the staged layout below.
 static StackPanel Appearance(){
  var root=new StackPanel();root.Children.Add(Hint("Visual style for the bar, panels and app themes. Most changes save immediately; color previews and Discord settings have their own Apply buttons. Focus mode keeps its own colors."));
  var barSection=Section(root,"AppearanceBar","Bar & Corners","Bar style and margins, corner radius, outline, screen frame and workspace numbers.");
  var colorsSection=Section(root,"AppearanceColors","Theme colors","Wallpaper palette, custom colors and live preview.");
  var typeSection=Section(root,"AppearanceTypography","Typography & scale","Unified bar size, power-screen scale and shared font.");
  var surfacesSection=Section(root,"AppearanceSurfaces","Glass & texture","Transparency, contrast, blur, brightness and grain.");
  Func<string,StackPanel> barGroup=title=>{var heading=SubHeading(title);if(barSection.Children.Count>0)heading.Margin=new Thickness(0,16,0,6);else heading.Margin=new Thickness(0,0,0,6);barSection.Children.Add(heading);var group=new StackPanel();barSection.Children.Add(group);return group;};
  var barStyleGroup=barGroup("Bar style & margins");var shapeGroup=barGroup("Corners & screen frame");var workspacesGroup=barGroup("Workspace numbers");
  var motionSection=Section(root,"AppearanceMotion","Animation","Timing, easing and separate panel transitions.");
  var panelsSection=Section(root,"AppearancePanels","Panels & indicators","Control Center size and workspace/wallpaper picker styles.");
  var mediaSection=Section(root,"AppearanceMedia","Media player & visualizer","Player style, height and how strongly the visualizer responds to audio.");
  var appsSection=Section(root,"AppearanceApps","App windows & themes","Window styling, optional wallpaper tint and Discord Material sync.");
  var lockSection=Section(root,"AppearanceLockScreen","Lock screen","Wallpaper sync and lock-screen blur.");
  colorsSection.Children.Add(PaletteEditor.Build());var panel=typeSection;
  var scaleLabel=new TextBlock{FontSize=12,Margin=new Thickness(0,0,0,4)};var guiScale=new Slider{Name="RiceGuiScale",Minimum=75,Maximum=125,TickFrequency=5,IsSnapToTickEnabled=true,Value=BarAppearance.Settings.guiScale,SmallChange=5,LargeChange=10};Action showScale=()=>scaleLabel.Text="Zebar GUI scale  "+(int)guiScale.Value+"%";showScale();
  var scaleSettle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};scaleSettle.Tick+=delegate{if(guiScale.IsMouseCaptureWithin)return;scaleSettle.Stop();BarAppearance.Update(s=>s.guiScale=(int)guiScale.Value);};guiScale.ValueChanged+=delegate{showScale();scaleSettle.Stop();scaleSettle.Start();};guiScale.Unloaded+=delegate{if(scaleSettle.IsEnabled){scaleSettle.Stop();BarAppearance.Update(s=>s.guiScale=(int)guiScale.Value);}};
  panel.Children.Add(scaleLabel);panel.Children.Add(guiScale);panel.Children.Add(Hint("75-125%, in 5% steps. Scales the bar, its height and the custom power screen together. Applies when you release the slider; 100% restores the 50px bar. Crowded groups scroll horizontally."));
  panel.Children.Add(new TextBlock{Text="Font",FontSize=12,Margin=new Thickness(0,0,0,4)});
  var font=new ComboBox{Name="RiceFont",IsEditable=true,IsTextSearchEnabled=false,StaysOpenOnEdit=true,MaxDropDownHeight=240,Text=BarAppearance.Settings.fontFamily??"Rubik",Margin=new Thickness(0,0,0,7),ToolTip=RiceFont.Folder+" - Select a font, or type to filter and press Enter."};var setFonts=Suggestions.AttachFilter(font,RiceFont.Names);
  var preview=new FrameworkElementFactory(typeof(TextBlock));preview.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());preview.SetBinding(TextBlock.FontFamilyProperty,new System.Windows.Data.Binding{Converter=new FontPreviewConverter()});preview.SetValue(TextBlock.FontSizeProperty,15.0);preview.SetValue(TextBlock.PaddingProperty,new Thickness(3,2,3,2));font.ItemTemplate=new DataTemplate{VisualTree=preview};
  // The normal audio picker template displays FriendlyName; this one also exposes an editor.
  font.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'><Grid><Border Background='{DynamicResource ThemeRaised}' BorderBrush='{DynamicResource ThemeBorder}' BorderThickness='1' CornerRadius='8'/><ToggleButton Width='32' HorizontalAlignment='Right' Focusable='False' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='Transparent'><Path Data='M0,0 L4,4 L8,0' Stroke='{DynamicResource ThemeMuted}' StrokeThickness='1.5' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate></ToggleButton.Template></ToggleButton><TextBox x:Name='PART_EditableTextBox' Margin='10,6,34,6' Background='Transparent' Foreground='{DynamicResource ThemeText}' CaretBrush='{DynamicResource ThemeText}' BorderThickness='0' VerticalContentAlignment='Center'/><Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'><Border Background='{DynamicResource ThemeRaised}' BorderBrush='{DynamicResource ThemeBorder}' BorderThickness='1' Padding='3' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'><ScrollViewer MaxHeight='240'><ItemsPresenter/></ScrollViewer></Border></Popup></Grid></ControlTemplate>");
  Action applyFont=()=>{var name=font.Text.Trim();if(name.Length==0){font.Text=BarAppearance.Settings.fontFamily??"Rubik";return;}if(name!=BarAppearance.Settings.fontFamily)BarAppearance.Update(s=>s.fontFamily=name);};
  font.DropDownClosed+=delegate{applyFont();};font.LostKeyboardFocus+=delegate{if(!font.IsKeyboardFocusWithin&&!font.IsDropDownOpen)applyFont();};
  font.PreviewKeyDown+=(sender,e)=>{if(e.Key==System.Windows.Input.Key.Enter){applyFont();font.IsDropDownOpen=false;e.Handled=true;}};
  var fontRow=new Grid{Margin=new Thickness(0,0,0,7)};fontRow.ColumnDefinitions.Add(new ColumnDefinition());fontRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  font.Margin=new Thickness(0);fontRow.Children.Add(font);
  var refreshFonts=Button("Refresh","RiceFontRefresh");refreshFonts.Margin=new Thickness(6,0,0,0);refreshFonts.ToolTip="Rescan the Fonts folder";Grid.SetColumn(refreshFonts,1);fontRow.Children.Add(refreshFonts);
  refreshFonts.Click+=delegate{RiceFont.Refresh();setFonts(RiceFont.Names);BarAppearance.Update(s=>s.fontRevision=(s.fontRevision+1)&Int32.MaxValue);};
  font.DropDownOpened+=delegate{FontPickerOpen=true;};font.DropDownClosed+=delegate{FontPickerOpen=false;};font.Unloaded+=delegate{FontPickerOpen=false;};
  panel.Children.Add(fontRow);
  panel.Children.Add(new GoogleFontsView(name=>{setFonts(RiceFont.Names);font.Text=name;BarAppearance.Update(s=>{s.fontFamily=name;s.fontRevision=(s.fontRevision+1)&Int32.MaxValue;});}));
  panel.Children.Add(Hint("Choose a downloaded/local font or type a Windows font family and press Enter. Refresh rescans Rime and local font folders."));
  panel=panelsSection;var dimensions=new Grid{Margin=new Thickness(0,0,0,7)};dimensions.ColumnDefinitions.Add(new ColumnDefinition());dimensions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});dimensions.ColumnDefinitions.Add(new ColumnDefinition());var widthPanel=new StackPanel();var heightPanel=new StackPanel();Grid.SetColumn(heightPanel,2);dimensions.Children.Add(widthPanel);dimensions.Children.Add(heightPanel);panel.Children.Add(dimensions);
  var widthLabel=new TextBlock{Text="Control Center width  "+BarAppearance.Settings.centerWidth+" px",FontSize=12,Margin=new Thickness(0,4,0,4)};widthPanel.Children.Add(widthLabel);
  var centerWidth=new Slider{Name="RiceCenterWidth",Minimum=480,Maximum=1200,TickFrequency=8,IsSnapToTickEnabled=true,Value=BarAppearance.Settings.centerWidth,ToolTip="Width in logical pixels; fits the monitor automatically."};
  centerWidth.ValueChanged+=delegate{int value=(int)Math.Round(centerWidth.Value);widthLabel.Text="Control Center width  "+value+" px";BarAppearance.Update(s=>s.centerWidth=value);};widthPanel.Children.Add(centerWidth);widthPanel.Children.Add(Hint("Panel width in logical pixels. Fits the monitor automatically."));
  var heightLabel=new TextBlock{Text="Max height  "+BarAppearance.Settings.centerMaxHeight+"% of monitor",FontSize=12,Margin=new Thickness(0,4,0,4)};heightPanel.Children.Add(heightLabel);var centerHeight=new Slider{Name="RiceCenterMaxHeight",Minimum=25,Maximum=90,TickFrequency=5,IsSnapToTickEnabled=true,Value=BarAppearance.Settings.centerMaxHeight};centerHeight.ValueChanged+=delegate{int value=(int)centerHeight.Value;heightLabel.Text="Max height  "+value+"% of monitor";BarAppearance.Update(s=>s.centerMaxHeight=value);};heightPanel.Children.Add(centerHeight);heightPanel.Children.Add(Hint("Maximum panel height as a percentage of the monitor it is on."));
  var source=new TextBlock{FontSize=11,Foreground=B("Muted"),Margin=new Thickness(0,8,0,0),TextTrimming=TextTrimming.CharacterEllipsis};
  Action showSource=()=>{var path=BarAppearance.Wallpaper;source.Text=BarAppearance.Settings.wallpaperColors?(path==null?"Reading wallpaper…":"Colors from "+Path.GetFileName(Path.GetDirectoryName(path))+"\\"+Path.GetFileName(path)):"";};
  Func<string,string,Func<AppearanceSettings,bool>,Action<AppearanceSettings>,Button> toggle=(text,name,get,flip)=>{
   var button=Button(text,name);button.Margin=new Thickness(0);
   Action paint=()=>{bool on=get(BarAppearance.Settings);button.Background=B(on?"Selected":"Raised");button.Foreground=B(on?"Text":"Muted");};
   button.Click+=delegate{BarAppearance.Update(flip);paint();showSource();};paint();return button;};
  var frost=toggle("Frosted glass","RiceFrost",s=>s.frost,s=>s.frost=!s.frost);
  var colors=toggle("Match wallpaper colors","RiceWallpaperColors",s=>s.wallpaperColors,s=>s.wallpaperColors=!s.wallpaperColors);
  surfacesSection.Children.Add(frost);colorsSection.Children.Insert(0,colors);
  surfacesSection.Children.Add(Hint("Frosted glass shows a softened wallpaper behind panels. These controls apply to the bar and native panels."));
  var windowsSection=Section(appsSection,"AppearanceSystemWindows","Windows & supported apps","Shared window borders, gaps and optional Windhawk wallpaper tint.");windowsSection.Children.Add(GlazeTab.Build(true));windowsSection.Children.Add(new AppWindowTintControls());
  Section(appsSection,"AppearanceDiscord","Discord","Material theme colors, corners and wallpaper-backed glass.").Children.Add(PaletteEditor.DiscordControls());
  // A row of mutually exclusive options (one highlighted), applied as they are clicked.
  StackPanel pendingChoice=null;
  Action<string,string[],Func<AppearanceSettings,string>,Action<AppearanceSettings,string>> choice=(text,values,get,set)=>{
   bool paired=text=="CC animation"||text=="Notification animation";var cell=new StackPanel();
   if(paired)cell.Children.Add(new TextBlock{Text=ChoiceLabel(text),FontSize=12,Margin=new Thickness(0,0,0,4)});else panel.Children.Add(new TextBlock{Text=ChoiceLabel(text),FontSize=12,Margin=new Thickness(0,0,0,4)});
   var row=new Grid{Margin=new Thickness(0,0,0,7)};if(paired)cell.Children.Add(row);else panel.Children.Add(row);var buttons=new List<Button>();
   Action paint=()=>{foreach(var b in buttons){bool on=(string)b.Tag==get(BarAppearance.Settings);b.Background=B(on?"Selected":"Raised");b.Foreground=B(on?"Text":"Muted");}};
   foreach(var option in values){
    var value=option;var b=Button(Char.ToUpperInvariant(option[0])+option.Substring(1),"Rice"+text.Replace(" ","")+"_"+option);b.Tag=option;b.Margin=new Thickness(buttons.Count==0?0:6,0,0,0);
    row.ColumnDefinitions.Add(new ColumnDefinition());Grid.SetColumn(b,buttons.Count);row.Children.Add(b);buttons.Add(b);
    b.Click+=delegate{BarAppearance.Update(s=>set(s,value));paint();};
   }
   paint();if(paired){cell.Children.Add(Hint(text=="CC animation"?"Fade in place or slide from the bar.":text=="Notification animation"?"Independent motion for the notification panel.":Explain(text)));if(pendingChoice==null){pendingChoice=cell;panel.Children.Add(cell);}else{panel.Children.Remove(pendingChoice);panel.Children.Add(Pair(pendingChoice,cell));pendingChoice=null;}}};
  // The bar's bottom line (and the control center's outline), and how everything moves.
  // Its thickness only matters while there is an outline, so the slider shows with it.
  var outlineWidth=new StackPanel();Action<string> showOutline=style=>outlineWidth.Visibility=style=="none"?Visibility.Collapsed:Visibility.Visible;showOutline(BarAppearance.Settings.edgeStyle);
  panel=shapeGroup;choice("Edge",AppearanceSettings.EdgeStyles,s=>s.edgeStyle,(s,v)=>{s.edgeStyle=v;showOutline(v);});panel.Children.Add(outlineWidth);
  panel=motionSection;choice("Motion",AppearanceSettings.MotionStyles,s=>s.motionStyle,(s,v)=>s.motionStyle=v);
  choice("CC animation",AppearanceSettings.PanelAnimations,s=>s.centerAnimation??"slide",(s,v)=>s.centerAnimation=v);

  choice("Notification animation",AppearanceSettings.PanelAnimations,s=>s.notificationAnimation??"slide",(s,v)=>s.notificationAnimation=v);

  panel=panelsSection;choice("Workspace indicator",AppearanceSettings.IndicatorStyles,s=>s.indicatorStyle,(s,v)=>s.indicatorStyle=v);
  panel.Children.Add(new TextBlock{Text="Classic: all workspaces. Gallery: neighboring cards. Ribbon: rolling number and rail. Zebar: an outline around the bar workspace numbers. Changes apply on the next open.",FontSize=10,Foreground=B("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,-2,0,7)});
  choice("Wallpaper indicator",AppearanceSettings.WallpaperIndicatorStyles,s=>s.wallpaperIndicatorStyle,(s,v)=>s.wallpaperIndicatorStyle=v);
  panel.Children.Add(new TextBlock{Text="Classic: thumbnail strip. Showcase: a large cover carousel. Filmstrip: a compact numbered contact strip. Applies on the next indicator open.",FontSize=10,Foreground=B("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,-2,0,7)});
  panel=workspacesGroup;choice("Workspace shape",AppearanceSettings.WorkspaceShapes,s=>s.workspaceShape,(s,v)=>s.workspaceShape=v);
  panel.Children.Add(Hint("Circle: the original look. Pill: wider, rounded ends. Square: softly rounded corners. Underline: plain numbers with a line under the one on screen."));
  choice("Workspaces shown",AppearanceSettings.WorkspaceShows,s=>s.workspaceShow,(s,v)=>s.workspaceShow=v);
  panel.Children.Add(Hint("Standard: 1-5, plus the one on screen. Occupied: only workspaces with windows, plus the one on screen. All: every workspace, 1-0."));
  Func<string,string,int,int,int,Func<int,string>,Action<AppearanceSettings,int>,StackPanel> stepper=(text,name,min,max,value,unit,set)=>{
   var cell=new StackPanel();var label=new TextBlock{FontSize=12,Margin=new Thickness(0,4,0,4)};cell.Children.Add(label);
   var slider=new Slider{Name=name,Minimum=min,Maximum=max,TickFrequency=name=="RiceWorkspaceSize"||name=="RiceNotchShadowStrength"?5:1,IsSnapToTickEnabled=true,Value=value};cell.Children.Add(slider);
   Action show=()=>label.Text=text+"  "+unit((int)slider.Value);show();
   slider.ValueChanged+=delegate{show();int next=(int)slider.Value;BarAppearance.Update(s=>set(s,next));};return cell;};
  outlineWidth.Children.Add(stepper("Outline thickness","RiceEdgeWidth",1,6,BarAppearance.Settings.edgeWidth,v=>v+" px",(s,v)=>s.edgeWidth=v));outlineWidth.Children.Add(Hint("Applies to the bar, Control Center, notifications and the screen frame, so their lines keep meeting."));
  var workspaceSize=stepper("Size","RiceWorkspaceSize",80,140,BarAppearance.Settings.workspaceSize,v=>v+"%",(s,v)=>s.workspaceSize=v);workspaceSize.Children.Add(Hint("Scales the numbers and their outlines."));
  var workspaceGap=stepper("Spacing","RiceWorkspaceGap",0,12,BarAppearance.Settings.workspaceGap,v=>v+" px",(s,v)=>s.workspaceGap=v);workspaceGap.Children.Add(Hint("Space between workspace numbers."));
  panel.Children.Add(Pair(workspaceSize,workspaceGap));
  // The bar itself. What every style has (margins, frame) stays in place; only what differs slides.
  var margins=new StackPanel();var placement=new StackPanel();var iconShadow=new StackPanel();var barSwap=new SlideSwap();var frameSwap=new SlideSwap();FrameworkElement topMargin=null;Action<AppearanceSettings> showFrameAvailable=null;
  Action<FrameworkElement,bool> available=(part,on)=>{if(part.IsEnabled==on)return;part.IsEnabled=on;double from=part.Opacity,to=on?1:.4;part.BeginAnimation(UIElement.OpacityProperty,null);part.Opacity=to;if(part.IsVisible)part.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(from,to,Motion.Time(220)){FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});};
  Action<AppearanceSettings> showBar=s=>{
   placement.Visibility=s.Islands||s.Notch?Visibility.Collapsed:Visibility.Visible; // the other styles place themselves
   iconShadow.Visibility=s.Notch?Visibility.Visible:Visibility.Collapsed; // only a notch leaves icons on the wallpaper
   available(margins,s.Floating);if(topMargin!=null)available(topMargin,!s.Notch); // an attached bar has no margins, a notch no top one
   if(showFrameAvailable!=null)showFrameAvailable(s);};
  barStyleGroup.Children.Add(LookPicker((s,way)=>barSwap.Swap(way,()=>frameSwap.Swap(way,()=>showBar(s)))));barStyleGroup.Children.Add(margins);barStyleGroup.Children.Add(barSwap);barSwap.Content.Children.Add(placement);barSwap.Content.Children.Add(iconShadow);
  panel=placement;choice("Bar style",AppearanceSettings.BarStyles,s=>s.barStyle,(s,v)=>{s.barStyle=v;showBar(s);});
  panel.Children.Add(Hint("Attached: spans the top of the screen. Floating: rounded corners with space around it; corners follow the corner radius. A floating bar can't have a screen frame. Margins need a floating bar."));
  // The notch style's shadow behind the icons beside the notch (frost-bar.css).
  Func<int,string> px=v=>v+" px";var shadowHeading=SubHeading("Icon shadow");shadowHeading.Margin=new Thickness(0,6,0,2);iconShadow.Children.Add(shadowHeading);
  iconShadow.Children.Add(Hint("The shadow that keeps the icons beside the notch readable on any wallpaper."));
  iconShadow.Children.Add(Pair(stepper("Strength","RiceNotchShadowStrength",0,100,BarAppearance.Settings.notchShadowStrength,v=>v==0?"off":v+"%",(s,v)=>s.notchShadowStrength=v),stepper("Blur","RiceNotchShadowBlur",0,16,BarAppearance.Settings.notchShadowBlur,px,(s,v)=>s.notchShadowBlur=v)));
  iconShadow.Children.Add(Pair(stepper("Drop","RiceNotchShadowDrop",0,10,BarAppearance.Settings.notchShadowDrop,px,(s,v)=>s.notchShadowDrop=v),stepper("Side offset","RiceNotchShadowSide",-10,10,BarAppearance.Settings.notchShadowSide,v=>v==0?"centered":Math.Abs(v)+(v<0?" px left":" px right"),(s,v)=>s.notchShadowSide=v)));
  // Three across, each with small buttons that step one pixel.
  Func<StackPanel,StackPanel> stepped=cell=>{
   var slider=cell.Children.OfType<Slider>().Single();cell.Children.Remove(slider);var row=new Grid();cell.Children.Add(row);
   foreach(var width in new[]{GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})row.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
   Func<string,string,int,Button> step=(text,suffix,by)=>{var b=Button(text,slider.Name+suffix);b.Width=b.Height=24;b.MinHeight=0;b.Padding=new Thickness(0);b.Margin=new Thickness(0);b.VerticalAlignment=VerticalAlignment.Center;b.Click+=delegate{slider.Value=Math.Max(slider.Minimum,Math.Min(slider.Maximum,slider.Value+by));};row.Children.Add(b);return b;};
   step("\u2212","Minus",-1);slider.Margin=new Thickness(8,0,8,0);slider.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(slider,1);row.Children.Add(slider);Grid.SetColumn(step("+","Plus",1),2);return cell;};
  var marginRow=new Grid{Margin=new Thickness(0,0,0,7)};margins.Children.Add(marginRow);
  foreach(var cell in new[]{
   stepper("Left margin","RiceBarMarginLeft",0,32,BarAppearance.Settings.barMarginLeft,v=>v+" px",(s,v)=>s.barMarginLeft=v),
   stepper("Top margin","RiceBarMarginTop",0,32,BarAppearance.Settings.barMarginTop,v=>v+" px",(s,v)=>s.barMarginTop=v),
   stepper("Right margin","RiceBarMarginRight",0,32,BarAppearance.Settings.barMarginRight,v=>v+" px",(s,v)=>s.barMarginRight=v)}){
   if(marginRow.Children.Count>0)marginRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});
   marginRow.ColumnDefinitions.Add(new ColumnDefinition());Grid.SetColumn(stepped(cell),marginRow.ColumnDefinitions.Count-1);marginRow.Children.Add(cell);}
  topMargin=(FrameworkElement)marginRow.Children[1];
  // 0-100% sliders that apply as they move.
  StackPanel pendingSlider=null;
  Action<string,string,int,Action<AppearanceSettings,int>,int> percent=(text,name,value,set,max)=>{
   var cell=new StackPanel();var label=new TextBlock{FontSize=12,Margin=new Thickness(0,4,0,4)};cell.Children.Add(label);
   var slider=new Slider{Minimum=name=="RiceRibbonSensitivity"?25:0,Maximum=max,TickFrequency=5,IsSnapToTickEnabled=true,Value=value,Name=name};
   Action showLabel=()=>label.Text=text+"  "+(int)slider.Value+"%";showLabel();
   slider.ValueChanged+=delegate{showLabel();int next=(int)slider.Value;BarAppearance.Update(s=>set(s,next));};
   cell.Children.Add(slider);cell.Children.Add(Hint(Explain(text)));if(pendingSlider==null){panel.Children.Add(cell);pendingSlider=cell;}else{panel.Children.Remove(pendingSlider);panel.Children.Add(Pair(pendingSlider,cell));pendingSlider=null;}};
  panel=surfacesSection;percent("Transparency","RiceTransparency",BarAppearance.Settings.transparency,(s,v)=>s.transparency=v,100);
  percent("Surface contrast","RiceSurfaceContrast",BarAppearance.Settings.surfaceContrast,(s,v)=>s.surfaceContrast=v,100);

  percent("Frost blur","RiceBlur",BarAppearance.Settings.blur,(s,v)=>s.blur=v,100);
  percent("Frost brightness","RiceBrightness",BarAppearance.Settings.brightness,(s,v)=>s.brightness=v,100);
  percent("Grain","RiceGrain",BarAppearance.Settings.grain,(s,v)=>s.grain=v,100);
  pendingSlider=null;panel=shapeGroup;percent("Corner radius","RiceRadius",BarAppearance.Settings.radius,(s,v)=>s.radius=v,200);
  pendingSlider=null;panel=motionSection;percent("Animation speed","RiceMotion",BarAppearance.Settings.motion,(s,v)=>s.motion=v,200);
  // Screen frame thickness: − and + step one pixel, Off removes the frame (0). Its inner corners follow the
  // corner radius above, and GlazeWM's edge gaps follow the thickness (ScreenFrame).
  panel=shapeGroup;var frameLabel=new TextBlock{FontSize=12,Margin=new Thickness(0,4,0,4)};panel.Children.Add(frameLabel);
  var frameRow=new Grid{Margin=new Thickness(0,0,0,7)};panel.Children.Add(frameRow);
  foreach(var width in new[]{GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto,GridLength.Auto})frameRow.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
  var minus=Button("\u2212","RiceFrameMinus");var plus=Button("+","RiceFramePlus");var off=Button("Off","RiceFrameOff");
  minus.Width=plus.Width=34;minus.Margin=new Thickness(0);plus.Margin=new Thickness(0);off.Margin=new Thickness(6,0,0,0);off.Padding=new Thickness(12,7,12,7);
  var frameSlider=new Slider{Minimum=0,Maximum=24,TickFrequency=1,IsSnapToTickEnabled=true,Value=BarAppearance.Settings.frame,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,10,0),Name="RiceFrame"};
  Grid.SetColumn(frameSlider,1);Grid.SetColumn(plus,2);Grid.SetColumn(off,3);
  frameRow.Children.Add(minus);frameRow.Children.Add(frameSlider);frameRow.Children.Add(plus);frameRow.Children.Add(off);
  bool floating=false;Action showFrame=()=>{int v=(int)frameSlider.Value;frameLabel.Text="Screen frame thickness  "+(floating?"unavailable":v==0?"off":v+" px");off.Background=B(v==0?"Selected":"Raised");off.Foreground=B(v==0?"Text":"Muted");};
  frameSlider.ValueChanged+=delegate{showFrame();int v=(int)frameSlider.Value;BarAppearance.Update(s=>s.frame=v);};
  minus.Click+=delegate{frameSlider.Value=Math.Max(0,frameSlider.Value-1);};
  plus.Click+=delegate{frameSlider.Value=Math.Min(24,frameSlider.Value+1);};
  off.Click+=delegate{frameSlider.Value=0;};
  // A floating bar has no frame: the control is disabled, and the saved thickness returns with the attached bar.
  var frameHint=Hint("");frameHint.Name="RiceFrameHint";frameSwap.Content.Children.Add(frameHint);panel.Children.Add(frameSwap);
  showFrameAvailable=s=>{floating=s.Floating;frameRow.IsEnabled=!floating;frameSlider.Opacity=floating?.4:1;showFrame();int saved=(int)frameSlider.Value;
   frameHint.Text=s.Islands||s.Notch?"Not available with the "+LookName(s.barLook)+" style. To use a screen frame, choose Frost with an attached bar"+(saved>0?"; your "+saved+" px frame will come back.":"."):floating?"Not available with a floating bar. To use a screen frame, set Placement to Attached"+(saved>0?"; your "+saved+" px frame will come back.":"."):"Sets the screen-edge frame thickness. Off removes the frame; tiled-window gaps follow its size. Needs the attached bar.";};
  showBar(BarAppearance.Settings);
  panel=mediaSection;choice("Player style",AppearanceSettings.MediaStyles,s=>s.mediaStyle,(s,v)=>s.mediaStyle=v);
  panel.Children.Add(Hint("Ribbons: soft waves that follow the volume. Spectrum: bars along the bottom, bass to treble. Halo: a round cover with a ring of bars. Spectrum and Halo follow everything your PC plays; the sound is never saved."));
  mediaSection.Children.Add(RibbonControl());lockSection.Children.Add(LockScreenControl(false));
  colorsSection.Children.Add(source);showSource();
  // The wallpaper is read in the background; refresh the caption once it is known.
  var refresh=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};refresh.Tick+=delegate{showSource();};
  source.Loaded+=delegate{refresh.Start();};source.Unloaded+=delegate{refresh.Stop();};
  return root;
 }
 internal static void StyleSearch(TextBox field){
  PaletteEditor.Field(field);
  field.Background=B("Surface");
  field.BorderBrush=B("Accent");
  field.Margin=new Thickness(0,5,0,8);
 }
 internal static Button Button(string text,string name){return new Button{Content=text,Name=name,FontSize=12,Padding=new Thickness(8,7,8,7),BorderThickness=new Thickness(1),BorderBrush=B("Border"),Background=B("Raised"),Margin=new Thickness(0,0,5,0)};}
 static FrameworkElement WallpaperFolderControl(bool heading=true){
  var panel=new StackPanel{Margin=new Thickness(0,12,0,12)};if(heading)panel.Children.Add(new TextBlock{Text="Wallpaper library",FontSize=15});
  var path=new TextBlock{Text=WallpaperSettings.Load().ImageFolder(),FontSize=11,Foreground=B("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,8)};panel.Children.Add(path);
  var row=new WrapPanel();panel.Children.Add(row);
  var choose=Button("Choose folder","WallpaperChooseFolder");var open=Button("Open folder","WallpaperOpenFolder");var presets=Button("Use presets","WallpaperUsePresets");var copy=Button("Copy presets to configured folder","WallpaperCopyPresets");
  foreach(var button in new[]{choose,open,presets,copy}){button.Margin=new Thickness(0,0,5,5);row.Children.Add(button);}
  var status=new TextBlock{FontSize=11,Foreground=B("Muted"),TextWrapping=TextWrapping.Wrap,Visibility=Visibility.Collapsed};panel.Children.Add(status);
  Action<string> report=text=>{status.Text=text;status.Visibility=Visibility.Visible;};
  Action<string> select=folder=>{try{WallpaperSettings.SetFolder(folder);path.Text=WallpaperSettings.Load().ImageFolder();}catch(Exception error){path.Text=error.Message;}};
  choose.Click+=delegate{using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="Choose your wallpaper library. Subfolders become categories.",SelectedPath=WallpaperSettings.Load().ImageFolder()})if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK)select(dialog.SelectedPath);};
  open.Click+=delegate{try{var folder=WallpaperSettings.Load().ImageFolder();Directory.CreateDirectory(folder);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder){UseShellExecute=true});}catch(Exception error){path.Text=error.Message;}};
  presets.Click+=delegate{select(WallpaperPresets.Folder);};
  copy.Click+=async delegate{
   var target=WallpaperSettings.Load().ImageFolder();bool chosen=false;
   if(WallpaperPresets.IsPresets(target)){
    // No folder of their own yet: ask for one, copy into it, then make it the library.
    var pictures=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);var suggested=Path.Combine(pictures,"Wallpapers");
    using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="Your library is still the bundled presets. Choose a folder to copy them into; it becomes your wallpaper library.",SelectedPath=Directory.Exists(suggested)?suggested:pictures,ShowNewFolderButton=true}){
     if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK){report("Copy cancelled. Nothing changed.");return;}
     target=dialog.SelectedPath;chosen=true;
    }
   }
   copy.IsEnabled=false;report("Copying presets...");
   try{
    var result=await System.Threading.Tasks.Task.Run(()=>WallpaperPresets.Copy(WallpaperPresets.Folder,target));
    if(chosen)select(target);
    int copied=result[0],kept=result[1];
    report(copied==0&&kept>0?"All "+kept+" presets were already in your library.":"Copied "+copied+" preset wallpaper"+(copied==1?"":"s")+(kept>0?"; kept "+kept+" that were already there.":".")+(chosen?" This folder is now your library.":""));
   }catch(Exception error){report(error.Message);}finally{copy.IsEnabled=true;}
  };
  panel.Children.Add(Hint("Add JPG, PNG or BMP images here. Subfolders become categories; All includes every category. Folder changes apply the next time you open the wallpaper indicator."));return panel;
 }
 /// <summary>Visual customization lives on its own tab.</summary>
 public static StackPanel BuildAppearance(){var panel=new StackPanel{Margin=new Thickness(0,14,0,0)};var sections=Appearance();SectionOrder.Attach(sections,"appearance");SectionOrder.Attach((StackPanel)sections.Children.OfType<SectionExpander>().Single(s=>s.Name=="AppearanceApps").Content,"appearanceApps");panel.Children.Add(sections);return panel;}
 public static StackPanel BuildConfigure(){
  var panel=new StackPanel{Margin=new Thickness(0,14,0,0)};panel.Children.Add(Hint("Choose what the desktop does. Appearance controls how it looks; these sections control layout, files, app behavior and shortcuts."));
  Section(panel,"ConfigureSetups","Setups","Save your whole bar, switch between setups and share them as files.").Children.Add(SetupsView.Build());
  Section(panel,"ConfigureLayout","Bar widgets & layout","Choose visible widgets, arrange groups and save with Apply layout.").Children.Add(BarLayoutEditor.Build(false));
  var windowBehavior=Section(panel,"ConfigureWindows","Workspace & window behavior","App assignments, taskbar pins and inactive windows.");
  windowBehavior.Children.Add(new WorkspaceAppEditor());
  windowBehavior.Children.Add(GlazeTab.Build(false));
  Section(panel,"ConfigureWallpapers","Wallpaper library","Choose the image folder; its subfolders become picker categories.").Children.Add(WallpaperFolderControl(false));
  var exclusions=Section(panel,"ConfigureApps","Exclusions","Keep apps out of GlazeWM's tiling or management, or out of the wallpaper-tint integration.");
  exclusions.Children.Add(SubHeading("GlazeWM exclusions"));exclusions.Children.Add(GlazeExclusionControls());
  exclusions.Children.Add(SubHeading("App integration exclusions"));exclusions.Children.Add(AppWindowTintControls.BuildExclusions(false));
  panel.Children.Add(BatchAppsView.Build());
  Section(panel,"ConfigureShortcuts","Keyboard shortcuts","Workspace, wallpaper and setup indicator keys, and the notification-center shortcut.").Children.Add(IndicatorKeyControl.Build(false));SectionOrder.Attach(panel,"configure");return panel;
 }
 static TextBlock SubHeading(string text){return new TextBlock{Text=text,FontSize=13,FontWeight=FontWeights.Medium,Foreground=B("Text"),Margin=new Thickness(0,8,0,2)};}
 /// <summary>Two lists of executable names; each saves on Enter or when the field loses focus, if it changed.</summary>
 static FrameworkElement GlazeExclusionControls(){
  var panel=new StackPanel();var current=GlazeExclusions.Load();
  Func<string,string,List<string>,TextBox> field=(name,title,values)=>{
   panel.Children.Add(new TextBlock{Text=title,FontSize=12,Foreground=B("Text"),Margin=new Thickness(0,8,0,0)});
   var box=new TextBox{Name=name,Text=String.Join(", ",values),Padding=new Thickness(9,6,9,6),Margin=new Thickness(0,4,0,0),Background=B("Raised"),Foreground=B("Text")};panel.Children.Add(box);Suggestions.AttachApps(box);return box;};
  var tiling=field("ConfigureGlazeTilingExcluded","Tiling exclusion",current.tiling);
  panel.Children.Add(Hint("Stays on the workspace it opens on, but GlazeWM never tiles or resizes it, and a full-screen window stays full screen. Games already get this automatically."));
  var complete=field("ConfigureGlazeCompleteExcluded","Complete exclusion",current.complete);
  panel.Children.Add(Hint("GlazeWM ignores the app entirely: no tiling, no workspace (it stays on screen when you switch), no focus border. Takes effect for open windows right away; an app you remove from this list is managed again once you reopen it."));
  panel.Children.Add(Hint("Start typing an app's name to pick it from your running and installed apps, or enter executable names separated by commas. Press Enter or leave the field to save."));
  var status=Hint("");panel.Children.Add(status);
  string saved=tiling.Text+"|"+complete.Text;
  Action save=()=>{
   string t=tiling.Text,c=complete.Text;if(t+"|"+c==saved)return;saved=t+"|"+c;status.Text="Saving...";
   System.Threading.Tasks.Task.Run(()=>{try{return GlazeExclusions.Save(t,c);}catch(Exception error){return error.Message;}}).ContinueWith(task=>{
    var now=GlazeExclusions.Load();status.Text=task.Result;
    if(!tiling.IsKeyboardFocused)tiling.Text=String.Join(", ",now.tiling);if(!complete.IsKeyboardFocused)complete.Text=String.Join(", ",now.complete);saved=tiling.Text+"|"+complete.Text;
   },System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
  };
  foreach(var box in new[]{tiling,complete}){box.LostKeyboardFocus+=delegate{save();};box.PreviewKeyDown+=(sender,e)=>{if(e.Key==System.Windows.Input.Key.Enter){save();e.Handled=true;}};}
  return panel;
 }
 public static StackPanel Section(StackPanel root,string name,string title,string description){
  var body=new StackPanel{Name=name+"Content",Margin=new Thickness(0,6,0,8)};
  root.Children.Add(new SectionExpander{Name=name,Header=SectionHeader(title,description),Content=body,Margin=new Thickness(0,2,0,4),HorizontalContentAlignment=HorizontalAlignment.Stretch});return body;
 }
 public static StackPanel SectionHeader(string title,string description){var header=new StackPanel();header.Children.Add(new TextBlock{Text=title,FontSize=15,FontWeight=FontWeights.Medium,Foreground=B("Text")});header.Children.Add(new TextBlock{Text=description,FontSize=10,TextWrapping=TextWrapping.Wrap,Foreground=B("Muted"),Margin=new Thickness(0,3,12,0)});return header;}

 static string LookName(string look){return Char.ToUpperInvariant(look[0])+look.Substring(1);}
 /// <summary>The bar styles as small drawings of a screen's top edge. Colors, glass, corners and layout carry over.</summary>
 /// <param name="changed">Shows a style's own settings; way is 1 for a style further right, -1 for one further left.</param>
 static StackPanel LookPicker(Action<AppearanceSettings,int> changed){
  var root=new StackPanel();root.Children.Add(new TextBlock{Text="Style",FontSize=12,Margin=new Thickness(0,0,0,4)});
  var row=new Grid{Margin=new Thickness(0,0,0,7)};root.Children.Add(row);var cards=new List<Button>();string chosen=BarAppearance.Settings.barLook;System.Windows.Threading.DispatcherTimer settle=null;
  Action paint=()=>{foreach(var card in cards){bool on=(string)card.Tag==chosen;card.Background=B(on?"Selected":"Raised");card.Foreground=B(on?"Text":"Muted");card.BorderBrush=B(on?"Accent":"Border");}};
  foreach(var option in AppearanceSettings.BarLooks){
   var look=option;var card=Button("","RiceBarLook_"+look);card.Tag=look;card.Margin=new Thickness(cards.Count==0?0:8,0,0,0);card.Padding=new Thickness(8,8,8,6);card.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   System.Windows.Automation.AutomationProperties.SetName(card,LookName(look)+" bar style");
   var face=new StackPanel();face.Children.Add(LookPreview(look));face.Children.Add(new TextBlock{Text=LookName(look),FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,0)});card.Content=face;
   row.ColumnDefinitions.Add(new ColumnDefinition());Grid.SetColumn(card,cards.Count);row.Children.Add(card);cards.Add(card);
   card.Click+=delegate{
    var now=BarAppearance.Settings;string before=settle!=null?chosen:now.barLook;chosen=look;paint();if(before==look){return;}
    int way=Array.IndexOf(AppearanceSettings.BarLooks,look)>Array.IndexOf(AppearanceSettings.BarLooks,before)?1:-1;
    changed(new AppearanceSettings{barLook=look,barStyle=now.barStyle},way);
    // The bar slides out first and takes on the style out of sight (src/lib/bar-slide.ts). A quick second pick joins the first.
    Action apply=()=>{settle=null;BarAppearance.Update(s=>s.barLook=chosen);};int ms=(int)Motion.Ms(BarSlideMs);
    if(settle!=null)return;if(!row.IsVisible||ms<=0||!SystemParameters.ClientAreaAnimation){apply();return;}
    MediaBridge.Broadcast("{\"barSlide\":{\"way\":"+way+",\"ms\":"+ms+"}}");
    var timer=settle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms+20)};timer.Tick+=delegate{timer.Stop();apply();};timer.Start();
   };
  }
  paint();root.Children.Add(Hint("Frost: one glass bar. Islands: each group of widgets is its own piece. Notch: the clock and what is playing hang from the top edge and open into Control Center; the rest sits on the wallpaper. Colors, glass, outline, corners and layout carry over."));return root;
 }
 const int BarSlideMs=150;
 static FrameworkElement LookPreview(string look){
  var screen=new Border{Width=120,Height=44,CornerRadius=new CornerRadius(6),Background=B("Surface"),ClipToBounds=true};var top=new Grid{VerticalAlignment=VerticalAlignment.Top,Height=14,Margin=look=="notch"?new Thickness(3,0,3,0):new Thickness(6,6,6,0)};screen.Child=top;
  foreach(var part in new[]{1.0,1.0,1.0})top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(part,GridUnitType.Star)});
  if(look=="frost"){var bar=new Border{Background=B("Track"),BorderBrush=B("Accent"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5)};Grid.SetColumnSpan(bar,3);top.Children.Add(bar);}
  // Each piece: column, width, alignment.
  Action<int,double,HorizontalAlignment,double> piece=(column,width,side,offset)=>{
   bool notch=look=="notch"&&column==1,shell=look=="islands"||notch;
   var b=new Border{Width=shell?width:width-8,Height=shell?14:4,CornerRadius=notch?new CornerRadius(0,0,6,6):new CornerRadius(shell?6:2),HorizontalAlignment=side,VerticalAlignment=notch?VerticalAlignment.Top:VerticalAlignment.Center,Background=shell?B("Track"):B("Muted"),BorderBrush=B("Accent"),BorderThickness=notch?new Thickness(1,0,1,1):new Thickness(shell?1:0)};
   double edge=look=="islands"?0:5;b.Margin=side==HorizontalAlignment.Left?new Thickness(offset+edge,0,0,0):side==HorizontalAlignment.Right?new Thickness(0,0,offset+edge,0):new Thickness(0);
   if(shell)b.Child=new Border{Height=4,Width=Math.Max(4,width-12),CornerRadius=new CornerRadius(2),Background=B("Muted"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   Grid.SetColumn(b,column);top.Children.Add(b);};
  piece(0,13,HorizontalAlignment.Left,0);piece(0,17,HorizontalAlignment.Left,look=="islands"?16:9);piece(1,look=="notch"?38:28,HorizontalAlignment.Center,0);piece(2,17,HorizontalAlignment.Right,look=="islands"?16:9);piece(2,13,HorizontalAlignment.Right,0);
  return screen;
 }
 static string ChoiceLabel(string text){switch(text){case "Edge":return "Panel outline";case "Motion":return "Animation easing";case "CC animation":return "Control Center transition";case "Notification animation":return "Notifications transition";case "Workspace indicator":return "Workspace switcher style";case "Wallpaper indicator":return "Wallpaper picker style";case "Workspace shape":return "Number style";case "Bar style":return "Placement";default:return text;}}


 /// <summary>The Layout tab: which bar widgets show, and where.</summary>
 public static StackPanel BuildLayout(){return BarLayoutEditor.Build();}
}
