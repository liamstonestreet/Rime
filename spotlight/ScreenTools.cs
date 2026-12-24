using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

/// <summary>/ocr: read the text in part of the screen with the recognizer built into Windows. Nothing leaves the PC.</summary>
static class ScreenText {
 public static void Start(){ScreenPicker.Region("Drag over the text to copy  \u00b7  Esc cancels",false,Read);}
 static async void Read(ScreenArea area){
  try{var text=await Recognize(area.Picture);if(text.Length==0){ToolToast.Show(Glyph.Text,"No text found there","Drag a little wider, or zoom in on small text.",new ToastAction("Try again",Start));return;}
   if(!Ui.CopyText(text)){ToolToast.Show(Glyph.Warning,"The clipboard is busy","Try again in a moment.",new ToastAction("Copy",()=>Ui.CopyText(text)));return;}
   int lines=text.Split('\n').Length;var actions=new List<ToastAction>();if(lines>1)actions.Add(new ToastAction("As one line",()=>{Ui.CopyText(OneLine(text));ToolToast.Show(Glyph.Check,"Copied as one line",OneLine(text));}));var link=BrowserPage.Clean(text);if(link!=null&&text.Contains("."))actions.Add(new ToastAction("Open link",()=>Ui.Open(link)));ToolToast.Show(Glyph.Text,lines==1?"Text copied":lines+" lines copied",OneLine(text),actions.ToArray());
  }catch(Exception e){ToolToast.Show(Glyph.Warning,"Could not read the text",e.Message);}
 }
 internal static string OneLine(string text){return System.Text.RegularExpressions.Regex.Replace(text.Replace("-\r\n",""),@"\s+"," ").Trim();}
 internal static async Task<string> Recognize(BitmapSource picture){
  var engine=Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();if(engine==null)throw new InvalidOperationException("Add a language with text recognition in Windows Settings > Language.");
  // Screen text is small for a recognizer that expects print, so modest selections are doubled or tripled first.
  int limit=(int)Windows.Media.Ocr.OcrEngine.MaxImageDimension,largest=Math.Max(picture.PixelWidth,picture.PixelHeight);double grow=largest*3<=Math.Min(limit,3000)?3:largest*2<=Math.Min(limit,5000)?2:largest>limit?(double)limit/largest:1;
  var data=await Task.Run(()=>{BitmapSource ready=picture;if(grow!=1){var scaled=new TransformedBitmap(picture,new ScaleTransform(grow,grow));scaled.Freeze();ready=scaled;}
   // A margin helps with text that touches the edge of the selection.
   int pad=24,w=ready.PixelWidth,h=ready.PixelHeight;if(w+pad*2<=limit&&h+pad*2<=limit){var flat=new FormatConvertedBitmap(ready,PixelFormats.Bgr32,null,0);var pixels=new byte[w*h*4];flat.CopyPixels(pixels,w*4,0);int W=w+pad*2,H=h+pad*2;var all=new byte[W*H*4];for(int i=0;i<all.Length;i+=4){all[i]=pixels[0];all[i+1]=pixels[1];all[i+2]=pixels[2];}for(int y=0;y<h;y++)Buffer.BlockCopy(pixels,y*w*4,all,((y+pad)*W+pad)*4,w*4);ready=BitmapSource.Create(W,H,96,96,PixelFormats.Bgr32,null,all,W*4);ready.Freeze();}
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(ready));using(var memory=new MemoryStream()){png.Save(memory);return memory.ToArray();}});
  using(var stream=new Windows.Storage.Streams.InMemoryRandomAccessStream()){var writer=new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0));writer.WriteBytes(data);await Wait(writer.StoreAsync());await Wait(writer.FlushAsync());var decoder=await Wait(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream));using(var bitmap=await Wait(decoder.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied))){var result=await Wait(engine.RecognizeAsync(bitmap));return String.Join("\r\n",result.Lines.Select(l=>l.Text)).Trim();}}
 }
 static Task<T> Wait<T>(Windows.Foundation.IAsyncOperation<T> operation){var done=new TaskCompletionSource<T>();operation.Completed=(op,status)=>{try{if(status==Windows.Foundation.AsyncStatus.Completed)done.TrySetResult(op.GetResults());else done.TrySetException(op.ErrorCode??new Exception("Windows could not finish."));}catch(Exception e){done.TrySetException(e);}};return done.Task;}
}

/// <summary>/color: point at any pixel, copy it, and optionally make it the accent.</summary>
static class ScreenColor {
 public static void Start(){ScreenPicker.Color(Copied);}
 static void Copied(Color value){
  string hex=ColorText.Hex(value);bool copied=Ui.CopyText(hex);var swatch=new Border{Width=34,Height=34,CornerRadius=new CornerRadius(9),Background=new SolidColorBrush(value),BorderBrush=Paint.Line,BorderThickness=new Thickness(1)};
  Action<string> again=text=>{Ui.CopyText(text);ToolToast.Show(Glyph.Check,"Copied "+text,null);};
  ToolToast.Show(Glyph.Color,copied?hex+" copied":hex,copied?null:"The clipboard is busy",swatch,6,new ToastAction("RGB",()=>again(ColorText.Rgb(value))),new ToastAction("HSL",()=>again(ColorText.Hsl(value))),new ToastAction("Use as accent",()=>Accent(hex)));
 }
 static async void Accent(string hex){try{var reply=await CenterLink.Send("palette-accent:"+hex.ToLowerInvariant());if(reply.Contains("\"ok\":true"))ToolToast.Show(Glyph.Color,"Accent changed to "+hex,"Undo it, or fine-tune it in Control Center > Appearance.",new ToastAction("Undo",async()=>{try{await CenterLink.Send("palette-accent:undo");}catch{}}));else throw new Exception("Control Center did not accept the color.");}catch(Exception e){ToolToast.Show(Glyph.Warning,"Could not change the accent",e is OperationCanceledException||e is WebSocketException?"Control Center is not running.":e.Message);}}
}

/// <summary>Sends one command to Control Center over its local, token-protected connection.</summary>
static class CenterLink {
 public static async Task<string> Send(string command){
  using(var stop=new CancellationTokenSource(4000))using(var socket=new ClientWebSocket()){socket.Options.Proxy=null;await socket.ConnectAsync(new Uri("ws://127.0.0.1:6138/"+BridgeTokens.Center),stop.Token);await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(command)),WebSocketMessageType.Text,true,stop.Token);
   var buffer=new byte[16384];for(int i=0;i<60;i++){using(var text=new MemoryStream()){WebSocketReceiveResult part;do{part=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),stop.Token);text.Write(buffer,0,part.Count);}while(!part.EndOfMessage);var reply=Encoding.UTF8.GetString(text.ToArray());if(reply=="{\"ok\":true}"||reply=="{\"ok\":false}")return reply;}}return "";}
 }
}

/// <summary>/record: record a part of the screen, or a whole monitor, to MP4 or GIF.</summary>
sealed class ScreenRecorder:GlassWindow {
 public static ScreenRecorder Current;static readonly ToolSettings settings=ToolSettings.Current;readonly ScreenArea area;readonly OutlineWindow outline;ToolProcess run;readonly DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};DateTime began;string temp;bool saving;
 public static void Start(){
  if(Current!=null){Current.Finish();return;}if(!MediaTools.Ready(false)){var setup=new ToolWindow(Glyph.Record,"Record screen",520);setup.Step(MediaSetup.Build(false,"Recording the screen uses ffmpeg, a well-known tool that Rime doesn't include.",()=>{if(!setup.Leaving){setup.Close();Start();}}));setup.OpenCentered();return;}
  ScreenPicker.Region("Drag over an area to record, or click for the whole screen  \u00b7  Esc cancels",true,a=>{Current=new ScreenRecorder(a);Current.Ready();});
 }
 public static bool Recording {get{return Current!=null&&Current.run!=null;}}
 internal ScreenRecorder(ScreenArea area):base(true){
  this.area=area;Title="Rime recorder";SizeToContent=SizeToContent.WidthAndHeight;outline=new OutlineWindow(area);clock.Tick+=delegate{if(time!=null)time.Text=Ui.Clock((DateTime.UtcNow-began).TotalSeconds);};
  PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&run==null&&!saving){e.Handled=true;Abandon();}};Closed+=delegate{clock.Stop();outline.Close();if(Current==this)Current=null;};
 }
 TextBlock time;
 internal UIElement ChoiceBar(){
  var kinds=new[]{"mp4","gif"};var chips=Ui.Chips("Format",new[]{"MP4","GIF"},settings.recordFormat=="gif"?1:0,i=>{settings.recordFormat=kinds[i];settings.Save();});foreach(FrameworkElement chip in chips.Children)chip.Margin=new Thickness(0,0,6,0);
  var size=Ui.Text(area.Pixels.Width+" \u00d7 "+area.Pixels.Height,12,Paint.Muted);var record=Ui.Button("Record","Primary",Begin);var close=Ui.IconButton(Glyph.Close,"Cancel",Abandon);var row=Ui.Row(12,size,chips,record,close);row.Margin=new Thickness(16,10,10,10);return row;
 }
 internal UIElement RunningBar(){
  var dot=new System.Windows.Shapes.Ellipse{Width=10,Height=10,Fill=Paint.Danger,VerticalAlignment=VerticalAlignment.Center};if(Motion.Speed>0)dot.BeginAnimation(OpacityProperty,new DoubleAnimation(1,.35,TimeSpan.FromMilliseconds(800)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});time=Ui.Text("0:00",14,Paint.Bright,true);time.MinWidth=44;
  var row=Ui.Row(10,dot,time,Ui.Button("Stop","Primary",Finish));row.Margin=new Thickness(16,10,12,10);return row;
 }
 void Ready(){outline.Present();Panel.Child=(UIElement)ChoiceBar();new WindowInteropHelper(this).EnsureHandle();HideFromCapture();Put();Present();Put();}
 /// <summary>Below the area, above it, or inside its bottom edge. The bar never appears in the recording.</summary>
 void Put(){
  UpdateLayout();var old=ScreenPicker.SetThreadDpiAwarenessContext(new IntPtr(-4));try{RECT size;GetWindowRect(Handle,out size);int w=size.right-size.left,h=size.bottom-size.top,gap=14;var a=area.Pixels;var m=area.Monitor;int x=(int)Math.Max(m.Left+gap,Math.Min(m.Right-w-gap,a.X+(a.Width-w)/2)),y=a.Y+a.Height+gap;if(y+h>m.Bottom-gap)y=a.Y-h-gap;if(y<m.Top+gap)y=(int)Math.Min(m.Bottom,a.Y+a.Height)-h-60;SetWindowPos(Handle,new IntPtr(-1),x,y,0,0,0x11);}finally{ScreenPicker.SetThreadDpiAwarenessContext(old);}
 }
 internal static List<string> Arguments(Int32Rect a,string output){
  // H.264 needs even sizes.
  return new List<string>{"-hide_banner","-y","-f","gdigrab","-framerate","30","-draw_mouse","1","-offset_x",a.X.ToString(),"-offset_y",a.Y.ToString(),"-video_size",a.Width/2*2+"x"+a.Height/2*2,"-i","desktop","-c:v","libx264","-preset","veryfast","-crf","20","-pix_fmt","yuv420p","-movflags","+faststart",output};
 }
 internal static List<string> GifArguments(string input,string output){return new List<string>{"-hide_banner","-nostdin","-y","-i",input,"-vf","fps=15,scale='min(960,iw)':-2:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4","-loop","0",output};}
 async void Begin(){
  temp=Path.Combine(Path.GetTempPath(),"Rime","record-"+Guid.NewGuid().ToString("N"));var file=Path.Combine(temp,"screen.mp4");ToolProcess started;try{Directory.CreateDirectory(temp);started=run=new ToolProcess(MediaTools.Ffmpeg,Arguments(area.Pixels,file),null,temp);}catch(Exception e){Failed(e.Message);return;}
  began=DateTime.UtcNow;Panel.Child=(UIElement)RunningBar();outline.Recording();Put();clock.Start();int code=await started.Finished;clock.Stop();if(started.Cancelled)return;if(!saving&&code!=0||!File.Exists(file)||new FileInfo(file).Length<500){Failed("ffmpeg stopped: "+(started.Errors.Split('\n').Select(l=>l.Trim()).LastOrDefault(l=>l.Length>0)??"no picture was recorded"));return;}
  try{outline.Hide();bool gif=settings.recordFormat=="gif";if(gif){var words=Ui.Row(12,Ui.Text("Making the GIF\u2026",13,Paint.Text));words.Margin=new Thickness(18,14,18,14);Panel.Child=words;Put();}else Hide();
   var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Rime");Directory.CreateDirectory(folder);var result=Path.Combine(folder,"Recording "+DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss")+(gif?".gif":".mp4"));
   if(gif){var convert=new ToolProcess(MediaTools.Ffmpeg,GifArguments(file,result),null,temp);if(await convert.Finished!=0)throw new Exception("The GIF could not be made.");}else await Task.Run(()=>File.Move(file,result));
   var picture=new Border{Width=64,Height=40,CornerRadius=new CornerRadius(6),Background=new ImageBrush(area.Picture){Stretch=Stretch.UniformToFill}};Close();ToolToast.Show(Glyph.Check,"Recording saved",Ui.Clock((DateTime.UtcNow-began).TotalSeconds)+"  \u00b7  "+Ui.Size(new FileInfo(result).Length),picture,10,new ToastAction("Copy file",()=>{if(Ui.CopyFile(result))ToolToast.Show(Glyph.Check,"Recording copied","Paste it into a chat or folder.");}),new ToastAction("Open",()=>Ui.Open(result)),new ToastAction("Show in folder",()=>Ui.Reveal(result)));Clean();
  }catch(Exception e){Failed(e.Message);}
 }
 public void Finish(){if(run==null){Abandon();return;}if(saving)return;saving=true;clock.Stop();run.Quit();var pending=run;Task.Delay(15000).ContinueWith(t=>{if(!pending.Finished.IsCompleted)pending.Cancel();});}
 void Abandon(){if(run!=null)run.Cancel();Dismiss();Clean();}
 void Failed(string message){if(IsLoaded)Close();else if(Current==this)Current=null;Clean();ToolToast.Show(Glyph.Warning,"The recording stopped",message);}
 void Clean(){var folder=temp;if(folder!=null)Task.Run(()=>{Thread.Sleep(400);try{Directory.Delete(folder,true);}catch{}});}
 [StructLayout(LayoutKind.Sequential)] struct RECT{public int left,top,right,bottom;}
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
}

/// <summary>A click-through line just outside the recorded area.</summary>
sealed class OutlineWindow:Window {
 readonly ScreenArea area;readonly Border line;
 public OutlineWindow(ScreenArea area){this.area=area;WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=null;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;ShowActivated=false;Topmost=true;IsHitTestVisible=false;Title="Rime recording area";line=new Border{BorderBrush=Paint.Accent,BorderThickness=new Thickness(2)};Content=line;}
 public void Present(){
  var old=ScreenPicker.SetThreadDpiAwarenessContext(new IntPtr(-4));try{Left=Top=0;Width=Height=20;var h=new WindowInteropHelper(this).EnsureHandle();SetWindowLongPtr(h,-20,new IntPtr(GetWindowLongPtr(h,-20).ToInt64()|0x080000A0));SetWindowDisplayAffinity(h,0x11);Show();double scale=HwndSource.FromHwnd(h).CompositionTarget.TransformToDevice.M11;int t=(int)Math.Ceiling(2*scale);var a=area.Pixels;SetWindowPos(h,new IntPtr(-1),a.X-t,a.Y-t,a.Width+t*2,a.Height+t*2,0x10);}finally{ScreenPicker.SetThreadDpiAwarenessContext(old);}
 }
 public void Recording(){line.BorderBrush=Paint.Danger;}
 [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint value);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
}
