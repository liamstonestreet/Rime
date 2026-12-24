using System;
using System.Windows;
using System.Windows.Media;

/// <summary>The outline the player and its lyrics share. An open side has no line and square corners, so the two read as one card.</summary>
static class PlayerSurface {
 const double Round=16;
 static Rect Reach(double w,double h,bool top,bool bottom,double inset){double from=top?inset:-Round*2,to=bottom?h-inset:h+Round*2;return new Rect(inset,from,Math.Max(0,w-2*inset),Math.Max(0,to-from));}
 public static void Outline(DrawingContext dc,Brush fill,Pen edge,double w,double h,bool top,bool bottom){dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));dc.DrawRoundedRectangle(fill,edge,Reach(w,h,top,bottom,.5),Round,Round);dc.Pop();}
 public static void Clip(DrawingContext dc,double w,double h,bool top,bool bottom){dc.PushClip(new CombinedGeometry(GeometryCombineMode.Intersect,new RectangleGeometry(Reach(w,h,top,bottom,0),Round,Round),new RectangleGeometry(new Rect(0,0,w,h))));}
}
/// <summary>The lower half of the player's card, holding the lyrics.</summary>
sealed class PlayerExtension:System.Windows.Controls.Decorator {
 static Brush B(string role){return ControlCenterTheme.Current.Brush(role);}
 readonly Pen edge=new Pen(B("Accent"),1),rule=new Pen(B("Text"),1);
 protected override Size MeasureOverride(Size space){if(Child==null)return new Size();Child.Measure(new Size(Math.Max(0,space.Width-36),Double.PositiveInfinity));return new Size(Child.DesiredSize.Width+36,Child.DesiredSize.Height+22);}
 protected override Size ArrangeOverride(Size space){if(Child!=null)Child.Arrange(new Rect(18,10,Math.Max(0,space.Width-36),Math.Max(0,space.Height-22)));return space;}
 protected override void OnRender(DrawingContext dc){double w=ActualWidth,h=ActualHeight;if(w<=2||h<=2)return;PlayerSurface.Outline(dc,B("MediaBase"),null,w,h,false,true);
  dc.PushOpacity(55/255.0);PlayerSurface.Outline(dc,null,edge,w,h,false,true);dc.Pop();dc.PushOpacity(.1);dc.DrawLine(rule,new Point(18,1.5),new Point(w-18,1.5));dc.Pop();}
}
/// <summary>The player's Spectrum and Halo styles: bars that follow the real sound, resting as dots when it is quiet.</summary>
sealed class MediaVisualizer : FrameworkElement,IDisposable {
 const int Steps=12,Spokes=72;
 internal readonly double[] Level=new double[SpectrumAnalyzer.Bands];
 readonly Pen edge=new Pen(new SolidColorBrush(),1);readonly SolidColorBrush backdrop=new SolidColorBrush();readonly SolidColorBrush[] tones=new SolidColorBrush[Steps];readonly Pen[] spokes=new Pen[Steps];
 string style="spectrum";int themeRevision=-1;bool themeWasActive,hooked,disposed,resting;DateTime last;
 /// <summary>The newest bands, or null while nothing is playing.</summary>
 public Func<float[]> Source;
 /// <summary>Space at the bottom of a narrow player that holds buttons instead of bars.</summary>
 public double Reserved {get{return reserved;}set{if(reserved==value)return;reserved=value;resting=false;InvalidateVisual();}}double reserved;
 public string Look {get{return style;}set{if(style==value)return;style=value;resting=false;InvalidateVisual();}}
 public bool Joined {get{return joined;}set{joined=value;resting=false;InvalidateVisual();}}bool joined;
 public MediaVisualizer(){IsHitTestVisible=false;for(int i=0;i<Steps;i++){tones[i]=new SolidColorBrush{Opacity=.38+.62*i/(Steps-1)};spokes[i]=new Pen(tones[i],2.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};}
  IsVisibleChanged+=delegate{if(!disposed&&IsVisible&&!hooked){last=DateTime.UtcNow;resting=false;hooked=true;CompositionTarget.Rendering+=Frame;InvalidateVisual();}else if(!IsVisible&&hooked){hooked=false;CompositionTarget.Rendering-=Frame;}};}
 // ---- geometry, shared with the layout around it
 /// <summary>Height of the bars along the bottom of Spectrum.</summary>
 internal static double BarsHeight(double height){return Math.Max(30,Math.Min(110,height-MediaCard.SpectrumArt(height)-34));}
 /// <summary>Outer radius of Halo's ring; the cover inside is two thirds of it.</summary>
 internal static double HaloRadius(double width,double height){return Math.Max(44,Math.Min(Math.Min(118,height/2-9),(width-322)/2)) /* the controls need about 260 */;}
 internal static double HaloCover(double radius){return Math.Round(radius*.68);}
 internal static Point HaloCenter(double width,double height){return new Point(HaloRadius(width,height)+16,height/2);}

 void UpdateTheme(){var theme=ControlCenterTheme.Current;if(themeRevision==theme.Revision&&!ThemeTransition.Active&&!themeWasActive)return;themeWasActive=ThemeTransition.Active;themeRevision=theme.Revision;
  backdrop.Color=theme.Color("MediaBase");var accent=theme.Color("Accent");foreach(var tone in tones)tone.Color=accent;((SolidColorBrush)edge.Brush).Color=Color.FromArgb(55,accent.R,accent.G,accent.B);}
 internal bool Advance(float[] bands,double dt){double most=0;for(int i=0;i<Level.Length;i++){double target=bands==null?0:Math.Max(0,Math.Min(1,bands[i]));Level[i]+=(target-Level[i])*(1-Math.Exp(-dt*(target>Level[i]?30:9)));if(Level[i]<.002&&target==0)Level[i]=0;most=Math.Max(most,Math.Max(target,Level[i]));}return most>0;}
 void Frame(object sender,EventArgs args){if(disposed)return;var now=DateTime.UtcNow;double dt=Math.Min(.1,(now-last).TotalSeconds);last=now;
  bool moving=Advance(BarAppearance.Settings.motion==0||Source==null?null:Source(),dt),theme=ThemeTransition.Active||themeWasActive||themeRevision!=ControlCenterTheme.Current.Revision;
  if(moving||theme||!resting)InvalidateVisual();resting=!moving;}
 static int Tone(double level){return (int)Math.Round(Math.Min(1,level*1.25)*(Steps-1));}
 protected override void OnRender(DrawingContext dc){base.OnRender(dc);UpdateTheme();double w=ActualWidth,h=ActualHeight;if(w<=2||h<=2)return;
  PlayerSurface.Outline(dc,backdrop,edge,w,h,true,!joined);if(style=="halo")Halo(dc,w,h);else Spectrum(dc,w,h);}
 void Spectrum(DrawingContext dc,double w,double h){const double side=20,below=14;double step=(w-2*side)/Level.Length,bar=Math.Max(2,Math.Min(9,step*.56)),tall=BarsHeight(h-reserved);
  for(int i=0;i<Level.Length;i++){double height=bar+Level[i]*(tall-bar);dc.DrawRoundedRectangle(tones[Tone(Level[i])],null,new Rect(side+i*step+(step-bar)/2,h-below-height,bar,height),bar/2,bar/2);}}
 void Halo(DrawingContext dc,double w,double h){h-=reserved;double outer=HaloRadius(w,h),from=HaloCover(outer)+outer*.09+1.5,reach=outer-from-1.5,width=Math.Max(1.8,outer*.03);var center=HaloCenter(w,h);foreach(var pen in spokes)pen.Thickness=width;
  for(int k=0;k<Spokes;k++){
   // Bass at the bottom, rising the same way on both sides to treble at the top.
   double way=(Math.Min(k,Spokes-1-k)+.5)/(Spokes/2),band=way*(Level.Length-1);int low=(int)band;double level=Level[low]+(Level[Math.Min(Level.Length-1,low+1)]-Level[low])*(band-low),angle=Math.PI/2+(k+.5)/Spokes*2*Math.PI,cos=Math.Cos(angle),sin=Math.Sin(angle),end=from+.01+level*reach;
   dc.DrawLine(spokes[Tone(level)],new Point(center.X+cos*from,center.Y+sin*from),new Point(center.X+cos*end,center.Y+sin*end));}}
 public void Dispose(){disposed=true;Source=null;if(hooked){CompositionTarget.Rendering-=Frame;hooked=false;}}
}
