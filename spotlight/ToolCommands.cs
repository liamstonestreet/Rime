using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>The slash commands that open a tool: how each reads in the list, and what Enter does.</summary>
static class ToolCommands {
 public static readonly string[][] All={
  new[]{"/fetchvid","Download a video or its sound, from your browser tab or a link","mp3"},
  new[]{"/clip","Find and paste something you copied","link"},new[]{"/timer","Start a countdown","10m pasta"},new[]{"/remind","Get a reminder at a set time","5pm call mom"},new[]{"/note","Save a quick note to a text file","buy milk"},
  new[]{"/record","Record part of the screen as MP4 or GIF",""},new[]{"/compress","Shrink a video to fit a size limit","10mb"},
  new[]{"/ocr","Copy text from anywhere on the screen",""},new[]{"/color","Pick a color from the screen",""},new[]{"/mictest","Record five seconds of your mic and hear it back",""},new[]{"/qr","Turn a link or text into a QR code","your link"},
  new[]{"/kill","Close an app that is stuck","Discord"},new[]{"/port","See what is using a port, and stop it","3000"}
 };
 /// <summary>Every slash command's icon, all from the Windows icon font.</summary>
 public static string Icon(string command){
  switch(command){
   case "/fetchvid":return Glyph.Video;case "/clip":return Glyph.Clipboard;case "/timer":return Glyph.Timer;case "/remind":return Glyph.Bell;case "/note":return Glyph.Note;case "/record":return Glyph.Record;case "/compress":return Glyph.Compress;
   case "/ocr":return Glyph.Text;case "/color":return Glyph.Color;case "/qr":return Glyph.Code;case "/mictest":return Glyph.Mic;case "/kill":return Glyph.Kill;case "/port":return Glyph.Port;
   case "/apps":return "\uE71D";case "/calc":return "\uE8EF";case "/files":return Glyph.File;case "/folders":return Glyph.Folder;case "/windows":return "\uE7C4";case "/web":return Glyph.Globe;case "/settings":return "\uE713";case "/copy":return Glyph.Copy;
   case "/home":return "\uE80F";case "/desktop":return "\uE7F4";case "/documents":return "\uE8F1";case "/downloads":return Glyph.Download;case "/recycle":return Glyph.Bin;case "/date":return "\uE787";case "/time":return "\uE823";
   case "/openall":return "\uE8A7";case "/closeall":return "\uE711";case "/refresh":return "\uE72C";case "/reload":return "\uE777";case "/lock":return "\uE72E";case "/help":return "\uE897";
  }return null;
 }
 // Ending a program or a timer takes two presses. The first turns the row into the question.
 static string armed;static DateTime armedAt;
 public static bool NeedsConfirm(string kind){return kind=="kill"||kind=="port"||kind=="unremind"||kind=="clipclear";}
 /// <summary>True on the second Enter for the same row, but not when one long press repeats.</summary>
 public static bool Confirmed(SpotlightResult row){var age=(DateTime.UtcNow-armedAt).TotalSeconds;if(armed==row.Key&&age<8){if(age<.25)return false;armed=null;return true;}armed=row.Key;armedAt=DateTime.UtcNow;return false;}
 public static void Disarm(){armed=null;}
 internal static SpotlightResult Confirm(SpotlightResult row,string question,string detail){if(armed==row.Key&&(DateTime.UtcNow-armedAt).TotalSeconds<8){row.Name=question;if(detail!=null)row.Detail=detail;}return row;}
 /// <summary>These lists change by themselves, so they redraw while they are open.</summary>
 public static bool Live(string query){int space=query.IndexOf(' ');var name=(space<0?query:query.Substring(0,space)).ToLowerInvariant();return name=="/kill"||name=="/port"||name=="/timer"||name=="/remind"||name=="/clip"||name=="/fetchvid";}
 internal static SpotlightResult Row(string name,string detail,string glyph,string kind,string value){var row=SpotlightSearch.Result(name,detail,kind,value);row.Glyph=glyph;return row;}
 /// <summary>Rows for a tool command, or null when the command is not one. On its own, a command is titled by its name.</summary>
 public static SpotlightResult[] Rows(string command,string arg){
  switch(command){
   case "/fetchvid":string link,format;if(!FetchWindow.Parse(arg,out link,out format))return new[]{Row("Paste a video link, or a format like mp3","Try /fetchvid mp3, or /fetchvid with a link",Glyph.Video,"hint","")};
    var rows=new List<SpotlightResult>{Row(arg.Length==0?command:format==null?"Fetch video":"Download as "+VideoPlan.Label(format),link!=null?BrowserPage.Host(link)+(format==null?"  \u00b7  Choose the format next":"  \u00b7  Starts right away"):(arg.Length==0?"Download a video from":"From")+" your open browser tab, or a link you copied",Glyph.Video,"fetchvid",arg)};
    foreach(var job in VideoJob.Active)rows.Add(Row(job.Title,job.Progress.Stage+(job.Progress.Value>0?"  \u00b7  "+Math.Floor(job.Progress.Value*100)+"%":""),Glyph.Download,"fetchjob",job.Plan.Temp));return rows.ToArray();
   case "/clip":return ClipHistory.Rows(arg);case "/timer":return Reminders.Rows(true,arg);case "/remind":return Reminders.Rows(false,arg);case "/note":return Notes.Rows(arg);case "/kill":return ProcessTools.KillRows(arg);case "/port":return ProcessTools.PortRows(arg);
   case "/record":return new[]{ScreenRecorder.Recording?Row(command,"Stop recording and save it to Videos > Rime",Glyph.Stop,"record",""):Row(command,"Record an area you drag over, or click for the whole screen. No sound.",Glyph.Record,"record","")};
   case "/compress":double? size=arg.Length==0?null:CompressWindow.ParseSize(arg);if(arg.Length>0&&!size.HasValue)return new[]{Row("Add a size, like 10mb","The largest file you want",Glyph.Compress,"hint","")};
    return new[]{Row(size.HasValue?"Compress video to under "+size.Value.ToString("0.##")+" MB":command,(size.HasValue?"The":"Shrink the")+" video selected in File Explorer, or choose one next",Glyph.Compress,"compress",arg)};
   case "/ocr":return new[]{Row(command,"Copy text you drag over, even in pictures and videos",Glyph.Text,"ocr","")};
   case "/color":return new[]{Row(command,"Pick a color from the screen and copy its hex code",Glyph.Color,"color","")};
   case "/mictest":return new[]{Row(command,"Record five seconds of your mic and hear it back",Glyph.Mic,"mictest","")};
   case "/qr":if(arg.Length>0)return new[]{Row("Make a QR code",arg,Glyph.Code,"qr",arg)};return new[]{Row("QR code for what you copied","Uses the link or text on your clipboard",Glyph.Code,"qrclip",""),Row("QR code for your browser tab","Uses the page open in your browser",Glyph.Code,"qrpage","")};
  }return null;
 }
 /// <summary>Handled without leaving Spotlight, so the list can show the change.</summary>
 public static bool Stays(string kind){return kind=="unremind"||kind=="clipclear";}
 public static bool Runs(string kind){return kind=="fetchvid"||kind=="fetchjob"||kind=="record"||kind=="compress"||kind=="ocr"||kind=="color"||kind=="mictest"||kind=="qr"||kind=="qrclip"||kind=="qrpage"||kind=="clip"||kind=="clipclear"||kind=="timer"||kind=="remind"||kind=="unremind"||kind=="note"||kind=="noteopen"||kind=="kill"||kind=="port";}
 /// <summary>Starts a tool once Spotlight has left the screen, so it is never in a capture.</summary>
 public static async void Run(string kind,string value){
  try{switch(kind){
   case "fetchvid":string link,format;FetchWindow.Parse(value,out link,out format);FetchWindow.Open(link,format);return;
   case "fetchjob":var job=VideoJob.Active.FirstOrDefault(j=>j.Plan.Temp==value);if(job!=null)FetchWindow.Show(job);return;
   case "clip":ClipHistory.Use(value);return;case "clipclear":ClipHistory.Clear();return;case "timer":Reminders.Begin(true,value);return;case "remind":Reminders.Begin(false,value);return;case "unremind":Reminders.Remove(value);return;
   case "note":Notes.Save(value);return;case "noteopen":Ui.Open(Notes.FileName);return;case "kill":ProcessTools.Kill(value);return;case "port":ProcessTools.EndPort(value);return;
   case "record":ScreenRecorder.Start();return;case "compress":CompressWindow.Open(value.Length==0?null:CompressWindow.ParseSize(value),null);return;case "ocr":ScreenText.Start();return;case "color":ScreenColor.Start();return;case "mictest":MicTestWindow.Open();return;case "qr":QrWindow.Open(value);return;
   case "qrclip":var text=System.Windows.Clipboard.ContainsText()?System.Windows.Clipboard.GetText().Trim():"";if(text.Length==0)ToolToast.Show(Glyph.Clipboard,"Nothing to use on the clipboard","Copy a link or some text first, or type it after /qr.");else QrWindow.Open(text);return;
   case "qrpage":var page=(await BrowserPage.Open()).FirstOrDefault();if(page==null)ToolToast.Show(Glyph.Globe,"No open web page found","Open the page in your browser, or type a link after /qr.");else QrWindow.Open(page);return;
  }}catch(Exception e){ToolToast.Show(Glyph.Warning,"That didn't work",e.Message);}
 }
}
