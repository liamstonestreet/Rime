using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

sealed class DiscordVoiceState {
 public bool available {get;set;}
 public bool? muted {get;set;}
 public bool? deafened {get;set;}
 public string error {get;set;}
}
// Mute presses Discord's own mute button through UI Automation (no keybind needed; tens of milliseconds)
// and answers at once with the predicted state; reading the button confirms it afterwards. The button is
// found by walking Discord's UI Automation tree (about 100-200 ms), so it is found once and cached:
// re-reading or pressing a cached button costs about 1 ms. While Discord is hidden (tray, another
// workspace) the button is unreachable, so the global Toggle Mute shortcut (Ctrl+Alt+Shift+F9) is sent.
static class DiscordVoice {
 static readonly SemaphoreSlim gate=new SemaphoreSlim(1); // one UI Automation walk at a time
 internal static Func<string,DiscordVoiceState> Query=Read;
 internal static Func<bool> Running=IsRunning;
 internal static Func<bool> ModifiersDown=AnyModifierDown;
 internal static Action Press=PressShortcut;
 internal static Func<bool?> ReadMuted=CachedMuted;
 internal static Action Find=FindIfMissing;
 internal static Func<bool> Click=ClickCached;
 // Called from a worker thread when a toggle is confirmed, or found not to have worked.
 internal static Action<DiscordVoiceState> Confirmed=delegate{};
 static readonly object cache=new object();
 static AutomationElement cachedMute,cachedDeafen;
 static bool? lastMuted;
 static int toggles,verifying;
 // Status reads taken across a toggle are stale; callers compare this before and after.
 public static int Toggles {get{return Thread.VolatileRead(ref toggles);}}
 public static bool Settling {get{return Thread.VolatileRead(ref verifying)>0;}}

 public static async Task<DiscordVoiceState> Run(string action){
  if(action=="mute")return await Task.Run(()=>{try{return Toggle();}catch{return new DiscordVoiceState{error="Discord could not be muted. Keep Discord running and try again."};}});
  if(action!="status"&&action!="deafen")return new DiscordVoiceState{error="Unknown Discord action."};
  if(!gate.Wait(0))return new DiscordVoiceState{error="Discord is still responding. Try again in a moment."};
  var work=Task.Run(()=>{try{return Query(action);}catch{return new DiscordVoiceState{error="Discord's voice controls are unavailable. Keep Discord running and try again."};}finally{gate.Release();}});
  if(await Task.WhenAny(work,Task.Delay(2500))!=work)return new DiscordVoiceState{error="Discord did not respond in time."};
  return await work;
 }

 static DiscordVoiceState Toggle(){
  if(!Running()){lock(cache){cachedMute=cachedDeafen=null;lastMuted=null;}return new DiscordVoiceState{error="Discord isn't running."};}
  Find();
  bool? before=ReadMuted();
  lock(cache){if(before.HasValue)lastMuted=before;else before=lastMuted;}
  bool clicked=Click();
  if(!clicked){
   if(ModifiersDown())return new DiscordVoiceState{available=true,muted=before,error="Release the keyboard modifiers and try again."};
   Press();
  }
  int id=Interlocked.Increment(ref toggles);
  bool? predicted=before.HasValue?!before.Value:(bool?)null;
  lock(cache)lastMuted=predicted;
  Interlocked.Increment(ref verifying);
  Task.Run(()=>{try{Verify(id,before,clicked);}catch{}finally{Interlocked.Decrement(ref verifying);}});
  return new DiscordVoiceState{available=true,muted=predicted};
 }

 // Watches Discord's button flip after the click or shortcut. Reports only the latest toggle.
 static void Verify(int id,bool? before,bool clicked){
  var read=ReadMuted;var report=Confirmed;
  if(read()==null&&gate.Wait(0)){try{Locate();}catch{}finally{gate.Release();}}
  bool? current=null;
  for(int attempt=0;attempt<25;attempt++){
   Thread.Sleep(40);
   if(Thread.VolatileRead(ref toggles)!=id)return;
   current=read();
   if(current.HasValue&&(!before.HasValue||current!=before))break;
  }
  if(Thread.VolatileRead(ref toggles)!=id)return;
  if(!current.HasValue)return; // Discord is hidden: keep the prediction
  lock(cache)lastMuted=current;
  bool deafened=false;AutomationElement deafen;lock(cache)deafen=cachedDeafen;var deafState=State(deafen);if(deafState.HasValue)deafened=deafState.Value;
  if(before.HasValue&&current==before)report(new DiscordVoiceState{available=true,muted=current,deafened=deafened,error=clicked?"Discord did not respond to its mute button. Try again.":"Discord is hidden, so Rime used its Toggle Mute shortcut, which isn't set. In Discord Settings > Keybinds, assign Toggle Mute to Ctrl+Alt+Shift+F9, or open Discord and try again."});
  else report(new DiscordVoiceState{available=true,muted=current,deafened=deafened});
 }

 internal static string Identify(string label){
  var match=Regex.Match((label??"").Trim(),@"^(unmute|undeafen|mute|deafen)(?=\s*(?:$|\(|microphone\b|audio\b))",RegexOptions.IgnoreCase);
  return match.Success?match.Groups[1].Value.ToLowerInvariant():null;
 }
 internal static bool? ResolveState(string label,bool? toggled){return toggled??(Identify(label)==null?(bool?)null:Identify(label)=="unmute"||Identify(label)=="undeafen");}
 static bool? State(AutomationElement button){
  if(button==null)return null;
  try{
   object pattern;bool? toggled=null;
   if(button.TryGetCurrentPattern(TogglePattern.Pattern,out pattern)){var state=((TogglePattern)pattern).Current.ToggleState;if(state!=ToggleState.Indeterminate)toggled=state==ToggleState.On;}
   return ResolveState(button.Current.Name,toggled);
  }catch{return null;}
 }
 // The cached button's state, or null when none is cached or it is gone (no tree walk).
 static bool? CachedMuted(){
  AutomationElement mute;lock(cache)mute=cachedMute;
  var state=State(mute);
  if(!state.HasValue&&mute!=null)lock(cache){if(cachedMute==mute)cachedMute=cachedDeafen=null;}
  return state;
 }
 static void FindIfMissing(){if(CachedMuted()==null&&gate.Wait(0)){try{Locate();}catch{}finally{gate.Release();}}}
 // Presses the cached mute button. False when there is none (Discord hidden) or it could not be pressed.
 static bool ClickCached(){
  AutomationElement mute;lock(cache)mute=cachedMute;if(mute==null)return false;
  try{
   object pattern;
   if(mute.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)){((InvokePattern)pattern).Invoke();return true;}
   if(mute.TryGetCurrentPattern(TogglePattern.Pattern,out pattern)){((TogglePattern)pattern).Toggle();return true;}
  }catch{lock(cache){if(cachedMute==mute)cachedMute=cachedDeafen=null;}}
  return false;
 }
 static bool IsRunning(){
  foreach(var name in new[]{"Discord","DiscordPTB","DiscordCanary"}){var found=Process.GetProcessesByName(name);bool any=found.Length>0;foreach(var p in found)p.Dispose();if(any)return true;}
  return false;
 }
 // Finds Discord's mute and deafen buttons. Names are fetched in the same call as the buttons.
 static void Locate(){
  var processes=new HashSet<uint>();foreach(var name in new[]{"Discord","DiscordPTB","DiscordCanary"})foreach(var p in Process.GetProcessesByName(name))using(p)processes.Add((uint)p.Id);
  var windows=new List<IntPtr>();EnumWindows((h,l)=>{uint pid;GetWindowThreadProcessId(h,out pid);if(processes.Contains(pid)&&IsWindowVisible(h))windows.Add(h);return true;},IntPtr.Zero);
  var request=new CacheRequest();request.Add(AutomationElement.NameProperty);request.AutomationElementMode=AutomationElementMode.Full;
  foreach(var window in windows){
   AutomationElementCollection buttons;
   try{using(request.Activate())buttons=AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));}catch{continue;}
   AutomationElement mute=null,deafen=null;
   foreach(AutomationElement button in buttons){string name=Identify(button.Cached.Name);if(name=="mute"||name=="unmute")mute=button;else if(name=="deafen"||name=="undeafen")deafen=button;}
   if(mute==null)continue;
   lock(cache){cachedMute=mute;cachedDeafen=deafen;}
   return;
  }
 }
 static DiscordVoiceState Read(string action){
  if(!IsRunning()){lock(cache){cachedMute=cachedDeafen=null;lastMuted=null;}return new DiscordVoiceState{error="Discord isn't running."};}
  if(CachedMuted()==null)Locate();
  AutomationElement mute,deafen;lock(cache){mute=cachedMute;deafen=cachedDeafen;}
  if(mute==null){
   if(action=="deafen")return new DiscordVoiceState{error="Open Discord to deafen; its voice controls aren't accessible while it is hidden."};
   bool? guess;lock(cache)guess=lastMuted;
   // Hidden in the tray or on another workspace: the mute shortcut still works.
   return new DiscordVoiceState{available=true,muted=guess};
  }
  if(action=="deafen"){
   object pattern;
   if(deafen!=null&&deafen.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))((InvokePattern)pattern).Invoke();
   else throw new InvalidOperationException();
  }
  var muted=State(mute);
  if(muted.HasValue&&!Settling)lock(cache)lastMuted=muted;
  return new DiscordVoiceState{available=true,muted=muted,deafened=State(deafen)};
 }
 static bool AnyModifierDown(){return new[]{0x10,0x11,0x12,0x5B,0x5C,0x78}.Any(key=>(GetAsyncKeyState(key)&0x8000)!=0);}
 static void PressShortcut(){
  // Discord handles this global shortcut without activating its window.
  foreach(byte key in new byte[]{0x11,0x12,0x10,0x78})keybd_event(key,0,0,UIntPtr.Zero);
  foreach(byte key in new byte[]{0x78,0x10,0x12,0x11})keybd_event(key,0,2,UIntPtr.Zero);
 }
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc callback,IntPtr data);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
}
