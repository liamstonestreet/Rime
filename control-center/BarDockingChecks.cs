using System;
using System.Collections.Generic;
using System.Drawing;

static class BarDockingChecks {
 sealed class Fake:IBarDockingTarget {
  public readonly List<string> Calls=new List<string>();public readonly List<Rectangle> Reservations=new List<Rectangle>();public bool FailPlace;public int OtherTop;
  public void Register(IntPtr h){Calls.Add("register");}
  public Rectangle Query(IntPtr h,Rectangle r){Calls.Add("query");return new Rectangle(r.Left,r.Top+OtherTop,r.Width,r.Height);}
  public Rectangle Reserve(IntPtr h,Rectangle r){Calls.Add("reserve");Reservations.Add(r);return r;}
  public Rectangle Place(IntPtr h,Rectangle r){Calls.Add("place");if(FailPlace)throw new Exception("placement denied");return r;}
  public Rectangle Resize(IntPtr h,Rectangle r){Calls.Add("resize");if(FailPlace)throw new Exception("placement denied");return r;}
 }
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static void Settle(BarDockingController owner){foreach(var due in owner.TakeDue())owner.Commit(due,owner.Reserve(due));}
 public static void Run(){
  var json=new System.Web.Script.Serialization.JavaScriptSerializer();var migrated=json.Deserialize<AppearanceSettings>("{\"guiScale\":105,\"barHeight\":96}");migrated.Normalize();Check(migrated.BarHeight==53&&!json.Serialize(migrated).Contains("barHeight"),"Legacy height must not override unified scale");
  string config="{\"widgets\":[{\"name\":\"glazewm\",\"privileges\":{\"token\":\"kept\"},\"presets\":[{\"name\":\"default\",\"height\":\"50px\",\"width\":\"100%\",\"dockToEdge\":{\"enabled\":true}},{\"name\":\"other\",\"height\":\"99px\"}]},{\"name\":\"other\",\"presets\":[{\"name\":\"default\",\"height\":\"22px\"}]}]}";
  string patched=BarDocking.PatchPresetHeight(config,53);Check(patched.Contains("53px")&&patched.Contains("99px")&&patched.Contains("22px")&&patched.Contains("kept")&&BarDocking.PatchPresetHeight(patched,53)==patched,"Startup persistence must be idempotent and preserve other widget settings");
  foreach(var dpi in new[]{1.0,1.25,1.5,1.75,2.0,3.0})foreach(var monitor in new[]{new Rectangle(0,0,1920,1080),new Rectangle(-2560,-200,2560,1440)}){
   var target=new Fake();var owner=new BarDockingController(target);var handle=new IntPtr(10);var current=new Rectangle(monitor.Left,monitor.Top,monitor.Width,(int)Math.Ceiling(50*dpi));var work=monitor;
   foreach(var scale in new[]{100,125,75,105,100}){
    int height=AppearanceSettings.BarHeightForScale(scale);int first=target.Calls.Count;bool startup=first==0;
    current=owner.Apply(handle,current,monitor,work,dpi,height);
    Check(current.Height==(int)Math.Ceiling(height*dpi-1e-6),"The bar must take its new height at once");
    if(startup)Check(String.Join(" ",target.Calls)=="register query reserve place","Registration/query must precede reservation and sizing");
    else{Check(target.Calls.Count==first+1&&target.Calls[first]=="resize"&&owner.HasDue,"A live resize must not wait for Windows to reserve space");Settle(owner);Check(target.Calls[first+1]=="query"&&target.Calls[first+2]=="reserve"&&!owner.HasDue,"The reservation must follow a live resize");}
    Check(target.Reservations[target.Reservations.Count-1]==current,"Reserved and visible dimensions must match");
    work=Rectangle.FromLTRB(monitor.Left,current.Bottom,monitor.Right,monitor.Bottom);owner.Apply(handle,current,monitor,work,dpi,height);int idle=target.Calls.Count;owner.Apply(handle,current,monitor,work,dpi,height);Check(target.Calls.Count==idle,"Stable bars must not be repeatedly resized/re-registered");
    int bottom=monitor.Top+(int)Math.Floor(height*dpi+1e-6);var drawable=BarDocking.Drawable(current,dpi,height,bottom);Check(drawable.Bottom==bottom,"Fresh drawable edge must align native panels");
    Check(BarDocking.Drawable(current,dpi,height,current.Bottom+10).Bottom==bottom,"Stale larger-height anchors must be rejected");
   }
   int reservations=target.Reservations.Count;foreach(var step in new[]{51,55,60,58})current=owner.Apply(handle,current,monitor,work,dpi,step);Check(target.Reservations.Count==reservations,"Dragging must not reserve space at every step");Settle(owner);Check(target.Reservations.Count==reservations+1&&target.Reservations[reservations]==current,"Only the settled height is reserved");
   current=owner.Apply(handle,current,monitor,work,dpi,56);var late=owner.TakeDue();var got=owner.Reserve(late[0]);current=owner.Apply(handle,current,monitor,work,dpi,50);owner.Commit(late[0],got);Check(owner.HasDue,"A resize during a reservation must be reserved again");Settle(owner);Check(target.Reservations[target.Reservations.Count-1]==current,"The last height must win");
   work=Rectangle.FromLTRB(monitor.Left,current.Bottom,monitor.Right,monitor.Bottom);owner.Apply(handle,current,monitor,work,dpi,50);
   target.Calls.Clear();owner.Apply(handle,current,monitor,monitor,dpi,50);Settle(owner);Check(target.Calls.Contains("register")&&target.Calls.IndexOf("reserve")>target.Calls.IndexOf("register"),"Lost desktop reservation must be repaired even if the HWND did not move");
  }
  var invalid=new Fake();try{new BarDockingController(invalid).Apply(new IntPtr(5),new Rectangle(0,0,1920,50),new Rectangle(0,0,1920,1080),new Rectangle(0,0,1920,1080),0,50);}catch(InvalidOperationException){}Check(invalid.Calls.Count==0,"Invalid or destroyed-window DPI must not change reservations");
  var failing=new Fake{FailPlace=true};var rollback=new BarDockingController(failing);var old=new Rectangle(0,0,1920,50);try{rollback.Apply(new IntPtr(2),old,new Rectangle(0,0,1920,1080),new Rectangle(0,50,1920,1030),1,63);}catch{}Check(failing.Reservations.Count==2&&failing.Reservations[1]==old,"Failed native resize must restore the previous reservation");
  var withOther=new Fake{OtherTop=24};var adjusted=new BarDockingController(withOther).Apply(new IntPtr(4),old,new Rectangle(0,0,1920,1080),new Rectangle(0,0,1920,1080),1,53);Check(adjusted.Top==24&&adjusted.Height==53,"Respect other appbars when Windows adjusts placement");
  Console.WriteLine("PASS: unified GUI height and legacy migration; native register/query/reserve/resize ordering, grow/shrink, six DPI scales and negative monitor origins, idle suppression, lost-reservation repair, rollback and fresh/stale connector measurements. Fake docking target; desktop unchanged.");
 }
}
