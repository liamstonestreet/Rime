using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
static class QuickActionChecks {
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 public static void Run(){
  string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"quick-action-fixtures-"+Guid.NewGuid().ToString("N"));
  var launch=QuickActions.Launch;
  try{
   string file=QuickActions.Reflection(folder,new DateTime(2026,10,31,23,59,0));Check(Path.GetFileName(file)=="2026-10-31.md","Reflection date must use the local day's invariant yyyy-MM-dd name");
   File.WriteAllText(file,"Existing reflection must survive.");
   Parallel.For(0,12,i=>QuickActions.Reflection(folder,new DateTime(2026,10,31)));
   Check(File.ReadAllText(file)=="Existing reflection must survive."&&Directory.GetFiles(folder).Length==1,"Repeated and concurrent clicks must never overwrite or duplicate a reflection");
   QuickActions.Reflection(folder,new DateTime(2026,11,1));Check(Directory.GetFiles(folder).Length==2,"Midnight must select a new daily note");
   string special=Path.Combine(folder,"A & B note.md"),uri=QuickActions.NoteUri(special);Check(uri.StartsWith("obsidian://open?path=")&&uri.Contains("%20")&&uri.Contains("%26")&&Uri.UnescapeDataString(uri.Substring(21))==Path.GetFullPath(special),"Obsidian URI must safely encode the full note path");
   int launches=0;string opened=null;QuickActions.Launch=value=>{launches++;opened=value;};
   var reply=MediaBridge.Receive("quick-action:github");Check(opened=="https://github.com/"&&reply.Contains("\"ok\":true"),"GitHub must use the fixed URL and the shell's default-browser handler");
   MediaBridge.Receive("quick-action:not-an-action");Check(launches==1,"Unknown actions must never launch an arbitrary URI");
  }finally{QuickActions.Launch=launch;if(Directory.Exists(folder)){foreach(var f in Directory.GetFiles(folder))File.Delete(f);Directory.Delete(folder);}}
  foreach(var label in new[]{"Mute","Mute (Ctrl+Shift+M)","Unmute microphone"})Check(DiscordVoice.Identify(label)!=null,"Discord mute control not recognized");
  Check(DiscordVoice.Identify("Undeafen (Ctrl+Shift+D)")=="undeafen"&&DiscordVoice.Identify("Mute channel")==null&&DiscordVoice.Identify("Mute server")==null,"Discord controls must exclude unrelated channel/server mute buttons");
  Check(DiscordVoice.ResolveState("Mute",true)==true&&DiscordVoice.ResolveState("Deafen",true)==true&&DiscordVoice.ResolveState("Unmute",false)==false&&DiscordVoice.ResolveState("Undeafen",null)==true,"Actual Discord toggle state must take precedence over a static button name");
  foreach(bool microphone in new[]{true,false}){
   var path=new System.Windows.Shapes.Path();var label=new System.Windows.Controls.TextBlock();var row=new System.Windows.Controls.StackPanel();row.Children.Add(new System.Windows.Controls.Border{Child=path});row.Children.Add(label);var button=new System.Windows.Controls.Button{Content=row};
   QuickActions.PaintVoiceRow(button,microphone,false);int normal=System.Windows.Media.PathGeometry.CreateFromGeometry(path.Data).Figures.Count;
   QuickActions.PaintVoiceRow(button,microphone,true);Check(label.Text==(microphone?"Unmute microphone":"Undeafen audio")&&System.Windows.Media.PathGeometry.CreateFromGeometry(path.Data).Figures.Count==normal+1,"Disabled voice state must show the inverse action and a slashed icon");
   QuickActions.PaintVoiceRow(button,microphone,false);Check(label.Text==(microphone?"Mute microphone":"Deafen audio")&&System.Windows.Media.PathGeometry.CreateFromGeometry(path.Data).Figures.Count==normal,"Restoring voice state must remove the slash and restore the action label");
  }
  Task.Run(async()=>{
   var query=DiscordVoice.Query;var running=DiscordVoice.Running;var modifiers=DiscordVoice.ModifiersDown;var press=DiscordVoice.Press;var read=DiscordVoice.ReadMuted;var confirmed=DiscordVoice.Confirmed;var find=DiscordVoice.Find;var click=DiscordVoice.Click;
   var started=new ManualResetEventSlim();var release=new ManualResetEventSlim();Task<DiscordVoiceState> first=null;
   try{
    DiscordVoice.Query=action=>{started.Set();release.Wait();return new DiscordVoiceState{available=true,muted=true,deafened=false};};
    first=DiscordVoice.Run("status");Check(started.Wait(1000),"Discord worker did not start");var busy=await DiscordVoice.Run("deafen");Check(!busy.available&&!String.IsNullOrEmpty(busy.error),"Repeated Discord reads must not accumulate UIA workers");
    // Mute presses Discord's button at once and predicts the result, even while a slow read is running.
    int presses=0,clicks=0;bool muted=false;DiscordVoice.Running=()=>true;DiscordVoice.ModifiersDown=()=>false;DiscordVoice.Find=()=>{};DiscordVoice.Click=()=>{clicks++;muted=!muted;return true;};DiscordVoice.Press=()=>presses++;DiscordVoice.ReadMuted=()=>muted;
    var confirm=new TaskCompletionSource<DiscordVoiceState>();DiscordVoice.Confirmed=state=>confirm.TrySetResult(state);
    var watch=System.Diagnostics.Stopwatch.StartNew();var toggled=await DiscordVoice.Run("mute");
    Check(watch.ElapsedMilliseconds<250&&clicks==1&&presses==0&&toggled.available&&toggled.muted==true&&toggled.error==null,"Mute must send the shortcut at once and predict the new state, even while a read is running");
    Check(await Task.WhenAny(confirm.Task,Task.Delay(2000))==confirm.Task&&confirm.Task.Result.muted==true&&confirm.Task.Result.error==null,"Mute must be confirmed from Discord's button");
    release.Set();Check((await first).muted==true,"Discord result state lost");
    // Hidden Discord: the button is unreachable, so the shortcut is sent. One Discord ignores (no Toggle Mute keybind) is reported, not assumed.
    var ignored=new TaskCompletionSource<DiscordVoiceState>();DiscordVoice.Confirmed=state=>ignored.TrySetResult(state);DiscordVoice.Click=()=>false;
    var unconfirmed=await DiscordVoice.Run("mute");Check(unconfirmed.muted==false&&presses==1,"Hidden Discord must fall back to the shortcut and predict unmuted");
    Check(await Task.WhenAny(ignored.Task,Task.Delay(3000))==ignored.Task&&!String.IsNullOrEmpty(ignored.Task.Result.error)&&ignored.Task.Result.muted==true,"An ignored mute shortcut must produce an honest error and the real state");
    DiscordVoice.Running=()=>false;var closed=await DiscordVoice.Run("mute");Check(!closed.available&&presses==1&&clicks==1,"Mute must not press keys or buttons when Discord is closed");
    DiscordVoice.Query=action=>{throw new InvalidOperationException();};var failure=await DiscordVoice.Run("status");Check(!failure.available&&!String.IsNullOrEmpty(failure.error),"Inaccessible Discord must produce an honest error");
   }finally{release.Set();if(first!=null)first.GetAwaiter().GetResult();DiscordVoice.Query=query;DiscordVoice.Running=running;DiscordVoice.ModifiersDown=modifiers;DiscordVoice.Press=press;DiscordVoice.ReadMuted=read;DiscordVoice.Confirmed=confirmed;DiscordVoice.Find=find;DiscordVoice.Click=click;started.Dispose();release.Dispose();}
  }).GetAwaiter().GetResult();
  Console.WriteLine("PASS: daily reflection naming, midnight, concurrent reopen without overwrite, encoded Obsidian URI, default-browser GitHub routing and bounded/error-safe Discord actions. No real notes/apps/voice settings changed.");
 }
}
