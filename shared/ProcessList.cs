using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

// Process lookups without .NET's Process class. Process.GetProcessesByName and Process.ProcessName
// read every process and thread on the system (about 5 ms and a burst of garbage per call). Naming one
// process by id costs about 0.04 ms; a full snapshot still costs ~6 ms (Windows collects every thread),
// so repeated "is X running" checks go through ProcessWatch, which only snapshots when its answer changes.
static class ProcessList {
 internal sealed class Entry {public uint Pid,Parent;public string Name;} // Name keeps its ".exe"

 public static List<Entry> Snapshot(){
  var result=new List<Entry>();var snapshot=CreateToolhelp32Snapshot(2,0);if(snapshot==new IntPtr(-1))return result;
  try{var value=new PROCESSENTRY32{Size=(uint)Marshal.SizeOf(typeof(PROCESSENTRY32))};if(Process32First(snapshot,ref value))do{result.Add(new Entry{Pid=value.Pid,Parent=value.Parent,Name=value.Name});}while(Process32Next(snapshot,ref value));}
  finally{CloseHandle(snapshot);}
  return result;
 }
 /// <summary>Ids of processes with any of these names (without ".exe", any case), in this session only when asked.</summary>
 public static HashSet<uint> Ids(bool thisSession,params string[] names){
  var ids=new HashSet<uint>();uint session=0;if(thisSession)ProcessIdToSessionId(GetCurrentProcessId(),out session);
  foreach(var entry in Snapshot()){
   var name=Strip(entry.Name);bool match=false;foreach(var wanted in names)if(String.Equals(name,wanted,StringComparison.OrdinalIgnoreCase)){match=true;break;}
   uint value;if(match&&(!thisSession||ProcessIdToSessionId(entry.Pid,out value)&&value==session))ids.Add(entry.Pid);
  }
  return ids;
 }
 public static HashSet<uint> Ids(params string[] names){return Ids(false,names);}
 public static bool Running(params string[] names){return Ids(false,names).Count>0;}
 /// <summary>The running process's executable path, or "" when it has exited or cannot be opened.</summary>
 public static string Path(uint pid){
  var handle=OpenProcess(0x1000,false,pid);if(handle==IntPtr.Zero)return "";
  return PathOf(handle);
 }
 static string PathOf(IntPtr handle){
  try{uint code;if(GetExitCodeProcess(handle,out code)&&code!=259)return ""; // exited; a handle someone holds keeps it openable
   var text=new StringBuilder(1024);int size=text.Capacity;return QueryFullProcessImageName(handle,0,text,ref size)?text.ToString():"";}finally{CloseHandle(handle);}
 }
 /// <summary>Process name as Process.ProcessName gives it (file name without ".exe"), or "" when unknown.</summary>
 public static string Name(uint pid){
  if(pid==0)return "";var handle=OpenProcess(0x1000,false,pid);
  if(handle!=IntPtr.Zero){var path=PathOf(handle);return path.Length>0?Strip(System.IO.Path.GetFileName(path)):"";}
  // Protected processes refuse even limited access; only those are worth a snapshot. Exited ones are not.
  if(Marshal.GetLastWin32Error()==5)foreach(var entry in Snapshot())if(entry.Pid==pid)return Strip(entry.Name);
  return "";
 }
 internal static string Strip(string name){name=name??"";return name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?name.Substring(0,name.Length-4):name;}

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct PROCESSENTRY32 {public uint Size,Usage,Pid;public UIntPtr Heap;public uint Module,Threads,Parent;public int Priority;public uint Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Name;}
 [DllImport("kernel32.dll")]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,EntryPoint="Process32FirstW")]static extern bool Process32First(IntPtr h,ref PROCESSENTRY32 entry);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,EntryPoint="Process32NextW")]static extern bool Process32Next(IntPtr h,ref PROCESSENTRY32 entry);
 [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr h,uint flags,StringBuilder path,ref int size);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll")]static extern bool GetExitCodeProcess(IntPtr h,out uint code);
 [DllImport("kernel32.dll")]static extern bool ProcessIdToSessionId(uint pid,out uint session);
 [DllImport("kernel32.dll")]static extern uint GetCurrentProcessId();
}

/// <summary>
/// "Is this program running, and as which processes?" for code that asks repeatedly. While a process it
/// found is still alive under its name, the answer costs a few id lookups; it takes a fresh snapshot only
/// when one of them exits, or (when nothing was running) once the recheck interval has passed.
/// </summary>
sealed class ProcessWatch {
 readonly string[] names;readonly bool thisSession;readonly TimeSpan recheck;readonly object gate=new object();
 uint[] ids=new uint[0];DateTime looked=DateTime.MinValue;
 public ProcessWatch(TimeSpan recheck,bool thisSession,params string[] names){this.recheck=recheck;this.thisSession=thisSession;this.names=names;}
 public ProcessWatch(params string[] names):this(TimeSpan.FromSeconds(2),false,names){}
 bool Ours(uint pid){var name=ProcessList.Name(pid);foreach(var wanted in names)if(String.Equals(name,wanted,StringComparison.OrdinalIgnoreCase))return true;return false;}
 public uint[] Ids(){lock(gate){
  bool allAlive=ids.Length>0;foreach(var id in ids)if(!Ours(id)){allAlive=false;break;}
  if(allAlive)return (uint[])ids.Clone();
  if(ids.Length==0&&DateTime.UtcNow-looked<recheck)return new uint[0];
  var found=new List<uint>(ProcessList.Ids(thisSession,names));ids=found.ToArray();looked=DateTime.UtcNow;return (uint[])ids.Clone();
 }}
 public bool Running {get{return Ids().Length>0;}}
}
