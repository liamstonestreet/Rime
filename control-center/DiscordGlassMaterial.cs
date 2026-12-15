using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Web.Script.Serialization;

// A bounded, preblurred image; Discord never needs a full-resolution wallpaper
// or a live blur on each message. One cached image, regenerated only on changes.
static class DiscordGlassMaterial {
 static string imageKey,image,grainKey,grain;
 internal static string Prepare(AppearanceSettings settings,string wallpaper,Dictionary<string,string> palette){
  string background=null;if(settings.discordMaterial=="material"){imageKey=null;image=null;}
  if(settings.discordMaterial!="material"&&wallpaper!=null&&File.Exists(wallpaper)){
   string key=wallpaper+"|"+File.GetLastWriteTimeUtc(wallpaper).Ticks+"|"+settings.discordGlassBlur;
   if(key!=imageKey){image=Render(wallpaper,settings.discordGlassBlur);imageKey=key;}
   background=image;
  }
  string noiseKey=settings.discordGlassGrain.ToString();if(noiseKey!=grainKey){grain=Noise(settings.discordGlassGrain);grainKey=noiseKey;}
  string tone; if(palette==null||!palette.TryGetValue("--nord-0",out tone)||!PaletteOptions.Valid(tone))tone="#20232b";
  var json=new JavaScriptSerializer{MaxJsonLength=4*1024*1024}.Serialize(new{style=settings.discordMaterial,tint=settings.discordGlassTint,blur=settings.discordGlassBlur,grain=settings.discordGlassGrain,tone,image=background,noise=grain});
  string path=Path.Combine(AppCatalog.Folder,"discord-material.json");
  if(!File.Exists(path)||File.ReadAllText(path)!=json){string temp=path+".tmp";File.WriteAllText(temp,json);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
  return path;
 }
 internal static string Render(string wallpaper,int blur){
  using(var source=SmallImage.Load(wallpaper,960)){
   double factor=Math.Min(1,960.0/Math.Max(source.Width,source.Height));
   using(var frame=new Bitmap(Math.Max(1,(int)(source.Width*factor)),Math.Max(1,(int)(source.Height*factor)),PixelFormat.Format32bppArgb)){
    using(var graphics=Graphics.FromImage(frame)){graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;graphics.DrawImage(source,0,0,frame.Width,frame.Height);}
    FrostMaterial.Frost(frame,Math.Max(0,Math.Min(100,blur))*.3,50);
    using(var memory=new MemoryStream()){frame.Save(memory,ImageFormat.Jpeg);return "data:image/jpeg;base64,"+Convert.ToBase64String(memory.ToArray());}
   }
  }
 }
 static string Noise(int amount){
  using(var tile=new Bitmap(64,64)){var random=new Random(731);for(int y=0;y<64;y++)for(int x=0;x<64;x++){int c=random.Next(256);tile.SetPixel(x,y,Color.FromArgb((int)Math.Round(Math.Max(0,Math.Min(100,amount))*.2),c,c,c));}
   using(var memory=new MemoryStream()){tile.Save(memory,ImageFormat.Png);return "data:image/png;base64,"+Convert.ToBase64String(memory.ToArray());}
  }
 }
}
