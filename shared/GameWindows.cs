using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
// Read-only process ancestry; no injected code or access to game memory.
static class GameWindows {
 static readonly object gate=new object();static DateTime sampled;static Dictionary<uint,Entry> processes=new Dictionary<uint,Entry>();
 sealed class Entry {public uint Parent;public string Name;}
 static string Name(string name){return System.IO.Path.GetFileNameWithoutExtension(name??"").ToLowerInvariant();}
 static readonly string[] Launchers={"steam","steamwebhelper","prismlauncher","prism launcher","battle.net","battle.net launcher","epicgameslauncher","eadesktop","ealauncher","ubisoftconnect","upc","crashpad_handler","crashreporter","gameoverlayui","steamerrorreporter","chrome","msedge","firefox","explorer","cmd","powershell","pwsh"};
 // Popular games by process name. GlazeWM has no rule for these: Rime floats them only when GlazeWM tiles them.
 internal static readonly HashSet<string> Known=new HashSet<string>{"overwatch","valorant","valorant-win64-shipping","cs2","r5apex","r5apex_dx12","rainbowsix","rainbowsix_vulkan","marvel-win64-shipping","cod","modernwarfare","bf6","bf2042","haloinfinite","deltaforceclient-win64-shipping","tf_win64","destiny2","escapefromtarkov","fortniteclient-win64-shipping","tslgame","league of legends","dota2","rocketleague","robloxplayerbeta","wow","wowclassic","diablo iv","hearthstone","pathofexile_x64","pathofexile_x64steam","pathofexilesteam","warframe.x64","genshinimpact","starrail","zenlesszonezero","osu!","fc25","fc26","gta5","gta5_enhanced","eldenring","bg3","bg3_dx11","cyberpunk2077","helldivers2","rustclient","palworld-win64-shipping","monsterhunterwilds","streetfighter6","sotgame","deadbydaylight-win64-shipping","terraria","stardew valley","hades2","among us","lethal company"};
 internal static bool Matches(string name,string path,IEnumerable<string> parents){name=Name(name);if(Launchers.Contains(name)||name.StartsWith("rime")||name=="zebar")return false;
  if(Known.Contains(name))return true;
  if((path??"").Replace('/','\\').IndexOf(@"\steamapps\common\",StringComparison.OrdinalIgnoreCase)>=0)return true;
  var ancestors=parents.Select(Name).ToArray();return ancestors.Contains("steam")||((name=="java"||name=="javaw")&&(ancestors.Contains("prismlauncher")||ancestors.Contains("prism launcher")));
 }
 // Whether a process is a game is fixed when it starts (its path and launcher), so each answer is kept
 // per process: the timers and hooks that ask several times a second cost one id lookup, not a snapshot.
 static readonly Dictionary<uint,KeyValuePair<string,bool>> known=new Dictionary<uint,KeyValuePair<string,bool>>();
 public static bool IsGame(IntPtr window){uint pid;GetWindowThreadProcessId(window,out pid);if(pid==0)return false;
  var path=ProcessList.Path(pid);
  lock(gate){
   KeyValuePair<string,bool> hit;if(path.Length>0&&known.TryGetValue(pid,out hit)&&hit.Key==path)return hit.Value;
   // A process newer than the last snapshot needs a fresh one, or it would be cached as "not a game".
   if(!processes.ContainsKey(pid)||DateTime.UtcNow-sampled>TimeSpan.FromSeconds(1)){processes=Snapshot();sampled=DateTime.UtcNow;}
   bool game=Classify(pid,path);
   if(path.Length>0){if(known.Count>512)known.Clear();known[pid]=new KeyValuePair<string,bool>(path,game);}
   return game;
  }
 }
 static bool Classify(uint pid,string path){
  Entry entry;if(!processes.TryGetValue(pid,out entry))return false;var parents=new List<string>();uint current=entry.Parent;var seen=new HashSet<uint>{pid};
  for(int i=0;i<32&&seen.Add(current);i++){Entry parent;if(!processes.TryGetValue(current,out parent))break;parents.Add(parent.Name);current=parent.Parent;}
  return Matches(String.IsNullOrEmpty(path)?entry.Name:System.IO.Path.GetFileName(path),path,parents);
 }
 public static IntPtr ForegroundGame {get{var window=GetForegroundWindow();return window!=IntPtr.Zero&&IsGame(window)?window:IntPtr.Zero;}}
 static Dictionary<uint,Entry> Snapshot(){var result=new Dictionary<uint,Entry>();foreach(var p in ProcessList.Snapshot())result[p.Pid]=new Entry{Parent=p.Parent,Name=p.Name};return result;}
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
}
