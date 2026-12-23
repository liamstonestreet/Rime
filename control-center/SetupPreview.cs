using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

/// <summary>A small drawing of a setup: the top of a screen with its bar style, widgets, corners, outline and colors.</summary>
static class SetupPreview {
 static Color Tone(Setup setup,string role){string hex;Color fallback=ControlCenterTheme.Current.Color(role);
  if(setup.Look.paletteMode=="custom"&&setup.Look.customPalette!=null&&setup.Look.customPalette.TryGetValue(role=="Surface"?"--nord-0":role=="Accent"?"--nord-8":"--nord-6",out hex))return ControlCenterPalette.Parse(hex);
  return setup.Colors.TryGetValue(role,out hex)?ControlCenterPalette.Parse(hex):fallback;}
 public static FrameworkElement Build(Setup setup,double width,double height){
  var look=setup.Look;var surface=Tone(setup,"Surface");var accent=new SolidColorBrush(Tone(setup,"Accent"));var text=new SolidColorBrush(Tone(setup,"Text")){Opacity=.85};
  var root=new Grid{Width=width,Height=height,Clip=new RectangleGeometry(new Rect(0,0,width,height),7,7),IsHitTestVisible=false};root.Background=new LinearGradientBrush(ControlCenterPalette.Mix(surface,accent.Color,.45),ControlCenterPalette.Mix(surface,Colors.Black,.25),60);
  var picture=new Image{Stretch=Stretch.UniformToFill,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};root.Children.Add(picture);LoadPicture(setup,picture);
  double unit=width/300,barHeight=17*unit*look.guiScale/100,round=look.radius/100.0;bool islands=look.barLook=="islands",notch=look.barLook=="notch",floating=islands||notch||look.barStyle=="floating";
  var glass=new SolidColorBrush(surface){Opacity=Math.Max(.35,1-look.transparency/100.0*.8)};Func<double> line=()=>look.edgeStyle=="none"?0:Math.Max(.75,look.edgeWidth*.45*unit);double corner=Math.Min(barHeight/2,6*unit*round);
  double side=floating?Math.Min(10,look.barMarginLeft*.45)*unit:0,right=floating?Math.Min(10,look.barMarginRight*.45)*unit:0,top=floating&&!notch?Math.Min(10,look.barMarginTop*.45)*unit:0;
  var bar=new Grid{Height=barHeight,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(side,top,right,0)};root.Children.Add(bar);
  if(!islands&&!notch)bar.Children.Add(new Border{Background=glass,BorderBrush=accent,BorderThickness=floating?new Thickness(line()):new Thickness(0,0,0,line()),CornerRadius=new CornerRadius(floating?corner:0)});
  var layout=setup.Bar.Layout;Func<IEnumerable<string>,List<string>> shown=null;shown=keys=>keys.SelectMany(k=>layout.groups.ContainsKey(k)?(IEnumerable<string>)shown(layout.groups[k].items):new[]{k}).Where(k=>{bool on;return setup.Bar.Enabled.TryGetValue(k,out on)&&on;}).ToList();
  Func<double,double,Brush,double,FrameworkElement> blob=(w,h,fill,r)=>new Border{Width=w*unit,Height=h*unit,Background=fill,CornerRadius=new CornerRadius(r*unit),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(1.6*unit,0,1.6*unit,0)};
  double shape=look.workspaceShape=="square"?1:3*Math.Min(1,round+.2);
  Func<string,FrameworkElement> widget=key=>{var row=new StackPanel{Orientation=Orientation.Horizontal};
   switch(key){
    case "workspaces":for(int i=0;i<3;i++)row.Children.Add(blob(i==0&&look.workspaceShape=="pill"?11:6,look.workspaceShape=="underline"&&i>0?1.5:6,i==0?(Brush)accent:text,shape));break;
    case "search":row.Children.Add(blob(26,3,text,1.5));break;
    case "clock":row.Children.Add(blob(24,3.4,text,1.7));break;
    case "spotify":case "helium":row.Children.Add(blob(7,7,accent,3.5));row.Children.Add(blob(13,2.6,text,1.3));break;
    case "memory":case "cpu":case "volume":row.Children.Add(blob(5,5,text,1));row.Children.Add(blob(islands||notch?6:11,3,accent,1.5));break;
    case "tasks":for(int i=0;i<3;i++)row.Children.Add(blob(6,6,i==0?(Brush)accent:text,2));break;
    case "quickActions":for(int i=0;i<2;i++)row.Children.Add(blob(5,5,text,2));break;
    default:row.Children.Add(blob(5,5,text,1.8));break;}
   return row;};
  Func<List<string>,bool,FrameworkElement> cluster=(keys,shell)=>{var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};foreach(var key in keys)row.Children.Add(widget(key));
   if(!shell||keys.Count==0)return row;return new Border{Background=glass,BorderBrush=accent,BorderThickness=notch?new Thickness(line(),0,line(),line()):new Thickness(line()),CornerRadius=notch?new CornerRadius(0,0,corner,corner):new CornerRadius(corner),Padding=new Thickness(3*unit,0,3*unit,0),Margin=new Thickness(0,0,islands?3*unit:0,0),Height=barHeight,Child=row};};
  // The rows in order: left, any rows before the center, the center, rows after it, right.
  var before=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(islands||notch?0:4*unit,0,0,0)};var middle=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};var after=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,islands||notch?0:4*unit,0)};
  bool passed=false;foreach(var name in layout.rowOrder){var keys=shown(name=="left"?layout.left:name=="center"?layout.center:name=="right"?layout.right:layout.groups[name].items);
   if(name=="center"){middle.Children.Add(cluster(keys,islands||notch));passed=true;}else{var part=cluster(keys,islands);if(layout.groups.ContainsKey(name)&&keys.Count>0)part.Margin=new Thickness(5*unit,0,5*unit,0);(passed?after:before).Children.Add(part);}}
  // The sides give way to the center, as on the bar.
  var sides=new Grid();sides.ColumnDefinitions.Add(new ColumnDefinition());sides.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(44*unit)});sides.ColumnDefinitions.Add(new ColumnDefinition());before.ClipToBounds=after.ClipToBounds=true;Grid.SetColumn(after,2);
  Action<StackPanel> fit=part=>{var box=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=part.HorizontalAlignment,VerticalAlignment=VerticalAlignment.Center,Child=part};Grid.SetColumn(box,Grid.GetColumn(part));sides.Children.Add(box);};fit(before);fit(after);bar.Children.Add(sides);bar.Children.Add(middle);
  return root;
 }
 static string cachedPath;static BitmapSource cached;
 static void LoadPicture(Setup setup,Image target){
  if(setup.HasWallpaper){try{var data=SetupFile.Preview(setup.Path);if(data!=null){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=480;image.StreamSource=new System.IO.MemoryStream(data);image.EndInit();image.Freeze();target.Source=image;}}catch{}return;}
  // No wallpaper of its own: it goes over the one in use.
  string path;try{path=SetupLibrary.CurrentWallpaper();}catch{return;}if(path==null)return;if(path==cachedPath&&cached!=null){target.Source=cached;return;}
  System.Threading.Tasks.Task.Run(()=>{try{return ScaledDecode.Load(path,480);}catch{return null;}}).ContinueWith(done=>{if(done.Result!=null&&!target.Dispatcher.HasShutdownStarted)target.Dispatcher.BeginInvoke(new Action(()=>{cachedPath=path;cached=done.Result;target.Source=cached;}));});
 }
}
