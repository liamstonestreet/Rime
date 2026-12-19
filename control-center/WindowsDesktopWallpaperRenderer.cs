using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed class WindowsDesktopWallpaperRenderer:IWallpaperPlatform {
 public System.Drawing.Rectangle[] Screens {get{return System.Windows.Forms.Screen.AllScreens.Select(screen=>screen.Bounds).ToArray();}}
 public string Style {get{return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallpaperStyle","10") as string;}}
 public IWallpaperFadeCover CreateCover(System.Drawing.Rectangle bounds,System.Drawing.Bitmap picture){return new CoverWindow(bounds,picture);}
 public Task Present(){return Task.Run(()=>{DwmFlush();});}
 public Task Wait(int ms){return Task.Delay(ms);}
 public Task<ThemeTransitionData> BeginTheme(string path){return BarAppearance.BeginWallpaper(path);}
 public void EndTheme(){BarAppearance.EndWallpaper();DiscordMaterialSync.Queue();}
 public void Warm(string path){BarAppearance.WarmWallpaperLook(path);}
 public Task Commit(string path){return Task.Run(()=>{if(!SystemParametersInfo(0x14,0,path,3))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());LockScreenWallpaper.Queue(path);});}
 public Task Animate(IList<IWallpaperFadeCover> covers,ThemeTransitionData timeline,CancellationToken cancellation){return WallpaperFadeAnimator.Run(covers,timeline,cancellation);}
 public void Log(string message){WallpaperSwitcher.Log(message);}
 public WallpaperImage[] Build(string path,System.Drawing.Rectangle[] screens,string style){
  int sourceWidth,sourceHeight;
  using(var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   var header=BitmapFrame.Create(input,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);sourceWidth=header.PixelWidth;sourceHeight=header.PixelHeight;
  }
  double need=screens.Max(b=>Math.Max(b.Width/(double)sourceWidth,b.Height/(double)sourceHeight))*sourceWidth;
  var decoded=ScaledDecode.Load(path,(int)Math.Ceiling(Math.Min(sourceWidth,need)));
  var bgra=new FormatConvertedBitmap(decoded,PixelFormats.Pbgra32,null,0);
  using(var source=new System.Drawing.Bitmap(bgra.PixelWidth,bgra.PixelHeight,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
   var bits=source.LockBits(new System.Drawing.Rectangle(0,0,source.Width,source.Height),System.Drawing.Imaging.ImageLockMode.WriteOnly,source.PixelFormat);
   try{bgra.CopyPixels(Int32Rect.Empty,bits.Scan0,bits.Stride*bits.Height,bits.Stride);}finally{source.UnlockBits(bits);}
   var result=new List<WallpaperImage>();try{foreach(var b in screens){
    var picture=new System.Drawing.Bitmap(b.Width,b.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
    try{using(var g=System.Drawing.Graphics.FromImage(picture)){
     g.Clear(System.Drawing.Color.Black);
     g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
     g.DrawImage(source,Place(style,source.Width,source.Height,b.Width,b.Height));
    }}catch{picture.Dispose();throw;}
    result.Add(new WallpaperImage{Bounds=b,Picture=picture});
   }return result.ToArray();}catch{foreach(var cover in result)cover.Picture.Dispose();throw;}
  }
 }
 internal static System.Drawing.RectangleF Place(string style,double iw,double ih,int w,int h){
  if(style=="2")return new System.Drawing.RectangleF(0,0,w,h);
  bool fill=style!="6"&&style!="0";
  double scale=style=="6"?Math.Min(w/iw,h/ih):style=="0"?1:Math.Max(w/iw,h/ih),sw=iw*scale,sh=ih*scale;
  return new System.Drawing.RectangleF((float)((w-sw)/2),(float)((h-sh)/(fill?3:2)),(float)sw,(float)sh);
 }

 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SystemParametersInfo(int action,int param,string value,int flags);
 [DllImport("dwmapi.dll")]static extern int DwmFlush();
}

// Coalesced, short-lived integration work after the native wallpaper transition.
static class DiscordMaterialSync {
 static readonly object gate=new object();static bool running,pending,stopped;static string lastKey;
 public static string Status {get {if(!BarAppearance.Settings.discordColorSync)return "Discord theme sync is off. No Discord theme is required to use Rime.";return FindTheme()!=null?"Material theme found. Colors, corners and the selected background sync after Apply or wallpaper changes. Choose Material to restore the normal background.":"Material theme not found in the Equicord, Vencord, Vesktop or Equibop themes folders. Sync will safely skip it; your Discord client is unchanged.";}}
 // Finds the installed Material Discord theme whatever the file is called (the official download is
 // Material-Discord.theme.css). Picks the most recently changed copy across the client mods' themes folders.
 internal static string FindTheme(){
  string roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);string best=null;DateTime newest=DateTime.MinValue;
  foreach(var client in new[]{"Equicord","Vencord","Vesktop","equibop"}){
   string folder=Path.Combine(roaming,client,"themes");if(!Directory.Exists(folder))continue;
   string[] files;try{files=Directory.GetFiles(folder,"*.css");}catch{continue;}
   foreach(var file in files){try{
    string name=Path.GetFileName(file).ToLowerInvariant();bool match=name.Replace("-","").Replace("_","").Replace(" ","").StartsWith("materialdiscord");
    if(!match){using(var reader=new StreamReader(file)){var head=new char[600];int count=reader.Read(head,0,head.Length);match=System.Text.RegularExpressions.Regex.IsMatch(new string(head,0,count),@"@name\s+Material[\s-]*Discord",System.Text.RegularExpressions.RegexOptions.IgnoreCase);}}
    if(!match)continue;var changed=File.GetLastWriteTimeUtc(file);if(best==null||changed>newest){best=file;newest=changed;}
   }catch{}}
  }
  return best;
 }
 internal static string SyncKey(System.Collections.Generic.Dictionary<string,string> palette,AppearanceSettings settings){return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(palette)+settings.discordAccent+settings.discordCustomColor+"|radius="+settings.radius+"|material="+settings.discordMaterial+"|tint="+settings.discordGlassTint+"|blur="+settings.discordGlassBlur+"|grain="+settings.discordGlassGrain+"|wallpaper="+WallpaperKey();}
 static string WallpaperKey(){var path=BarAppearance.Wallpaper??WallpaperSource.Current();try{return path+"|"+(path==null?0:File.GetLastWriteTimeUtc(path).Ticks);}catch{return path??"";}}
 public static void Queue(bool force=false){var settings=BarAppearance.Settings;if(!settings.discordColorSync||PaletteOptions.Previewing)return;var palette=BarAppearance.Palette;string key=SyncKey(palette,settings);lock(gate){if(stopped||(!force&&key==lastKey))return;lastKey=key;pending=true;if(running)return;running=true;}Task.Run((Action)Run);}
 public static void Stop(){lock(gate){stopped=true;pending=false;}}
 static void Run(){while(true){lock(gate){if(stopped||!pending){running=false;return;}pending=false;}
  try{
   string script=Path.Combine(AppCatalog.Folder,@"integrations\discord\sync-material.ps1");
   string theme=FindTheme();
   if(!File.Exists(script)||theme==null||!File.Exists(theme))continue;
   var settings=BarAppearance.Settings;if(!settings.discordColorSync)continue;
   string palette=Path.Combine(AppCatalog.Folder,"wallpaper-theme.json");
   string material=DiscordGlassMaterial.Prepare(settings,BarAppearance.Wallpaper??WallpaperSource.Current(),BarAppearance.Palette);
   string rounding=" -Roundedness "+settings.radius.ToString(System.Globalization.CultureInfo.InvariantCulture)+" -GlassFile \""+material+"\" -AppearanceFile \""+Path.Combine(AppCatalog.Folder,"bar-appearance.json")+"\"";
   string accent=settings.discordAccent=="secondary"?"--nord-7":"--nord-8";string extra=settings.discordAccent=="custom"&&PaletteOptions.Valid(settings.discordCustomColor)?" -AccentHex \""+settings.discordCustomColor+"\"":" -AccentKey \""+accent+"\"";
   if(BarAppearance.Palette==null&&settings.discordAccent!="custom")extra=" -SkipAccent";
   var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -ExecutionPolicy Bypass -File \""+script+"\" -Once -ThemeFile \""+theme+"\" -PaletteFile \""+palette+"\""+extra+rounding){UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden};
   System.Diagnostics.Process process;
   lock(gate){if(stopped){running=false;return;}process=System.Diagnostics.Process.Start(info);}
   using(process){if(!process.WaitForExit(15000)){process.Kill();WallpaperSwitcher.Log("Discord Material sync timed out");}else if(process.ExitCode!=0)WallpaperSwitcher.Log("Discord Material sync failed: "+process.ExitCode);}
  }catch(Exception error){WallpaperSwitcher.Log("Discord Material sync: "+error.Message);}
 }}
}
