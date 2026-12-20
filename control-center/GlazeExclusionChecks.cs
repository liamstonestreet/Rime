using System;
using System.Linq;

/// <summary>String-only checks: no GlazeWM config, setting file or window is touched.</summary>
static class GlazeExclusionChecks {
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static void Run(){
  var names=GlazeExclusions.Names(" Game.EXE, editor ;\"My App.exe\"\r\neditor.exe,, ");
  Check(names.SequenceEqual(new[]{"Game","editor","My App"}),"Names must drop .exe, quotes, blanks and duplicates: "+String.Join("|",names));
  foreach(var nl in new[]{"\n","\r\n"}){
   string config=("window_rules:\n  # Lightshot capture overlay (install.ps1)\n  - commands: ['ignore']\n    match:\n      - window_process: { equals: 'Lightshot' }\nkeybindings: []\n").Replace("\n",nl);
   string added=GlazeExclusions.Generate(config,new[]{"Some App","a.b"});
   Check(added.Contains("  - commands: ['ignore']"+nl+"    match:"+nl+"      - window_process: { regex: '(?i)^(Some App|a\\.b)$' }"+nl),"Complete exclusions must become one escaped ignore rule");
   Check(added.Contains("# Lightshot capture overlay (install.ps1)"+nl+"  - commands: ['ignore']"),"Other rules must be kept");
   Check(GlazeExclusions.Generate(added,new[]{"Some App","a.b"})==added,"Regenerating the same list must change nothing");
   string replaced=GlazeExclusions.Generate(added,new[]{"Other"});
   Check(replaced.Contains("(?i)^(Other)$")&&!replaced.Contains("Some App"),"A new list must replace the owned block");
   Check(GlazeExclusions.Generate(replaced,new string[0])==config,"An empty list must remove the owned block and restore the original config");
   Check(GlazeExclusions.Generate(config,new string[0])==config,"An empty list must leave an untouched config alone");
   Check(GlazeExclusions.Generate(config,new[]{"O'Brien"}).Contains("O''Brien"),"Quotes must be escaped for YAML");
  }
  // Suggestions: ranking, exclusion of listed apps, and inserting the pick into a comma list.
  var catalog=new[]{new AppSuggestion{Name="Discord",Exe="Discord.exe",Running=true},new AppSuggestion{Name="Visual Studio Code",Exe="Code.exe"},new AppSuggestion{Name="Spotify",Exe="Spotify.exe",Running=true},new AppSuggestion{Name="Riot Client",Exe="RiotClientServices.exe"}};
  Check(Suggestions.Match(catalog,"code",new string[0],8).First().Exe=="Code.exe","Executable prefix must match");
  Check(Suggestions.Match(catalog,"studio",new string[0],8).Single().Exe=="Code.exe","A word of the friendly name must match");
  Check(Suggestions.Match(catalog,"o",new string[0],8).Count==4,"Substrings must match");
  Check(!Suggestions.Match(catalog,"",new[]{"Discord.exe"},8).Any(a=>a.Exe=="Discord.exe")&&Suggestions.Match(catalog,"",new string[0],8).All(a=>a.Running),"An empty field suggests running apps not already listed");
  Check(Suggestions.Match(catalog,"discord.exe",new string[0],8).Single().Exe=="Discord.exe","A fully typed app is still offered");
  int caret;string inserted=Suggestions.Insert("Spotify.exe, dis",16,"Discord.exe",out caret);
  Check(inserted=="Spotify.exe, Discord.exe, "&&caret==inserted.Length,"The pick must replace the typed name and leave room for the next: "+inserted);
  inserted=Suggestions.Insert("vis, Spotify.exe",3,"Code.exe",out caret);
  Check(inserted=="Code.exe, Spotify.exe"&&caret==8,"A pick in the middle must keep the names after it: "+inserted);
  var fonts=new System.Windows.Controls.ComboBox{IsEditable=true,Text="Second"};var setFonts=Suggestions.AttachFilter(fonts,new[]{"First","Second"});
  Check(fonts.Text=="Second","A filtered font list must keep the current font, not select its first entry");
  fonts.Text="Kept";setFonts(new[]{"Other"});Check(fonts.Text=="Kept"&&((System.Collections.IEnumerable)fonts.ItemsSource).Cast<string>().Single()=="Other","Replacing fonts must keep the typed text");
  Console.WriteLine("PASS: app suggestions rank prefixes, words and substrings, skip listed apps, and insert picks into comma lists.");
  Console.WriteLine("PASS: GlazeWM exclusions parse names, write one owned ignore rule, keep other rules, replace and remove it cleanly (LF/CRLF). Strings only; no config touched.");
 }
}
