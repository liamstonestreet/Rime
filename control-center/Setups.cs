using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

/// <summary>A whole bar as one file (.rimesetup): look, widgets, layout and optionally the wallpaper.</summary>
sealed class Setup {
 public string Name,Path;public bool HasWallpaper;
 public AppearanceSettings Look;public RiceSettings Bar;
 public Dictionary<string,string> Colors=new Dictionary<string,string>(); // for its preview only
 public string Key {get{return key??(key=SetupFile.Fingerprint(this));}}string key;
}

/// <summary>
/// Reads and writes setup files: a zip with setup.json, and wallpaper and preview pictures when included, or
/// setup.json on its own. Files come from other people, so only the settings listed here are
/// read, every value is validated, and nothing in a file can name a path, an app or a command.
/// </summary>
static class SetupFile {
 public const string Extension=".rimesetup";const string Format="rime-setup";const int Version=1,MaxName=40;
 const long MaxFile=48L*1024*1024,MaxJson=512*1024,MaxPicture=40L*1024*1024;
 // What a setup carries. Anything about this PC or its owner stays out (Private); a check keeps the two lists complete.
 internal static readonly string[] Shared={"fontFamily","guiScale","frost","blur","brightness","surfaceContrast","transparency","wallpaperColors","grain","radius","edgeStyle","edgeWidth","motion","motionStyle","indicatorStyle","wallpaperIndicatorStyle","borderWidth","mediaPlayerHeight","mediaStyle","ribbonSensitivity","calendarCompact","centerWidth","centerMaxHeight","centerAnimation","notificationAnimation","frame","barLook","barStyle","barMarginLeft","barMarginRight","barMarginTop","workspaceShape","workspaceShow","workspaceSize","workspaceGap","notchShadowStrength","notchShadowBlur","notchShadowDrop","notchShadowSide","paletteMode","customPalette"};
 internal static readonly string[] Private={"wallpaperPalettes","discordColorSync","discordMaterial","discordGlassTint","discordGlassBlur","discordGlassGrain","discordAccent","discordCustomColor","fontRevision","appWindowTint","appWindowTintRich","appWindowTintExcluded","notificationShortcut","lockScreenSync","lockScreenBlur","syncCorners"};
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=(int)MaxJson*2,RecursionLimit=32};}

 public static string CleanName(string name){name=Regex.Replace(name??"",@"[\p{C}\s]+"," ").Trim();if(name.Length>MaxName)name=name.Substring(0,MaxName).Trim();return name;}
 /// <summary>What is on screen now.</summary>
 public static Setup Current(string name){
  var look=BarAppearance.Settings.Copy();
  // Edits made to one wallpaper's colors are filed under its path; carry the colors themselves instead.
  if(look.paletteMode=="adjusted"&&BarAppearance.Palette!=null){look.paletteMode="custom";look.customPalette=new Dictionary<string,string>(BarAppearance.Palette);}
  var setup=new Setup{Name=CleanName(name),Look=CleanLook(look),Bar=CleanBar(RiceSettings.Load())};
  foreach(var role in new[]{"Surface","Accent","Text"}){var c=ControlCenterTheme.Current.Color(role);setup.Colors[role]=String.Format("#{0:x2}{1:x2}{2:x2}",c.R,c.G,c.B);}
  return setup;
 }
 static AppearanceSettings CleanLook(AppearanceSettings look){
  var clean=new AppearanceSettings();CopyShared(look,clean);
  // A font is only ever a name: WPF would otherwise accept a location, even one on another computer.
  if(!Regex.IsMatch(clean.fontFamily??"",@"^[\p{L}\p{N}][\p{L}\p{N} ._'&()+-]{0,79}$"))clean.fontFamily=new AppearanceSettings().fontFamily;
  var known=WallpaperPalette.Defaults();clean.customPalette=clean.paletteMode=="custom"&&clean.customPalette!=null?clean.customPalette.Where(p=>known.ContainsKey(p.Key)&&PaletteOptions.Valid(p.Value)).ToDictionary(p=>p.Key,p=>p.Value.ToLowerInvariant()):null;
  if(clean.paletteMode=="adjusted")clean.paletteMode="wallpaper";
  clean.Normalize();return clean;
 }
 internal static void CopyShared(AppearanceSettings from,AppearanceSettings to){
  foreach(var name in Shared){var property=typeof(AppearanceSettings).GetProperty(name);var value=property.GetValue(from,null);
   if(name=="customPalette"){if(from.paletteMode!="custom")continue;if(value!=null)value=new Dictionary<string,string>((Dictionary<string,string>)value);} // otherwise the user's own custom colors stay for later
   property.SetValue(to,value,null);}
 }
 static RiceSettings CleanBar(RiceSettings bar){
  var clean=new RiceSettings();foreach(var key in RiceSettings.Keys)clean.Enabled[key]=bar.Enabled[key];clean.Enabled["clock"]=true;
  clean.Layout=BarLayoutDocument.Parse(bar.Layout??new BarLayoutDocument{left=bar.left,right=bar.right});clean.left=clean.Layout.left;clean.right=clean.Layout.right;return clean;
 }
 static Dictionary<string,object> Document(Setup setup){
  var json=Json();var all=json.Deserialize<Dictionary<string,object>>(json.Serialize(setup.Look));
  return new Dictionary<string,object>{{"format",Format},{"version",Version},{"name",setup.Name},{"appearance",Shared.Where(k=>all[k]!=null).ToDictionary(k=>k,k=>all[k])},{"widgets",json.DeserializeObject(setup.Bar.Json())},{"colors",setup.Colors}};
 }
 /// <summary>Equal for setups that make the same bar, whatever they are called.</summary>
 internal static string Fingerprint(Setup setup){var document=Document(setup);var text=new StringBuilder();Sorted(document["appearance"],text);Sorted(document["widgets"],text);using(var sha=SHA1.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-","");}
 static void Sorted(object value,StringBuilder text){
  var map=value as IDictionary;var list=value as IEnumerable;
  if(map!=null){text.Append('{');foreach(var key in map.Keys.Cast<string>().OrderBy(k=>k,StringComparer.Ordinal)){text.Append(key).Append(':');Sorted(map[key],text);text.Append(',');}text.Append('}');}
  else if(list!=null&&!(value is string)){text.Append('[');foreach(var item in list){Sorted(item,text);text.Append(',');}text.Append(']');}
  else text.Append(Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture));
 }

 public static void Write(Setup setup,string path,byte[] wallpaper,byte[] preview){
  string temp=path+".tmp";
  try{
   using(var zip=ZipFile.Open(Fresh(temp),ZipArchiveMode.Create)){
    Add(zip,"setup.json",Encoding.UTF8.GetBytes(Json().Serialize(Document(setup))));if(wallpaper!=null){Add(zip,"wallpaper.jpg",wallpaper);if(preview!=null)Add(zip,"preview.jpg",preview);}}
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static string Fresh(string path){if(File.Exists(path))File.Delete(path);return path;}
 static void Add(ZipArchive zip,string name,byte[] data){using(var stream=zip.CreateEntry(name,name.EndsWith(".jpg")?CompressionLevel.NoCompression:CompressionLevel.Optimal).Open())stream.Write(data,0,data.Length);}
 static bool Zipped(string path){using(var file=Open(path))return file.ReadByte()=='P'&&file.ReadByte()=='K';}
 static FileStream Open(string path){return File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);}
 /// <summary>One named entry, or null. Sizes written in the file are not trusted; reading stops at the limit.</summary>
 static byte[] Entry(string path,string name,long limit){
  if(!Zipped(path))return null;
  using(var file=Open(path))using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){var entry=zip.GetEntry(name);if(entry==null)return null;using(var stream=entry.Open())return Limited(stream,limit);}
 }
 static byte[] Limited(Stream stream,long limit){var memory=new MemoryStream();var buffer=new byte[65536];int read;while((read=stream.Read(buffer,0,buffer.Length))>0){if(memory.Length+read>limit)throw new InvalidDataException("The file is too large.");memory.Write(buffer,0,read);}return memory.ToArray();}
 public static byte[] Wallpaper(string path){return Entry(path,"wallpaper.jpg",MaxPicture);}
 public static byte[] Preview(string path){return Entry(path,"preview.jpg",2*1024*1024);}

 /// <summary>Reads and validates a setup; throws with a message fit to show.</summary>
 public static Setup Read(string path){
  const string wrong="This is not a Rime setup file.";
  try{
   if(new FileInfo(path).Length>MaxFile)throw new InvalidDataException("The file is too large.");
   bool picture=false;byte[] data;
   if(Zipped(path)){data=Entry(path,"setup.json",MaxJson);using(var file=Open(path))using(var zip=new ZipArchive(file,ZipArchiveMode.Read))picture=zip.GetEntry("wallpaper.jpg")!=null;}
   else using(var file=Open(path))data=Limited(file,MaxJson);
   if(data==null)throw new InvalidDataException(wrong);
   var json=Json();var document=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(data).TrimStart('\ufeff'));object value;
   if(document==null||!document.TryGetValue("format",out value)||value as string!=Format)throw new InvalidDataException(wrong);
   if(!document.TryGetValue("version",out value)||!(value is int)||(int)value<1)throw new InvalidDataException(wrong);
   if((int)value>Version)throw new InvalidDataException("This setup was made with a newer version of Rime. Update Rime to use it.");
   object appearance,widgets,name,colors;if(!document.TryGetValue("appearance",out appearance)||!(appearance is IDictionary)||!document.TryGetValue("widgets",out widgets)||!(widgets is IDictionary))throw new InvalidDataException(wrong);
   var known=((Dictionary<string,object>)appearance).Where(p=>Shared.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value);
   document.TryGetValue("name",out name);string title=CleanName(name as string);if(title.Length==0)title=CleanName(System.IO.Path.GetFileNameWithoutExtension(path));
   var setup=new Setup{Name=title,Path=path,HasWallpaper=picture,Look=CleanLook(json.ConvertToType<AppearanceSettings>(known)),Bar=CleanBar(RiceSettings.Parse(json.Serialize(widgets)))};
   if(document.TryGetValue("colors",out colors)&&colors is IDictionary)foreach(var role in new[]{"Surface","Accent","Text"}){object hex;if(((Dictionary<string,object>)colors).TryGetValue(role,out hex)&&PaletteOptions.Valid(hex as string))setup.Colors[role]=(string)hex;}
   return setup;
  }catch(InvalidDataException error){throw new InvalidDataException(error.Message.StartsWith("Th")?error.Message:wrong);}
  catch(IOException){throw;}
  catch(UnauthorizedAccessException){throw;}
  catch(Exception){throw new InvalidDataException(wrong);}
 }

 /// <summary>A picture redrawn as JPEG: no larger than a 4K screen, and without the camera and location details photos carry.</summary>
 internal static byte[] Picture(Func<Stream> open,int width,int quality){
  int pixels;using(var stream=open())pixels=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0].PixelWidth;
  using(var stream=open()){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;if(pixels>width)image.DecodePixelWidth=width;image.StreamSource=stream;image.EndInit();image.Freeze();
   var encoder=new JpegBitmapEncoder{QualityLevel=quality};encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(image,System.Windows.Media.PixelFormats.Bgr24,null,0)));using(var result=new MemoryStream()){encoder.Save(result);return result.ToArray();}}
 }
}

/// <summary>The saved setups, and switching between them.</summary>
static class SetupLibrary {
 public const string UnsavedName="Unsaved changes";
 internal static string Folder=Path.Combine(AppCatalog.Folder,"setups");
 internal static Func<string> CurrentWallpaper=WallpaperSource.Windows;internal static Func<string,Task> ApplyWallpaper=DesktopWallpaper.Apply;
 internal static Func<List<string>> Images=()=>WallpaperSwitcher.Images(WallpaperSettings.Load().ImageFolder());
 static string WallpaperFolder {get{return Path.Combine(Folder,"wallpapers");}}
 /// <summary>True for a wallpaper that came with a setup and is not in the wallpaper library.</summary>
 public static bool OwnsWallpaper(string path){return path!=null&&String.Equals(Path.GetDirectoryName(path),WallpaperFolder,StringComparison.OrdinalIgnoreCase)&&File.Exists(path);}
 public static event Action Changed; // a setup was added, replaced, removed or applied (UI thread)
 public static event Action Applied;
 static string applied; // the file last applied, to tell identical setups apart
 static readonly System.Threading.SemaphoreSlim switching=new System.Threading.SemaphoreSlim(1);
 static readonly Dictionary<string,Tuple<long,long,Setup>> read=new Dictionary<string,Tuple<long,long,Setup>>(StringComparer.OrdinalIgnoreCase);
 static void Raise(Action handler){if(handler!=null)handler();}

 /// <summary>Saved setups by name (what was unsaved last). Unreadable files are skipped.</summary>
 public static List<Setup> All(){return Load().OrderBy(s=>s.Name==UnsavedName).ThenBy(s=>s.Name,StringComparer.CurrentCultureIgnoreCase).ToList();}
 static IEnumerable<Setup> Load(){
  if(!Directory.Exists(Folder))yield break;
  foreach(var path in Directory.GetFiles(Folder,"*"+SetupFile.Extension)){Setup setup=null;
   try{var info=new FileInfo(path);Tuple<long,long,Setup> known;if(read.TryGetValue(path,out known)&&known.Item1==info.LastWriteTimeUtc.Ticks&&known.Item2==info.Length)setup=known.Item3;else{setup=SetupFile.Read(path);read[path]=Tuple.Create(info.LastWriteTimeUtc.Ticks,info.Length,setup);}}catch(Exception e){WallpaperSwitcher.Log("setup "+Path.GetFileName(path)+": "+e.Message);}
   if(setup!=null)yield return setup;}
 }
 /// <summary>The setup in use, or null when the bar has changes no setup holds.</summary>
 public static Setup InUse(List<Setup> all){var now=SetupFile.Current("").Key;return all.FirstOrDefault(s=>s.Path==applied&&s.Key==now)??all.FirstOrDefault(s=>s.Key==now);}
 static string FileFor(string name){
  var safe=Regex.Replace(new string(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'-':c).ToArray()),@"[. ]+$","");if(safe.Length==0||Regex.IsMatch(safe,@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)",RegexOptions.IgnoreCase))safe="Setup "+safe;
  Directory.CreateDirectory(Folder);var path=Path.Combine(Folder,safe+SetupFile.Extension);for(int i=2;File.Exists(path);i++)path=Path.Combine(Folder,safe+" "+i+SetupFile.Extension);return path;
 }
 static string FreeName(string name,List<Setup> all){var result=name;for(int i=2;all.Any(s=>String.Equals(s.Name,result,StringComparison.CurrentCultureIgnoreCase));i++)result=SetupFile.CleanName(name.Substring(0,Math.Min(name.Length,36)))+" "+i;return result;}
 static Task Store(Setup setup,string path,bool wallpaper){
  string source=wallpaper?CurrentWallpaper():null;
  return Task.Run(()=>{byte[] picture=null,preview=null;if(source!=null&&File.Exists(source)){picture=SetupFile.Picture(()=>File.OpenRead(source),3840,92);preview=SetupFile.Picture(()=>new MemoryStream(picture),480,85);}SetupFile.Write(setup,path,picture,preview);});
 }
 /// <summary>Saves the current bar under a new name.</summary>
 public static async Task<Setup> Save(string name,bool wallpaper){
  name=SetupFile.CleanName(name);if(name.Length==0)throw new InvalidOperationException("Give the setup a name first.");if(String.Equals(name,UnsavedName,StringComparison.CurrentCultureIgnoreCase)||All().Any(s=>String.Equals(s.Name,name,StringComparison.CurrentCultureIgnoreCase)))throw new InvalidOperationException("There is already a setup called "+name+". Choose another name, or use Update on that one.");
  var setup=SetupFile.Current(name);var path=FileFor(name);await Store(setup,path,wallpaper);applied=path;Raise(Changed);return setup;
 }
 /// <summary>Replaces a saved setup with the current bar, keeping its name and whether it has a wallpaper.</summary>
 public static async Task Update(Setup setup){await Store(SetupFile.Current(setup.Name),setup.Path,setup.HasWallpaper);applied=setup.Path;Raise(Changed);}
 public static void Delete(Setup setup){File.Delete(setup.Path);read.Remove(setup.Path);Raise(Changed);}
 /// <summary>Checks a file from someone else and adds it to the library, rewritten so it holds nothing but what was checked.</summary>
 public static async Task<Setup> Import(string file){
  var setup=await Task.Run(()=>SetupFile.Read(file));setup.Name=FreeName(setup.Name==UnsavedName?"Imported setup":setup.Name,All());var path=FileFor(setup.Name);
  await Task.Run(()=>{byte[] picture=null,preview=null;if(setup.HasWallpaper){var data=SetupFile.Wallpaper(file);try{picture=SetupFile.Picture(()=>new MemoryStream(data),3840,92);}catch(Exception){throw new InvalidDataException("The wallpaper in this setup could not be read.");}preview=SetupFile.Picture(()=>new MemoryStream(picture),480,85);}SetupFile.Write(setup,path,picture,preview);});
  Raise(Changed);return All().First(s=>s.Path==path);
 }
 public static Task Export(Setup setup,string file){return Task.Run(()=>SetupFile.Write(setup,file,SetupFile.Wallpaper(setup.Path),SetupFile.Preview(setup.Path)));}

 /// <summary>Switches the bar to a setup. A bar no setup holds is kept first, as "Unsaved changes".</summary>
 public static async Task Apply(Setup setup){
  await switching.WaitAsync();
  try{
   byte[] picture=setup.HasWallpaper?await Task.Run(()=>SetupFile.Wallpaper(setup.Path)):null; // before "Unsaved changes" can be replaced
   var all=All();if(InUse(all)==null){var unsaved=all.FirstOrDefault(s=>s.Name==UnsavedName);await Store(SetupFile.Current(UnsavedName),unsaved!=null?unsaved.Path:FileFor(UnsavedName),setup.HasWallpaper);}
   var from=BarAppearance.Settings;bool slides=from.barLook!=setup.Look.barLook;int ms=(int)Motion.Ms(150);
   if(slides&&ms>0&&System.Windows.SystemParameters.ClientAreaAnimation){int way=Array.IndexOf(AppearanceSettings.BarLooks,setup.Look.barLook)>Array.IndexOf(AppearanceSettings.BarLooks,from.barLook)?1:-1;MediaBridge.Broadcast("{\"barSlide\":{\"way\":"+way+",\"ms\":"+ms+"}}");await Task.Delay(ms+20);} // as the style picker does
   var bar=RiceSettings.Load();foreach(var key in RiceSettings.Keys)bar.Enabled[key]=setup.Bar.Enabled[key];bar.Layout=BarLayoutDocument.Parse(setup.Bar.Layout);bar.left=bar.Layout.left;bar.right=bar.Layout.right;bar.Save();
   MediaBridge.Broadcast(bar.Json()); // now, with the new look, rather than at the next poll
   BarAppearance.Update(s=>SetupFile.CopyShared(setup.Look,s));applied=setup.Path;Raise(Applied);Raise(Changed);
   if(picture!=null)await UseWallpaper(picture);
  }finally{switching.Release();}
 }
 static async Task UseWallpaper(byte[] picture){
  var folder=WallpaperFolder;string path=null;
  // The user's own copy of the same picture is better: the original quality, and the wallpaper picker knows it.
  await Task.Run(()=>{path=PictureMatch.Find(picture,Images());if(path!=null)return;Directory.CreateDirectory(folder);string id;using(var sha=SHA1.Create())id=BitConverter.ToString(sha.ComputeHash(picture)).Replace("-","").Substring(0,16).ToLowerInvariant();path=Path.Combine(folder,id+".jpg");if(!File.Exists(path)){File.WriteAllBytes(path+".tmp",picture);File.Move(path+".tmp",path);}});
  var previous=CurrentWallpaper();if(String.Equals(previous,path,StringComparison.OrdinalIgnoreCase))return;
  await ApplyWallpaper(path);
  // Pictures are unpacked from their setups when needed, so only the ones in use are kept here.
  if(Directory.Exists(folder))foreach(var old in Directory.GetFiles(folder))if(!String.Equals(old,path,StringComparison.OrdinalIgnoreCase)&&!String.Equals(old,previous,StringComparison.OrdinalIgnoreCase))try{File.Delete(old);}catch{}
 }
}

/// <summary>Finds a setup's wallpaper among the user's images. Setups hold a fresh JPEG without its file name, so pictures are compared by how they look.</summary>
static class PictureMatch {
 const int Side=32;
 static readonly System.Collections.Concurrent.ConcurrentDictionary<string,byte[]> seen=new System.Collections.Concurrent.ConcurrentDictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase); // 3 KB for each image compared
 public static string Find(byte[] picture,List<string> images){
  int width,height;byte[] wanted;try{Size(()=>new MemoryStream(picture),out width,out height);wanted=Small(()=>new MemoryStream(picture));}catch{return null;}
  var scores=new double[images.Count];
  Parallel.For(0,images.Count,new ParallelOptions{MaxDegreeOfParallelism=Math.Max(1,Math.Min(4,Environment.ProcessorCount/2))},i=>{
   scores[i]=double.MaxValue;try{int w,h;Func<Stream> open=()=>File.OpenRead(images[i]);Size(open,out w,out h);
    if(Math.Min(w,3840)!=width||Math.Abs((double)w/h-(double)width/height)>.01)return; // setups keep the size, up to 3840 wide
    var stamp=images[i]+"|"+File.GetLastWriteTimeUtc(images[i]).Ticks;byte[] small;if(!seen.TryGetValue(stamp,out small))seen[stamp]=small=Small(open);scores[i]=Difference(wanted,small);}catch{}});
  int best=-1;for(int i=0;i<scores.Length;i++)if(scores[i]<3&&(best<0||scores[i]<scores[best]))best=i;return best<0?null:images[best];
 }
 static void Size(Func<Stream> open,out int width,out int height){using(var stream=open()){var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];width=frame.PixelWidth;height=frame.PixelHeight;}}
 static byte[] Small(Func<Stream> open){
  using(var stream=open()){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=image.DecodePixelHeight=Side;image.StreamSource=stream;image.EndInit();
   var pixels=new byte[Side*Side*3];new FormatConvertedBitmap(image,System.Windows.Media.PixelFormats.Bgr24,null,0).CopyPixels(pixels,Side*3,0);return pixels;}
 }
 /// <summary>Average difference per color channel, out of 255.</summary>
 static double Difference(byte[] a,byte[] b){long sum=0;for(int i=0;i<a.Length;i++)sum+=Math.Abs(a[i]-b[i]);return (double)sum/a.Length;}
}
