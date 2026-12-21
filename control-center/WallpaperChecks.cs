using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class WallpaperChecks {
 static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 static BitmapSource Landscape(int index){
  var colors=new[]{"#475F7C","#A57E77","#647F7D","#877E9A","#526B8E","#8F9982","#A28D70","#607E8B"};var visual=new DrawingVisual();using(var drawing=visual.RenderOpen()){
   var sky=(Color)ColorConverter.ConvertFromString(colors[index%colors.Length]);drawing.DrawRectangle(new LinearGradientBrush(sky,Color.FromRgb(30,40,60),90),null,new Rect(0,0,640,360));drawing.DrawEllipse(new SolidColorBrush(Color.FromArgb(170,235,225,200)),null,new Point(450-index%3*60,85),29,29);
   for(int layer=0;layer<3;layer++){var shape=new StreamGeometry();using(var path=shape.Open()){path.BeginFigure(new Point(0,360),true,true);path.LineTo(new Point(0,210+layer*22),true,false);for(int x=0;x<=800;x+=80)path.LineTo(new Point(x,170+layer*40+(x/80%2==0?index*3:-36)),true,false);path.LineTo(new Point(640,360),true,false);}drawing.DrawGeometry(new SolidColorBrush(Color.FromRgb((byte)(35-layer*5),(byte)(57-layer*7),(byte)(78-layer*8))),null,shape);}
  }var bitmap=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();return bitmap;
 }
 static void Set(object target,string name,object value){target.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(target,value);}
 static void Wait(int ms){var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);}
 // Up/Down between categories: direction, wrapping, interruption, settling, and mid-scroll pictures (checks\wallpaper-scroll-*.png).
 static void CategoryScrolls(Window owner,List<string> files,Action<string,Image,int> load){
  var previous=BarAppearance.Settings.wallpaperIndicatorStyle;var state=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wallpaper-scroll-state-"+Guid.NewGuid().ToString("N")+".json");bool animated=SystemParameters.ClientAreaAnimation&&Motion.Ms(320)>0;
  try{foreach(var style in AppearanceSettings.WallpaperIndicatorStyles){
   BarAppearance.Update(s=>s.wallpaperIndicatorStyle=style);var picker=new WallpaperPicker{LoadThumbnail=load,PrepareWallpaper=path=>{},BrowserStatePath=state};
   var groups=new List<WallpaperCategory>{new WallpaperCategory{Key="a",Name="First",Images=files.Take(9).ToList()},new WallpaperCategory{Key="b",Name="Second",Images=files.Skip(20).Take(9).ToList()},new WallpaperCategory{Key="c",Name="Third",Images=files.Skip(43).Take(9).ToList()}};
   Set(picker,"categories",groups);Set(picker,"browserState",new WallpaperBrowserState());Set(picker,"holding",true);
   typeof(WallpaperPicker).GetMethod("Fill",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(picker,new object[]{groups[0].Images,groups[0].Images[4],style});Set(picker,"open",true);
   var frame=(FrameworkElement)picker.Content;System.Windows.Documents.TextElement.SetFontFamily(frame,owner.FontFamily);System.Windows.Documents.TextElement.SetForeground(frame,ControlCenterTheme.Current.Brush("Text"));
   Action<string> shoot=name=>{frame.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));frame.Arrange(new Rect(frame.DesiredSize));frame.UpdateLayout();if(name==null)return;var image=new RenderTargetBitmap((int)Math.Ceiling(frame.ActualWidth),(int)Math.Ceiling(frame.ActualHeight),96,96,PixelFormats.Pbgra32);image.Render(frame);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wallpaper-scroll-"+style+"-"+name+".png")))png.Save(file);};
   Action settled=()=>{Wait((int)Motion.Ms(320)+250);Check(!picker.CategoryScrolling&&picker.IncomingOffset==0&&picker.OutgoingOffset==0,"Category scroll must settle and drop its picture: "+style);};
   shoot(null);if(!animated){picker.ChangeCategory(1);Check(!picker.CategoryScrolling,"Animation off must switch categories at once");picker.Close();continue;}
   picker.ChangeCategory(1);Wait(90);shoot("down");Check(picker.CategoryScrolling&&picker.IncomingOffset>0&&picker.OutgoingOffset<0&&picker.CategoryName=="Second","Down must bring the next category up from below: "+style);
   picker.ChangeCategory(1);Check(picker.CategoryScrolling&&picker.CategoryTail>0&&picker.CategoryName=="Third","A press mid-scroll must carry on scrolling: "+style);Wait(60);shoot("interrupted");for(int press=0;press<12;press++){picker.ChangeCategory(press<8?1:-1);Wait(15);}Check(picker.CategoryTail<=300&&picker.CategoryName=="First","Rapid presses must keep the outgoing picture bounded: "+style);settled();picker.ChangeCategory(-1);settled();
   picker.ChangeCategory(1);Wait(90);Check(picker.CategoryName=="First"&&picker.IncomingOffset>0,"Down past the last category must keep scrolling down: "+style);settled();
   picker.ChangeCategory(-1);Wait(90);shoot("up");Check(picker.CategoryName=="Third"&&picker.IncomingOffset<0&&picker.OutgoingOffset>0,"Up must bring the previous category down from above: "+style);settled();shoot("settled");
   picker.ChooseCategory(0);Wait(60);Check(picker.IncomingOffset<0,"Clicking an earlier category must scroll up: "+style);
   picker.Cancel();picker.Close();Check(!picker.CategoryScrolling,"Closing must drop the outgoing picture");
  }}finally{BarAppearance.Update(s=>s.wallpaperIndicatorStyle=previous);File.Delete(state);File.Delete(state+".bak");}
  Console.WriteLine("PASS: wallpaper categories scroll with the arrow pressed, keep direction when wrapping, continue when interrupted, and settle clean in all three styles.");
 }
 internal static void Run(Window owner){
  var samples=Enumerable.Range(0,8).Select(Landscape).ToArray();var files=Enumerable.Range(0,80).Select(i=>Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Wallpaper "+i.ToString("00")+".png")).ToList();int requests=0;
  Action<string,Image,int> load=(path,image,width)=>{requests++;int number=int.Parse(Path.GetFileNameWithoutExtension(path).Split(' ').Last());image.Source=samples[number%samples.Length];};
  foreach(var style in new[]{"showcase","filmstrip"}){
   requests=0;var view=new WallpaperVariants(style,files,load);view.Select(3,false);Check(requests<12,"New wallpaper styles must not decode the whole library");Check(view.VisibleIndices.Length==(style=="showcase"?3:7),"Unexpected wallpaper preview count");
   for(int i=0;i<40;i++){view.Select(i,true);Check(view.RetainedCards<=(style=="showcase"?9:13),"Rapid browsing must keep the card pool bounded");}view.Settle();Check(view.SelectedIndex==39&&view.RetainedCards<=(style=="showcase"?5:9),"Wallpaper animations must settle at the newest selection");view.Select(0,false);Check(view.VisibleIndices.Contains(79),"Carousel neighbors must wrap at the library ends");
   int beforeRelease=requests;view.ReleaseImages();view.Select(0,false);Check(requests>beforeRelease,"Released hidden previews must reload when reopened on the same selection");
   foreach(int count in new[]{0,1,2}){var small=new WallpaperVariants(style,files.Take(count).ToList(),load);small.Select(0,false);small.Settle();Check(small.RetainedCards<=count,"Small wallpaper libraries must not create duplicate cards");}
  }
  foreach(var style in AppearanceSettings.WallpaperIndicatorStyles){
   var picker=new WallpaperPicker{LoadThumbnail=load};int applied=0,prepared=0;string chosen=null;picker.PrepareWallpaper=path=>{prepared++;};picker.ApplyWallpaper=path=>{applied++;chosen=path;return Task.FromResult(0);};var fill=typeof(WallpaperPicker).GetMethod("Fill",BindingFlags.NonPublic|BindingFlags.Instance);
   Action<string> open=current=>{Set(picker,"holding",true);fill.Invoke(picker,new object[]{files,current,style});Set(picker,"open",true);};
   open(files[3]);picker.Release();Check(applied==0,"Opening and releasing without browsing must not apply wallpaper");
   open(files[3]);picker.Step(files,files[3],1);picker.Release();Check(applied==1&&chosen==files[4]&&prepared>0,"Release must apply exactly the selected wallpaper");
   open(files[3]);picker.Step(files,files[3],1);picker.Cancel();picker.Release();Check(applied==1,"Escape/cancel must never apply wallpaper");
   open(files[3]);picker.Step(files,files[3],1);picker.Step(files,files[3],-1);picker.Release();Check(applied==1,"Returning to the original wallpaper must not reapply it");
   open(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"not-in-library.jpg"));picker.Release();Check(applied==1,"Unknown current wallpaper must not accidentally apply the first image on release");
   open(files[3]);var frame=(FrameworkElement)picker.Content;System.Windows.Documents.TextElement.SetFontFamily(frame,owner.FontFamily);System.Windows.Documents.TextElement.SetForeground(frame,ControlCenterTheme.Current.Brush("Text"));frame.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));frame.Arrange(new Rect(frame.DesiredSize));frame.UpdateLayout();var image=new RenderTargetBitmap((int)Math.Ceiling(frame.DesiredSize.Width*2),(int)Math.Ceiling(frame.DesiredSize.Height*2),192,192,PixelFormats.Pbgra32);image.Render(frame);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wallpaper-"+style+".png")))png.Save(file);
   var fit=(Viewbox)typeof(WallpaperPicker).GetField("fit",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(picker);
   Check(picker.UseLayoutRounding&&picker.SnapsToDevicePixels&&TextOptions.GetTextFormattingMode(picker)==TextFormattingMode.Ideal&&TextOptions.GetTextRenderingMode(picker)==TextRenderingMode.Grayscale,"Wallpaper labels must retain font metrics with grayscale rendering and pixel-aligned layout");
   foreach(string field in new[]{"name","count","navigationHint","categoryScroll"}){
    var label=(FrameworkElement)typeof(WallpaperPicker).GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(picker);
    for(DependencyObject ancestor=label;ancestor!=null;ancestor=VisualTreeHelper.GetParent(ancestor)){var visual=ancestor as UIElement;Check(!(ancestor is Viewbox)&&(visual==null||visual.Effect==null),"Wallpaper text must not be scaled or rasterized through an ancestor effect: "+field);}
   }
   picker.FitPreview(480,220);frame.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));frame.Arrange(new Rect(frame.DesiredSize));frame.UpdateLayout();picker.FitPreview(480,220);frame.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));frame.Arrange(new Rect(frame.DesiredSize));frame.UpdateLayout();
   Check(fit.DesiredSize.Width<=480&&fit.DesiredSize.Height<=220,"Wallpaper previews must scale down for smaller/scaled monitors");
   var nativeCount=(TextBlock)typeof(WallpaperPicker).GetField("count",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(picker);Point origin=nativeCount.TranslatePoint(new Point(),frame),unit=nativeCount.TranslatePoint(new Point(1,1),frame);Check(Math.Abs(unit.X-origin.X-1)<.01&&Math.Abs(unit.Y-origin.Y-1)<.01&&nativeCount.FontSize==13,"Narrow-screen fitting must preserve native-size label glyphs");
   var narrow=new RenderTargetBitmap((int)Math.Ceiling(frame.ActualWidth*1.25),(int)Math.Ceiling(frame.ActualHeight*1.25),120,120,PixelFormats.Pbgra32);narrow.Render(frame);var narrowPng=new PngBitmapEncoder();narrowPng.Frames.Add(BitmapFrame.Create(narrow));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wallpaper-native-text-"+style+".png")))narrowPng.Save(file);
   picker.Cancel();picker.Close();
  }
  CategoryScrolls(owner,files,load);
  Console.WriteLine("PASS: Classic/Showcase/Filmstrip browsing and release/cancel behavior, unknown-current safety, carousel wraparound, small libraries, bounded thumbnail pools, rapid-change settling and fit-to-monitor scaling. Native-size, effect-free labels at narrow widths and fractional-DPI rendering verified. Synthetic previews only; no wallpaper changed.");
 }
}
