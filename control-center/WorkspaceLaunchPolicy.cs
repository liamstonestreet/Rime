using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

sealed class WorkspaceLaunchWindow {public string Id,Process,Title,AppId;public long Handle;public DateTime StartedUtc;public bool IsGame;}
sealed class WorkspaceLaunchMove {public string WindowId,Workspace,RuleStamp;public string[] LaunchPeers;public bool Follow;}

// Decides only on new window identities. Config edits, title changes and focus
// changes cannot reassign a known window. Managed windows across all workspaces
// define running instances; tray-only background processes do not block routing.
sealed class WorkspaceLaunchPolicy {
 readonly Func<DateTime,bool> follow;
 public WorkspaceLaunchPolicy():this(now=>true){}
 public WorkspaceLaunchPolicy(Func<DateTime,bool> follow){this.follow=follow;}
 WorkspaceLaunchWindow[] previous;readonly Dictionary<string,DateTime> recentGames=new Dictionary<string,DateTime>();
 sealed class Pending {public DateTime Created;public bool Follow,Game;public HashSet<string> Rules,Cohort;}
 readonly Dictionary<string,Pending> pending=new Dictionary<string,Pending>();
 internal static readonly TimeSpan IdentityAllowance=TimeSpan.FromSeconds(8);
 internal static string RuleKey(WorkspaceApp r){return String.Join("|",new[]{r.id,r.workspace,r.processPattern,r.titlePattern,r.windowAppId});}
 internal bool HasPending {get{return pending.Count>0;}}
 static string Name(string value){return Regex.Replace(value??"",@"\.exe$","",RegexOptions.IgnoreCase).ToLowerInvariant();}
 internal static bool Matches(WorkspaceApp rule,WorkspaceLaunchWindow window){if((rule.id??"").StartsWith("rime-game-default:",StringComparison.Ordinal)&&!window.IsGame)return false;return !String.IsNullOrEmpty(rule.windowAppId)?String.Equals(rule.windowAppId,window.AppId,StringComparison.OrdinalIgnoreCase)&&WorkspaceApp.Match(Name(window.Process),rule.processPattern):rule.Matches(Name(window.Process),window.Title);}
 public WorkspaceLaunchMove[] Observe(WorkspaceLaunchWindow[] windows,WorkspaceApp[] rules,bool enabled,DateTime now){
  rules=rules.Where(rule=>rule.route!=false&&!String.IsNullOrWhiteSpace(rule.processPattern)).ToArray();
  if(previous==null){previous=windows.Where(w=>w.StartedUtc==default(DateTime)||now-w.StartedUtc<TimeSpan.Zero||now-w.StartedUtc>TimeSpan.FromMinutes(2)).ToArray();}
  var known=new HashSet<string>(previous.Select(w=>w.Id));
  foreach(var key in recentGames.Keys.ToArray())if(now-recentGames[key]>IdentityAllowance)recentGames.Remove(key);
  foreach(var game in windows.Where(w=>w.IsGame&&w.Handle>0)){string key=game.Handle+"|"+game.StartedUtc.Ticks+"|"+Name(game.Process);if(recentGames.ContainsKey(key))known.Add(game.Id);recentGames[key]=now;}
  var moves=new List<WorkspaceLaunchMove>();
  var alive=new HashSet<string>(windows.Select(w=>w.Id));foreach(var id in pending.Keys.ToArray())if(!alive.Contains(id)||now-pending[id].Created>IdentityAllowance+(pending[id].Game?TimeSpan.FromSeconds(1):TimeSpan.Zero))pending.Remove(id);
  if(enabled)foreach(var window in windows.Where(w=>!known.Contains(w.Id))){var candidates=rules.Where(r=>String.IsNullOrWhiteSpace(window.Process)||WorkspaceApp.Match(Name(window.Process),r.processPattern)).Select(RuleKey).ToArray();if(candidates.Length>0)pending[window.Id]=new Pending{Created=now,Follow=follow(now),Game=window.IsGame,Rules=new HashSet<string>(candidates),Cohort=new HashSet<string>(windows.Where(w=>!known.Contains(w.Id)).Select(w=>w.Id))};}
  foreach(var window in windows.Where(w=>pending.ContainsKey(w.Id)).ToArray()){
   var rule=rules.Where(r=>pending[window.Id].Rules.Contains(RuleKey(r))&&Matches(r,window)).OrderByDescending(r=>!String.IsNullOrEmpty(r.windowAppId)).ThenByDescending(r=>!String.IsNullOrEmpty(r.titlePattern)).FirstOrDefault();if(rule==null)continue;
   // Give an explicit game title/AppID rule the normal settling allowance before falling back to 6.
   if((rule.id??"").StartsWith("rime-game-default:",StringComparison.Ordinal)&&now-pending[window.Id].Created<IdentityAllowance&&rules.Any(r=>!(r.id??"").StartsWith("rime-game-default:",StringComparison.Ordinal)&&pending[window.Id].Rules.Contains(RuleKey(r))))continue;
   var cohort=pending[window.Id].Cohort;bool followWindow=pending[window.Id].Follow;pending.Remove(window.Id);
   bool other=windows.Any(w=>w.Id!=window.Id&&!cohort.Contains(w.Id)&&Matches(rule,w));
   bool first=!other;
   if(enabled&&first&&Regex.IsMatch(rule.workspace??"",@"^[A-Za-z0-9_-]+$")){Guid id;if(Guid.TryParse(window.Id,out id))moves.Add(new WorkspaceLaunchMove{WindowId=id.ToString(),Workspace=rule.workspace,RuleStamp=RuleKey(rule),Follow=followWindow,LaunchPeers=windows.Where(w=>cohort.Contains(w.Id)&&Matches(rule,w)).Select(w=>w.Id).ToArray()});}
  }
  previous=windows;return moves.ToArray();
 }
}

// Floating state is independent of assignment; explicit app rules override the game default.
static class GameWorkspacePolicy {
 internal const string FloatingCommand="set-floating --centered=false --shown-on-top=false";
 internal static WorkspaceApp[] Rules(WorkspaceLaunchWindow[] windows,WorkspaceApp[] configured){
  var result=new List<WorkspaceApp>(configured);
  foreach(var window in windows.Where(w=>w.IsGame&&!String.IsNullOrWhiteSpace(w.Process))){
   if(configured.Any(r=>WorkspaceLaunchPolicy.Matches(r,window)))continue;
   string process=Regex.Replace(window.Process,@"\.exe$","",RegexOptions.IgnoreCase);
   string key="rime-game-default:"+process.ToLowerInvariant();if(result.Any(r=>r.id==key))continue;
   result.Add(new WorkspaceApp{id=key,workspace="6",processPattern="^"+Regex.Escape(process)+"$",name=process});
  }
  return result.ToArray();
 }
 internal static bool ShouldFloat(string state){return state=="tiling";}
}

// Uses session logon time, not helper startup: rebuilding Rime does not restart the quiet period.
static class SessionStartup {
 internal static readonly TimeSpan QuietPeriod=TimeSpan.FromMinutes(2);
 static readonly DateTime logon=ReadLogon();
 internal static bool ShouldFollow(DateTime started,DateTime now){return started==default(DateTime)||now>=started+QuietPeriod;}
 public static bool FollowNow {get{return ShouldFollow(logon,DateTime.UtcNow);}}
 static DateTime ReadLogon(){IntPtr buffer=IntPtr.Zero;try{int bytes;int session;using(var process=System.Diagnostics.Process.GetCurrentProcess())session=process.SessionId;
  if(WTSQuerySessionInformation(IntPtr.Zero,session,24,out buffer,out bytes)&&bytes>=System.Runtime.InteropServices.Marshal.SizeOf(typeof(SessionInfo))){var info=(SessionInfo)System.Runtime.InteropServices.Marshal.PtrToStructure(buffer,typeof(SessionInfo));if(info.LogonTime>0)return DateTime.FromFileTimeUtc(info.LogonTime);}
 }catch{}finally{if(buffer!=IntPtr.Zero)WTSFreeMemory(buffer);}
 // Shell start is a fallback on systems where session information is unavailable.
 try{int session;using(var current=System.Diagnostics.Process.GetCurrentProcess())session=current.SessionId;var oldest=DateTime.MaxValue;foreach(var process in System.Diagnostics.Process.GetProcessesByName("explorer"))using(process){try{if(process.SessionId==session&&process.StartTime.ToUniversalTime()<oldest)oldest=process.StartTime.ToUniversalTime();}catch{}}if(oldest!=DateTime.MaxValue)return oldest;}catch{}return default(DateTime);
 }
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential,CharSet=System.Runtime.InteropServices.CharSet.Unicode)]struct SessionInfo {
 public int State;public uint SessionId,IncomingBytes,OutgoingBytes,IncomingFrames,OutgoingFrames,IncomingCompressedBytes,OutgoingCompressedBytes;
 [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr,SizeConst=32)]public string Station;
 [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr,SizeConst=17)]public string Domain;
 [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr,SizeConst=21)]public string User;
 public long ConnectTime,DisconnectTime,LastInputTime,LogonTime,CurrentTime;
 }
 [System.Runtime.InteropServices.DllImport("wtsapi32.dll",EntryPoint="WTSQuerySessionInformationW",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]static extern bool WTSQuerySessionInformation(IntPtr server,int session,int infoClass,out IntPtr buffer,out int bytes);
 [System.Runtime.InteropServices.DllImport("wtsapi32.dll")]static extern void WTSFreeMemory(IntPtr buffer);
}
