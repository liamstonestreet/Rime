using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

/// <summary>One copied thing. Pictures are kept as PNG, so a screenshot costs kilobytes instead of megabytes.</summary>
sealed class Clip {public string Id,Text;public byte[] Picture;public string[] Files;public ImageSource Thumb;public int Width,Height;public DateTime At;
 public long Bytes {get{return Picture!=null?Picture.Length+10000:Text!=null?Text.Length*2L:Files.Sum(f=>f.Length*2L);}}
 public bool Same(Clip other){return Text!=null?Text==other.Text:Files!=null?other.Files!=null&&Files.SequenceEqual(other.Files):other.Picture!=null&&Picture.SequenceEqual(other.Picture);}
}

/// <summary>
/// /clip: what you copied since Rime started. Only ever in memory: never written to disk, gone on restart.
/// Anything a password manager marks as private is skipped, by the same marks Windows' own history obeys.
/// </summary>
static class ClipHistory {
 const int MostItems=100;const long MostBytes=24*1024*1024;static readonly List<Clip> items=new List<Clip>();static IntPtr window;static bool listening;static int reading,version;static Dispatcher home;
 public static event Action Changed;public static IntPtr Target; // The window to paste into; zero when Spotlight was opened from the bar.
 public static bool On {get{return SpotlightSettings.Current.clipboardHistory;}}
 public static void Start(IntPtr handle){window=handle;home=Dispatcher.CurrentDispatcher;Apply();}
 public static void Apply(){if(window==IntPtr.Zero)return;if(On&&!listening){listening=AddClipboardFormatListener(window);Read();}else if(!On){if(listening){RemoveClipboardFormatListener(window);listening=false;}version++;items.Clear();}}
 public static void Message(int message){if(message==0x31D&&listening)Read();}
 // Another program's clipboard can answer slowly, so it is read on its own thread and never holds up the bar.
 static void Read(){
  int mine=++version;if(Interlocked.Exchange(ref reading,1)==1)return;var thread=new Thread(()=>{Clip found=null;int seen=mine;try{Thread.Sleep(90);seen=Volatile.Read(ref version);for(int i=0;i<4;i++)try{found=Take(Clipboard.GetDataObject());break;}catch(COMException){Thread.Sleep(60);}}catch{}finally{Interlocked.Exchange(ref reading,0);}
   home.BeginInvoke(new Action(()=>{if(!On)return;if(found!=null)Add(found);if(seen!=version)Read();}));});thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();
 }
 internal static bool Private(IDataObject data){
  if(data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing",false)||data.GetDataPresent("Clipboard Viewer Ignore",false))return true;if(!data.GetDataPresent("CanIncludeInClipboardHistory",false))return false;
  var stream=data.GetData("CanIncludeInClipboardHistory",false) as Stream;if(stream==null)return true;var flag=new byte[4];int got=stream.Read(flag,0,4);return got<1||flag.Take(got).All(b=>b==0);
 }
 internal static Clip Take(IDataObject data){
  if(data==null||Private(data))return null;var clip=new Clip{Id=Guid.NewGuid().ToString("N"),At=DateTime.Now};
  if(data.GetDataPresent(DataFormats.FileDrop)){clip.Files=data.GetData(DataFormats.FileDrop) as string[];return clip.Files==null||clip.Files.Length==0?null:clip;}
  if(data.GetDataPresent(DataFormats.UnicodeText)){clip.Text=data.GetData(DataFormats.UnicodeText) as string;if(!String.IsNullOrWhiteSpace(clip.Text))return clip.Text.Length>1000000?null:clip;clip.Text=null;}
  if(!data.GetDataPresent(DataFormats.Bitmap))return null;var picture=data.GetData(DataFormats.Bitmap) as BitmapSource;if(picture==null)return null;
  var flat=new FormatConvertedBitmap(picture,PixelFormats.Bgr32,null,0);clip.Width=flat.PixelWidth;clip.Height=flat.PixelHeight;var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(flat));using(var memory=new MemoryStream()){png.Save(memory);clip.Picture=memory.ToArray();}
  if(clip.Picture.Length>MostBytes/2)return null;double scale=Math.Min(1,72.0/Math.Max(clip.Width,clip.Height));var small=new TransformedBitmap(flat,new ScaleTransform(scale,scale));var thumb=new WriteableBitmap(small);thumb.Freeze();clip.Thumb=thumb;return clip;
 }
 internal static void Add(Clip clip){items.RemoveAll(i=>i.Same(clip));items.Insert(0,clip);while(items.Count>MostItems||items.Count>1&&items.Sum(i=>i.Bytes)>MostBytes)items.RemoveAt(items.Count-1);if(Changed!=null)Changed();}
 public static void Clear(){items.Clear();version++;if(Changed!=null)Changed();}
 internal static int Count {get{return items.Count;}}
 static string Ago(DateTime at){var t=DateTime.Now-at;return t.TotalSeconds<60?"Just now":t.TotalMinutes<60?(int)t.TotalMinutes+" min ago":WhenText.Day(at,DateTime.Now);}
 static string OneLine(string text){text=Regex.Replace(text.Length>400?text.Substring(0,400):text,@"\s+"," ").Trim();return text.Length>140?text.Substring(0,140)+"\u2026":text;}
 public static SpotlightResult[] Rows(string arg){
  if(!On)return new[]{ToolCommands.Row("Clipboard history is off","Turn it on in Control Center > Configure > Spotlight",Glyph.Clipboard,"hint","")};var rows=new List<SpotlightResult>();
  foreach(var clip in items){string name,detail,glyph;if(clip.Text!=null){name=OneLine(clip.Text);int lines=clip.Text.Trim().Count(c=>c=='\n')+1;detail=lines>1?lines+" lines":Regex.IsMatch(name,@"^https?://\S+$")?"Link":"Text";glyph=detail=="Link"?Glyph.Link:Glyph.Text;}else if(clip.Files!=null){name=String.Join(", ",clip.Files.Take(3).Select(Path.GetFileName));detail=clip.Files.Length==1?"File":clip.Files.Length+" files";glyph=Glyph.File;}else{name="Picture";detail=clip.Width+" \u00d7 "+clip.Height;glyph=Glyph.Image;}
   if(arg.Length>0&&(name+" "+detail+" "+(clip.Text??"")).IndexOf(arg,StringComparison.CurrentCultureIgnoreCase)<0)continue;var row=ToolCommands.Row(name,detail+"  \u00b7  "+Ago(clip.At),glyph,"clip",clip.Id);row.Thumb=clip.Thumb;rows.Add(row);if(rows.Count==58)break;}
  if(rows.Count==0)return new[]{arg.Length>0?ToolCommands.Row("Nothing copied matches that","Try fewer letters",Glyph.Clipboard,"hint",""):ToolCommands.Row("Nothing copied yet","Things you copy show up here until Rime restarts",Glyph.Clipboard,"hint","")};
  if(arg.Length==0)rows.Add(ToolCommands.Confirm(ToolCommands.Row("Clear clipboard history","It is only in memory, and clears on its own when Rime restarts",Glyph.Bin,"clipclear","all"),"Press Enter again to clear all "+items.Count,null));return rows.ToArray();
 }
 internal static bool Copy(string id){
  var clip=items.FirstOrDefault(i=>i.Id==id);if(clip==null)return false;if(clip.Text!=null)return Ui.CopyText(clip.Text);var data=new DataObject();
  if(clip.Files!=null){var files=new System.Collections.Specialized.StringCollection();files.AddRange(clip.Files);data.SetFileDropList(files);}else{var decoder=new PngBitmapDecoder(new MemoryStream(clip.Picture),BitmapCreateOptions.None,BitmapCacheOption.OnLoad);data.SetImage(decoder.Frames[0]);data.SetData("PNG",new MemoryStream(clip.Picture));}
  for(int i=0;i<4;i++)try{Clipboard.SetDataObject(data,true);return true;}catch(COMException){Thread.Sleep(25);}return false;
 }
 /// <summary>Copies the item, then pastes it where you were typing. From the bar there is no such place, so it only copies.</summary>
 public static async void Use(string id){
  var target=Target;Target=IntPtr.Zero;if(!Copy(id)){ToolToast.Show(Glyph.Warning,"Could not copy it","The clipboard is busy. Try again.");return;}
  if(target!=IntPtr.Zero&&IsWindow(target)){if(ForegroundWindow.Current!=target)ForegroundWindow.Take(target);await System.Threading.Tasks.Task.Delay(60);if(ForegroundWindow.Current==target&&Paste())return;}
  ToolToast.Show(Glyph.Clipboard,"Copied","Press Ctrl+V to paste it.",null,2.5);
 }
 static bool Paste(){
  // A key still held down would turn Ctrl+V into something else.
  foreach(int key in new[]{0x10,0x12,0x5B,0x5C})if((GetAsyncKeyState(key)&0x8000)!=0)return false;var keys=new[]{Key(0x11,false),Key(0x56,false),Key(0x56,true),Key(0x11,true)};return SendInput((uint)keys.Length,keys,Marshal.SizeOf(typeof(INPUT)))==keys.Length;
 }
 static INPUT Key(ushort code,bool up){return new INPUT{type=1,key=new KEYBDINPUT{code=code,flags=up?2u:0}};}
 internal static int InputSize {get{return Marshal.SizeOf(typeof(INPUT));}}
 [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT{public ushort code,scan;public uint flags,time;public IntPtr extra;public uint pad1,pad2;}
 [StructLayout(LayoutKind.Sequential)] struct INPUT{public uint type;public KEYBDINPUT key;}
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,INPUT[] inputs,int size);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
 [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
}
