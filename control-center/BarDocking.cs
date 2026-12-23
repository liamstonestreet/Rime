using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

interface IBarDockingTarget {
 void Register(IntPtr handle);
 Rectangle Query(IntPtr handle,Rectangle requested);
 Rectangle Reserve(IntPtr handle,Rectangle bounds);
 Rectangle Place(IntPtr handle,Rectangle bounds);
 Rectangle Resize(IntPtr handle,Rectangle bounds); // the window only; its reservation follows
}

// Resize the existing HWND and its reservation together. Never relaunch the
// WebView or remove its AppBar during a scale change. Resizing takes a few ms, but
// Windows takes a few hundred per monitor to reserve space, so an existing bar is resized
// at once and its reservation follows (TakeDue, Reserve on a worker, Commit) once it settles.
sealed class BarDockingController {
 sealed class State {public Rectangle Bounds,Monitor,Work,Reserved;public int Height;public bool Due,Lost;}
 public sealed class Reservation {public IntPtr Handle;public Rectangle Bounds;public bool Register;}
 readonly IBarDockingTarget target;readonly Dictionary<IntPtr,State> applied=new Dictionary<IntPtr,State>();
 public BarDockingController(IBarDockingTarget target){this.target=target;}
 public void Clear(){applied.Clear();}
 public bool Knows(IntPtr handle){return applied.ContainsKey(handle);}
 public void Retain(HashSet<IntPtr> live){foreach(var key in new List<IntPtr>(applied.Keys))if(!live.Contains(key))applied.Remove(key);}
 public Rectangle Apply(IntPtr handle,Rectangle current,Rectangle monitor,Rectangle work,double dpi,int logicalHeight){
  if(Double.IsNaN(dpi)||Double.IsInfinity(dpi)||dpi<=0||logicalHeight<=0||monitor.Width<=0||logicalHeight*dpi>monitor.Height)throw new InvalidOperationException("Invalid bar geometry.");
  int height=(int)Math.Ceiling(logicalHeight*dpi-1e-6);State previous;
  bool known=applied.TryGetValue(handle,out previous),reserved=work.Top>=current.Bottom;
  if(known&&previous.Work.IsEmpty&&reserved)previous.Work=work; // the first look after a reservation
  if(known&&previous.Bounds==current&&previous.Reserved==current&&previous.Monitor==monitor&&previous.Work==work&&previous.Height==height&&current.Height==height&&reserved&&!previous.Due)return current;
  if(known&&previous.Monitor==monitor){
   var bounds=new Rectangle(previous.Reserved.Left,previous.Reserved.Top,monitor.Width,height);
   if(bounds!=current)try{bounds=target.Resize(handle,bounds);}catch{applied.Remove(handle);throw;}
   bool lost=work.Top<bounds.Bottom&&previous.Reserved==bounds; // reserved for this size, yet Windows no longer holds it
   applied[handle]=new State{Bounds=bounds,Monitor=monitor,Work=work,Height=height,Reserved=previous.Reserved,Lost=previous.Lost||lost,Due=previous.Due||lost||previous.Reserved!=bounds||(!previous.Work.IsEmpty&&previous.Work!=work)};return bounds;
  }
  target.Register(handle); // ABM_NEW may report an already registered HWND.
  var queried=target.Query(handle,new Rectangle(monitor.Left,monitor.Top,monitor.Width,height));
  var next=target.Reserve(handle,new Rectangle(queried.Left,queried.Top,queried.Width,height));
  try{next=target.Place(handle,next);}
  catch{target.Reserve(handle,current);applied.Remove(handle);throw;}
  applied[handle]=new State{Bounds=next,Monitor=monitor,Work=work,Height=height,Reserved=next};return next;
 }
 public bool HasDue {get{foreach(var state in applied.Values)if(state.Due)return true;return false;}}
 public List<Reservation> TakeDue(){var due=new List<Reservation>();foreach(var pair in applied)if(pair.Value.Due){due.Add(new Reservation{Handle=pair.Key,Bounds=pair.Value.Bounds,Register=pair.Value.Lost});pair.Value.Due=pair.Value.Lost=false;}return due;}
 /// <summary>The slow part. Touches no controller state, so it can run off the UI thread.</summary>
 public Rectangle Reserve(Reservation due){
  if(due.Register)target.Register(due.Handle);
  var queried=target.Query(due.Handle,due.Bounds);return target.Reserve(due.Handle,new Rectangle(queried.Left,queried.Top,queried.Width,due.Bounds.Height));
 }
 public void Commit(Reservation due,Rectangle reserved){
  State state;if(!applied.TryGetValue(due.Handle,out state))return;
  if(state.Bounds!=due.Bounds){state.Due=true;return;} // resized again meanwhile
  if(reserved!=state.Bounds)state.Bounds=target.Place(due.Handle,reserved); // another appbar moved it
  state.Reserved=state.Bounds;state.Work=Rectangle.Empty;state.Due=state.Lost;
 }
}

static class BarDocking {
 static readonly BarDockingController controller=new BarDockingController(new WindowsTarget());
 static string persisted;static DateTime persistedStamp;public static event Action Changed;
 static readonly Dictionary<string,Tuple<DateTime,int?>> measurements=new Dictionary<string,Tuple<DateTime,int?>>();
 // Called for every top-level window by the frame's poll: compare the title's length before reading it.
 static string barTitle;
 public static bool IsOurBar(IntPtr handle){if(barTitle==null)barTitle="Zebar - "+new DirectoryInfo(AppCatalog.Folder).Name+" / glazewm";if(GetWindowTextLength(handle)!=barTitle.Length)return false;var text=new StringBuilder(barTitle.Length+1);GetWindowText(handle,text,text.Capacity);return text.ToString().Equals(barTitle,StringComparison.OrdinalIgnoreCase);}
 public static Rectangle Ensure(IntPtr handle,Rectangle current,Rectangle monitor,double dpi,int height){
  var info=new MonitorInfo{size=Marshal.SizeOf(typeof(MonitorInfo))};if(!GetMonitorInfo(MonitorFromWindow(handle,2),ref info))throw new InvalidOperationException("Windows could not read the monitor working area.");
  var work=Rectangle.FromLTRB(info.work.left,info.work.top,info.work.right,info.work.bottom);
  bool known=controller.Knows(handle);var next=controller.Apply(handle,current,monitor,work,dpi,height);
  if(!known){var changed=Changed;if(changed!=null)changed();}
  else if(controller.HasDue&&(next!=current||settle==null||!settle.IsEnabled))QueueReservation();
  return next;
 }
 // Reserves the bar's space once its size has stopped changing, so dragging a slider stays smooth.
 static System.Windows.Threading.DispatcherTimer settle;static bool reserving;static int generation;
 static void QueueReservation(){
  if(settle==null){settle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};settle.Tick+=delegate{if(reserving)return;settle.Stop();ReserveDue();};}
  settle.Stop();settle.Start();
 }
 static void ReserveDue(){
  var due=controller.TakeDue();if(due.Count==0)return;reserving=true;int ticket=generation;var ui=System.Windows.Threading.Dispatcher.CurrentDispatcher;
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   var done=new List<Tuple<BarDockingController.Reservation,Rectangle>>();
   foreach(var item in due)try{done.Add(Tuple.Create(item,controller.Reserve(item)));}catch(Exception e){WallpaperSwitcher.Log("bar docking: "+e.Message);}
   ui.BeginInvoke(new Action(()=>{reserving=false;if(ticket!=generation)return;
    foreach(var item in done)try{controller.Commit(item.Item1,item.Item2);}catch(Exception e){WallpaperSwitcher.Log("bar docking: "+e.Message);}
    if(controller.HasDue)QueueReservation();var changed=Changed;if(changed!=null)changed();}));
  });
 }
 public static void Clear(){++generation;if(settle!=null){settle.Stop();settle=null;}controller.Clear();persisted=null;measurements.Clear();}
 public static void Retain(HashSet<IntPtr> live){controller.Retain(live);}
 // Persistence only: disk writes do not invoke Zebar's relaunch API. The live
 // reservation is handled above; the preset supplies the right startup height.
 public static void PersistHeight(int height){
  string path=Path.Combine(AppCatalog.Folder,"zpack.json"),wanted=height+"px";if(!File.Exists(path))return;var stamp=File.GetLastWriteTimeUtc(path);if(persisted==wanted&&stamp==persistedStamp)return;
  var original=File.ReadAllText(path);var next=PatchPresetHeight(original,height);
  if(next!=original){string temp=path+".rime-height.tmp";try{File.WriteAllText(temp,next);File.Replace(temp,path,null);}finally{if(File.Exists(temp))File.Delete(temp);}}persisted=wanted;persistedStamp=File.GetLastWriteTimeUtc(path);
 }
 internal static string PatchPresetHeight(string text,int height){
  var serializer=new JavaScriptSerializer();var pack=serializer.Deserialize<Dictionary<string,object>>(text);bool changed=false;string wanted=height+"px";
  foreach(Dictionary<string,object> widget in (System.Collections.IEnumerable)pack["widgets"]){if((string)widget["name"]!="glazewm")continue;foreach(Dictionary<string,object> preset in (System.Collections.IEnumerable)widget["presets"]){if((string)preset["name"]!="default"||Equals(preset["height"],wanted))continue;preset["height"]=wanted;changed=true;}}
  return changed?serializer.Serialize(pack):text;
 }
 // A fresh WebView measurement wins over the logical estimate, but a stale
 // anchor from before the resize must never pull the edge back to 50px.
 internal static Rectangle Drawable(Rectangle host,double dpi,int logicalHeight,int? measuredBottom=null){
  int bottom=host.Top+Math.Min(host.Height,(int)Math.Floor(logicalHeight*dpi+1e-6));
  if(measuredBottom.HasValue&&measuredBottom.Value<=host.Bottom&&measuredBottom.Value>host.Top&&host.Bottom-measuredBottom.Value<=Math.Ceiling(dpi))bottom=measuredBottom.Value;
  return Rectangle.FromLTRB(host.Left,host.Top,host.Right,bottom);
 }
 public static int? MeasuredBottom(Rectangle host){try{var path=Path.Combine(AppCatalog.Folder,"center-anchor-"+host.X+"_"+host.Y+".txt");var stamp=File.GetLastWriteTimeUtc(path);Tuple<DateTime,int?> previous;if(measurements.TryGetValue(path,out previous)&&previous.Item1==stamp)return previous.Item2;int? value=null;var parts=File.ReadAllText(path).Split(' ');int bottom;if(parts.Length==7&&Int32.TryParse(parts[6],out bottom))value=bottom;if(measurements.Count>64)measurements.Clear();measurements[path]=Tuple.Create(stamp,value);return value;}catch{return null;}}
 sealed class WindowsTarget:IBarDockingTarget {
  static AppBarData Data(IntPtr h,Rectangle r){return new AppBarData{size=Marshal.SizeOf(typeof(AppBarData)),window=h,edge=1,rect=new Rect{left=r.Left,top=r.Top,right=r.Right,bottom=r.Bottom}};}
  public void Register(IntPtr h){var data=Data(h,Rectangle.Empty);SHAppBarMessage(0,ref data);}
  public Rectangle Query(IntPtr h,Rectangle r){var data=Data(h,r);if(SHAppBarMessage(2,ref data)==UIntPtr.Zero)throw new InvalidOperationException("Windows could not query the bar reservation.");return Rectangle.FromLTRB(data.rect.left,data.rect.top,data.rect.right,data.rect.bottom);}
  public Rectangle Reserve(IntPtr h,Rectangle r){var data=Data(h,r);if(SHAppBarMessage(3,ref data)==UIntPtr.Zero)throw new InvalidOperationException("Windows could not reserve the bar area.");return Rectangle.FromLTRB(data.rect.left,data.rect.top,data.rect.right,data.rect.bottom);}
  public Rectangle Place(IntPtr h,Rectangle r){var placed=Resize(h,r);var data=Data(h,r);SHAppBarMessage(9,ref data);return placed;}
  public Rectangle Resize(IntPtr h,Rectangle r){if(!SetWindowPos(h,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,0x0014))throw new InvalidOperationException("Windows could not resize Zebar.");Rect actual;if(!GetWindowRect(h,out actual))return r;return Rectangle.FromLTRB(actual.left,actual.top,actual.right,actual.bottom);}
 }
 [StructLayout(LayoutKind.Sequential)]struct Rect{public int left,top,right,bottom;}
 [StructLayout(LayoutKind.Sequential)]struct AppBarData{public int size;public IntPtr window;public uint callback,edge;public Rect rect;public IntPtr parameter;}
 [StructLayout(LayoutKind.Sequential)]struct MonitorInfo{public int size;public Rect monitor,work;public uint flags;}
 [DllImport("shell32.dll")]static extern UIntPtr SHAppBarMessage(uint message,ref AppBarData data);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int hgt,uint flags);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Rect rect);
 [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
 [DllImport("user32.dll")]static extern bool GetMonitorInfo(IntPtr h,ref MonitorInfo info);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder text,int count);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowTextLength(IntPtr h);
}
