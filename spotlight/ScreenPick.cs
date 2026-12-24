using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

/// <summary>A picked part of the screen, in real pixels.</summary>
sealed class ScreenArea {public Int32Rect Pixels;public Rect Monitor;public BitmapSource Picture;}

/// <summary>
/// Freezes every monitor's picture and lets you drag over a part of it or point at a pixel. Works in real
/// pixels on monitors with different scaling. Esc or right-click cancels.
/// </summary>
static class ScreenPicker {
 static readonly List<PickWindow> open=new List<PickWindow>();public static bool Active {get{return open.Count>0;}}
 public static void Region(string hint,bool wholeScreen,Action<ScreenArea> done){Start(false,hint,wholeScreen,done,null);}
 public static void Color(Action<System.Windows.Media.Color> done){Start(true,"Click a color to copy it  \u00b7  Arrow keys move one pixel  \u00b7  Esc cancels",false,null,done);}
 static void Start(bool color,string hint,bool whole,Action<ScreenArea> region,Action<System.Windows.Media.Color> picked){
  if(Active)return;ToolToast.Clear();var old=SetThreadDpiAwarenessContext(new IntPtr(-4));
  try{var monitors=new List<RECT>();EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr h,IntPtr dc,ref RECT r,IntPtr data){monitors.Add(r);return true;},IntPtr.Zero);var shots=monitors.Select(Capture).ToArray();POINT mouse;GetCursorPos(out mouse);
   for(int i=0;i<monitors.Count;i++){var window=new PickWindow(monitors[i],shots[i],color,hint,whole);window.Region+=area=>{Close();if(region!=null)region(area);};window.Picked+=value=>{Close();if(picked!=null)picked(value);};window.Cancelled+=Close;open.Add(window);window.Reveal(mouse);}
   var front=open.FirstOrDefault(w=>w.Contains(mouse))??open.FirstOrDefault();if(front!=null){front.Activate();ForegroundWindow.Take(new WindowInteropHelper(front).Handle);front.Focus();}
  }catch(Exception e){Close();ToolToast.Show(Glyph.Warning,"Could not read the screen",e.Message);}finally{SetThreadDpiAwarenessContext(old);}
 }
 public static void Close(){foreach(var window in open.ToArray())window.Close();open.Clear();}
 internal static void Repaint(PickWindow except){foreach(var window in open)if(window!=except)window.Idle();}
 internal static BitmapSource Capture(RECT area){
  int w=area.right-area.left,h=area.bottom-area.top;IntPtr screen=GetDC(IntPtr.Zero),memory=CreateCompatibleDC(screen),bitmap=CreateCompatibleBitmap(screen,w,h),before=SelectObject(memory,bitmap);
  try{if(!BitBlt(memory,0,0,w,h,screen,area.left,area.top,0x40CC0020))throw new InvalidOperationException("Windows did not allow a screen capture.");SelectObject(memory,before);var image=Imaging.CreateBitmapSourceFromHBitmap(bitmap,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());var copy=new FormatConvertedBitmap(image,PixelFormats.Bgr32,null,0);copy.Freeze();return copy;}
  finally{SelectObject(memory,before);DeleteObject(bitmap);DeleteDC(memory);ReleaseDC(IntPtr.Zero,screen);}
 }
 [StructLayout(LayoutKind.Sequential)] internal struct RECT{public int left,top,right,bottom;}
 [StructLayout(LayoutKind.Sequential)] internal struct POINT{public int X,Y;}
 delegate bool MonitorProc(IntPtr h,IntPtr dc,ref RECT r,IntPtr data);
 [DllImport("user32.dll")] internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorProc callback,IntPtr data);
 [DllImport("user32.dll")] internal static extern bool GetCursorPos(out POINT p);
 [DllImport("user32.dll")] internal static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int w,int h);
 [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr o);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
 [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to,int x,int y,int w,int h,IntPtr from,int sx,int sy,int op);
}

sealed class PickWindow:Window {
 readonly ScreenPicker.RECT bounds;readonly BitmapSource shot;readonly PickLayer layer;readonly bool color,whole;double scale=1;bool dragging;ScreenPicker.POINT from;
 public event Action<ScreenArea> Region;public event Action<System.Windows.Media.Color> Picked;public event Action Cancelled;
 internal PickWindow(ScreenPicker.RECT bounds,BitmapSource shot,bool color,string hint,bool whole){
  this.bounds=bounds;this.shot=shot;this.color=color;this.whole=whole;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=true;Background=Brushes.Black;WindowStartupLocation=WindowStartupLocation.Manual;Cursor=Cursors.Cross;FontFamily=RiceFont.Current;Title="Rime picker";Focusable=true;
  var root=new Grid();var image=new Image{Source=shot,Stretch=Stretch.Fill};RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);root.Children.Add(image);layer=new PickLayer(shot,color,hint,FontFamily);root.Children.Add(layer);Content=root;
  MouseMove+=delegate{Track();};MouseLeftButtonDown+=(s,e)=>{if(color)return;from=Here();dragging=true;CaptureMouse();Track();};MouseLeftButtonUp+=delegate{Release();};MouseRightButtonDown+=(s,e)=>{e.Handled=true;if(dragging){dragging=false;ReleaseMouseCapture();Track();}else if(Cancelled!=null)Cancelled();};
  PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;if(Cancelled!=null)Cancelled();return;}if(!color)return;int step=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?10:1,x=e.Key==Key.Left?-step:e.Key==Key.Right?step:0,y=e.Key==Key.Up?-step:e.Key==Key.Down?step:0;if(x!=0||y!=0){e.Handled=true;var old=ScreenPicker.SetThreadDpiAwarenessContext(new IntPtr(-4));ScreenPicker.POINT p;ScreenPicker.GetCursorPos(out p);ScreenPicker.SetCursorPos(p.X+x,p.Y+y);ScreenPicker.SetThreadDpiAwarenessContext(old);Track();}else if(e.Key==Key.Enter){e.Handled=true;Release();}};
 }
 internal bool Contains(ScreenPicker.POINT p){return p.X>=bounds.left&&p.X<bounds.right&&p.Y>=bounds.top&&p.Y<bounds.bottom;}
 internal void Reveal(ScreenPicker.POINT mouse){
  Left=Top=0;Width=Height=100;ShowActivated=false;var handle=new WindowInteropHelper(this).EnsureHandle();SetWindowPos(handle,new IntPtr(-1),bounds.left,bounds.top,bounds.right-bounds.left,bounds.bottom-bounds.top,0x10);Show();SetWindowPos(handle,new IntPtr(-1),bounds.left,bounds.top,bounds.right-bounds.left,bounds.bottom-bounds.top,0x10);
  scale=HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice.M11;layer.Scale=scale;if(Contains(mouse))Track();else Idle();Ui.FadeIn(layer,140);
 }
 internal void Idle(){layer.Set(null,null,false);}
 ScreenPicker.POINT Here(){var old=ScreenPicker.SetThreadDpiAwarenessContext(new IntPtr(-4));ScreenPicker.POINT p;try{ScreenPicker.GetCursorPos(out p);}finally{ScreenPicker.SetThreadDpiAwarenessContext(old);}p.X=Math.Max(0,Math.Min(bounds.right-bounds.left-1,p.X-bounds.left));p.Y=Math.Max(0,Math.Min(bounds.bottom-bounds.top-1,p.Y-bounds.top));return p;}
 Int32Rect Selected(ScreenPicker.POINT p){int x=Math.Min(from.X,p.X),y=Math.Min(from.Y,p.Y);return new Int32Rect(x,y,Math.Abs(p.X-from.X)+1,Math.Abs(p.Y-from.Y)+1);}
 void Track(){ScreenPicker.Repaint(this);var p=Here();layer.Set(p,dragging?Selected(p):(Int32Rect?)null,true);}
 void Release(){
  var p=Here();if(color){if(Picked!=null)Picked(PickLayer.Pixel(shot,p.X,p.Y));return;}if(!dragging)return;dragging=false;ReleaseMouseCapture();var area=Selected(p);
  if(area.Width<6||area.Height<6){if(!whole){Track();return;}area=new Int32Rect(0,0,bounds.right-bounds.left,bounds.bottom-bounds.top);}
  var picture=new CroppedBitmap(shot,area);picture.Freeze();if(Region!=null)Region(new ScreenArea{Picture=picture,Pixels=new Int32Rect(bounds.left+area.X,bounds.top+area.Y,area.Width,area.Height),Monitor=new Rect(bounds.left,bounds.top,bounds.right-bounds.left,bounds.bottom-bounds.top)});
 }
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
}

/// <summary>Draws the dimming, the selection, the color magnifier and the hint above a frozen screen.</summary>
sealed class PickLayer:FrameworkElement {
 readonly BitmapSource shot;readonly bool color;readonly string hint;readonly Typeface face;ScreenPicker.POINT? mouse;Int32Rect? area;bool here;public double Scale=1;
 static readonly Brush dim=Frozen(120,0,0,0),shade=Frozen(215,24,28,36),light=Frozen(255,236,239,244);
 static Brush Frozen(byte a,byte r,byte g,byte b){var brush=new SolidColorBrush(Color.FromArgb(a,r,g,b));brush.Freeze();return brush;}
 internal PickLayer(BitmapSource shot,bool color,string hint,FontFamily font){this.shot=shot;this.color=color;this.hint=hint;face=new Typeface(font,FontStyles.Normal,FontWeights.Medium,FontStretches.Normal);RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.NearestNeighbor);}
 internal void Set(ScreenPicker.POINT? p,Int32Rect? selected,bool active){mouse=p;area=selected;here=active;InvalidateVisual();}
 internal static Color Pixel(BitmapSource image,int x,int y){var data=new byte[4];image.CopyPixels(new Int32Rect(Math.Max(0,Math.Min(image.PixelWidth-1,x)),Math.Max(0,Math.Min(image.PixelHeight-1,y)),1,1),data,4,0);return Color.FromRgb(data[2],data[1],data[0]);}
 FormattedText Words(string text,double size,Brush brush){return new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,brush,Scale);}
 void Pill(DrawingContext dc,string text,Point center,double size){var words=Words(text,size,light);var box=new Rect(center.X-words.Width/2-16,center.Y-words.Height/2-9,words.Width+32,words.Height+18);double r=Math.Min(box.Height/2,box.Height/2*Roundness.Scale);dc.DrawRoundedRectangle(shade,null,box,r,r);dc.DrawText(words,new Point(box.X+16,box.Y+9));}
 protected override void OnRender(DrawingContext dc){
  var full=new Rect(0,0,ActualWidth,ActualHeight);var accent=Paint.Accent;
  if(!color){Geometry cover=new RectangleGeometry(full);Rect hole=Rect.Empty;if(area.HasValue){var a=area.Value;hole=new Rect(a.X/Scale,a.Y/Scale,a.Width/Scale,a.Height/Scale);cover=new CombinedGeometry(GeometryCombineMode.Exclude,cover,new RectangleGeometry(hole));}
   dc.DrawGeometry(dim,null,cover);if(area.HasValue){dc.DrawRectangle(null,new Pen(accent,1.5),hole);double y=hole.Bottom+22;if(y>ActualHeight-16)y=Math.Max(18,hole.Top-22);Pill(dc,area.Value.Width+" \u00d7 "+area.Value.Height,new Point(Math.Max(60,Math.Min(ActualWidth-60,hole.X+hole.Width/2)),y),12);}}
  if(here&&!area.HasValue)Pill(dc,hint,new Point(ActualWidth/2,mouse.HasValue&&mouse.Value.Y/Scale<120?ActualHeight-70:60),13);
  if(!color||!here||!mouse.HasValue)return;
  // An odd grid keeps the chosen pixel in the exact middle of the lens.
  int cells=11,half=cells/2;double cell=12,radius=cells*cell/2;double px=mouse.Value.X/Scale,py=mouse.Value.Y/Scale,cx=px+radius+26,cy=py+radius+26;if(cx+radius>ActualWidth-10)cx=px-radius-26;if(cy+radius+50>ActualHeight)cy=py-radius-60;var lens=new Point(cx,cy);var value=Pixel(shot,mouse.Value.X,mouse.Value.Y);
  dc.DrawEllipse(shade,new Pen(light,1),lens,radius+8,radius+8);dc.PushClip(new EllipseGeometry(lens,radius,radius));for(int y=-half;y<=half;y++)for(int x=-half;x<=half;x++){int sx=mouse.Value.X+x,sy=mouse.Value.Y+y;if(sx<0||sy<0||sx>=shot.PixelWidth||sy>=shot.PixelHeight)continue;var brush=new SolidColorBrush(Pixel(shot,sx,sy));dc.DrawRectangle(brush,null,new Rect(cx+(x-.5)*cell,cy+(y-.5)*cell,cell+.5,cell+.5));}dc.Pop();
  dc.DrawEllipse(null,new Pen(new SolidColorBrush(value),5),lens,radius+2.5,radius+2.5);double bright=(value.R*.299+value.G*.587+value.B*.114)/255;dc.DrawRectangle(null,new Pen(bright>.55?Brushes.Black:Brushes.White,1.5),new Rect(cx-cell/2,cy-cell/2,cell,cell));Pill(dc,ColorText.Hex(value),new Point(cx,cy+radius+26),13);
 }
}

static class ColorText {
 public static string Hex(Color c){return String.Format("#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);}
 public static string Rgb(Color c){return String.Format("rgb({0}, {1}, {2})",c.R,c.G,c.B);}
 public static string Hsl(Color c){var d=System.Drawing.Color.FromArgb(c.R,c.G,c.B);return String.Format(CultureInfo.InvariantCulture,"hsl({0:0}, {1:0}%, {2:0}%)",d.GetHue(),d.GetSaturation()*100,d.GetBrightness()*100);}
}
