using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Threading;

/// <summary>One countdown or reminder. Times are UTC ticks, so sleep, restarts and clock changes don't move them.</summary>
sealed class Reminder {
 public string id="",text="";public bool timer,rung;public long due,length;
 [ScriptIgnore] public DateTime Due {get{return new DateTime(due,DateTimeKind.Utc).ToLocalTime();}}
 [ScriptIgnore] public TimeSpan Left {get{return new DateTime(due,DateTimeKind.Utc)-DateTime.UtcNow;}}
 [ScriptIgnore] public string Title {get{return text.Length>0?text:timer?"Timer":"Reminder";}}
}

/// <summary>/timer and /remind. Kept in reminders.json beside the helpers, so they outlive a reload or a restart.</summary>
static class Reminders {
 static List<Reminder> items=new List<Reminder>();static readonly DispatcherTimer clock=new DispatcherTimer();static readonly Dictionary<string,ToolToast> alerts=new Dictionary<string,ToolToast>();static bool started;
 internal static string FileName=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"reminders.json");internal static Action<Reminder,bool> Alert=ShowAlert;
 public static event Action Changed;
 public static Reminder[] Waiting(bool timers){return items.Where(i=>i.timer==timers&&!i.rung).OrderBy(i=>i.due).ToArray();}
 public static Reminder Find(string id){return items.FirstOrDefault(i=>i.id==id);}
 public static void Start(){Load();clock.Tick+=delegate{Check();};started=true;foreach(var item in items.Where(i=>i.rung))Alert(item,true);Check();if(Changed!=null)Changed();}
 /// <summary>The running timers for the bar's countdown. It gets the end time once and counts down by itself.</summary>
 public static string Running(){return new JavaScriptSerializer().Serialize(new{timers=Waiting(true).Select(i=>new{id=i.id,text=i.text,due=(i.due-epoch)/TimeSpan.TicksPerMillisecond}).ToArray()});}
 static readonly long epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).Ticks;
 internal static void Load(){items=new List<Reminder>();try{if(File.Exists(FileName))items=new JavaScriptSerializer().Deserialize<List<Reminder>>(File.ReadAllText(FileName)).Where(i=>i!=null&&!String.IsNullOrEmpty(i.id)&&i.due>0&&i.due<DateTime.MaxValue.Ticks).ToList();foreach(var item in items)item.text=item.text??"";}catch{try{File.Copy(FileName,FileName+".bad",true);}catch{}}}
 static bool Save(){bool ok=true;try{JsonFile.Write(FileName,new JavaScriptSerializer().Serialize(items));}catch{ok=false;}if(Changed!=null)Changed();return ok;}
 public static Reminder Add(bool timer,string text,DateTime dueLocal,TimeSpan length,out bool saved){var item=new Reminder{id=Guid.NewGuid().ToString("N"),timer=timer,text=text,due=dueLocal.ToUniversalTime().Ticks,length=length.Ticks};items.Add(item);saved=Save();Check();return item;}
 public static void Remove(string id){ToolToast toast;if(alerts.TryGetValue(id,out toast)){alerts.Remove(id);if(toast!=null&&!toast.Leaving)toast.Dismiss();}if(items.RemoveAll(i=>i.id==id)>0)Save();Schedule();}
 static void Snooze(Reminder item,int minutes){alerts.Remove(item.id);item.rung=false;item.due=DateTime.UtcNow.AddMinutes(minutes).Ticks;Save();Schedule();}
 /// <summary>Rings everything that is due. Called at least every 30 seconds, which also catches a PC that just woke up.</summary>
 internal static void Check(){
  var due=items.Where(i=>!i.rung&&i.Left<=TimeSpan.FromMilliseconds(50)).OrderBy(i=>i.due).ToArray();foreach(var item in due)item.rung=true;if(due.Length>0)Save();foreach(var item in due)Alert(item,item.Left<TimeSpan.FromMinutes(-2));Schedule();
 }
 static void Schedule(){clock.Stop();if(!started)return;var next=items.Where(i=>!i.rung).OrderBy(i=>i.due).FirstOrDefault();if(next==null)return;clock.Interval=TimeSpan.FromMilliseconds(Math.Max(30,Math.Min(30000,next.Left.TotalMilliseconds)));clock.Start();}
 static void ShowAlert(Reminder item,bool late){
  string detail=late?"Was due "+WhenText.Day(item.Due,DateTime.Now).ToLowerInvariant():item.timer?WhenText.Span(TimeSpan.FromTicks(item.length))+" timer finished":"Reminder  \u00b7  "+item.Due.ToString("t");string id=item.id;
  alerts[id]=ToolToast.Show(item.timer?Glyph.Timer:Glyph.Bell,item.text.Length>0?item.text:"Time's up",detail,null,0,new ToastAction("+5 min",()=>Snooze(item,5)),new ToastAction("Done",()=>{alerts.Remove(id);Remove(id);}));
  if(!late)Sound(item.timer?"Alarm01.wav":"Windows Notify Calendar.wav");
 }
 static void Sound(string name){if(ToolToast.Silent)return;try{var file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Media",name);if(File.Exists(file))new System.Media.SoundPlayer(file).Play();else System.Media.SystemSounds.Exclamation.Play();}catch{}}

 // ---- rows and actions
 public static SpotlightResult[] Rows(bool timer,string arg){
  var now=DateTime.Now;string kind=timer?"timer":"remind",glyph=timer?Glyph.Timer:Glyph.Bell;
  if(arg.Length>0){string label;
   if(timer){TimeSpan length;if(!WhenText.Timer(arg,out length,out label))return new[]{ToolCommands.Row("Add a length, like 10m","Try 10m pasta, 1h30m or 25:00",glyph,"hint","")};return new[]{ToolCommands.Row("Start a "+WhenText.Span(length)+" timer"+(label.Length>0?" for "+label:""),"Ends "+Lower(WhenText.Day(now+length,now)),glyph,kind,arg)};}
   DateTime due;if(!WhenText.Reminder(arg,now,out due,out label))return new[]{ToolCommands.Row("Add a time that's still ahead","Try 5pm, in 20m, tomorrow 9am, friday at 3 or dec 28 2pm",glyph,"hint","")};
   if(label.Length==0)return new[]{ToolCommands.Row("What should I remind you about?",WhenText.Day(due,now)+"  \u00b7  Keep typing",glyph,"hint","")};
   return new[]{ToolCommands.Row("Remind me: "+label,WhenText.Day(due,now)+"  \u00b7  in "+WhenText.Span(due-now),glyph,kind,arg)};
  }
  var rows=Waiting(timer).Select(item=>ToolCommands.Confirm(ToolCommands.Row(item.Title,timer?Ui.Clock(Math.Ceiling(item.Left.TotalSeconds))+" left  \u00b7  Enter to cancel it":WhenText.Day(item.Due,now)+"  \u00b7  Enter to cancel it",glyph,"unremind",item.id),"Press Enter again to cancel "+item.Title,null)).ToList();
  rows.Add(timer?ToolCommands.Row("/timer",rows.Count==0?"Start a countdown. Type how long, like 10m pasta":"Start another. Type how long, like 10m pasta",glyph,"hint",""):ToolCommands.Row("/remind",rows.Count==0?"Get a reminder. Type when and what, like 5pm call mom":"Add another. Type when and what, like 5pm call mom",glyph,"hint",""));return rows.ToArray();
 }
 static string Lower(string text){return text.StartsWith("Today at ")?text.Substring(6):text.StartsWith("Tomorrow")?"t"+text.Substring(1):text;}
 public static void Begin(bool timer,string arg){
  var now=DateTime.Now;string label;Reminder item;bool saved;string title,detail;
  if(timer){TimeSpan length;if(!WhenText.Timer(arg,out length,out label))return;item=Add(true,label,now+length,length,out saved);title=(label.Length>0?label+": ":"")+WhenText.Span(length)+" timer started";detail="Ends "+Lower(WhenText.Day(now+length,now));}
  else{DateTime due;if(!WhenText.Reminder(arg,now,out due,out label)||label.Length==0){ToolToast.Show(Glyph.Warning,"That time has just passed","Try again with a later time.");return;}item=Add(false,label,due,TimeSpan.Zero,out saved);title="Reminder set: "+label;detail=WhenText.Day(due,now);}
  if(!saved)detail+=". It couldn't be saved, so it won't survive a restart.";ToolToast.Show(timer?Glyph.Timer:Glyph.Bell,title,detail,new ToastAction("Undo",()=>Remove(item.id)));
 }
}

/// <summary>/note: one plain Markdown file in Documents, newest day last, easy to open anywhere.</summary>
static class Notes {
 internal static string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Rime notes.md");
 static DateTime read;static string[] recent=new string[0];
 public static string Append(string text,DateTime now){
  text=Regex.Replace(text,@"\s+"," ").Trim();string day="## "+now.ToString("yyyy-MM-dd"),old=File.Exists(FileName)?File.ReadAllText(FileName):"";var last=Regex.Matches(old,@"(?m)^## \d{4}-\d\d-\d\d(?=\r?$)");
  string added=(old.Length==0?"# Notes\r\n":old.EndsWith("\n")?"":"\r\n")+(last.Count>0&&last[last.Count-1].Value==day?"":"\r\n"+day+"\r\n\r\n")+"- "+now.ToString("HH:mm")+" "+text+"\r\n";File.AppendAllText(FileName,added,new UTF8Encoding(false));return added;
 }
 /// <summary>Takes back the last addition, but only if nothing was written after it.</summary>
 public static bool Undo(string added){var all=File.ReadAllText(FileName);if(!all.EndsWith(added,StringComparison.Ordinal))return false;all=all.Substring(0,all.Length-added.Length);if(all.Length==0)File.Delete(FileName);else File.WriteAllText(FileName,all,new UTF8Encoding(false));return true;}
 internal static string[] Recent(){try{if(!File.Exists(FileName)){recent=new string[0];read=DateTime.MinValue;return recent;}var changed=File.GetLastWriteTimeUtc(FileName);if(changed!=read){recent=File.ReadAllLines(FileName).Where(l=>Regex.IsMatch(l,@"^- \d\d:\d\d \S")||l.StartsWith("## ")).ToArray();read=changed;}}catch{}return recent;}
 public static SpotlightResult[] Rows(string arg){
  if(arg.Length>0)return new[]{ToolCommands.Row("Save note",arg,Glyph.Note,"note",arg)};var rows=new List<SpotlightResult>();string day="";
  foreach(var line in Recent()){if(line.StartsWith("## ")){day=line.Substring(3);continue;}DateTime at;string when=DateTime.TryParse(day+" "+line.Substring(2,5),System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out at)?WhenText.Day(at,DateTime.Now):day;rows.Add(ToolCommands.Row(line.Substring(8),when+"  \u00b7  Enter to copy",Glyph.Note,"copy",line.Substring(8)));}
  rows.Reverse();rows=rows.Take(20).ToList();if(File.Exists(FileName))rows.Insert(0,ToolCommands.Row("Open your notes","Documents > Rime notes.md",Glyph.File,"noteopen",""));else rows.Add(ToolCommands.Row("/note","Type a note to save it in Documents > Rime notes.md",Glyph.Note,"hint",""));return rows.ToArray();
 }
 public static void Save(string text){
  try{var added=Append(text,DateTime.Now);ToolToast.Show(Glyph.Note,"Note saved",text,new ToastAction("Undo",()=>{try{if(!Undo(added))ToolToast.Show(Glyph.Warning,"The file changed since then","Open it to remove the note yourself.",new ToastAction("Open",()=>Ui.Open(FileName)));}catch(Exception e){ToolToast.Show(Glyph.Warning,"Could not undo it",e.Message);}}),new ToastAction("Open",()=>Ui.Open(FileName)));}
  catch(Exception e){ToolToast.Show(Glyph.Warning,"The note was not saved",e.Message,null,12,new ToastAction("Copy it",()=>Ui.CopyText(text)),new ToastAction("Try again",()=>Save(text)));}
 }
}
