using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;

/// <summary>
/// Reads the address shown in open browser windows through Windows' accessibility interface, only when a
/// command asks for it. Nothing is stored. Background tabs are not visible to it.
/// </summary>
static class BrowserPage {
 static readonly string[] browsers={"chrome","msedge","brave","vivaldi","opera","firefox","zen","librewolf","waterfox","floorp","helium","dia","arc","thorium","chromium","comet"};
 static readonly string[] videoHosts={"youtube.com","youtu.be","vimeo.com","twitch.tv","tiktok.com","dailymotion.com","soundcloud.com","bandcamp.com","instagram.com","facebook.com","x.com","twitter.com","reddit.com","bilibili.com","streamable.com","ted.com"};
 /// <summary>A web address from an address bar (which hides "https://"), or null for a search or anything else.</summary>
 public static string Clean(string value){
  value=(value??"").Trim();if(value.Length<4||value.Length>2000||value.Any(c=>Char.IsWhiteSpace(c)||Char.IsControl(c)))return null;
  if(!Regex.IsMatch(value,@"^[a-z][a-z0-9+.-]*:",RegexOptions.IgnoreCase)||Regex.IsMatch(value,@"^[a-z0-9.-]+:\d",RegexOptions.IgnoreCase))value="https://"+value;Uri uri;
  if(!Uri.TryCreate(value,UriKind.Absolute,out uri)||uri.Scheme!="https"&&uri.Scheme!="http"||uri.UserInfo.Length>0||uri.Host.IndexOf('.')<1)return null;return uri.AbsoluteUri;
 }
 public static string Host(string address){try{var host=new Uri(address).Host.ToLowerInvariant();return host.StartsWith("www.")?host.Substring(4):host.StartsWith("m.")?host.Substring(2):host;}catch{return "";}}
 static bool Is(string host,string site){return host==site||host.EndsWith("."+site);}
 /// <summary>The YouTube video in an address, or null. The id also gives the preview picture before yt-dlp answers.</summary>
 public static string YouTubeId(string address){var host=Host(address);var match=Is(host,"youtu.be")?Regex.Match(address,@"youtu\.be/([\w-]{11})"):Is(host,"youtube.com")?Regex.Match(address,@"(?:[?&]v=|/shorts/|/live/|/embed/)([\w-]{11})"):Match.Empty;return match.Success?match.Groups[1].Value:null;}
 /// <summary>How likely an address is to be a video: 3 a YouTube video, 2 a page on a video site, 1 any page, 0 none.</summary>
 public static int Rank(string address){if(address==null)return 0;if(YouTubeId(address)!=null)return 3;var host=Host(address);Uri uri=new Uri(address);return videoHosts.Any(s=>Is(host,s))&&uri.AbsolutePath.Length>1&&!(Is(host,"youtube.com")&&!uri.AbsolutePath.StartsWith("/playlist"))?2:1;}
 /// <summary>Addresses of the visible tabs, front window first.</summary>
 public static Task<string[]> Open(){
  var work=Task.Run(()=>{var pages=new List<string>();foreach(var window in Windows())try{
    var bar=AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.IsValuePatternAvailableProperty,true)));
    if(bar==null)continue;var address=Clean(((ValuePattern)bar.GetCurrentPattern(ValuePattern.Pattern)).Current.Value);if(address!=null&&!pages.Contains(address))pages.Add(address);
   }catch{}return pages.ToArray();});
  return Task.WhenAny(work,Task.Delay(1800)).ContinueWith(t=>work.IsCompleted&&!work.IsFaulted?work.Result:new string[0]);
 }
 static List<IntPtr> Windows(){var list=new List<IntPtr>();EnumWindows((h,l)=>{int cloaked;var name=new StringBuilder(80);if(IsWindowVisible(h)&&!(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&(cloaked&~2)!=0)&&GetWindowTextLength(h)>0&&GetClassName(h,name,80)>0&&(name.ToString().StartsWith("Chrome_WidgetWin")||name.ToString()=="MozillaWindowClass")){uint pid;GetWindowThreadProcessId(h,out pid);if(browsers.Contains(ProcessList.Name(pid).ToLowerInvariant()))list.Add(h);}return list.Count<12;},IntPtr.Zero);return list;}
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr l);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int size);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int size);
}
