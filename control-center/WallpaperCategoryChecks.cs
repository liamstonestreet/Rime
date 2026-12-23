using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Media.Imaging;

static class WallpaperCategoryChecks {
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static void Set(object target,string name,object value){typeof(WallpaperPicker).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(target,value);}
 public static void Run(){
  var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wallpaper-categories-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var previousStyle=BarAppearance.Settings.wallpaperIndicatorStyle;
  try{
   Directory.CreateDirectory(Path.Combine(root,"Nature","Mountains"));Directory.CreateDirectory(Path.Combine(root,"Genshin"));Directory.CreateDirectory(Path.Combine(root,"Empty"));
   var names=new[]{"root.jpg",@"Nature\10.png",@"Nature\2.jpg",@"Nature\Mountains\lake.bmp",@"Genshin\1.jpeg"};foreach(var name in names)File.WriteAllText(Path.Combine(root,name),"");File.WriteAllText(Path.Combine(root,"Nature","notes.txt"),"ignored");
   var groups=WallpaperLibrary.Scan(root);Check(groups[0].Key=="all"&&groups[0].Images.Count==5,"All must include every supported image across categories");Check(groups.Count==4&&groups.Last().Key=="uncategorized","Root images need Uncategorized; empty folders should not become categories");var nature=groups.Single(g=>g.Name=="Nature");Check(nature.Images.Count==3&&Path.GetFileName(nature.Images[0])=="2.jpg"&&nature.Images.Any(p=>p.EndsWith("lake.bmp")),"Category scans must include nested folders and numeric sorting");
   foreach(var style in AppearanceSettings.WallpaperIndicatorStyles){BarAppearance.Update(s=>s.wallpaperIndicatorStyle=style);
    var state=Path.Combine(root,"browser-"+style+".json");var picker=new WallpaperPicker{LibraryFolder=()=>root,BrowserStatePath=state,LoadThumbnail=(path,image,width)=>{},PrepareWallpaper=path=>{}};int applied=0;string chosen=null;picker.ApplyWallpaper=path=>{applied++;chosen=path;return Task.FromResult(0);};
    typeof(WallpaperPicker).GetMethod("ConfigureLibrary",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(picker,new object[]{groups[0].Images,null});
    var current=Path.Combine(root,"root.jpg");typeof(WallpaperPicker).GetMethod("Fill",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(picker,new object[]{groups[0].Images,current,style});Set(picker,"holding",true);Set(picker,"open",true);
    int position=groups.FindIndex(g=>g.Name=="Nature");picker.ChooseCategory(position);Check(picker.CategoryName=="Nature"&&picker.SelectedWallpaper==nature.Images[0],"Selecting a category must filter the carousel");picker.Step(null,null,1);var remembered=picker.SelectedWallpaper;picker.ChooseCategory(0);picker.ChooseCategory(position);Check(picker.SelectedWallpaper==remembered,"Each category must remember its selected image");
    var frame=(System.Windows.FrameworkElement)picker.Content;frame.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));frame.Arrange(new System.Windows.Rect(frame.DesiredSize));frame.UpdateLayout();var preview=new RenderTargetBitmap((int)Math.Ceiling(frame.DesiredSize.Width),(int)Math.Ceiling(frame.DesiredSize.Height),96,96,System.Windows.Media.PixelFormats.Pbgra32);preview.Render(frame);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(preview));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wallpaper-categories-"+style+".png")))png.Save(output);
    string copied=null;picker.CopyWallpaper=path=>{copied=path;return Task.FromResult(0);};picker.CopySelected().GetAwaiter().GetResult();Check(copied==remembered&&copied!=current&&applied==0&&picker.SelectedWallpaper==remembered,"Copy must use the highlighted category image without applying or moving selection");
    picker.CopyWallpaper=path=>{throw new IOException("clipboard busy");};picker.CopySelected().GetAwaiter().GetResult();Check(applied==0&&picker.IsBrowsing,"Copy failure must leave browsing intact");
    picker.Release();Check(applied==1&&chosen==remembered,"Release must apply a changed path even when category indices match");
    var saved=WallpaperBrowserState.Load(state,root);Check(saved.category==nature.Key&&saved.positions[nature.Key]==remembered,"Category and image positions must persist");
    Set(picker,"holding",true);Set(picker,"open",true);picker.ChangeCategory(1);picker.Cancel();picker.Release();Check(applied==1,"Category navigation followed by Escape must not apply wallpaper");
    // Opening after the wallpaper changed: by the picker (resume browsing), by something else (go to it), and to one outside the library.
    Action<string> configure=now=>typeof(WallpaperPicker).GetMethod("ConfigureLibrary",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(picker,new object[]{groups[0].Images,now});Func<WallpaperBrowserState> browsing=()=>(WallpaperBrowserState)typeof(WallpaperPicker).GetField("browserState",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(picker);
    string left=picker.CategoryName;configure(remembered);Check(picker.CategoryName==left,"A wallpaper chosen here must not move the place browsing was left at");
    var elsewhere=Path.Combine(root,@"Genshin\1.jpeg");picker.ChooseCategory(position);configure(elsewhere);Check((picker.CategoryName=="Genshin"||picker.CategoryName=="All")&&browsing().positions[browsing().category]==elsewhere,"A wallpaper set by a setup must be the one the picker opens on");
    var folder=SetupLibrary.Folder;try{SetupLibrary.Folder=Path.Combine(root,"setups");Directory.CreateDirectory(Path.Combine(SetupLibrary.Folder,"wallpapers"));var foreign=Path.Combine(SetupLibrary.Folder,"wallpapers","ab.jpg");File.WriteAllText(foreign,"");configure(foreign);Check(picker.CategoryName=="From a setup"&&browsing().positions["setup"]==foreign,"A setup's own wallpaper must be shown in the picker");configure(elsewhere);Check(picker.CategoryName=="Genshin"||picker.CategoryName=="All","The extra category must go with its wallpaper");}finally{SetupLibrary.Folder=folder;}
    picker.Close();
   }
   var empty=WallpaperLibrary.Scan(Path.Combine(root,"missing"));Check(empty.Count==1&&empty[0].Images.Count==0,"Missing folders need a safe empty All category");
   // Copy presets: keeps categories, copies images only, never overwrites, refuses the presets folder itself.
   var presetSource=Path.Combine(root,"copy-presets");var library=Path.Combine(root,"copy-library");
   Directory.CreateDirectory(Path.Combine(presetSource,"Nature"));Directory.CreateDirectory(Path.Combine(library,"Nature"));
   File.WriteAllText(Path.Combine(presetSource,"Nature","1.jpg"),"preset");File.WriteAllText(Path.Combine(presetSource,"top.png"),"preset");File.WriteAllText(Path.Combine(presetSource,"notes.txt"),"x");
   File.WriteAllText(Path.Combine(library,"Nature","1.jpg"),"mine");
   var copiedPresets=WallpaperPresets.Copy(presetSource,library);
   Check(copiedPresets[0]==1&&copiedPresets[1]==1,"Copy must add new presets and skip existing names");
   Check(File.ReadAllText(Path.Combine(library,"Nature","1.jpg"))=="mine","Copy must never overwrite the user's image");
   Check(File.Exists(Path.Combine(library,"top.png"))&&!File.Exists(Path.Combine(library,"notes.txt")),"Copy must keep layout and skip non-images");
   Check(WallpaperPresets.Copy(presetSource,library)[0]==0,"A second copy must add nothing");
   bool refusedSame=false,refusedInside=false;try{WallpaperPresets.Copy(presetSource,presetSource);}catch(InvalidOperationException){refusedSame=true;}try{WallpaperPresets.Copy(presetSource,Path.Combine(presetSource,"Nature"));}catch(InvalidOperationException){refusedInside=true;}
   Check(refusedSame&&refusedInside,"Copy must refuse the presets folder and folders inside it");
   Check(WallpaperPresets.IsPresets(WallpaperPresets.Folder+"\\")&&!WallpaperPresets.IsPresets(library),"Presets detection must ignore trailing slashes");
   Console.WriteLine("PASS: copy presets keeps categories, skips existing images and non-images, refuses the presets folder.");
   Console.WriteLine("PASS: wallpaper category discovery, All/root/nested images, numeric sorting, all three styles, remembered positions, release/cancel and persistent state. Selected-image clipboard routing/error recovery verified with a fake writer; no real clipboard or wallpaper changed.");
  }finally{BarAppearance.Update(s=>s.wallpaperIndicatorStyle=previousStyle);var safe=Path.GetFullPath(root);if(safe.StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)+"wallpaper-categories-check-",StringComparison.OrdinalIgnoreCase))Directory.Delete(safe,true);}
 }
}
