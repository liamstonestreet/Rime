using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

/// <summary>Settings that depend on a choice. When it changes, a picture of the old ones slides out to the side as the
/// new ones slide in from the other, the way the tabs do, and the height follows.</summary>
sealed class SlideSwap:Grid {
 readonly StackPanel content=new StackPanel();readonly TranslateTransform place=new TranslateTransform();Image old;Window tracked;int revision;
 public StackPanel Content {get{return content;}}
 public SlideSwap(){ClipToBounds=true;content.VerticalAlignment=VerticalAlignment.Top;content.RenderTransform=place;Children.Add(content);Unloaded+=delegate{Settle();};}
 internal bool Sliding {get{return old!=null;}}
 void Settle(){++revision;place.BeginAnimation(TranslateTransform.XProperty,null);place.X=0;content.BeginAnimation(OpacityProperty,null);BeginAnimation(HeightProperty,null);Height=Double.NaN;if(old!=null){Children.Remove(old);old=null;SectionExpander.Count(tracked,-1);tracked=null;}}
 /// <summary>Runs change; direction 1 brings the new settings in from the right, -1 from the left.</summary>
 public void Swap(int direction,Action change){
  double width=ActualWidth,from=ActualHeight,ms=Motion.Ms(220);
  if(!IsVisible||width<1||ms<=0||!SystemParameters.ClientAreaAnimation){Settle();change();return;}
  var dpi=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;Settle();
  var picture=new RenderTargetBitmap((int)Math.Ceiling(width*dpi.M11),Math.Max(1,(int)Math.Ceiling(from*dpi.M22)),96*dpi.M11,96*dpi.M22,PixelFormats.Pbgra32);
  var drawing=new DrawingVisual();using(var d=drawing.RenderOpen())d.DrawRectangle(new VisualBrush(content){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,width,from)},null,new Rect(0,0,width,from));
  picture.Render(drawing);picture.Freeze();var leaving=new TranslateTransform();
  old=new Image{Source=picture,Width=width,Height=from,Stretch=Stretch.Fill,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,RenderTransform=leaving};
  change();content.Measure(new Size(width,Double.PositiveInfinity));double to=content.DesiredSize.Height;Height=from;Children.Add(old);tracked=Window.GetWindow(this);SectionExpander.Count(tracked,1);
  int ticket=revision;var time=TimeSpan.FromMilliseconds(ms);
  Func<double,double,IEasingFunction,DoubleAnimation> move=(a,b,ease)=>DisplayCadence.At(this,new DoubleAnimation(a,b,time){EasingFunction=ease});
  var arrive=move(direction*width,0,Motion.Shift());arrive.Completed+=delegate{if(ticket==revision)Settle();};
  leaving.BeginAnimation(TranslateTransform.XProperty,move(0,-direction*width,Motion.Shift()));old.BeginAnimation(OpacityProperty,move(1,0,null));
  content.BeginAnimation(OpacityProperty,move(0,1,null));BeginAnimation(HeightProperty,move(from,to,new CubicEase{EasingMode=EasingMode.EaseInOut}));place.BeginAnimation(TranslateTransform.XProperty,arrive);
 }
}
