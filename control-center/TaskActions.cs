using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
static class GlazeCommand {
 internal static Func<string,string> Execute=RunProcess;
 public static string Run(string args){return Execute(args);}
 static string RunProcess(string args){var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"glzr.io\GlazeWM\cli\glazewm.exe");if(!File.Exists(path))path="glazewm.exe";using(var p=Process.Start(new ProcessStartInfo(path,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){var output=p.StandardOutput.ReadToEnd();p.WaitForExit();if(p.ExitCode!=0)throw new Exception("GlazeWM command failed");return output;}}
 /// <summary>
 /// Reloads GlazeWM's config without the side effect of the reload refocusing a workspace of its own
 /// choosing (and moving the cursor there): the focused workspace, window and cursor are put back.
 /// </summary>
 public static void ReloadConfig(){
  string workspace=null,window=null;Point cursor;bool cursorKnown=GetCursorPos(out cursor);
  try{
   foreach(Dictionary<string,object> w in (System.Collections.IEnumerable)Query("workspaces")["workspaces"])if((bool)w["hasFocus"]){workspace=(string)w["name"];break;}
   window=(string)((Dictionary<string,object>)Query("focused")["focused"])["id"];
  }catch{}
  Command("wm-reload-config");
  try{if(workspace!=null)Command("focus --workspace "+workspace);if(window!=null)Command("focus --container-id "+window);}catch{}
  finally{if(cursorKnown)SetCursorPos(cursor.x,cursor.y);}
 }
 /// <summary>
 /// A config reload never moves open workspaces, so a workspace bound to a monitor stays where it is
 /// until GlazeWM restarts (for example, the second monitor keeps workspace 2 although 9 and 0 are
 /// bound to it). Moves each misplaced workspace now: a bound one to its monitor, and an unbound one
 /// off a monitor that has bound workspaces, to the first monitor. GlazeWM then fills an emptied
 /// monitor with a workspace bound to it. Focus, window and cursor are put back. Returns the moves made.
 /// </summary>
 public static int PlaceBoundWorkspaces(WorkspaceDefinition[] definitions){
  var bound=new Dictionary<string,int>();
  foreach(var d in definitions)if(d!=null&&d.monitor.HasValue&&!String.IsNullOrEmpty(d.name))bound[d.name]=d.monitor.Value-1;
  if(bound.Count==0)return 0;
  int moved=0;string workspace=null,window=null;Point cursor=new Point();bool cursorKnown=false;
  try{
   for(int pass=0;pass<12;pass++){
    var monitors=new List<Dictionary<string,object>>();
    foreach(Dictionary<string,object> m in (System.Collections.IEnumerable)Query("monitors")["monitors"])monitors.Add(m);
    if(monitors.Count<2)break;
    var boundMonitors=new HashSet<int>();foreach(var index in bound.Values)if(index>0&&index<monitors.Count)boundMonitors.Add(index);
    string name=null;int from=-1,to=-1;
    for(int i=0;i<monitors.Count&&name==null;i++){
     object children;if(!monitors[i].TryGetValue("children",out children)||children==null)continue;
     foreach(Dictionary<string,object> w in (System.Collections.IEnumerable)children){
      object value;if(!w.TryGetValue("name",out value)||!(value is string))continue;
      string n=(string)value;int target;
      if(bound.TryGetValue(n,out target)){if(target<0||target>=monitors.Count||target==i)continue;}
      else if(boundMonitors.Contains(i))target=0;
      else continue;
      name=n;from=i;to=target;break;
     }
    }
    if(name==null)break;
    if(moved==0){
     cursorKnown=GetCursorPos(out cursor);
     try{
      foreach(Dictionary<string,object> w in (System.Collections.IEnumerable)Query("workspaces")["workspaces"])if((bool)w["hasFocus"]){workspace=(string)w["name"];break;}
      window=(string)((Dictionary<string,object>)Query("focused")["focused"])["id"];
     }catch{}
    }
    Command("focus --workspace "+name);
    Command("move-workspace --direction "+Direction(monitors[from],monitors[to]));
    moved++;
   }
  }finally{
   if(moved>0){
    try{if(workspace!=null)Command("focus --workspace "+workspace);if(window!=null)Command("focus --container-id "+window);}catch{}
    if(cursorKnown)SetCursorPos(cursor.x,cursor.y);
   }
  }
  return moved;
 }
 // The adjacent-monitor direction from one monitor toward another, by their centers.
 static string Direction(Dictionary<string,object> from,Dictionary<string,object> to){
  Func<Dictionary<string,object>,string,double> n=(m,k)=>{object v;return m.TryGetValue(k,out v)&&v!=null?Convert.ToDouble(v,System.Globalization.CultureInfo.InvariantCulture):0;};
  double dx=(n(to,"x")+n(to,"width")/2)-(n(from,"x")+n(from,"width")/2),dy=(n(to,"y")+n(to,"height")/2)-(n(from,"y")+n(from,"height")/2);
  return Math.Abs(dx)>=Math.Abs(dy)?(dx>0?"right":"left"):(dy>0?"down":"up");
 }
 static Dictionary<string,object> Query(string name){return (Dictionary<string,object>)new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Run("query "+name))["data"];}
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Point{public int x,y;}
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 public static void Command(string args){var result=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Run("command "+args));if(result.ContainsKey("success")&&!(bool)result["success"])throw new Exception("GlazeWM rejected the command");}
}
// Dispatch to the target's window procedure, where native title-bar/taskbar animation hooks run.
static class TaskWindowCommands {
 internal const int Minimize=0xF020,Restore=0xF120;
 internal static Func<long,bool> IsMinimized=h=>IsIconic(new IntPtr(h));
 internal static Func<long,bool> IsForeground=h=>GetForegroundWindow()==new IntPtr(h);
 internal static Action<long,int> Send=(h,command)=>{if(!PostMessage(new IntPtr(h),0x0112,new IntPtr(command),new IntPtr(-1)))throw new System.ComponentModel.Win32Exception();};
 internal static Action<int> Delay=System.Threading.Thread.Sleep;
 internal static void Change(long handle,bool minimize,Func<bool> alive){
  if(!alive())return;Send(handle,minimize?Minimize:Restore);
  // Off the UI thread; never focus a still-minimized window and bypass its owner's restore.
  for(int i=0;i<150;i++){if(!alive())return;if(IsMinimized(handle)==minimize)return;Delay(10);}
  throw new InvalidOperationException("The window did not respond to the taskbar command.");
 }
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll",EntryPoint="PostMessageW",SetLastError=true)]static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
}
static class TaskActions {
 sealed class WindowClosedException:InvalidOperationException {public WindowClosedException():base("This window has closed") {}}
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 internal static Dictionary<string,object> Validate(string id,long handle){var native=GameTasks.Find(id,handle);if(native!=null)return native;var root=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(GlazeCommand.Run("query windows"));var data=(Dictionary<string,object>)root["data"];foreach(var item in (System.Collections.IEnumerable)data["windows"]){var w=(Dictionary<string,object>)item;if((string)w["id"]==id&&Convert.ToInt64(w["handle"])==handle)return w;}throw new WindowClosedException();}
 internal static string Presence(string json){try{var items=new JavaScriptSerializer().Deserialize<List<Dictionary<string,object>>>(json);if(items==null||items.Count>128)return "{\"ok\":false}";var results=new List<object>();foreach(var item in items){object rawId,rawHandle;if(!item.TryGetValue("id",out rawId)||!item.TryGetValue("handle",out rawHandle))return "{\"ok\":false}";long handle=Convert.ToInt64(rawHandle);string id=Convert.ToString(rawId);if(handle<=0||id.Length>128)return "{\"ok\":false}";results.Add(new{id=id,handle=handle,alive=NativeAlive(handle)});}return new JavaScriptSerializer().Serialize(new{taskPresence=results});}catch{return "{\"ok\":false}";}}
 public static string Receive(string text){if(text.StartsWith("task-presence:",StringComparison.Ordinal))return Presence(text.Substring(14));if(text.StartsWith("task-toggle:",StringComparison.Ordinal)){var parts=text.Split(':');Guid target;long handle;if(parts.Length!=4||!Guid.TryParse(parts[1],out target)||!long.TryParse(parts[2],out handle)||handle<=0||(parts[3]!="0"&&parts[3]!="1"))return "{\"ok\":false}";Run(parts[1],handle,false,true,parts[3]=="1");return "{\"ok\":true}";}var p=text.Split(':');Guid id;long hwnd;if(p.Length!=5||!Guid.TryParse(p[1],out id)||!long.TryParse(p[2],out hwnd))return "{\"ok\":false}";if(p[0]=="task-focus")Run(p[1],hwnd,false);else if(p[0]=="task-menu")Application.Current.Dispatcher.BeginInvoke(new Action(()=>Menu(p[1],hwnd)));return "{\"ok\":true}";}
 public static void Focus(string id,long handle){Run(id,handle,false);} public static void End(string id,long handle){Run(id,handle,true);}
 internal static void Toggle(string id,long handle,bool wasFocused){
  Validate(id,handle);
  if(!TaskWindowCommands.IsMinimized(handle)&&(wasFocused||TaskWindowCommands.IsForeground(handle))){TaskWindowCommands.Change(handle,true,()=>NativeAlive(handle));return;}
  Activate(id,handle,true);
 }
 internal static Func<long,bool> NativeAlive=h=>IsWindow(new IntPtr(h));
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 internal static void Activate(string id,long h,bool validated=false){
  if(GameTasks.Activate(id,h))return;if(!validated)Validate(id,h);
  if(TaskWindowCommands.IsMinimized(h)){
   TaskWindowCommands.Change(h,false,()=>NativeAlive(h));Validate(id,h);
  }
  GlazeCommand.Command("focus --container-id "+id);
 }
 internal static void KillIfRunning(Action kill,Func<bool> exited){try{kill();}catch{try{if(exited())return;}catch{}throw;}}
 static void EndWindow(string id,long h){try{Validate(id,h);}catch(WindowClosedException){return;}uint pid;GetWindowThreadProcessId(new IntPtr(h),out pid);if(pid==0)return;
  Process process;try{process=Process.GetProcessById((int)pid);}catch(ArgumentException){return;}
  using(process){if(process.Id==Process.GetCurrentProcess().Id||process.HasExited)return;KillIfRunning(process.Kill,()=>process.HasExited);}
 }
 static readonly object actionGate=new object();
 static async void Run(string id,long h,bool end,bool toggle=false,bool wasFocused=false){Exception failure=null;try{await Task.Run(()=>{lock(actionGate){if(end)EndWindow(id,h);else if(toggle)Toggle(id,h,wasFocused);else Activate(id,h);}});}catch(WindowClosedException){return;}catch(Exception ex){failure=ex;}if(failure!=null)await Application.Current.Dispatcher.InvokeAsync(new Action(()=>MessageBox.Show(failure.Message,"Taskbar")));}
 // The window lookup (for the header) runs off the UI thread; the menu then opens at the cursor.
 static async void Menu(string id,long h){
  string header="";
  try{header=await Task.Run(()=>{var w=Validate(id,h);var title=Convert.ToString(w.ContainsKey("title")?w["title"]:"");var app=Convert.ToString(w.ContainsKey("processName")?w["processName"]:"");return String.IsNullOrWhiteSpace(title)?app:title;});}
  catch(Exception ex){RimeMenu.Log("task menu lookup: "+ex.Message);return;} // Usually: the window closed first.
  try{
   RimeMenu.Show(header,new[]{
    new RimeMenuItem("Focus window",()=>Run(id,h,false)),
    new RimeMenuItem("End task",()=>Run(id,h,true),"Force closes the app. Unsaved changes can be lost.",true)});
  }catch(Exception ex){RimeMenu.Log("task menu: "+ex);}
 }
}
