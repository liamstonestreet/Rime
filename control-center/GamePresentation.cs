using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
// Hide bar/frame only for monitor-covering games. Ordinary windowed games keep the shell visible.
static class GamePresentation {
 static DispatcherTimer timer;static readonly HashSet<IntPtr> hidden=new HashSet<IntPtr>();
 public static void Start(){if(timer!=null)return;GameTasks.Start();timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};timer.Tick+=delegate{Refresh();};timer.Start();Refresh();}
 public static void Stop(){GameTasks.Stop();if(timer!=null){timer.Stop();timer=null;}foreach(var h in hidden)if(IsWindow(h))ShowWindowAsync(h,4);hidden.Clear();ScreenFrame.GameMonitor=null;}
 static void Refresh(){try{var game=GameWindows.ForegroundGame;System.Drawing.Rectangle? monitor=game==IntPtr.Zero||!CoversMonitor(game)?(System.Drawing.Rectangle?)null:System.Windows.Forms.Screen.FromHandle(game).Bounds;ScreenFrame.GameMonitor=monitor;
  foreach(var h in new List<IntPtr>(hidden))if(!IsWindow(h)||monitor==null||System.Windows.Forms.Screen.FromHandle(h).Bounds!=monitor.Value){if(IsWindow(h))ShowWindowAsync(h,4);hidden.Remove(h);}
  if(monitor==null)return;var ids=new HashSet<uint>();foreach(var process in Process.GetProcessesByName("zebar"))using(process)ids.Add((uint)process.Id);
  EnumWindows((h,p)=>{uint pid;GetWindowThreadProcessId(h,out pid);RECT rect;if(ids.Contains(pid)&&IsWindowVisible(h)&&GetWindowRect(h,out rect)&&rect.Bottom-rect.Top>30&&rect.Bottom-rect.Top<200&&System.Windows.Forms.Screen.FromHandle(h).Bounds==monitor.Value){ShowWindowAsync(h,0);hidden.Add(h);}return true;},IntPtr.Zero);
 }catch{/* A game closing during lookup must not affect focus. */}}
 internal static bool Covers(System.Drawing.Rectangle window,System.Drawing.Rectangle monitor){return window.Left<=monitor.Left+2&&window.Top<=monitor.Top+2&&window.Right>=monitor.Right-2&&window.Bottom>=monitor.Bottom-2;}
 static bool CoversMonitor(IntPtr window){RECT r;if(IsIconic(window)||!GetWindowRect(window,out r))return false;return Covers(System.Drawing.Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom),System.Windows.Forms.Screen.FromHandle(window).Bounds);}
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [StructLayout(LayoutKind.Sequential)]struct RECT{public int Left,Top,Right,Bottom;}
 delegate bool Callback(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]static extern bool EnumWindows(Callback callback,IntPtr p);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RECT rect);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int mode);
}

// Ignored game windows stay outside GlazeWM's tiling tree, but remain launchable from the bar.
static class GameTasks {
 sealed class Entry {public string Id,Title,Process;public long Handle;public uint Pid;public bool Focused;public DateTime MissingUntil;}
 static readonly object gate=new object();static Dictionary<long,Entry> windows=new Dictionary<long,Entry>();static readonly HashSet<string> routed=new HashSet<string>();static System.Threading.Timer timer;static int busy,generation;static string snapshot="{\"gameWindows\":[]}";
 public static string Snapshot(){lock(gate)return snapshot;}
 public static void Start(){if(timer!=null)return;int version=++generation;timer=new System.Threading.Timer(o=>{if(System.Threading.Interlocked.Exchange(ref busy,1)!=0)return;try{if(version==generation)Refresh(version);}catch(Exception e){WallpaperSwitcher.Log("game taskbar: "+e.Message);}finally{System.Threading.Interlocked.Exchange(ref busy,0);}},null,0,1000);}
 public static void Stop(){++generation;var old=timer;timer=null;if(old!=null)old.Dispose();lock(gate){windows.Clear();routed.Clear();snapshot="{\"gameWindows\":[]}";}}
 static void Refresh(int version){var next=new Dictionary<long,Entry>();var foreground=GetForegroundWindow();EnumWindows((h,p)=>{try{if(!IsWindowVisible(h)||GetWindow(h,4)!=IntPtr.Zero||(GetWindowLong(h,-20)&0x80)!=0)return true;var title=new System.Text.StringBuilder(1024);if(GetWindowText(h,title,title.Capacity)==0||!GameWindows.IsGame(h))return true;uint pid;GetWindowThreadProcessId(h,out pid);Entry old;lock(gate)windows.TryGetValue(h.ToInt64(),out old);string process;using(var instance=Process.GetProcessById((int)pid))process=instance.ProcessName;next[h.ToInt64()]=new Entry{Id=old!=null&&old.Pid==pid?old.Id:Guid.NewGuid().ToString(),Handle=h.ToInt64(),Pid=pid,Title=title.ToString(),Process=process,Focused=h==foreground};}catch{}return true;},IntPtr.Zero);
  // Animation helpers can hide an existing HWND briefly; preserve its game identity and routing.
  Entry[] previous;lock(gate)previous=System.Linq.Enumerable.ToArray(windows.Values);
  foreach(var old in previous)if(!next.ContainsKey(old.Handle)&&Valid(old.Id,old.Handle)){
   DateTime until=old.MissingUntil==default(DateTime)?DateTime.UtcNow.AddSeconds(3):old.MissingUntil;
   if(DateTime.UtcNow<until)next[old.Handle]=new Entry{Id=old.Id,Handle=old.Handle,Pid=old.Pid,Title=old.Title,Process=old.Process,Focused=false,MissingUntil=until};
  }
  string value=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new{gameWindows=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.OrderBy(next.Values,e=>e.Handle),e=>new{id=e.Id,handle=e.Handle,title=e.Title,processName=e.Process,hasFocus=e.Focused,nativeGame=true,workspace="6"}))});bool changed;
  lock(gate){if(version!=generation)return;windows=next;changed=value!=snapshot;snapshot=value;routed.RemoveWhere(id=>!System.Linq.Enumerable.Any(next.Values,e=>e.Id==id));}
  if(changed)MediaBridge.Broadcast(value);
  foreach(var e in next.Values)if(e.Focused){bool first;lock(gate)first=routed.Add(e.Id);if(first&&SessionStartup.FollowNow&&version==generation&&GetForegroundWindow()==new IntPtr(e.Handle)){try{GlazeCommand.Command("focus --workspace 6");if(version==generation&&Valid(e.Id,e.Handle))SetForegroundWindow(new IntPtr(e.Handle));}catch{}}}
 }
 public static bool Valid(string id,long handle){Entry e;lock(gate){if(!windows.TryGetValue(handle,out e)||e.Id!=id)return false;}uint pid;GetWindowThreadProcessId(new IntPtr(handle),out pid);return pid==e.Pid&&IsWindow(new IntPtr(handle));}
 public static Dictionary<string,object> Find(string id,long handle){if(!Valid(id,handle))return null;lock(gate){Entry e;if(!windows.TryGetValue(handle,out e)||e.Id!=id)return null;return new Dictionary<string,object>{{"id",e.Id},{"handle",e.Handle},{"title",e.Title},{"processName",e.Process},{"nativeGame",true}};}}
 internal static void RestoreGame(Action focusWorkspace,Func<bool> alive,Func<bool> minimized,Action restore,Action foreground){focusWorkspace();if(!alive())return;if(minimized())restore();if(alive())foreground();}
 public static bool Activate(string id,long handle){if(!Valid(id,handle))return false;var h=new IntPtr(handle);RestoreGame(()=>GlazeCommand.Command("focus --workspace 6"),()=>Valid(id,handle),()=>IsIconic(h),()=>TaskWindowCommands.Change(handle,false,()=>Valid(id,handle)),()=>SetForegroundWindow(h));return true;}
 delegate bool Callback(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]static extern bool EnumWindows(Callback callback,IntPtr p);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint command);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,System.Text.StringBuilder text,int count);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int mode);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
}
