using System;
using System.Windows;

/// <summary>The bar's notch (src/lib/bar-surface.ts notchPath): shoulders flare out to the top of the screen, the bottom
/// corners are round. DIPs; inset moves the path inside the shape.</summary>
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
}

/// <summary>The control center leaving the notch, like a drop: it swells out below the notch, hangs on by a neck, and the
/// neck closes. Open 0 is the notch alone; 1 is the notch and, below it, a panel of its own (as under Islands). The
/// notch never changes, and the panel only widens below the bar, so the widgets beside the notch stay clear.
/// The neck is cut by a circle on each side that rolls down the notch's side, round its corner and along its bottom to
/// the middle, so every curve meets the next smoothly. One path throughout: once apart, the join is an empty,
/// undrawn line.</summary>
sealed class NotchPour {
 /// <summary>One side, from the top of the screen down: the notch, the neck, the panel.</summary>
 internal sealed class Half {
  public Point Start,Flare,Down,Corner,Neck,Top,TopEnd,Shoulder,Side,Floor;
  public Size FlareSize,NotchCorner,NeckSize,TopCorner,BottomCorner;
 }
 public readonly Half Left,Right;public readonly bool Apart;public readonly double PanelTop,PanelBottom;
 public NotchPour(double open,double notchLeft,double notchRight,double head,double notchRadius,double panelLeft,double panelRight,double panelTop,double panelBottom,double panelRadius,double inset){
  double t=Math.Max(0,Math.Min(1,open)),v=1-Math.Pow(1-t,1/3.0); // v runs evenly in time: the opening eases as a cubic
  double loosen=Ramp(v,.22,.38),close=Ramp(v,.38,.72);loosen=loosen*loosen*(3-2*loosen);close*=close;Apart=v>=.72;
  double middle=(notchLeft+notchRight)/2;PanelBottom=head+(panelBottom-head)*t;
  double topLeft,topRight;
  Left=Trace(1,t,loosen,close,Apart,notchLeft,middle,head,notchRadius,panelLeft,panelTop,PanelBottom,panelRadius,inset,out topLeft);
  Right=Trace(-1,t,loosen,close,Apart,-notchRight,-middle,head,notchRadius,-panelRight,panelTop,PanelBottom,panelRadius,inset,out topRight);
  PanelTop=Math.Max(topLeft,topRight);
 }
 static double Ramp(double v,double from,double to){return Math.Max(0,Math.Min(1,(v-from)/(to-from)));}
 static Size Round(double r){return new Size(r,r);}
 // Worked out for the left side; the right is its mirror image (sign -1).
 static Half Trace(int sign,double t,double loosen,double close,bool apart,double notch,double middle,double head,double notchRadius,double panel,double panelTop,double bottom,double panelRadius,double i,out double top){
  Func<double,double,Point> at=(across,down)=>new Point(sign*across,down);
  double s=Math.Max(0,Math.Min(NotchShape.Shoulder(notchRadius),head/2)),r=Math.Max(0,Math.Min(notchRadius,Math.Min(middle-notch,head-s))),ri=Math.Max(0,r-i);
  double side=notch+(panel-notch)*t,wider=notch-side,round=r+(panelRadius-r)*t,corner=Math.Max(Math.Min(panelRadius,Math.Abs(wider)/2),panelRadius*loosen);
  double gap=(panelTop-head)*loosen;top=Math.Min(head+gap,bottom-round-corner);
  if(wider<-2*i-.01){top=Math.Min(head+gap,bottom);corner=Math.Min(corner,(bottom-top)/2);round=Math.Min(round,bottom-top-Math.Max(i,corner));} // a panel narrower than the notch grows from its bottom
  double ball=Math.Max(gap/2,Math.Max(0,Math.Min(Math.Min(r*.75,wider/2),top-s))*(1-loosen)+gap/2*loosen),y=top-ball;
  double bi=Math.Max(0,round-i),ci=Math.Max(0,corner-i),x0=notch+i;
  var h=new Half{Start=at(notch-s,-i),Flare=at(x0,s),FlareSize=Round(s+i),NotchCorner=Round(ri),NeckSize=Round(ball+i),TopCorner=Round(ci),BottomCorner=Round(bi),
   TopEnd=at(side+i+ci,top+i),Shoulder=at(side+i,top+i+ci),Side=at(side+i,bottom-i-bi),Floor=at(side+i+bi,bottom-i)};
  if(loosen==0&&Math.Abs(wider)<2*i+.01){ // still the notch: one straight side
   h.Down=h.Corner=h.Neck=h.Top=h.TopEnd=h.Shoulder=at(x0,Math.Min(head-i-ri,bottom-i-bi));h.NeckSize=h.TopCorner=Round(0);return h;
  }
  h.Down=at(x0,head-i-ri);
  if(apart){h.Corner=at(x0+ri,head-i);h.Neck=at(middle,head-i);h.Top=at(middle,top+i);h.NeckSize=Round(0);return h;}
  // Where the circle rests against the notch: its side, its corner, or its bottom (then it is free to slide).
  double dy=y-(head-r),x=dy<=0?notch-ball:notch+r-Math.Sqrt(Math.Max(0,(r+ball)*(r+ball)-dy*dy));
  if(loosen<1&&x>=side+Math.Max(i,corner)){
   if(dy<=0)h.Down=h.Corner=h.Neck=at(x0,y);
   else{double ux=(x-notch-r)/(r+ball),uy=dy/(r+ball);h.Corner=at(x0+ri+ux*ri,head-i-ri+uy*ri);h.Neck=at(Math.Max(x0,x-ux*(ball+i)),y-uy*(ball+i));}
   h.Top=at(x,top+i);return h;
  }
  ball=gap/2;double from=Math.Max(notch+r,x0),end=Math.Max(from,middle-ball-i);x=Math.Min(end,Math.Max(from+(end-from)*close,side+Math.Max(i,corner)));
  h.NeckSize=Round(ball+i);h.Corner=at(x0+ri,head-i);h.Neck=at(x,head-i);h.Top=at(x,top+i);return h;
 }
}
