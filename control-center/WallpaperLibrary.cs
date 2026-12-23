using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

sealed class WallpaperCategory {public string Key,Name;public List<string> Images=new List<string>();}
interface IWallpaperLibrary {List<WallpaperCategory> Scan(string folder);}
sealed class WallpaperLibraryService:IWallpaperLibrary {
 static readonly string[] Types={".jpg",".jpeg",".png",".bmp"};
 internal static List<string> Sort(IEnumerable<string> paths){return paths.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p=>{long n;return Int64.TryParse(Path.GetFileNameWithoutExtension(p),out n)?n:Int64.MaxValue;}).ThenBy(Path.GetFileName,StringComparer.OrdinalIgnoreCase).ThenBy(p=>p,StringComparer.OrdinalIgnoreCase).ToList();}
 List<string> Files(string folder,bool recursive){var files=new List<string>();try{files.AddRange(Directory.GetFiles(folder).Where(p=>Types.Contains(Path.GetExtension(p).ToLowerInvariant())));if(recursive)foreach(var child in Directory.GetDirectories(folder))try{if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0)files.AddRange(Files(child,true));}catch{}}catch{}return files;}
 public List<WallpaperCategory> Scan(string folder){var groups=new List<WallpaperCategory>();if(!Directory.Exists(folder))return new List<WallpaperCategory>{new WallpaperCategory{Key="all",Name="All"}};folder=Path.GetFullPath(folder);
  var root=Sort(Files(folder,false));try{foreach(var child in Directory.GetDirectories(folder).OrderBy(Path.GetFileName,StringComparer.OrdinalIgnoreCase)){try{if((File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0)continue;var images=Sort(Files(child,true));if(images.Count>0){var name=Path.GetFileName(child);groups.Add(new WallpaperCategory{Key="folder:"+name,Name=name=="All"?"All (folder)":name,Images=images});}}catch{}}}catch{}
  if(root.Count>0)groups.Add(new WallpaperCategory{Key="uncategorized",Name=groups.Any(g=>g.Name=="Uncategorized")?"Uncategorized (root)":"Uncategorized",Images=root});
  groups.Insert(0,new WallpaperCategory{Key="all",Name="All",Images=Sort(groups.SelectMany(g=>g.Images))});return groups;
 }
}
/// <summary>Copies the bundled preset wallpapers into the user's own library, keeping category subfolders.</summary>
static class WallpaperPresets {
 static readonly string[] Types={".jpg",".jpeg",".png",".bmp"};
 public static string Folder {get{return Path.Combine(AppCatalog.Folder,"presets","wallpapers");}}
 static string Full(string path){return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path)).TrimEnd('\\');}
 public static bool IsPresets(string folder){return String.Equals(Full(folder),Full(Folder),StringComparison.OrdinalIgnoreCase);}
 /// <summary>Never overwrites: an image already in the target (same category and name) is left alone.</summary>
 public static int[] Copy(string source,string target){
  source=Full(source);target=Full(target);
  if(String.Equals(source,target,StringComparison.OrdinalIgnoreCase)||target.StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Choose a folder outside the presets.");
  if(!Directory.Exists(source))throw new DirectoryNotFoundException("The preset wallpapers were not found. Run Rime Setup to restore them.");
  int copied=0,skipped=0;
  foreach(var file in Directory.GetFiles(source,"*",SearchOption.AllDirectories).Where(p=>Types.Contains(Path.GetExtension(p).ToLowerInvariant()))){
   var destination=Path.Combine(target,file.Substring(source.Length+1));
   if(File.Exists(destination)){skipped++;continue;}
   Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Copy(file,destination,false);copied++;
  }
  return new[]{copied,skipped};
 }
}
sealed class WallpaperBrowserState {
 public string root {get;set;}public string category {get;set;}public string wallpaper {get;set;}public Dictionary<string,string> positions {get;set;}
 public WallpaperBrowserState(){category="all";positions=new Dictionary<string,string>();}
 public static WallpaperBrowserState Load(string path,string root){return new WallpaperBrowserStateStore().Load(path,root);}
 public void Save(string path){new WallpaperBrowserStateStore().Save(path,this);}
}
static class WallpaperLibrary {
 static readonly WallpaperLibraryService service=new WallpaperLibraryService();
 public static List<WallpaperCategory> Scan(string folder){return service.Scan(folder);}
 internal static List<string> Sort(IEnumerable<string> paths){return WallpaperLibraryService.Sort(paths);}
}
