using System;
using System.Windows;

/// <summary>The bar's notch (src/lib/bar-surface.ts notchPath): shoulders flare out to the top of the screen, the bottom
/// corners are round. The control center is the same shape, grown: its corners travel straight from the notch's own to
/// the panel's, so the clock appears to open up. DIPs; inset moves the path inside the shape.</summary>
sealed class NotchShape {
 public readonly Point Start,FlareLeft,SideLeft,CornerLeft,Floor,CornerRight,SideRight,FlareRight,End;public readonly Size FlareSize,CornerSize;
 public NotchShape(double left,double right,double bottom,double shoulder,double radius,double inset){
  double x0=left+inset,x1=Math.Max(x0,right-inset),s=Math.Max(0,Math.Min(shoulder,bottom/2)),b=bottom-inset,c=Math.Max(0,Math.Min(radius-inset,Math.Min((x1-x0)/2,b-s)));
  Start=new Point(left-s,-inset);FlareLeft=new Point(x0,s);SideLeft=new Point(x0,b-c);CornerLeft=new Point(x0+c,b);Floor=new Point(x1-c,b);CornerRight=new Point(x1,b-c);SideRight=FlareRight=new Point(x1,s);End=new Point(right+s,-inset);
  FlareSize=new Size(s+inset,s+inset);CornerSize=new Size(c,c);
 }
 /// <summary>The bar's own radius and shoulder (src/lib/appearance.ts, bar-surface.ts).</summary>
 public static double Radius(double roundness,int guiScale){return Math.Min(18*roundness,22)*guiScale/100.0;}
 public static double Shoulder(double radius){return radius*.55;}
 /// <summary>Part open: 0 is the notch itself, 1 the whole panel.</summary>
 public static NotchShape Grown(double open,double notchLeft,double notchRight,double notchBottom,double panelLeft,double panelRight,double panelBottom,double notchRadius,double panelRadius,double inset){
  double t=Math.Max(0,Math.Min(1,open));Func<double,double,double> mix=(a,b)=>a+(b-a)*t;
  return new NotchShape(mix(notchLeft,Math.Min(notchLeft,panelLeft)),mix(notchRight,Math.Max(notchRight,panelRight)),mix(notchBottom,panelBottom),Shoulder(notchRadius),mix(notchRadius,panelRadius),inset);
 }
}
