using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

/// <summary>A list read off the UI thread. Rows show the last answer at once and update when a newer one arrives.</summary>
sealed class LiveList<T> {
 readonly Func<T[]> read;T[] value;DateTime at;bool reading;public LiveList(Func<T[]> read){this.read=read;}
 /// <summary>The last answer, or null while a first (or long outdated) one is being read.</summary>
 public T[] Get(){var age=DateTime.UtcNow-at;if(!reading&&age.TotalSeconds>.9)Begin();return age.TotalSeconds<6?value:null;}
 public void Forget(){at=DateTime.MinValue;}
 async void Begin(){reading=true;T[] next=null;try{next=await Task.Run(read);}catch{}reading=false;value=next??new T[0];at=DateTime.UtcNow;ProcessTools.Announce();}
}

sealed class RunningApp {public string Process,Name,Path;public int Count;public long Memory;public bool Hung,Windowed;public ImageSource Icon;}
sealed class OpenPort {public int Port;public uint Pid;public string Process,Path;}

/// <summary>/port and /kill: see what is running, and end it after a second Enter.</summary>
static class ProcessTools {
 public static event Action Changed;internal static void Announce(){if(Changed!=null)Changed();}
 internal static readonly LiveList<RunningApp> Apps=new LiveList<RunningApp>(ReadApps);internal static readonly LiveList<OpenPort> Ports=new LiveList<OpenPort>(ReadPorts);
 // Ending one of these would log you out, crash Windows or take the desktop and Rime with it.
 static readonly HashSet<string> keep=new HashSet<string>(new[]{"Idle","Memory Compression","Secure System","LsaIso","sihost","ctfmon","taskhostw","RuntimeBroker","fontdrvhost","conhost","OpenConsole","MsMpEng","audiodg","TextInputHost","SecurityHealthSystray","SecurityHealthService","spoolsv","dllhost","WmiPrvSE","backgroundTaskHost","SearchIndexer","SearchProtocolHost","SearchFilterHost","smartscreen","UserOOBEBroker","LockApp","LogonUI","msedgewebview2","RimeSetup"},StringComparer.OrdinalIgnoreCase);
 internal static bool Kept(string name){return String.IsNullOrEmpty(name)||keep.Contains(name)||WorkspaceBatch.Protected(name);}
 static readonly Dictionary<string,KeyValuePair<string,ImageSource>> known=new Dictionary<string,KeyValuePair<string,ImageSource>>(StringComparer.OrdinalIgnoreCase);
 static KeyValuePair<string,ImageSource> Describe(string path,string process){
  if(String.IsNullOrEmpty(path))return new KeyValuePair<string,ImageSource>(process,null);KeyValuePair<string,ImageSource> hit;lock(known)if(known.TryGetValue(path,out hit))return hit;
  string name=null;ImageSource picture=null;try{name=FileVersionInfo.GetVersionInfo(path).FileDescription;}catch{}try{using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(path)){var image=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());image.Freeze();picture=image;}}catch{}
  name=(name??"").Trim();hit=new KeyValuePair<string,ImageSource>(name.Length==0||name.Length>50?process:name,picture);lock(known)known[path]=hit;return hit;
 }
 internal static RunningApp[] ReadApps(){
  var windowed=new HashSet<uint>();var hung=new HashSet<uint>();EnumWindows((h,p)=>{
   if(!IsWindowVisible(h)||GetWindow(h,4)!=IntPtr.Zero||GetWindowTextLength(h)==0||(GetWindowLongPtr(h,-20).ToInt64()&0x80)!=0)return true;uint pid;GetWindowThreadProcessId(h,out pid);bool stuck=IsHungAppWindow(h);
   // Store apps draw inside a frame that belongs to Windows; the app is the child window's process.
   if(ProcessList.Name(pid)=="ApplicationFrameHost"){uint frame=pid;EnumChildWindows(h,(child,q)=>{uint inner;GetWindowThreadProcessId(child,out inner);if(inner!=frame&&inner!=0){pid=inner;return false;}return true;},IntPtr.Zero);}
   windowed.Add(pid);if(stuck)hung.Add(pid);return true;},IntPtr.Zero);
  uint mine;ProcessIdToSessionId((uint)Process.GetCurrentProcess().Id,out mine);string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\";var result=new List<RunningApp>();
  foreach(var group in ProcessList.Snapshot().Where(e=>{uint session;return e.Pid>4&&ProcessIdToSessionId(e.Pid,out session)&&session==mine;}).GroupBy(e=>ProcessList.Strip(e.Name),StringComparer.OrdinalIgnoreCase)){
   if(Kept(group.Key))continue;var ids=group.Select(e=>e.Pid).ToArray();bool shown=ids.Any(windowed.Contains);string path=ids.Select(ProcessList.Path).FirstOrDefault(s=>s.Length>0)??"";if(!shown&&path.StartsWith(windows,StringComparison.OrdinalIgnoreCase))continue;
   long memory=0;foreach(var id in ids)memory+=Memory(id);var about=Describe(path,group.Key);result.Add(new RunningApp{Process=group.Key,Name=about.Key,Icon=about.Value,Path=path,Count=ids.Length,Memory=memory,Windowed=shown,Hung=ids.Any(hung.Contains)});
  }return result.OrderByDescending(a=>a.Hung).ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
 }
 static long Memory(uint pid){var handle=OpenProcess(0x1000,false,pid);if(handle==IntPtr.Zero)return 0;try{var m=new MEMORY{size=(uint)Marshal.SizeOf(typeof(MEMORY))};return K32GetProcessMemoryInfo(handle,out m,m.size)?(long)m.workingSet.ToUInt64():0;}finally{CloseHandle(handle);}}
 internal static OpenPort[] ReadPorts(){
  var found=new List<OpenPort>();foreach(int family in new[]{2,23}){int size=0;GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,3,0);for(int attempt=0;attempt<3&&size>0;attempt++){var memory=Marshal.AllocHGlobal(size);try{uint code=GetExtendedTcpTable(memory,ref size,false,family,3,0);if(code==122)continue;if(code!=0)break;
   int count=Marshal.ReadInt32(memory),row=family==2?24:56,port=family==2?8:20,pid=family==2?20:52;for(int i=0;i<count;i++){int raw=Marshal.ReadInt32(memory,4+i*row+port);found.Add(new OpenPort{Port=((raw&0xFF)<<8)|((raw>>8)&0xFF),Pid=(uint)Marshal.ReadInt32(memory,4+i*row+pid)});}break;}finally{Marshal.FreeHGlobal(memory);}}}
  var ports=found.GroupBy(p=>p.Port+"|"+p.Pid).Select(g=>g.First()).ToArray();foreach(var item in ports){item.Path=ProcessList.Path(item.Pid);item.Process=item.Pid==4?"System":ProcessList.Name(item.Pid);if(item.Process.Length==0)item.Process="Process "+item.Pid;}
  return ports.OrderBy(p=>p.Port).ThenBy(p=>p.Pid).ToArray();
 }
 static bool WindowsOwn(OpenPort p){return p.Pid<=4||Kept(p.Process)||p.Process.StartsWith("Process ")||p.Path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase);}
 public static SpotlightResult[] PortRows(string arg){return PortRows(arg,Ports.Get());}
 internal static SpotlightResult[] PortRows(string arg,OpenPort[] ports){
  if(ports==null)return new[]{ToolCommands.Row("Looking at open ports\u2026","",Glyph.Port,"hint","")};arg=arg.TrimStart(':');int number;bool exact=Int32.TryParse(arg,out number);if(exact&&(number<1||number>65535))return new[]{ToolCommands.Row("Ports go from 1 to 65535","",Glyph.Port,"hint","")};
  var matches=ports.Where(p=>arg.Length==0?!WindowsOwn(p):exact?p.Port==number:p.Process.IndexOf(arg,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
  if(matches.Length==0)return new[]{ToolCommands.Row(exact?"Port "+number+" is free":arg.Length>0?"No open port belongs to that":"No apps are listening on a port",exact?"Nothing on this PC is listening on it":"Type a number, like 3000",Glyph.Port,"hint","")};
  return matches.Select(p=>{string owner=p.Process;if(WindowsOwn(p))return ToolCommands.Row("Port "+p.Port+"  \u00b7  "+owner,p.Process.StartsWith("Rime")||p.Process=="zebar"?"Part of Rime, so it can't be stopped here":"Part of Windows or another account, so it can't be stopped here",Glyph.Port,"hint",p.Port+"|"+p.Pid);
   return ToolCommands.Confirm(ToolCommands.Row("Port "+p.Port+"  \u00b7  "+owner,"Enter to stop it  \u00b7  "+(p.Path.Length>0?p.Path:"PID "+p.Pid),Glyph.Port,"port",p.Port+"|"+p.Pid),"Press Enter again to stop "+owner,"Frees port "+p.Port+". Unsaved work in it is lost.");}).ToArray();
 }
 public static SpotlightResult[] KillRows(string arg){return KillRows(arg,Apps.Get());}
 internal static SpotlightResult[] KillRows(string arg,RunningApp[] apps){
  if(apps==null)return new[]{ToolCommands.Row("Looking at running apps\u2026","",Glyph.Kill,"hint","")};var matches=apps.Where(a=>arg.Length==0?a.Windowed||a.Hung:(a.Name+" "+a.Process).IndexOf(arg,StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
  if(matches.Length==0)return new[]{ToolCommands.Row(arg.Length>0?"No running app matches that":"No apps are open","Windows and Rime itself are left out on purpose",Glyph.Kill,"hint","")};
  return matches.Select(a=>{var row=ToolCommands.Row(a.Name,(a.Hung?"Not responding  \u00b7  ":a.Windowed?"":"In the background  \u00b7  ")+Ui.Size(a.Memory)+(a.Count>1?"  \u00b7  "+a.Count+" processes":""),Glyph.Kill,"kill",a.Process);row.Thumb=a.Icon;return ToolCommands.Confirm(row,"Press Enter again to close "+a.Name,"Closes it by force. Unsaved work is lost.");}).ToArray();
 }
 public static async void EndPort(string value){
  var parts=value.Split('|');int port=Int32.Parse(parts[0]);uint pid=UInt32.Parse(parts[1]);string name="";
  // Asked again right before ending it, in case the port changed hands since the list was drawn.
  var result=await Task.Run(()=>{var now=ReadPorts().FirstOrDefault(p=>p.Port==port&&p.Pid==pid);if(now==null)return "gone";name=now.Process;if(WindowsOwn(now))return "Windows or Rime needs it.";return End(pid,name);});Ports.Forget();
  if(result=="gone")ToolToast.Show(Glyph.Port,"Port "+port+" was already free",null);else if(result==null)ToolToast.Show(Glyph.Check,"Port "+port+" is free",name+" was stopped.");else ToolToast.Show(Glyph.Warning,"Could not stop "+name,result);
 }
 public static async void Kill(string process){
  int ended=0;string title=process;var problem=await Task.Run(()=>{if(Kept(process))return "Windows or Rime needs it.";var ids=ProcessList.Ids(true,process);if(ids.Count==0)return "gone";title=Describe(ids.Select(ProcessList.Path).FirstOrDefault(s=>s.Length>0),process).Key;string failed=null;foreach(var id in ids){var error=End(id,process);if(error==null)ended++;else failed=error;}
   // Closing the main process often closes the rest first, so only what is still there counts as a failure.
   System.Threading.Thread.Sleep(250);return failed!=null&&ProcessList.Ids(true,process).Overlaps(ids)?failed:null;});Apps.Forget();
  if(problem=="gone")ToolToast.Show(Glyph.Check,title+" was already closed",null);else if(problem==null)ToolToast.Show(Glyph.Check,title+" closed",null);else ToolToast.Show(Glyph.Warning,"Could not close "+title,problem);
 }
 /// <summary>Ends one process if it still has the expected name. Null means it worked or was already gone.</summary>
 internal static string End(uint pid,string name){
  try{using(var process=Process.GetProcessById((int)pid)){if(!String.Equals(process.ProcessName,name,StringComparison.OrdinalIgnoreCase))return null;process.Kill();process.WaitForExit(3000);return null;}}
  catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}catch(Win32Exception e){return e.NativeErrorCode==5?"It runs as administrator. Use Task Manager to close it.":e.Message;}
 }
 delegate bool WindowProc(IntPtr h,IntPtr p);
 [StructLayout(LayoutKind.Sequential)] struct MEMORY{public uint size,faults;public UIntPtr peakWorkingSet,workingSet,a,b,c,d,e,f;}
 [DllImport("user32.dll")] static extern bool EnumWindows(WindowProc callback,IntPtr p);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,WindowProc callback,IntPtr p);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint which);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr h);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(uint pid,out uint session);
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process,out MEMORY memory,uint size);
 [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool order,int family,int kind,uint reserved);
}
