using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

/// <summary>Palette brushes for the tool windows. They follow wallpaper colors like the rest of Spotlight.</summary>
static class Paint {
 public static readonly SolidColorBrush Bright=SpotlightTheme.Role("--nord-6","#ECEFF4"),Text=SpotlightTheme.Role("--nord-4","#D8DEE9"),Muted=SpotlightTheme.Role("--muted-2","#96A7BA"),
  Accent=SpotlightTheme.Role("--nord-8","#88C0D0"),AccentSoft=SpotlightTheme.Role("--nord-8","#3088C0D0"),AccentHover=SpotlightTheme.Role("--nord-8","#D988C0D0"),OnAccent=SpotlightTheme.Role("--nord-0","#2E3440"),
  Raised=SpotlightTheme.Role("--nord-4","#14D8DEE9"),RaisedHover=SpotlightTheme.Role("--nord-4","#26D8DEE9"),Line=SpotlightTheme.Role("--edge","#507F9BA8"),Track=SpotlightTheme.Role("--nord-3","#4C566A"),
  Base=SpotlightTheme.Role("--nord-0","#2E3440"),Danger=SpotlightTheme.Role("--nord-11","#BF616A"),Good=SpotlightTheme.Role("--nord-14","#A3BE8C");
 /// <summary>Creates the brushes before the theme starts, so the first tool opens in the right colors.</summary>
 public static void Warm(){}
}

static class Glyph {
 public static readonly FontFamily Font=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
 public const string Close="\uE8BB",Video="\uE714",Download="\uE896",Text="\uE8D2",Color="\uE790",Clipboard="\uE77F",Port="\uE968",Timer="\uE916",Bell="\uEA8F",Note="\uE70B",Kill="\uEA39",Bin="\uE74D",Record="\uE7C8",Code="\uED14",Mic="\uE720",
  Compress="\uE73F",Folder="\uE8B7",File="\uE7C3",Image="\uE91B",Check="\uE73E",Warning="\uE7BA",Link="\uE71B",Stop="\uE71A",Music="\uE8D6",Copy="\uE8C8",Down="\uE70D",Up="\uE70E",Globe="\uE774";
}

/// <summary>The controls shared by every tool: one button, chip, switch, field and progress style.</summary>
static class Ui {
 static ResourceDictionary styles;
 public static ResourceDictionary Styles {get{if(styles!=null)return styles;
  styles=(ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style x:Key='Button' TargetType='Button'>
  <Setter Property='Foreground' Value='{DynamicResource TBright}'/><Setter Property='Background' Value='{DynamicResource TRaised}'/><Setter Property='Padding' Value='14,8'/><Setter Property='FontSize' Value='13'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='box' CornerRadius='9' Background='{TemplateBinding Background}' BorderThickness='1' BorderBrush='Transparent' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
   <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Background' Value='{DynamicResource TRaisedHover}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource TAccent}'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='box' Property='Opacity' Value='.75'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Primary' TargetType='Button'>
  <Setter Property='Foreground' Value='{DynamicResource TOnAccent}'/><Setter Property='Padding' Value='20,8'/><Setter Property='FontSize' Value='13'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='box' CornerRadius='9' Background='{DynamicResource TAccent}' BorderThickness='1' BorderBrush='Transparent' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
   <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Background' Value='{DynamicResource TAccentHover}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource TBright}'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='box' Property='Opacity' Value='.8'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Quiet' TargetType='Button'>
  <Setter Property='Foreground' Value='{DynamicResource TMuted}'/><Setter Property='Padding' Value='8,5'/><Setter Property='FontSize' Value='12'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='box' CornerRadius='7' Background='Transparent' BorderThickness='1' BorderBrush='Transparent' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
   <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Background' Value='{DynamicResource TRaisedHover}'/><Setter Property='Foreground' Value='{DynamicResource TBright}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource TAccent}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Chip' TargetType='RadioButton'>
  <Setter Property='Foreground' Value='{DynamicResource TText}'/><Setter Property='FontSize' Value='13'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Margin' Value='0,0,6,6'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'><Border x:Name='box' CornerRadius='9' Background='{DynamicResource TRaised}' BorderThickness='1' BorderBrush='Transparent' Padding='13,7'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
   <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Background' Value='{DynamicResource TRaisedHover}'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='box' Property='Background' Value='{DynamicResource TAccentSoft}'/><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource TAccent}'/><Setter Property='Foreground' Value='{DynamicResource TBright}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource TBright}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Switch' TargetType='CheckBox'>
  <Setter Property='Foreground' Value='{DynamicResource TText}'/><Setter Property='FontSize' Value='13'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><Grid Background='Transparent'><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions><ContentPresenter VerticalAlignment='Center'/>
   <Border x:Name='track' Grid.Column='1' Width='36' Height='20' CornerRadius='10' Background='{DynamicResource TTrack}' BorderThickness='1' BorderBrush='Transparent' VerticalAlignment='Center' Margin='12,0,0,0'><Border x:Name='knob' Width='12' Height='12' CornerRadius='6' Background='{DynamicResource TText}' HorizontalAlignment='Left' Margin='3,0,3,0'/></Border></Grid>
   <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='track' Property='Background' Value='{DynamicResource TAccent}'/><Setter TargetName='knob' Property='HorizontalAlignment' Value='Right'/><Setter TargetName='knob' Property='Background' Value='{DynamicResource TOnAccent}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='track' Property='BorderBrush' Value='{DynamicResource TBright}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Field' TargetType='TextBox'>
  <Setter Property='Foreground' Value='{DynamicResource TBright}'/><Setter Property='CaretBrush' Value='{DynamicResource TAccent}'/><Setter Property='SelectionBrush' Value='{DynamicResource TAccent}'/><Setter Property='FontSize' Value='13'/><Setter Property='VerticalContentAlignment' Value='Center'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border x:Name='box' CornerRadius='9' Background='{DynamicResource TRaised}' BorderThickness='1' BorderBrush='{DynamicResource TLine}' Padding='11,8'><Grid><TextBlock x:Name='hint' Text='{TemplateBinding Tag}' Foreground='{DynamicResource TMuted}' Visibility='Collapsed' IsHitTestVisible='False' TextTrimming='CharacterEllipsis' Margin='2,0,0,0'/><ScrollViewer x:Name='PART_ContentHost'/></Grid></Border>
   <ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='hint' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource TAccent}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
</ResourceDictionary>");
  styles["TBright"]=Paint.Bright;styles["TText"]=Paint.Text;styles["TMuted"]=Paint.Muted;styles["TAccent"]=Paint.Accent;styles["TAccentSoft"]=Paint.AccentSoft;styles["TAccentHover"]=Paint.AccentHover;styles["TOnAccent"]=Paint.OnAccent;
  styles["TRaised"]=Paint.Raised;styles["TRaisedHover"]=Paint.RaisedHover;styles["TLine"]=Paint.Line;styles["TTrack"]=Paint.Track;return styles;
 }}
 public static TextBlock Text(string text,double size,Brush brush,bool strong=false){return new TextBlock{Text=text,FontSize=size,Foreground=brush??Paint.Text,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};}
 public static TextBlock Icon(string glyph,double size,Brush brush){return new TextBlock{Text=glyph,FontFamily=Glyph.Font,FontSize=size,Foreground=brush??Paint.Accent,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};}
 public static Button Button(string label,string style,Action click){var button=new Button{Content=label,Style=(Style)Styles[style]};System.Windows.Automation.AutomationProperties.SetName(button,label);button.Click+=delegate{click();};return button;}
 public static Button IconButton(string glyph,string name,Action click){var button=Button(name,"Quiet",click);var icon=new TextBlock{Text=glyph,FontFamily=Glyph.Font,FontSize=11};button.Content=icon;button.ToolTip=name;button.Padding=new Thickness(8);return button;}
 public static WrapPanel Chips(string name,string[] labels,int selected,Action<int> changed){
  var panel=new WrapPanel();System.Windows.Automation.AutomationProperties.SetName(panel,name);KeyboardNavigation.SetDirectionalNavigation(panel,KeyboardNavigationMode.Contained);KeyboardNavigation.SetTabNavigation(panel,KeyboardNavigationMode.Once);string group=Guid.NewGuid().ToString("N");
  for(int i=0;i<labels.Length;i++){int index=i;var chip=new RadioButton{Content=labels[i],GroupName=group,IsChecked=i==selected,Style=(Style)Styles["Chip"]};chip.Checked+=delegate{if(changed!=null)changed(index);};chip.GotKeyboardFocus+=(s,e)=>{if(Keyboard.IsKeyDown(Key.Left)||Keyboard.IsKeyDown(Key.Right)||Keyboard.IsKeyDown(Key.Up)||Keyboard.IsKeyDown(Key.Down))chip.IsChecked=true;};panel.Children.Add(chip);}
  return panel;
 }
 public static CheckBox Switch(string title,string detail,bool value,Action<bool> changed){
  var words=new StackPanel();words.Children.Add(Text(title,13,Paint.Text));if(detail!=null){var small=Text(detail,11,Paint.Muted);small.Margin=new Thickness(0,1,0,0);words.Children.Add(small);}
  var box=new CheckBox{Content=words,IsChecked=value,Style=(Style)Styles["Switch"],Margin=new Thickness(0,6,0,6),HorizontalAlignment=HorizontalAlignment.Stretch};System.Windows.Automation.AutomationProperties.SetName(box,title);
  box.Checked+=delegate{changed(true);};box.Unchecked+=delegate{changed(false);};return box;
 }
 public static TextBox Field(string hint,string value){var box=new TextBox{Tag=hint,Text=value??"",Style=(Style)Styles["Field"]};System.Windows.Automation.AutomationProperties.SetName(box,hint);return box;}
 public static StackPanel Section(string title,params UIElement[] children){var panel=new StackPanel{Margin=new Thickness(0,0,0,10)};var label=Text(title,11,Paint.Muted);label.Margin=new Thickness(0,0,0,7);panel.Children.Add(label);foreach(var child in children)panel.Children.Add(child);return panel;}
 public static StackPanel Row(double gap,params FrameworkElement[] children){var row=new StackPanel{Orientation=Orientation.Horizontal};for(int i=0;i<children.Length;i++){if(i>0)children[i].Margin=new Thickness(gap,children[i].Margin.Top,children[i].Margin.Right,children[i].Margin.Bottom);row.Children.Add(children[i]);}return row;}
 /// <summary>A footer: words on the left, buttons on the right.</summary>
 public static Grid Footer(FrameworkElement left,params FrameworkElement[] buttons){var grid=new Grid{Margin=new Thickness(0,14,0,0)};grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});if(left!=null){left.VerticalAlignment=VerticalAlignment.Center;left.Margin=new Thickness(0,0,12,0);grid.Children.Add(left);}var row=Row(8,buttons);Grid.SetColumn(row,1);grid.Children.Add(row);return grid;}
 public static void FadeIn(UIElement element,double ms=160){if(!SystemParameters.ClientAreaAnimation||Motion.Speed<=0){element.BeginAnimation(UIElement.OpacityProperty,null);element.Opacity=1;return;}element.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,Motion.Time(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});}
 public static string Size(double bytes){if(bytes<=0)return "";if(bytes<1e6)return Math.Max(1,Math.Round(bytes/1e3))+" KB";if(bytes<1e9)return (bytes/1e6).ToString(bytes<1e7?"0.0":"0")+" MB";return (bytes/1e9).ToString("0.00")+" GB";}
 public static string Clock(double seconds){if(Double.IsNaN(seconds)||seconds<0)seconds=0;var t=TimeSpan.FromSeconds(Math.Floor(seconds));return t.TotalHours>=1?String.Format("{0}:{1:00}:{2:00}",(int)t.TotalHours,t.Minutes,t.Seconds):String.Format("{0}:{1:00}",t.Minutes,t.Seconds);}
 public static void Open(string path){try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});}catch(Exception e){ToolToast.Show(Glyph.Warning,"Could not open it",e.Message);}}
 public static void Reveal(string path){try{System.Diagnostics.Process.Start("explorer.exe","/select,\""+path+"\"");}catch(Exception e){ToolToast.Show(Glyph.Warning,"Could not open the folder",e.Message);}}
 public static bool CopyFile(string path){try{var files=new System.Collections.Specialized.StringCollection();files.Add(path);Clipboard.SetFileDropList(files);return true;}catch{return false;}}
 public static bool CopyText(string text){for(int i=0;i<4;i++)try{Clipboard.SetDataObject(text,true);return true;}catch(COMException){System.Threading.Thread.Sleep(25);}return false;}
}

/// <summary>A slim progress line that glides between values, or sweeps while the amount is unknown.</summary>
sealed class ProgressLine:FrameworkElement {
 public static readonly DependencyProperty ShownProperty=DependencyProperty.Register("Shown",typeof(double),typeof(ProgressLine),new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
 public static readonly DependencyProperty SweepProperty=DependencyProperty.Register("Sweep",typeof(double),typeof(ProgressLine),new FrameworkPropertyMetadata(-1.0,FrameworkPropertyMetadataOptions.AffectsRender));
 bool unknown;double target;
 public ProgressLine(){Height=6;Loaded+=delegate{if(unknown)Start();};Unloaded+=delegate{BeginAnimation(SweepProperty,null);};}
 public double Value {get{return target;}}
 public void Set(double value){unknown=false;BeginAnimation(SweepProperty,null);target=Math.Max(0,Math.Min(1,value));if(Motion.Speed<=0){BeginAnimation(ShownProperty,null);SetValue(ShownProperty,target);}else BeginAnimation(ShownProperty,new DoubleAnimation(target,TimeSpan.FromMilliseconds(260)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});}
 public void Unknown(){if(unknown)return;unknown=true;Start();}
 void Start(){BeginAnimation(SweepProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(1300)){RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});}
 protected override void OnRender(DrawingContext dc){double r=ActualHeight/2;dc.DrawRoundedRectangle(Paint.Raised,null,new Rect(0,0,ActualWidth,ActualHeight),r,r);
  double sweep=(double)GetValue(SweepProperty);if(unknown&&sweep>=0){double w=ActualWidth*.28,x=(ActualWidth+w)*sweep-w;dc.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),r,r));dc.DrawRoundedRectangle(Paint.Accent,null,new Rect(x,0,w,ActualHeight),r,r);dc.Pop();return;}
  double width=ActualWidth*(double)GetValue(ShownProperty);if(width>0.5)dc.DrawRoundedRectangle(Paint.Accent,null,new Rect(0,0,Math.Max(ActualHeight,width),ActualHeight),r,r);
 }
}

/// <summary>Frosted, rounded, borderless window used by every tool.</summary>
class GlassWindow:Window {
 readonly Grid host=new Grid();protected readonly Border Panel;Brush previous;bool leaving;public IntPtr Handle {get{return new WindowInteropHelper(this).Handle;}}
 readonly bool passive;
 public GlassWindow(bool passive){
  this.passive=passive;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;Background=Brushes.Transparent;Topmost=true;ShowInTaskbar=false;ShowActivated=!passive;SizeToContent=SizeToContent.Height;
  FontFamily=RiceFont.Current;FontSize=13;Foreground=Paint.Text;Resources.MergedDictionaries.Add(Ui.Styles);Resources["ThemeTrack"]=Paint.Track;ScrollChrome.Install(Resources);RiceFont.SmoothText(this);
  Panel=new Border{CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),BorderBrush=Paint.Line,Background=SpotlightTheme.Brush("#20273038")};host.Children.Add(Panel);Content=host;
  SizeChanged+=delegate{Frost();};LocationChanged+=delegate{Frost();};Action began=()=>{if(IsVisible)Frost();},frame=()=>{if(IsVisible)Tint();};ThemeTransition.Began+=began;ThemeTransition.Frame+=frame;Closed+=delegate{ThemeTransition.Began-=began;ThemeTransition.Frame-=frame;};
  SourceInitialized+=delegate{
   var source=HwndSource.FromHwnd(Handle);source.CompositionTarget.BackgroundColor=Colors.Transparent;var margins=new MARGINS{left=-1,right=-1,top=-1,bottom=-1};DwmExtendFrameIntoClientArea(Handle,ref margins);
   int none=unchecked((int)0xFFFFFFFE);DwmSetWindowAttribute(Handle,34,ref none,4);long style=GetWindowLongPtr(Handle,-20).ToInt64()|0x80;if(passive)style|=0x08000000;SetWindowLongPtr(Handle,-20,new IntPtr(style));
   if(passive)source.AddHook(delegate(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){if(msg==0x21){handled=true;return new IntPtr(3);}return IntPtr.Zero;});
   double scale=Math.Min(1,Roundness.Scale);int corner=scale<=0?1:scale<.75?3:2;DwmSetWindowAttribute(Handle,33,ref corner,4);Tint();
  };
 }
 void Tint(){if(Handle==IntPtr.Zero)return;var c=Paint.Base.Color;var accent=new ACCENT{state=4,color=unchecked((int)(0xAA000000u|((uint)c.B<<16)|((uint)c.G<<8)|c.R))};IntPtr memory=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ACCENT)));try{Marshal.StructureToPtr(accent,memory,false);var data=new COMPOSITION{attribute=19,data=memory,size=Marshal.SizeOf(typeof(ACCENT))};SetWindowCompositionAttribute(Handle,ref data);}finally{Marshal.FreeHGlobal(memory);}}
 void Frost(){if(!IsVisible)return;var frost=Handle==IntPtr.Zero?null:FrostFile.Behind(Handle);previous=ThemeTransition.Crossfade(previous,frost);
  // Tools hold small text and controls, so their tint never gets as clear as the bar's.
  var tint=new SolidColorBrush(Paint.Base.Color){Opacity=Math.Max(.62,FrostFile.TintOpacity())};host.Background=frost==null?(Brush)new SolidColorBrush(Color.FromArgb(90,Paint.Base.Color.R,Paint.Base.Color.G,Paint.Base.Color.B)):FrostFile.Under(previous,tint);}
 public void Present(){
  Roundness.Apply(this,Math.Min(1,Roundness.Scale));bool animate=SystemParameters.ClientAreaAnimation&&Motion.Speed>0;if(animate)Opacity=0;Show();Frost();
  if(animate){BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,Motion.Time(150)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});var slide=new TranslateTransform(0,passive?10:6);Panel.RenderTransform=slide;slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,Motion.Time(200)){EasingFunction=Motion.Arrive()});}
  if(!passive){Activate();ForegroundWindow.Take(Handle);}
 }
 public void Dismiss(){if(leaving)return;leaving=true;if(!SystemParameters.ClientAreaAnimation||Motion.Speed<=0||!IsVisible){Close();return;}var fade=new DoubleAnimation(0,Motion.Time(120));fade.Completed+=delegate{Close();};BeginAnimation(OpacityProperty,fade);}
 public bool Leaving {get{return leaving;}}
 /// <summary>Keeps the window out of recordings and screenshots.</summary>
 public void HideFromCapture(){SetWindowDisplayAffinity(Handle,0x11);}
 [StructLayout(LayoutKind.Sequential)] struct MARGINS{public int left,right,top,bottom;}
 [StructLayout(LayoutKind.Sequential)] struct ACCENT{public int state,flags,color,animation;}
 [StructLayout(LayoutKind.Sequential)] struct COMPOSITION{public int attribute;public IntPtr data;public int size;}
 [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref MARGINS margins);
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
 [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(IntPtr h,ref COMPOSITION data);
 [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint value);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
}

/// <summary>A tool with a title, a close button and a body that changes between steps. Drag the title to move it; Esc closes it.</summary>
class ToolWindow:GlassWindow {
 protected readonly ContentControl Body=new ContentControl{Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Stretch};readonly TextBlock title;public Action Primary;
 public ToolWindow(string glyph,string name,double width):base(false){
  Title="Rime "+name;Width=width;var stack=new StackPanel{Margin=new Thickness(18,14,18,18)};Panel.Child=stack;
  var header=new Grid{Background=Brushes.Transparent,Margin=new Thickness(0,0,-6,14)};header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var icon=Ui.Icon(glyph,15,Paint.Accent);icon.Margin=new Thickness(0,0,10,0);header.Children.Add(icon);title=Ui.Text(name,14,Paint.Bright,true);Grid.SetColumn(title,1);header.Children.Add(title);var close=Ui.IconButton(Glyph.Close,"Close",()=>Leave());close.IsTabStop=false;Grid.SetColumn(close,2);header.Children.Add(close);
  header.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)try{DragMove();}catch(InvalidOperationException){}};stack.Children.Add(header);stack.Children.Add(Body);
  PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;Leave();}else if(e.Key==Key.Enter&&Primary!=null&&!(Keyboard.FocusedElement is Button)){e.Handled=true;Primary();}};
 }
 protected virtual void Leave(){Dismiss();}
 public void Step(UIElement content){Body.Content=content;Roundness.Apply(this,Math.Min(1,Roundness.Scale));if(IsVisible)Ui.FadeIn(content);}
 public void OpenCentered(){
  var area=ToolScreens.Active().WorkingArea;var helper=new WindowInteropHelper(this);helper.EnsureHandle();double scale=HwndSource.FromHwnd(Handle).CompositionTarget.TransformToDevice.M11;Width=Math.Min(Width,area.Width/scale-24);
  Left=(area.Left+area.Width/2.0)/scale-Width/2;Top=(area.Top+area.Height*.17)/scale;Present();
 }
 /// <summary>Keeps a window that grew from running off the bottom of the screen.</summary>
 protected override void OnRenderSizeChanged(SizeChangedInfo info){base.OnRenderSizeChanged(info);if(Handle==IntPtr.Zero||!IsVisible)return;var area=System.Windows.Forms.Screen.FromHandle(Handle).WorkingArea;double scale=HwndSource.FromHwnd(Handle).CompositionTarget.TransformToDevice.M11,bottom=area.Bottom/scale-12;if(Top+ActualHeight>bottom)Top=Math.Max(area.Top/scale+12,bottom-ActualHeight);}
}

static class ToolScreens {
 /// <summary>The monitor being used: the one under the mouse.</summary>
 public static System.Windows.Forms.Screen Active(){return System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);}
}

static class ForegroundWindow {
 /// <summary>Gives a tool window the keyboard. Windows only allows this from the program in front, so it joins that program's input for a moment.</summary>
 public static void Take(IntPtr window){
  var front=GetForegroundWindow();if(front==window||window==IntPtr.Zero)return;uint ignored,other=GetWindowThreadProcessId(front,out ignored),mine=GetCurrentThreadId();bool joined=other!=0&&other!=mine&&AttachThreadInput(mine,other,true);
  try{BringWindowToTop(window);SetForegroundWindow(window);}finally{if(joined)AttachThreadInput(mine,other,false);}
 }
 public static IntPtr Current {get{return GetForegroundWindow();}}
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
 [DllImport("user32.dll")] static extern bool AttachThreadInput(uint from,uint to,bool attach);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
}

sealed class ToastAction {public string Label;public Action Run;public ToastAction(string label,Action run){Label=label;Run=run;}}

/// <summary>A small confirmation above the bottom edge. It never takes the keyboard, waits while the mouse is on it, and several stack.</summary>
sealed class ToolToast:GlassWindow {
 static readonly List<ToolToast> open=new List<ToolToast>();bool stays;readonly DispatcherTimer timer=new DispatcherTimer();readonly System.Windows.Forms.Screen screen=ToolScreens.Active();
 internal static bool Silent; // Checks and previews build toasts without showing them.
 public static ToolToast Show(string glyph,string title,string detail,params ToastAction[] actions){return Show(glyph,title,detail,null,4.5,actions);}
 public static ToolToast Show(string glyph,string title,string detail,UIElement picture,double seconds,params ToastAction[] actions){
  if(Silent)return null;var toast=new ToolToast(glyph,title,detail,picture,actions);toast.stays=seconds<=0;open.Add(toast);toast.Place(false);toast.Present();
  if(seconds>0){toast.timer.Interval=TimeSpan.FromSeconds(actions.Length>0?seconds+2.5:seconds);toast.timer.Tick+=delegate{toast.timer.Stop();toast.Dismiss();};toast.timer.Start();toast.MouseEnter+=delegate{toast.timer.Stop();};toast.MouseLeave+=delegate{toast.timer.Start();};}
  return toast;
 }
 internal ToolToast(string glyph,string title,string detail,UIElement picture,ToastAction[] actions):base(true){
  SizeToContent=SizeToContent.WidthAndHeight;MaxWidth=560;Title="Rime message";var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(16,12,12,12)};Panel.Child=row;
  var lead=picture as FrameworkElement??Ui.Icon(glyph,17,Paint.Accent);lead.Margin=new Thickness(0,0,13,0);row.Children.Add(lead);
  var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,MaxWidth=300,Margin=new Thickness(0,0,10,0)};var head=Ui.Text(title,13,Paint.Bright,true);head.TextTrimming=TextTrimming.CharacterEllipsis;head.MaxHeight=36;words.Children.Add(head);
  if(!String.IsNullOrEmpty(detail)){var small=Ui.Text(detail,11.5,Paint.Muted);small.Margin=new Thickness(0,2,0,0);small.TextTrimming=TextTrimming.CharacterEllipsis;small.MaxHeight=34;words.Children.Add(small);}row.Children.Add(words);
  foreach(var item in actions){var action=item;var button=Ui.Button(action.Label,"Button",()=>{Dismiss();action.Run();});button.Padding=new Thickness(11,6,11,6);button.FontSize=12;button.Margin=new Thickness(6,0,0,0);button.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(button);}
  if(actions.Length==0)row.Margin=new Thickness(16,12,8,12);
  System.Windows.Automation.AutomationProperties.SetLiveSetting(this,System.Windows.Automation.AutomationLiveSetting.Polite);Closed+=delegate{timer.Stop();open.Remove(this);foreach(var toast in open)toast.Place(true);};SizeChanged+=delegate{Place(false);};
 }
 void Place(bool glide){
  new WindowInteropHelper(this).EnsureHandle();double scale=HwndSource.FromHwnd(Handle).CompositionTarget.TransformToDevice.M11;var area=screen.WorkingArea;double bottom=area.Bottom/scale-36;foreach(var other in open){if(other==this)break;if(other.screen.DeviceName==screen.DeviceName)bottom-=other.ActualHeight+8;}
  double width=ActualWidth,height=ActualHeight;if(width<1){((FrameworkElement)Content).Measure(new Size(MaxWidth,Double.PositiveInfinity));width=((FrameworkElement)Content).DesiredSize.Width;height=((FrameworkElement)Content).DesiredSize.Height;}
  Left=(area.Left+area.Width/2.0)/scale-width/2;Top=bottom-height;
 }
 /// <summary>Closes passing messages before a screenshot. An alarm waits for its answer.</summary>
 public static void Clear(){foreach(var toast in open.Where(t=>!t.stays).ToArray())toast.Close();}
}
