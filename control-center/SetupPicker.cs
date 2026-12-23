using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

/// <summary>Hold a key (Right Alt unless changed) to flip through setups; letting go switches to the chosen one.</summary>
static class SetupSwitcher {
 static HoldKey hold;static IDisposable keys;static SetupPicker picker;
 public static void Start(){
  if(hold!=null)return;hold=new HoldKey(0){AltGrDelay=220};
  hold.Held=()=>{if(picker==null)picker=new SetupPicker();picker.Open();};hold.Step=delta=>{if(picker!=null)picker.Step(delta);};hold.Released=()=>{if(picker!=null)picker.Release();};hold.Cancelled=()=>{if(picker!=null)picker.FadeOut();};
  hold.Start();keys=IndicatorKeys.Watch(ApplyHoldKey);SetupLibrary.Changed+=Warm;Warm();
 }
 /// <summary>Draws the cards while nothing is happening, so opening only has to show them.</summary>
 static void Warm(){
  Application.Current.Dispatcher.BeginInvoke(new Action(()=>{if(hold==null||picker!=null&&picker.IsOpen)return;try{if(picker==null)picker=new SetupPicker();picker.Warm();}catch(Exception e){WallpaperSwitcher.Log("setup switcher warm-up: "+e.Message);}}),DispatcherPriority.ApplicationIdle);
 }
 public static void ApplyHoldKey(IndicatorKeySettings settings){if(hold!=null)hold.Rebind(IndicatorKeys.Code(settings.setup));}
 public static void Stop(){SetupLibrary.Changed-=Warm;if(keys!=null){keys.Dispose();keys=null;}if(hold!=null){hold.Dispose();hold=null;}if(picker!=null){try{picker.Close();}catch{}picker=null;}}
}

sealed class SetupPicker:Window {
 const double CardWidth=330,CardHeight=150,Gap=18,ViewWidth=3*CardWidth-60;
 readonly StackPanel strip=new StackPanel{Orientation=Orientation.Horizontal};readonly TranslateTransform scroll=new TranslateTransform();
 readonly TextBlock name=new TextBlock{FontSize=18,FontWeight=FontWeights.Medium,TextTrimming=TextTrimming.CharacterEllipsis},count=new TextBlock{FontSize=13,VerticalAlignment=VerticalAlignment.Center},hint=new TextBlock{FontSize=10,Margin=new Thickness(4,12,0,0),TextWrapping=TextWrapping.Wrap};
 readonly Border frame;readonly List<Border> cards=new List<Border>();readonly List<UIElement> marks=new List<UIElement>();string drawn;readonly StackPanel body=new StackPanel{Width=ViewWidth};
 List<Setup> setups=new List<Setup>();Setup current;int index;bool open,stepped;int fade;System.Drawing.Rectangle area;
 internal Func<Setup,System.Threading.Tasks.Task> Use=SetupLibrary.Apply;
 internal Setup Selected {get{return index>=0&&index<setups.Count?setups[index]:null;}}
 internal bool IsOpen {get{return open;}}
 internal UIElement Body {get{return body;}}
 static Brush B(string role){return ControlCenterTheme.Current.Brush(role);}
 public SetupPicker(){
  Title="Rime Setups";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;ShowInTaskbar=false;ShowActivated=false;Focusable=false;IsHitTestVisible=false;SizeToContent=SizeToContent.WidthAndHeight;Opacity=0;
  UseLayoutRounding=true;SnapsToDevicePixels=true;RiceFont.SmoothText(this);FontFamily=RiceFont.Current;Foreground=B("Text");ControlCenterTheme.Current.Install(Resources);count.Foreground=hint.Foreground=B("Muted");
  var header=new DockPanel{Margin=new Thickness(4,0,4,14)};DockPanel.SetDock(count,Dock.Right);header.Children.Add(count);header.Children.Add(name);
  var view=new Canvas{Width=ViewWidth,Height=CardHeight+8,ClipToBounds=true};strip.RenderTransform=scroll;Canvas.SetTop(strip,4);view.Children.Add(strip);body.Children.Add(header);body.Children.Add(view);body.Children.Add(hint);
  frame=new Border{Margin=new Thickness(18),CornerRadius=new CornerRadius(20),BorderBrush=B("Edge"),BorderThickness=new Thickness(1.5),Child=new Border{Child=body,Padding=new Thickness(20,16,20,18),CornerRadius=new CornerRadius(19),Background=B("Panel")}};
  var shadow=new Border{Margin=frame.Margin,CornerRadius=frame.CornerRadius,BorderBrush=Brushes.Black,BorderThickness=frame.BorderThickness,IsHitTestVisible=false,Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=24,ShadowDepth=3,Opacity=.4,Color=Colors.Black}};
  var layers=new Grid();layers.Children.Add(shadow);layers.Children.Add(frame);Content=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=layers};
  SourceInitialized+=delegate{var h=new WindowInteropHelper(this).Handle;SetWindowLongPtr(h,-20,new IntPtr(GetWindowLongPtr(h,-20).ToInt64()|0x08000000L|0x80L|0x20L));}; // never activates, takes no clicks
  SizeChanged+=delegate{Center();};DpiChanged+=delegate{Dispatcher.BeginInvoke(new Action(Center),DispatcherPriority.Background);};
 }
 internal void Load(List<Setup> all,Setup inUse){
  setups=all;current=inUse;stepped=false;index=Math.Max(0,all.IndexOf(inUse));
  // The cards stay from one opening to the next, unless something they show has changed.
  string signature=ControlCenterTheme.Current.Revision+"|"+BarAppearance.Settings.radius+"|"+SetupLibrary.CurrentWallpaper()+"|"+String.Join("|",all.Select(s=>s.Path+s.Name+s.Key+s.HasWallpaper));bool redraw=signature!=drawn;drawn=signature;if(redraw){strip.Children.Clear();cards.Clear();marks.Clear();}
  for(int i=0;redraw&&i<all.Count;i++){
   var face=new Grid{Clip=new RectangleGeometry(new Rect(0,0,CardWidth-6,CardHeight-6),11,11)};face.Children.Add(SetupPreview.Build(all[i],CardWidth-6,CardHeight-6));
   var label=new StackPanel{Orientation=Orientation.Horizontal};label.Children.Add(new TextBlock{Text=all[i].Name,FontSize=12,FontWeight=FontWeights.Medium,MaxWidth=200,TextTrimming=TextTrimming.CharacterEllipsis});var mark=new TextBlock{Text="IN USE",FontSize=9,Foreground=B("Accent"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};marks.Add(mark);label.Children.Add(mark);
   face.Children.Add(new Border{CornerRadius=new CornerRadius(7),Background=B("Surface"),Padding=new Thickness(9,3,9,4),Margin=new Thickness(9),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Child=label});
   var card=new Border{Width=CardWidth,Height=CardHeight,Margin=new Thickness(0,0,i<all.Count-1?Gap:0,0),CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(3),Child=face,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform(.88,.88)};strip.Children.Add(card);cards.Add(card);
  }
  for(int i=0;i<marks.Count;i++)marks[i].Visibility=all[i]==inUse?Visibility.Visible:Visibility.Collapsed;
  hint.Text=all.Count==0?"Save or import one in Control Center > Configure > Setups.":"\u2190 / \u2192 or [ / ] to choose   \u00b7   Release to switch   \u00b7   Esc to cancel"+(inUse==null?"   \u00b7   Your bar as it is now is kept as \u201c"+SetupLibrary.UnsavedName+"\u201d":"");Select(false);
 }
 void Select(bool animate){
  int ms=animate&&SystemParameters.ClientAreaAnimation?(int)Motion.Ms(260):0;Glide(scroll,TranslateTransform.XProperty,ViewWidth/2-(index*(CardWidth+Gap)+CardWidth/2),ms);
  for(int i=0;i<cards.Count;i++){bool on=i==index;var scale=(ScaleTransform)cards[i].RenderTransform;Glide(scale,ScaleTransform.ScaleXProperty,on?1:.88,ms);Glide(scale,ScaleTransform.ScaleYProperty,on?1:.88,ms);Glide(cards[i],OpacityProperty,on?1:.5,ms);cards[i].BorderBrush=B(on?"Accent":"SoftEdge");}
  name.Text=Selected==null?"No setups yet":Selected.Name;count.Text=setups.Count==0?"":"Setups \u00b7 "+(index+1)+" / "+setups.Count;
 }
 static void Glide(IAnimatable target,DependencyProperty property,double to,int ms){target.BeginAnimation(property,ms==0?null:new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms)){EasingFunction=Motion.Arrive()});if(ms==0)((DependencyObject)target).SetValue(property,to);}

 /// <summary>Lays the window out invisibly; like the wallpaper picker, it then stays up at zero opacity.</summary>
 public void Warm(){if(open)return;var all=SetupLibrary.All();Load(all,SetupLibrary.InUse(all));if(!IsVisible)Show();}
 public void Open(){
  ControlCenterTheme.Current.Apply(FocusMode.State);var all=SetupLibrary.All();Load(all,SetupLibrary.InUse(all));open=true;++fade;Roundness.Apply(this,BarAppearance.Settings.radius/100.0);
  POINT cursor;GetCursorPos(out cursor);area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cursor.x,cursor.y)).WorkingArea;if(!IsVisible)Show();
  // Land on the monitor first so WPF adopts its DPI; the window then resizes, and Center follows.
  SetWindowPos(new WindowInteropHelper(this).Handle,new IntPtr(-1),area.X,area.Y,0,0,0x0001|0x0010);Center();Dispatcher.BeginInvoke(new Action(Center),DispatcherPriority.Background);
  BeginAnimation(OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?Motion.Ms(110):0)));
 }
 public void Step(int delta){if(!open||setups.Count==0)return;if(!stepped&&current==null)index=delta>0?0:setups.Count-1;else index=((index+delta)%setups.Count+setups.Count)%setups.Count;stepped=true;Select(true);}
 public async void Release(){if(!open)return;var chosen=stepped?Selected:null;FadeOut();if(chosen==null||chosen==current)return;try{await Use(chosen);}catch(Exception e){WallpaperSwitcher.Log("setup "+chosen.Name+": "+e.Message);}}
 public void FadeOut(){if(!open)return;open=false;int version=++fade;var animation=new DoubleAnimation(0,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?Motion.Ms(180):0));animation.Completed+=delegate{if(version!=fade)return;frame.Background=null;};BeginAnimation(OpacityProperty,animation);}
 void Center(){
  if(!IsVisible||area.Width==0)return;var dpi=VisualTreeHelper.GetDpi(this);MaxWidth=Math.Max(320,area.Width/dpi.DpiScaleX-48);var handle=new WindowInteropHelper(this).Handle;RECT r;if(!GetWindowRect(handle,out r))return;
  int x=area.Left+(area.Width-(r.right-r.left))/2,y=area.Top+(area.Height-(r.bottom-r.top))/2;if(r.left!=x||r.top!=y)SetWindowPos(handle,new IntPtr(-1),x,y,0,0,0x0001|0x0010);Dispatcher.BeginInvoke(new Action(Frost),DispatcherPriority.Loaded);
 }
 void Frost(){if(!open||!IsVisible||frame.ActualWidth==0)return;var origin=frame.PointToScreen(new Point());var end=frame.PointToScreen(new Point(frame.ActualWidth,frame.ActualHeight));frame.Background=FrostFile.Behind(origin.X,origin.Y,end.X-origin.X,end.Y-origin.Y);}
 struct POINT{public int x,y;} struct RECT{public int left,top,right,bottom;}
 [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out RECT rect);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
 [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr window,int index,IntPtr value);
}
