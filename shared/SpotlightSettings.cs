using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

sealed class SpotlightSettings {
 public bool shortcutEnabled=true,searchApps=true,searchWindows=true,automaticFiles=true,webFallback=true,calculator=true,clipboardHistory=true;
 public int maxResults=12,width=720;
 public string webEngine="google";
 public string[] fileRoots={"Desktop","Documents","Downloads"};
 public static SpotlightSettings Current=Load();
 static string FileName {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"spotlight-settings.json");}}
 public void Normalize(){maxResults=Math.Max(5,Math.Min(20,maxResults));width=Math.Max(480,Math.Min(1000,width));if(webEngine!="bing"&&webEngine!="duckduckgo")webEngine="google";fileRoots=(fileRoots??new string[0]).Where(p=>!String.IsNullOrWhiteSpace(p)).Select(p=>p.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToArray();}
 public static SpotlightSettings Load(){try{var settings=new JavaScriptSerializer().Deserialize<SpotlightSettings>(File.ReadAllText(FileName));settings.Normalize();return settings;}catch{return new SpotlightSettings();}}
 public void Save(){Normalize();var json=new JavaScriptSerializer().Serialize(this);File.WriteAllText(FileName+".tmp",json);if(File.Exists(FileName))File.Replace(FileName+".tmp",FileName,null);else File.Move(FileName+".tmp",FileName);Current=this;}
 public string[] Roots(){return fileRoots.Select(p=>p.Equals("Desktop",StringComparison.OrdinalIgnoreCase)?Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory):p.Equals("Documents",StringComparison.OrdinalIgnoreCase)?Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments):p.Equals("Downloads",StringComparison.OrdinalIgnoreCase)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"):Environment.ExpandEnvironmentVariables(p)).ToArray();}
 public static string Binding(string text,bool enabled,string executable){
  var owned=new Regex(@"(?m)^(?:  # (?:rime floating Spotlight \(install\.ps1\)|(?:Nord|Rime) Spotlight floating search)\r?\n)?  - commands: \['[^\r\n]*RimeSpotlight\.exe[^\r\n]*'\]\r?\n    bindings: \['(?:ctrl|control)\+space'\][ \t]*(?:\r?\n|$)",RegexOptions.IgnoreCase);
  if(enabled&&owned.IsMatch(text))return text;
  string next=owned.Replace(text,"");if(!enabled)return next;
  if(Regex.IsMatch(next,@"(?i)['"" ](?:ctrl|control)\+space['"" ]"))throw new InvalidOperationException("Ctrl+Space is already assigned in GlazeWM. That binding was kept.");
  var keys=Regex.Match(next,@"(?m)^keybindings:[ \t]*\r?\n");if(!keys.Success)throw new InvalidOperationException("GlazeWM keybindings section not found.");
  string nl=text.Contains("\r\n")?"\r\n":"\n",path=executable.Replace('\\','/');if(path.Contains("'"))throw new InvalidOperationException("Install path contains an unsupported apostrophe.");
  string command="shell-exec "+(path.Contains(" ")?"\""+path+"\"":path);
  return next.Insert(keys.Index+keys.Length,"  # rime floating Spotlight (install.ps1)"+nl+"  - commands: ['"+command+"']"+nl+"    bindings: ['ctrl+space']"+nl);
 }
}
