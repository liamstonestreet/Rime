using System;
using System.Drawing;

static class PanelPlacementChecks {
 internal sealed class Monitors:IPanelMonitorSource {
  public Rectangle Bounds=new Rectangle(0,0,1920,1080);
  public MonitorContext At(int x,int y){return new MonitorContext(Bounds);}
  public MonitorContext Primary {get{return new MonitorContext(Bounds);}}
 }
 internal sealed class Target:IPanelPositionTarget {
  public double Width {get;set;}public System.Drawing.Point Origin;public int Moves;public Action Moved;
  public Target(){Width=759;}
  public bool TryOrigin(out System.Drawing.Point origin){origin=Origin;return true;}
  public void Position(int x,int y){Origin=new System.Drawing.Point(x,y);Moves++;if(Moved!=null)Moved();}
 }
 static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 public static void Run(){var monitors=new Monitors();var target=new Target();var placement=new PanelPlacementController(monitors,target,4);
  placement.KeepPosition();Check(target.Moves==0,"Unplaced window must not move");
  foreach(var bounds in new[]{new Rectangle(0,0,1920,1080),new Rectangle(-2560,-200,2560,1440)})foreach(double scale in new[]{1.0,1.25,1.5,1.75,2.0}){
   monitors.Bounds=bounds;double center=bounds.Left+bounds.Width/2.0,bottom=bounds.Top+50*scale;
   placement.Place(center,bottom,scale,759);Check(target.Origin.X==(int)Math.Round(center-target.Width*scale/2)&&target.Origin.Y==(int)Math.Round(bottom-4*scale),"Physical anchor placement shifted");
   double oldCenter=placement.X+target.Width*scale/2,oldBottom=placement.Y+4*scale;placement.ApplyWidth(1100);
   Check(Math.Abs(placement.X+target.Width*scale/2-oldCenter)<=.5&&placement.Y+4*scale==oldBottom,"Width edit moved anchor");
   Check((placement.MaxHeight(50)+4)*scale<=bounds.Height/2.0+.001,"Monitor height limit wrong");
   Check(target.Width*scale<=bounds.Width+.001,"Width exceeds monitor");
   int before=target.Moves;placement.KeepPosition();Check(before==target.Moves,"Stable position should be idle");
   target.Origin=new System.Drawing.Point(placement.X+5,placement.Y+5);target.Moved=placement.KeepPosition;placement.KeepPosition();target.Moved=null;Check(target.Moves==before+1&&target.Origin.Y==placement.Y,"Position correction must be reentrancy safe");
  }
  Check(PanelPlacementController.ConstrainWidth(5000,320,2)==136,"Narrow-monitor width constraint failed");
  Check(PanelPlacementController.HeightLimit(1080,1,0,4)==266&&PanelPlacementController.HeightLimit(1080,1,100,4)==968,"Height setting clamp failed");
  foreach(ControlCenterTab id in Enum.GetValues(typeof(ControlCenterTab)))Check(ControlCenterTabDefinition.All[ControlCenterTabDefinition.Index(id)].Id==id,"Tab identity/order mapping failed");
  foreach(double scale in new[]{1.0,1.25,1.5,1.75,2.0})foreach(double radius in new[]{0.0,1.0,2.0})foreach(double depth in new[]{0.0,1.0,300.0}){
   double line=Math.Floor(3*scale+1e-6)/scale;var frame=PanelFrameGeometry.Calculate(759,depth,4,line,24,radius,true);
   Check(frame.FlatLeft.X+frame.WingRight.X==759&&frame.CornerLeft.X+frame.Floor.X==759,"Outline lost left/right symmetry");
   Check(frame.WingSize.Width<=depth/2&&frame.CornerSize.Width<=depth/2&&frame.CoverLeft.Y==4,"Outline radius/cover limits changed");
   if(depth==0)Check(frame.WingSize.Width==0&&frame.CornerSize.Width==0&&frame.Start.Y==4-line/2,"Closed outline must remain a flat bar join");
  }
  // Islands: a closed panel of its own.
  foreach(double scale in new[]{1.0,1.25,1.5,2.0})foreach(double radius in new[]{0.0,1.0,2.0})foreach(double depth in new[]{0.0,1.0,8.0,60.0,300.0}){
   double line=Math.Floor(3*scale+1e-6)/scale;var island=PanelFrameGeometry.Detached(840,depth,8,line,24,radius);
   Check(Math.Abs(island.SideLeft.X+island.SideRight.X-840)<1e-6&&island.Start==island.FlatRight&&Math.Abs(island.Floor.Y-(8-line/2+(depth<.5?0:depth)))<1e-6,"Island panel must be closed and even");
  }
  // Notch: closed it is the notch, open it is the islands panel under it. Between, nothing jumps, the two sides mirror each
  // other, the neck only narrows, and beside the notch the shape stays within the space its shoulders and gap keep free.
  foreach(double scale in new[]{1.0,1.25,1.5,2.0})foreach(double thickness in new[]{1.0,3.0,6.0})foreach(double radius in new[]{0.0,.5,1.0,2.0})foreach(double wide in new[]{120.0,240.0,440.0,900.0}){
   double line=Math.Floor(thickness*scale+1e-6)/scale,i=line/2,nr=NotchShape.Radius(radius,100),pr=24*radius,left=420-wide/2,right=420+wide/2;string where=scale+"/"+thickness+"/"+radius+"/"+wide;
   Func<double,NotchPour> pour=o=>new NotchPour(o,left,right,44,nr,24,816,52-line,652,pr+i,i);var shut=pour(0);var bar=new NotchShape(left,right,44,NotchShape.Shoulder(nr),nr,i);
   Check(shut.Left.Start==bar.Start&&(shut.Left.Side-bar.SideLeft).Length<1e-6&&(shut.Left.Floor-bar.CornerLeft).Length<1e-6&&(shut.Right.Floor-bar.Floor).Length<1e-6&&shut.Left.Down.X==shut.Left.Shoulder.X&&!shut.Apart,"A closed panel must be exactly the notch "+where);
   var full=pour(1);var own=PanelFrameGeometry.Detached(840,600,8,line,24,radius);
   Check(full.Apart&&Math.Abs(full.Left.Side.X-own.SideLeft.X)<1e-6&&Math.Abs(full.Left.Shoulder.Y-44-own.WingLeft.Y)<1e-6&&Math.Abs(full.Left.Floor.Y-44-own.Floor.Y)<1e-6&&Math.Abs(full.Right.Side.X-own.SideRight.X)<1e-6,"An open panel must rest where it does under Islands "+where);
   Check((full.Left.Corner-bar.CornerLeft).Length<1e-6&&full.Left.Neck==full.Right.Neck,"The notch must be whole again once the panel is free "+where);
   double neck=double.MaxValue;NotchPour last=shut;for(int n=1;n<=400;n++){double o=1-Math.Pow(1-n/400.0,3);var p=pour(o);
    foreach(var half in new[]{p.Left,p.Right})foreach(var q in new[]{half.Down,half.Corner,half.Neck,half.Top,half.TopEnd,half.Shoulder,half.Side,half.Floor})Check(!double.IsNaN(q.X+q.Y)&&!double.IsInfinity(q.X+q.Y)&&q.X>=Math.Min(24,left)-1e-6&&q.X<=Math.Max(816,right)+1e-6,"The pour left its window "+where+" at "+o);
    Check(Math.Abs(p.Left.Neck.X+p.Right.Neck.X-840)<1e-6&&Math.Abs(p.Left.Top.X+p.Right.Top.X-840)<1e-6,"The sides must mirror each other "+where);
    Check(p.Left.TopEnd.X<=p.Left.Top.X+1e-6&&p.Left.Shoulder.Y<=p.Left.Side.Y+1e-6&&p.Left.Down.Y<=bar.SideLeft.Y+i+1e-6,"The outline must not double back "+where+" at "+o);
    Check(Math.Abs(p.PanelBottom-last.PanelBottom)<12&&Math.Abs(p.Left.Side.X-last.Left.Side.X)<8,"The panel must not jump "+where);last=p;
    double width=p.Right.Neck.X-p.Left.Neck.X;if(o<.5){Check(width<=wide&&(width>=wide-2*nr-line-1e-6||wide>792),"The panel must hang from the whole notch first "+where+" at "+o);continue;}Check(width<=neck+1e-6&&width>=-1e-6,"The neck must only narrow "+where+" at "+o);neck=width;
    if(p.Left.Shoulder.Y<40)Check(left-p.Left.Side.X<26,"The panel must be below the bar before it spreads over the widgets "+where+" at "+o);
   }
  }
  Console.WriteLine("PASS: the island panel stays even; the notch panel pours out of the notch, parts from it and rests as the island panel does, clear of the bar, at every scale, thickness and corner radius.");
  Console.WriteLine("PASS: pure frame geometry preserves symmetry, fractional-DPI joins, radius limits and flat closed state.");
  Console.WriteLine("PASS: extracted placement controller across positive/negative monitor origins and five DPI scales, anchor-preserving width, monitor limits and reentrant correction. Fake position target; no native moves/focus/workspace changes.");
 }
}
