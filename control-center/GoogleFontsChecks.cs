using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

static class GoogleFontsChecks {
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 sealed class Source:HttpMessageHandler {
  public byte[] Font;public bool Broken,Oversize;public int Requests;
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
   token.ThrowIfCancellationRequested();Requests++;string path=request.RequestUri.AbsolutePath;
   byte[] body=path.EndsWith("METADATA.pb")?Encoding.UTF8.GetBytes("name: \"Rubik\"\nlicense: \"OFL\"\nfonts {\n name: \"Rubik\"\n style: \"normal\"\n weight: 400\n filename: \"Rubik.ttf\"\n}\n"):path.EndsWith("OFL.txt")?Encoding.UTF8.GetBytes("Fixture license"):Broken?Encoding.UTF8.GetBytes("not a font"):Font;
   var response=new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(body)};if(Oversize)response.Content.Headers.ContentLength=100000000;return Task.FromResult(response);
  }
 }
 static System.Collections.Generic.IEnumerable<string> TextValues(DependencyObject root){var text=root as TextBlock;if(text!=null)yield return text.Text;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var value in TextValues(VisualTreeHelper.GetChild(root,i)))yield return value;}
 static System.Collections.Generic.IEnumerable<FontFamily> TextFaces(DependencyObject root){var text=root as TextBlock;if(text!=null)yield return text.FontFamily;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var value in TextFaces(VisualTreeHelper.GetChild(root,i)))yield return value;}
 static void Pump(Task task){if(!task.IsCompleted){var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};var clock=System.Diagnostics.Stopwatch.StartNew();timer.Tick+=delegate{if(task.IsCompleted||clock.ElapsedMilliseconds>5000){timer.Stop();frame.Continue=false;}};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);}Check(task.IsCompleted,"Inline font previews timed out");task.GetAwaiter().GetResult();}
 public static void Run(){
  foreach(string family in new[]{"Segoe UI","Arial Black","Courier New"})foreach(double width in new[]{120.0,240.0,800.0})foreach(double size in new[]{32.0,52.0}){
   var text=new TextBlock{Text="23:59:59",FontFamily=new FontFamily(family),FontSize=size,FontWeight=FontWeights.Medium};var ring=new FocusTimerRing(text,Brushes.Gray,Brushes.Blue);ring.Margin=new Thickness(0);ring.Measure(new Size(width,Double.PositiveInfinity));ring.Arrange(new Rect(ring.DesiredSize));ring.UpdateLayout();
   Check(ring.ActualWidth<=width+.01&&Math.Abs(ring.ActualWidth-ring.ActualHeight)<.01,"Timer ring must stay circular and fit its panel");var bounds=text.TransformToAncestor(ring).TransformBounds(new Rect(text.RenderSize));double center=ring.ActualWidth/2,allowed=center-6-18;foreach(var point in new[]{bounds.TopLeft,bounds.TopRight,bounds.BottomLeft,bounds.BottomRight})Check(Math.Sqrt(Math.Pow(point.X-center,2)+Math.Pow(point.Y-center,2))<=allowed+.1,"Timer text overlaps its circle with "+family+" at width "+width);
   double prior=ring.DesiredSize.Width;text.Text="11:11:11";ring.Measure(new Size(width,Double.PositiveInfinity));Check(Math.Abs(prior-ring.DesiredSize.Width)<.1,"Timer ring must not pulse with changing digits");
  }

  string json="{\"truncated\":false,\"tree\":[{\"path\":\"ofl/robotomono/METADATA.pb\"},{\"path\":\"ofl/robotomono/RobotoMono[wght].ttf\"},{\"path\":\"apache/test/METADATA.pb\"},{\"path\":\"apache/test/Test-Regular.ttf\"},{\"path\":\"ofl/../METADATA.pb\"}]}";
  var entries=GoogleFonts.ParseCatalog(json);Check(entries.Length==2&&entries.Any(e=>e.Name=="Roboto Mono"),"Catalog naming or unsafe-path filtering failed");
  bool rejected=false;try{GoogleFonts.ParseCatalog(json.Replace("false","true"));}catch(InvalidDataException){rejected=true;}Check(rejected,"Truncated catalog accepted");
  foreach(var path in new[]{"ofl/../../evil","ofl/font/evil","http://evil","ofl/test%2fescape"})Check(!GoogleFonts.SafeFolder(path),"Unsafe family path");
  Check(GoogleFonts.Raw("ofl/test","Test[wght].ttf").AbsoluteUri.Contains("%5B"),"Filename escaping");rejected=false;try{GoogleFonts.Raw("ofl/test","../file.ttf");}catch(InvalidDataException){rejected=true;}Check(rejected,"Unsafe filename accepted");
  var files=GoogleFonts.FontFiles("fonts { style: \"italic\" weight: 400 filename: \"Italic.ttf\" } fonts { style: \"normal\" weight: 700 filename: \"Bold.ttf\" } fonts { style: \"normal\" weight: 400 filename: \"Regular.ttf\" }");Check(files.SequenceEqual(new[]{"Regular.ttf","Bold.ttf"}),"Preview must prefer normal regular face");
  string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"google-font-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  try{
   string fixture=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","public","fonts","Rubik-VariableFont_wght.ttf"));
   var source=new Source{Font=File.ReadAllBytes(fixture)};using(var client=new HttpClient(source)){
    var entry=new GoogleFontEntry{Folder="ofl/rubik",Name="Rubik"};var font=GoogleFonts.Preview(entry,CancellationToken.None,client,root).GetAwaiter().GetResult();Check(font.Family!=null&&File.Exists(font.File),"Uninstalled font preview failed");
    var glyph=new Typeface(font.Family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);GlyphTypeface typeface;Check(glyph.TryGetGlyphTypeface(out typeface)&&typeface.FontUri.LocalPath.StartsWith(root,StringComparison.OrdinalIgnoreCase),"Preview silently fell back to an installed font");
    string installed=Path.Combine(root,"Installed");GoogleFonts.Install(font,CancellationToken.None,client,installed).GetAwaiter().GetResult();Check(File.ReadAllBytes(Path.Combine(installed,"ofl-rubik","Rubik.ttf")).SequenceEqual(source.Font)&&File.Exists(Path.Combine(installed,"ofl-rubik","OFL.txt")),"Private install must preserve font and license");
    var cancelled=new CancellationToken(true);rejected=false;try{GoogleFonts.Preview(entry,cancelled,client,root).GetAwaiter().GetResult();}catch(OperationCanceledException){rejected=true;}Check(rejected,"Cancelled selection accepted");
    source.Broken=true;rejected=false;try{GoogleFonts.Preview(new GoogleFontEntry{Folder="ofl/broken",Name="Broken"},CancellationToken.None,client,root).GetAwaiter().GetResult();}catch(InvalidDataException){rejected=true;}Check(rejected,"Invalid downloaded font accepted");source.Broken=false;
    source.Oversize=true;rejected=false;try{GoogleFonts.Fetch(new Uri("https://fixture.test/font"),1024,CancellationToken.None,client).GetAwaiter().GetResult();}catch(InvalidDataException){rejected=true;}Check(rejected,"Oversized download accepted");source.Oversize=false;
    rejected=false;try{GoogleFonts.Fetch(new Uri("https://fixture.test/font"),16,CancellationToken.None,client).GetAwaiter().GetResult();}catch(InvalidDataException){rejected=true;}Check(rejected,"Streaming size limit not enforced");
   }
   rejected=false;try{GoogleFonts.ValidateFont(Encoding.UTF8.GetBytes("an HTML error page"));}catch(InvalidDataException){rejected=true;}Check(rejected,"Invalid font accepted");
   var view=new GoogleFontsView(name=>{throw new Exception("Browsing must never apply a font");});view.Measure(new Size(400,Double.PositiveInfinity));view.Arrange(new Rect(view.DesiredSize));view.UpdateLayout();Check(view.DesiredSize.Width<=400,"Font browser overflows compact panels");
   var fields=typeof(GoogleFontsView).GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
   Func<string,object> field=name=>fields.Single(f=>f.Name==name).GetValue(view);
   Check(((FrameworkElement)field("browser")).Visibility==Visibility.Collapsed&&((FrameworkElement)field("previewPanel")).Visibility==Visibility.Collapsed,"Empty browser and misleading fallback preview must remain hidden before successful loads");
   Check(System.Windows.Automation.AutomationProperties.GetName((DependencyObject)field("search"))=="Search Google Fonts"&&System.Windows.Automation.AutomationProperties.GetName((DependencyObject)field("list"))=="Google Fonts results","Search/results need accessible labels");
   typeof(GoogleFontsView).GetField("catalog",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(view,entries);
   ((TextBox)field("search")).Text="no-such-font-fixture";
   Check(((FrameworkElement)field("noResults")).Visibility==Visibility.Visible,"Empty search requires an explanatory state");
   var results=(ListBox)field("list");var query=(TextBox)field("search");query.Text="rObOtO  mOnO";Check(results.Items.Count==1&&((GoogleFontEntry)results.Items[0]).Name=="Roboto Mono","Search must ignore case and whitespace");
   typeof(GoogleFontsView).GetField("catalog",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(view,entries.Reverse().ToArray());query.Text="";
   Check(results.Items.Count==entries.Length&&results.Items.Cast<GoogleFontEntry>().Select(e=>e.Name).SequenceEqual(entries.OrderBy(e=>e.Name,StringComparer.OrdinalIgnoreCase).Select(e=>e.Name)),"Empty query must restore every font in alphabetical order");
   ((FrameworkElement)field("browser")).Visibility=Visibility.Visible;
   view.Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(System.Xml.XmlReader.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"control-center-styles.xaml")));ControlCenterTheme.Current.Install(view.Resources);
   var frame=new Border{Width=480,Padding=new Thickness(12),Child=view,Background=ControlCenterTheme.Current.Brush("Panel")};System.Windows.Documents.TextElement.SetForeground(frame,ControlCenterTheme.Current.Brush("Text"));frame.Measure(new Size(480,Double.PositiveInfinity));frame.Arrange(new Rect(frame.DesiredSize));frame.UpdateLayout();
   foreach(var name in new[]{"search","sample","list"}){var control=(Control)field(name);control.ApplyTemplate();var surface=(Border)control.Template.FindName(name=="list"?"FontResultsSurface":"FontFieldSurface",control);Check(surface!=null,"Missing rounded font-browser surface: "+name);foreach(var factor in new[]{0.0,.7,2.0,.7}){Roundness.Apply(control,factor);Check(Math.Abs(surface.CornerRadius.TopLeft-8*factor)<.001,"Font-browser roundedness drifted: "+name);}if(name!="list")Check(control.Template.FindName("PART_ContentHost",control)!=null,"Rounded search/sample field lost its text editor");}
   var live=new CancellationTokenSource();typeof(GoogleFontsView).GetField("lifetime",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(view,live);
   int active=0,peak=0,calls=0;view.LoadPreview=async (entry,token)=>{int n=Interlocked.Increment(ref active);peak=Math.Max(peak,n);Interlocked.Increment(ref calls);try{await Task.Delay(15,token);return new GoogleFontPreview{Folder=entry.Folder,Name=entry.Name,Family=new FontFamily("Georgia")};}finally{Interlocked.Decrement(ref active);}};
   var priorContext=SynchronizationContext.Current;SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(view.Dispatcher));var inline=view.LoadRows();Pump(inline);var bindingFrame=new System.Windows.Threading.DispatcherFrame();view.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>bindingFrame.Continue=false));System.Windows.Threading.Dispatcher.PushFrame(bindingFrame);frame.UpdateLayout();Check(calls>0&&calls<=view.VisibleRows().Length&&peak<=2,"Only visible rows should load, with at most two simultaneous previews: calls="+calls+", visible="+view.VisibleRows().Length+", peak="+peak);
   foreach(var entry in view.VisibleRows())Check(entry.PreviewFamily.Source=="Georgia","Inline preview did not reach the font row");
   foreach(GoogleFontEntry item in results.Items){var container=(ListBoxItem)results.ItemContainerGenerator.ContainerFromItem(item);Check(TextFaces(container).Any(f=>f.Source=="Georgia"),"Visible font-name text did not render in its preview family: "+String.Join(",",TextFaces(container).Select(f=>f.Source)));}
   int oldCalls=calls;Pump(view.LoadRows());Check(calls==oldCalls,"Loaded rows should reuse cached previews");live.Cancel();int beforeCancel=calls;Pump(view.LoadRows());Check(calls==beforeCancel,"Closed/cancelled browser must not load previews");live.Dispose();SynchronizationContext.SetSynchronizationContext(priorContext);
   foreach(GoogleFontEntry item in results.Items){var container=(ListBoxItem)results.ItemContainerGenerator.ContainerFromItem(item);Check(container!=null&&TextValues(container).Contains(item.Name),"Font name did not render through WPF item binding: "+item.Name);}
   var image=new System.Windows.Media.Imaging.RenderTargetBitmap(600,(int)Math.Ceiling(frame.ActualHeight*1.25),120,120,PixelFormats.Pbgra32);image.Render(frame);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var output=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"google-fonts-browser-preview.png")))png.Save(output);


  }finally{if(Path.GetFullPath(root).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory),StringComparison.OrdinalIgnoreCase))try{Directory.Delete(root,true);}catch(IOException){}}
  Console.WriteLine("PASS: catalog, paths, regular-face selection, real uninstalled-font preview, private font/license saving, cancellation, download limits and compact initial UI. Fake HTTP only; no Windows fonts or live settings changed.");
 }
}
