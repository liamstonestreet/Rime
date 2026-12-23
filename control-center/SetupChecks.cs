using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

static class SetupChecks {
 static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
 static void Wait(Task task){var frame=new DispatcherFrame();task.ContinueWith(_=>frame.Continue=false);Dispatcher.PushFrame(frame);task.GetAwaiter().GetResult();}
 static void Pump(){Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.Background);}
 static string Refused(Action action){try{action();}catch(Exception e){return e.Message;}throw new Exception("A bad setup file was accepted");}
 static void Render(FrameworkElement host,string name){host.UpdateLayout();var image=new RenderTargetBitmap((int)(host.ActualWidth*2),(int)(host.ActualHeight*2),192,192,PixelFormats.Pbgra32);image.Render(host);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name)))png.Save(file);}

 internal static void Run(RimeControlCenter win){
  var context=SynchronizationContext.Current;SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"setup-checks"),folder=SetupLibrary.Folder,widgets=Path.Combine(AppCatalog.Folder,"rice-widgets.json"),widgetsBefore=File.Exists(widgets)?File.ReadAllText(widgets):null;
  var look=BarAppearance.Settings.Copy();var wallpaper=SetupLibrary.CurrentWallpaper;var apply=SetupLibrary.ApplyWallpaper;var images=SetupLibrary.Images;SetupLibrary.Images=()=>new List<string>();
  if(Directory.Exists(root))Directory.Delete(root,true);Directory.CreateDirectory(root);SetupLibrary.Folder=Path.Combine(root,"setups");
  string picture=Path.Combine(root,"picture.jpg"),used=null;SetupLibrary.CurrentWallpaper=()=>used??picture;SetupLibrary.ApplyWallpaper=path=>{used=path;return Task.FromResult(0);};
  try{Files(root,picture);Library(win,root,()=>used);}
  finally{
   BarAppearance.Update(s=>{foreach(var p in typeof(AppearanceSettings).GetProperties().Where(p=>p.CanWrite&&p.CanRead))p.SetValue(s,p.GetValue(look,null),null);});if(widgetsBefore==null)File.Delete(widgets);else File.WriteAllText(widgets,widgetsBefore);
   SetupLibrary.Folder=folder;SetupLibrary.CurrentWallpaper=wallpaper;SetupLibrary.ApplyWallpaper=apply;SetupLibrary.Images=images;Directory.Delete(root,true);SynchronizationContext.SetSynchronizationContext(context);
  }
  Keys();
  Console.WriteLine("PASS: setups save, share, import, validate, switch and undo without carrying personal settings; the switcher and its key work.");
 }

 static void Files(string root,string picture){
  // A new setting must be sorted into one of the lists before it can ship.
  var settings=typeof(AppearanceSettings).GetProperties().Where(p=>p.CanRead&&p.CanWrite).Select(p=>p.Name).OrderBy(n=>n).ToArray();var listed=SetupFile.Shared.Concat(SetupFile.Private).OrderBy(n=>n).ToArray();
  Check(settings.SequenceEqual(listed),"Every appearance setting must be listed as shared or private in Setups.cs: "+String.Join(", ",settings.Except(listed).Concat(listed.Except(settings))));

  // A photo with a location in it, wider than any screen.
  var visual=new DrawingVisual();using(var draw=visual.RenderOpen())draw.DrawRectangle(new LinearGradientBrush(Color.FromRgb(30,60,110),Color.FromRgb(220,140,90),35),null,new Rect(0,0,4200,1400));
  var bitmap=new RenderTargetBitmap(4200,1400,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);var metadata=new BitmapMetadata("jpg");metadata.SetQuery("/app1/ifd/{ushort=315}","SecretAuthor");var jpeg=new JpegBitmapEncoder();jpeg.Frames.Add(BitmapFrame.Create(bitmap,null,metadata,null));using(var file=File.Create(picture))jpeg.Save(file);
  Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(picture)).Contains("SecretAuthor"),"The test picture must carry details");
  var clean=SetupFile.Picture(()=>File.OpenRead(picture),3840,92);Check(!System.Text.Encoding.ASCII.GetString(clean).Contains("SecretAuthor"),"A shared wallpaper must not carry photo details");
  using(var stream=new MemoryStream(clean))Check(BitmapFrame.Create(stream).PixelWidth==3840,"A shared wallpaper must be scaled to 4K");

  BarAppearance.Update(s=>{s.barLook="notch";s.radius=70;s.appWindowTintExcluded="secret-app.exe";s.paletteMode="custom";s.customPalette=new Dictionary<string,string>{{"--nord-8","#22AA44"},{"--evil","#ffffff"},{"--nord-7","url(x)"}};s.wallpaperPalettes=new Dictionary<string,Dictionary<string,string>>{{@"c:\users\secret\one.jpg",new Dictionary<string,string>()}};});
  string path=Path.Combine(root,"one"+SetupFile.Extension);var made=SetupFile.Current("  My\r\nbar ");SetupFile.Write(made,path,null,null);var read=SetupFile.Read(path);
  Check(read.Name=="My bar"&&read.Look.barLook=="notch"&&read.Look.radius==70&&read.Key==made.Key&&!read.HasWallpaper,"A setup must survive saving and reading");
  Check(read.Look.customPalette.Count==1&&read.Look.customPalette["--nord-8"]=="#22aa44","Only known, valid colors may be read");
  string text;using(var zip=System.IO.Compression.ZipFile.OpenRead(path))using(var reader=new StreamReader(zip.GetEntry("setup.json").Open()))text=reader.ReadToEnd();
  Check(!text.ToLowerInvariant().Contains("secret")&&!SetupFile.Private.Any(p=>text.Contains("\""+p+"\"")),"A shared file must not hold personal settings");

  Func<string,string> json=body=>{File.WriteAllText(path,body);return path;};
  const string ok="{\"format\":\"rime-setup\",\"version\":1,\"name\":\"x\",\"widgets\":{\"power\":false,\"layout\":{\"left\":[\"clock\",\"evil\"]}},\"appearance\":";
  read=SetupFile.Read(json(ok+"{\"radius\":99999,\"barLook\":\"evil\",\"fontFamily\":\"\\\\\\\\server\\\\share\\\\#Font\",\"notificationShortcut\":\"win+x\",\"lockScreenSync\":true,\"unknown\":1}}"));
  Check(read.Look.radius<=200&&AppearanceSettings.BarLooks.Contains(read.Look.barLook)&&!read.Look.fontFamily.Contains("\\"),"Values from a file must be brought into range");
  Check(!read.Bar.Enabled["power"]&&!read.Bar.Json().Contains("evil"),"Unknown widgets must be dropped");
  const string wrong="This is not a Rime setup file.";
  Check(Refused(()=>SetupFile.Read(json("hello")))==wrong&&Refused(()=>SetupFile.Read(json("PK broken")))==wrong&&Refused(()=>SetupFile.Read(json("{}")))==wrong&&Refused(()=>SetupFile.Read(json("[1]")))==wrong&&Refused(()=>SetupFile.Read(json("")))==wrong&&Refused(()=>SetupFile.Read(json(ok+"3}")))==wrong&&Refused(()=>SetupFile.Read(json(ok+"{\"radius\":\"wide\"}}")))==wrong,"Files that are not setups need one clear message");
  Check(Refused(()=>SetupFile.Read(json(ok.Replace(":1,",":2,")+"{}}"))).Contains("newer version"),"A setup from a newer version must say so");
  using(var zip=System.IO.Compression.ZipFile.Open(Path.Combine(root,"bomb"+SetupFile.Extension),System.IO.Compression.ZipArchiveMode.Create))using(var stream=zip.CreateEntry("setup.json").Open())for(int i=0;i<64;i++)stream.Write(new byte[65536],0,65536);
  Check(Refused(()=>SetupFile.Read(Path.Combine(root,"bomb"+SetupFile.Extension))).Contains("too large"),"A small file that unpacks to a large one must be refused");
 }

 static void Library(RimeControlCenter win,string root,Func<string> used){
  Check(SetupLibrary.All().Count==0,"There must be no setups until one is saved or imported");var bare=(StackPanel)SetupsView.Build();((Action)bare.Tag)();Check(bare.Children.OfType<TextBlock>().Single(t=>t.Name=="SetupsEmpty").Visibility==Visibility.Visible,"An empty library must say what to do");
  var idle=new SetupPicker();idle.Load(SetupLibrary.All(),null);idle.Step(1);Check(idle.Selected==null,"The switcher must cope with no setups");idle.Close();
  BarAppearance.Update(s=>{s.barLook="islands";s.radius=140;s.paletteMode="wallpaper";});Wait(SetupLibrary.Save("Islands",false));BarAppearance.Update(s=>{s.barLook="notch";s.radius=70;s.paletteMode="custom";});
  Wait(SetupLibrary.Save("Mine",true));var all=SetupLibrary.All();var mine=all.Single(s=>s.Name=="Mine");Check(SetupLibrary.InUse(all)==mine&&mine.HasWallpaper&&SetupFile.Preview(mine.Path)!=null,"A saved setup must be in use, with its wallpaper");
  Check(Refused(()=>Wait(SetupLibrary.Save("mine",false))).Contains("already")&&Refused(()=>Wait(SetupLibrary.Save("  ",false))).Contains("name"),"Setups need a name of their own");
  Wait(SetupLibrary.Save("CON",false));Wait(SetupLibrary.Save("a/b:c",false));Check(SetupLibrary.All().Any(s=>s.Name=="a/b:c")&&SetupLibrary.All().Any(s=>s.Name=="CON"),"Names Windows does not allow for files must still work");
  foreach(var extra in SetupLibrary.All().Where(s=>s.Name=="CON"||s.Name=="a/b:c").ToList())SetupLibrary.Delete(extra);

  // Switch, with nothing unsaved.
  int applied=0;Action count=()=>applied++;SetupLibrary.Applied+=count;
  try{
   var islands=SetupLibrary.All().Single(s=>s.Name=="Islands");Wait(SetupLibrary.Apply(islands));var now=BarAppearance.Settings;
   Check(now.barLook=="islands"&&now.radius==islands.Look.radius&&applied==1&&SetupLibrary.InUse(SetupLibrary.All()).Name=="Islands","Applying a setup must change the bar");
   Check(now.appWindowTintExcluded=="secret-app.exe"&&now.wallpaperPalettes.Count==1&&now.customPalette["--nord-8"]=="#22AA44"&&used()==null,"Applying a setup must leave personal settings, custom colors and the wallpaper alone");
   Check(!SetupLibrary.All().Any(s=>s.Name==SetupLibrary.UnsavedName),"A saved bar needs no safety copy");
   // Change something, then switch: the change is kept.
   BarAppearance.Update(s=>s.radius=33);Check(SetupLibrary.InUse(SetupLibrary.All())==null,"A changed bar is no setup's");Wait(SetupLibrary.Apply(mine));
   var kept=SetupLibrary.All().Single(s=>s.Name==SetupLibrary.UnsavedName);Check(kept.Look.radius==33&&kept.HasWallpaper&&BarAppearance.Settings.radius==70,"Unsaved changes must be kept when switching");
   Check(used()!=null&&File.Exists(used())&&used().StartsWith(root),"The setup's wallpaper must be applied");
   BarAppearance.Update(s=>s.radius=34);Wait(SetupLibrary.Apply(kept));Check(BarAppearance.Settings.radius==33&&SetupLibrary.All().Single(s=>s.Name==SetupLibrary.UnsavedName).Look.radius==34,"Going back to unsaved changes must keep what they replace");
  }finally{SetupLibrary.Applied-=count;}

  // With the same picture in the user's library, that one is used.
  var mineAgain=SetupLibrary.All().Single(s=>s.Name=="Mine");SetupLibrary.Images=()=>new List<string>{Path.Combine(root,"picture.jpg")};Wait(SetupLibrary.Apply(mineAgain));Check(used()==Path.Combine(root,"picture.jpg"),"A setup must use the user's own copy of its wallpaper");SetupLibrary.Images=()=>new List<string>();
  var presets=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","presets","wallpapers"));var all44=Directory.Exists(presets)?Directory.GetFiles(presets,"*",SearchOption.AllDirectories).Where(f=>f.EndsWith(".jpg")||f.EndsWith(".png")).ToList():new List<string>();
  for(int i=0;i<all44.Count;i+=7){var packed=SetupFile.Picture(()=>File.OpenRead(all44[i]),3840,92);var time=System.Diagnostics.Stopwatch.StartNew();var found=PictureMatch.Find(packed,all44);if(i<8)Console.WriteLine("Wallpaper match among "+all44.Count+": "+time.ElapsedMilliseconds+" ms");Check(found==all44[i],"Wrong wallpaper matched: "+all44[i]+" gave "+found);Check(PictureMatch.Find(packed,all44.Where(f=>f!=all44[i]).ToList())==null,"A different wallpaper must not match "+all44[i]);}

  // Share it and add it back, as someone else would.
  string sent=Path.Combine(root,"sent"+SetupFile.Extension);Wait(SetupLibrary.Export(mine,sent));var import=SetupLibrary.Import(sent);Wait(import);Check(import.Result.Name=="Mine 2"&&import.Result.Key==mine.Key&&import.Result.HasWallpaper,"An imported setup must match the shared one under a free name");
  File.WriteAllText(sent,"not a setup");Check(Refused(()=>Wait(SetupLibrary.Import(sent))).Contains("not a Rime setup")&&SetupLibrary.All().Count==4,"A bad file must add nothing");

  // The page in Control Center.
  Wait(SetupLibrary.Apply(mine));var page=(StackPanel)SetupsView.Build();((Action)page.Tag)();var host=new Border{Width=800,Padding=new Thickness(14),Background=ControlCenterTheme.Current.Brush("Surface"),Resources=win.Resources,Child=page};System.Windows.Documents.TextElement.SetFontFamily(host,win.FontFamily);System.Windows.Documents.TextElement.SetForeground(host,ControlCenterTheme.Current.Brush("Text"));
  Action layout=()=>{host.Measure(new Size(800,double.PositiveInfinity));host.Arrange(new Rect(host.DesiredSize));host.UpdateLayout();};layout();var list=page.Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single();Check(list.Children.Count==SetupLibrary.All().Count,"Every setup needs a card");Settle();layout();Render(host,"setups.png");
  win.RebuildSettings();

  // The switcher.
  Setup chosen=null;var picker=new SetupPicker{Use=s=>{chosen=s;return Task.FromResult(0);}};all=SetupLibrary.All();var clock=System.Diagnostics.Stopwatch.StartNew();picker.Load(all,mine);double first=clock.Elapsed.TotalMilliseconds;var cards=(List<Border>)typeof(SetupPicker).GetField("cards",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(picker);var card=cards[0];
  clock.Restart();all=SetupLibrary.All();var inUse=SetupLibrary.InUse(all);double read=clock.Elapsed.TotalMilliseconds;clock.Restart();picker.Load(all,inUse);Console.WriteLine("Setup switcher: drawing "+first.ToString("0.0")+" ms ahead of time; opening "+read.ToString("0.0")+" ms reading + "+clock.Elapsed.TotalMilliseconds.ToString("0.0")+" ms");Check(cards[0]==card&&cards.Count==all.Count,"Opening again must reuse the cards");
  Check(picker.Selected.Path==mine.Path,"The switcher must start on the setup in use");
  var shell=(FrameworkElement)picker.Content;picker.Content=null;var stage=new Border{Background=new LinearGradientBrush(Color.FromRgb(40,60,90),Color.FromRgb(90,70,90),30),Child=shell,Resources=picker.Resources};System.Windows.Documents.TextElement.SetFontFamily(stage,picker.FontFamily);System.Windows.Documents.TextElement.SetForeground(stage,ControlCenterTheme.Current.Brush("Text"));stage.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));stage.Arrange(new Rect(stage.DesiredSize));Settle();Render(stage,"setup-picker.png");
  var open=typeof(SetupPicker).GetField("open",BindingFlags.NonPublic|BindingFlags.Instance);
  open.SetValue(picker,true);picker.Release();Check(chosen==null&&!picker.IsOpen,"Letting go without choosing must change nothing");
  open.SetValue(picker,true);picker.Step(1);picker.Release();Check(chosen!=null&&chosen.Path==all[(all.IndexOf(all.Single(s=>s.Path==mine.Path))+1)%all.Count].Path,"Letting go must use the chosen setup");
  chosen=null;open.SetValue(picker,true);picker.Step(1);picker.FadeOut();picker.Release();Check(chosen==null,"Cancelling must change nothing");
  picker.Load(all,null);open.SetValue(picker,true);picker.Step(1);Check(picker.Selected==all[0],"With unsaved changes the first step must land on the first setup");picker.FadeOut();picker.Close();
 }
 static void Settle(){var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);}

 // Feeds the hook directly (an F-key, so nothing is replayed to Windows): nothing here presses a real key.
 [StructLayout(LayoutKind.Sequential)] struct Key{public int vk,scan,flags,time;public UIntPtr extra;}
 static void Keys(){
  Func<string,string> setup=text=>IndicatorKeys.Parse(text).setup;Check(setup("{\"workspace\":\"leftalt\",\"wallpaper\":\"rightctrl\"}")=="rightalt"&&setup("{\"workspace\":\"rightalt\",\"wallpaper\":\"rightctrl\"}")=="none","Key files from before setups must keep working");
  if(GameWindows.ForegroundGame!=IntPtr.Zero){Console.WriteLine("SKIP: setup key timing (a game is in front)");return;}
  int held=0,released=0,cancelled=0,steps=0;var hold=new HoldKey(0x7C){AltGrDelay=220,Held=()=>held++,Released=()=>released++,Cancelled=()=>cancelled++,Step=d=>steps+=d};
  var hook=typeof(HoldKey).GetMethod("Hook",BindingFlags.NonPublic|BindingFlags.Instance);var waited=typeof(HoldKey).GetMethod("Waited",BindingFlags.NonPublic|BindingFlags.Instance);var memory=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Key)));
  Func<int,bool,int,bool> press=(vk,down,scan)=>{Marshal.StructureToPtr(new Key{vk=vk,scan=scan},memory,false);return (IntPtr)hook.Invoke(hold,new object[]{0,(IntPtr)(down?0x100:0x101),memory})==(IntPtr)1;};Action wait=()=>{waited.Invoke(hold,null);Pump();};
  try{
   press(0x7C,true,0);Pump();Check(held==1,"The switcher must open as soon as the key goes down");press(0x7C,false,0);Pump();Check(released==1,"Letting go must reach the switcher");
   // Right Alt as AltGr. Its release is only sent while closed: an open switcher replays it to Windows.
   hold.Rebind(0xA5);typeof(HoldKey).GetField("key",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(hold,0xA5);held=released=0;
   press(0xA2,true,0x21D);press(0xA5,true,0);press(0xA5,false,0);Pump();Check(held==0&&released==0,"A quick AltGr must not open the switcher");
   press(0xA2,true,0x21D);press(0xA5,true,0);Check(!press(0x51,true,0),"AltGr must still type");press(0xA2,true,0x21D);press(0xA5,true,0);press(0xA5,false,0);Pump();Check(held==0&&steps==0&&cancelled==0,"Typing with AltGr must not open the switcher");
   press(0xA2,true,0x21D);press(0xA5,true,0);wait();press(0xA2,true,0x21D);press(0xA5,true,0);Pump();Check(held==1&&cancelled==0,"AltGr's own Ctrl must not close the switcher");Check(!press(0x51,true,0),"Other keys must pass through");Pump();Check(cancelled==1,"Another key must close the switcher");press(0xA5,false,0);Pump();Check(released==0,"A closed switcher must not apply");
   typeof(HoldKey).GetField("key",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(hold,0x7C);held=released=cancelled=0;
   press(0x7C,true,0);press(0x7C,true,0);Pump();Check(held==1&&cancelled==0,"Key repeat must change nothing");Check(press(0x27,true,0),"Arrows must be kept while choosing");press(0x7C,false,0);Pump();Check(steps==1&&released==1,"Choosing and letting go failed");
   press(0x7C,true,0);Check(!press(0x51,true,0),"Other keys must pass through");Pump();Check(cancelled==1,"Another key must close the switcher");press(0x7C,false,0);Pump();Check(released==1,"A closed switcher must not apply");
  }finally{hold.Dispose();Marshal.FreeHGlobal(memory);}
 }
}
