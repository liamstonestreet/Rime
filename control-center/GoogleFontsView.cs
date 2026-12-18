using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class GoogleFontEntry:System.ComponentModel.INotifyPropertyChanged {
 public string Folder {get;set;}
 public string Name {get;set;}
 FontFamily previewFamily;
 public FontFamily PreviewFamily {get{return previewFamily??RiceFont.Current;}set{previewFamily=value;var changed=PropertyChanged;if(changed!=null)changed(this,new System.ComponentModel.PropertyChangedEventArgs("PreviewFamily"));}}
 public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
 public override string ToString(){return Name;}
}
sealed class GoogleFontPreview {
 public string Folder,File,License,Name;public FontFamily Family;
}
static class GoogleFonts {
 internal static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rime","GoogleFonts");
 static readonly HttpClient http=Create();
 static HttpClient Create(){var c=new HttpClient(new HttpClientHandler{SslProtocols=System.Security.Authentication.SslProtocols.Tls12,AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate});c.Timeout=TimeSpan.FromSeconds(45);c.DefaultRequestHeaders.UserAgent.ParseAdd("Rime/1.0");return c;}
 internal static bool SafeFolder(string value){return Regex.IsMatch(value??"",@"^(ofl|apache|ufl)/[a-z0-9]+$");}
 internal static Uri Raw(string folder,string file){if(!SafeFolder(folder)||String.IsNullOrEmpty(file)||file.Contains("/")||file.Contains("\\")||file=="..")throw new InvalidDataException("Invalid Google Fonts path.");return new Uri("https://raw.githubusercontent.com/google/fonts/main/"+folder+"/"+Uri.EscapeDataString(file));}
 internal static async Task<byte[]> Fetch(Uri url,int limit,CancellationToken token,HttpClient client=null){
  using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token)){
  deadline.CancelAfter(TimeSpan.FromSeconds(45));token=deadline.Token;
  using(var response=await (client??http).GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false)){
   response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>limit)throw new InvalidDataException("Font download exceeds the size limit.");
   using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))using(var result=new MemoryStream()){var buffer=new byte[16384];int read;while((read=await stream.ReadAsync(buffer,0,buffer.Length,token).ConfigureAwait(false))>0){if(result.Length+read>limit)throw new InvalidDataException("Font download exceeds the size limit.");result.Write(buffer,0,read);}return result.ToArray();}
  }
  }
 }
 internal static GoogleFontEntry[] ParseCatalog(string json){
  var data=new JavaScriptSerializer{MaxJsonLength=40*1024*1024}.Deserialize<Dictionary<string,object>>(json);if(data.ContainsKey("truncated")&&(bool)data["truncated"])throw new InvalidDataException("Google's font listing was incomplete. Please retry later.");
  var paths=((IEnumerable)data["tree"]).Cast<Dictionary<string,object>>().Select(v=>v["path"] as string).Where(p=>p!=null).ToArray();
  var firstFonts=paths.Where(p=>p.EndsWith(".ttf",StringComparison.OrdinalIgnoreCase)&&!p.Contains("Italic")).GroupBy(p=>p.Substring(0,p.LastIndexOf('/'))).ToDictionary(g=>g.Key,g=>g.First());
  return paths.Where(p=>p.EndsWith("/METADATA.pb",StringComparison.Ordinal)).Select(p=>p.Substring(0,p.Length-12)).Where(SafeFolder).Distinct().Select(folder=>{
   string filename;firstFonts.TryGetValue(folder,out filename);
   string name=filename==null?folder.Split('/')[1]:Path.GetFileNameWithoutExtension(filename).Split('[','-')[0];name=Regex.Replace(name,@"([a-z])([A-Z])","$1 $2");return new GoogleFontEntry{Folder=folder,Name=name};
  }).OrderBy(f=>f.Name,StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public static async Task<GoogleFontEntry[]> Catalog(CancellationToken token){
  Directory.CreateDirectory(Home);string file=Path.Combine(Home,"catalog.json");
  if(File.Exists(file)&&DateTime.UtcNow-File.GetLastWriteTimeUtc(file)<TimeSpan.FromDays(7))try{return ParseCatalog(File.ReadAllText(file));}catch{}
  try{var bytes=await Fetch(new Uri("https://api.github.com/repos/google/fonts/git/trees/main?recursive=1"),32*1024*1024,token).ConfigureAwait(false);var text=Encoding.UTF8.GetString(bytes);var result=ParseCatalog(text);AtomicWrite(file,bytes);return result;}
  catch(OperationCanceledException){throw;}catch{if(File.Exists(file))return ParseCatalog(File.ReadAllText(file));throw;}
 }
 internal static string[] FontFiles(string metadata){return Regex.Matches(metadata,@"fonts\s*\{([^{}]*)\}",RegexOptions.Singleline).Cast<Match>().Where(m=>Regex.IsMatch(m.Groups[1].Value,"style:\\s*\"normal\"")) .OrderBy(m=>Regex.IsMatch(m.Groups[1].Value,@"weight:\s*400\b")?0:1).Select(m=>Regex.Match(m.Groups[1].Value,"filename:\\s*\"([^\"]+)\"").Groups[1].Value).Where(f=>f.EndsWith(".ttf",StringComparison.OrdinalIgnoreCase)).Distinct().Take(8).ToArray();}
 public static async Task<GoogleFontPreview> Preview(GoogleFontEntry entry,CancellationToken token,HttpClient client=null,string cacheRoot=null){
  var metadata=Encoding.UTF8.GetString(await Fetch(Raw(entry.Folder,"METADATA.pb"),512*1024,token,client).ConfigureAwait(false));
  string license=Regex.Match(metadata,"(?m)^license:\\s*\"([^\"]+)\"").Groups[1].Value;
  string licenseFile=license=="OFL"?"OFL.txt":license=="APACHE2"?"LICENSE.txt":license=="UFL"?"LICENCE.txt":null;if(licenseFile==null)throw new InvalidDataException("This font's license is not supported yet.");
  string folder=Path.Combine(cacheRoot??Home,"Previews",entry.Folder.Replace('/','-'));Directory.CreateDirectory(folder);
  foreach(string name in FontFiles(metadata)){
   token.ThrowIfCancellationRequested();string file=Path.Combine(folder,Path.GetFileName(name));
   if(!File.Exists(file)){var bytes=await Fetch(Raw(entry.Folder,name),20*1024*1024,token,client).ConfigureAwait(false);ValidateFont(bytes);AtomicWrite(file,bytes);}
   var family=Fonts.GetFontFamilies(new Uri(folder+Path.DirectorySeparatorChar)).FirstOrDefault();GlyphTypeface glyph;
   if(family!=null&&new Typeface(family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out glyph))return new GoogleFontPreview{Folder=entry.Folder,File=file,License=licenseFile,Family=family,Name=family.FamilyNames.Values.FirstOrDefault()??entry.Name};
  }
  throw new InvalidDataException("Windows could not preview this font. Try another family.");
 }
 internal static void ValidateFont(byte[] bytes){if(bytes==null||bytes.Length<12||!(bytes[0]==0&&bytes[1]==1&&bytes[2]==0&&bytes[3]==0))throw new InvalidDataException("The download was not a TrueType font.");}
 static void AtomicWrite(string path,byte[] bytes){string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllBytes(temp,bytes);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 public static void PrunePreviews(){try{string root=Path.Combine(Home,"Previews");if(!Directory.Exists(root))return;var dirs=new DirectoryInfo(root).GetDirectories().OrderByDescending(d=>d.LastWriteTimeUtc).ToArray();long bytes=0;for(int i=0;i<dirs.Length;i++){bytes+=dirs[i].GetFiles().Sum(f=>f.Length);if(i>=20||bytes>96L*1024*1024)try{foreach(var file in dirs[i].GetFiles())file.Delete();dirs[i].Delete();}catch{}}}catch{}}
 public static async Task Install(GoogleFontPreview preview,CancellationToken token,HttpClient client=null,string destinationRoot=null){
  var license=await Fetch(Raw(preview.Folder,preview.License),512*1024,token,client).ConfigureAwait(false);token.ThrowIfCancellationRequested();
  string directory=Path.Combine(destinationRoot??RiceFont.DownloadFolder,preview.Folder.Replace('/','-'));Directory.CreateDirectory(directory);
  AtomicWrite(Path.Combine(directory,preview.License),license);string target=Path.Combine(directory,Path.GetFileName(preview.File));if(!File.Exists(target))AtomicWrite(target,File.ReadAllBytes(preview.File));
 }
}

sealed class GoogleFontsView:StackPanel {
 readonly Button browse=RiceLayout.Button("Browse Google Fonts","GoogleFontsBrowse"),download=RiceLayout.Button("Download & use","GoogleFontsDownload");
 readonly TextBox search=new TextBox{ToolTip="Search Google Fonts by family name",Margin=new Thickness(0,6,0,6)},sample=new TextBox{Text="The quick brown fox jumps over the lazy dog. 0123456789",Margin=new Thickness(0,6,0,6)};
 readonly TextBlock status=RiceLayout.Hint("Preview and download Google Fonts for Rime. No Windows installation or account needed."),preview=new TextBlock{FontSize=22,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(4,6,4,6)};
 readonly ListBox list=new ListBox{Height=180,Margin=new Thickness(0,6,0,0)};
 readonly StackPanel previewPanel=new StackPanel{Visibility=Visibility.Collapsed};
 readonly TextBlock noResults=RiceLayout.Hint("No matching fonts. Try a different name.");
 readonly StackPanel browser=new StackPanel{Visibility=Visibility.Collapsed};readonly Action<string> installed;
 readonly System.Windows.Threading.DispatcherTimer rowDelay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
 readonly SemaphoreSlim rowSlots=new SemaphoreSlim(2,2);
 readonly Dictionary<string,GoogleFontPreview> rowCache=new Dictionary<string,GoogleFontPreview>();
 readonly LinkedList<GoogleFontEntry> recentRows=new LinkedList<GoogleFontEntry>();
 CancellationTokenSource rows;
 internal Func<GoogleFontEntry,CancellationToken,Task<GoogleFontPreview>> LoadPreview=(entry,token)=>GoogleFonts.Preview(entry,token);
 GoogleFontEntry[] catalog;GoogleFontPreview selected;CancellationTokenSource lifetime,selection;int revision,loadRevision;bool loading;
 public GoogleFontsView(Action<string> installed){this.installed=installed;Margin=new Thickness(0,6,0,10);Children.Add(browse);Children.Add(status);Children.Add(browser);RiceLayout.StyleSearch(search);PaletteEditor.Field(sample);browser.Children.Add(RiceLayout.Hint("Search fonts"));var searchHost=new Grid();searchHost.Children.Add(search);var placeholder=new TextBlock{Text="Type a font name...",Foreground=ControlCenterTheme.Current.Brush("Muted"),Margin=new Thickness(9,0,9,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};searchHost.Children.Add(placeholder);search.TextChanged+=delegate{placeholder.Visibility=String.IsNullOrEmpty(search.Text)?Visibility.Visible:Visibility.Collapsed;};browser.Children.Add(searchHost);browser.Children.Add(RiceLayout.Hint("Font families - select one to preview"));browser.Children.Add(list);browser.Children.Add(noResults);noResults.Visibility=Visibility.Collapsed;browser.Children.Add(previewPanel);previewPanel.Children.Add(RiceLayout.Hint("Preview text - type your own sample"));previewPanel.Children.Add(sample);previewPanel.Children.Add(preview);previewPanel.Children.Add(download);download.IsEnabled=false;System.Windows.Automation.AutomationProperties.SetName(search,"Search Google Fonts");System.Windows.Automation.AutomationProperties.SetName(list,"Google Fonts results");System.Windows.Automation.AutomationProperties.SetName(sample,"Font preview sample text");
  var fieldTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'><Border x:Name='FontFieldSurface' CornerRadius='8' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'><ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/></Border></ControlTemplate>");search.Template=sample.Template=fieldTemplate;
  list.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ListBox'><Border x:Name='FontResultsSurface' CornerRadius='8' Background='{TemplateBinding Background}' BorderBrush='{DynamicResource ThemeBorder}' BorderThickness='1' Padding='4'><ScrollViewer Focusable='False' CanContentScroll='{TemplateBinding ScrollViewer.CanContentScroll}' HorizontalScrollBarVisibility='Disabled' VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border></ControlTemplate>");
  list.Background=ControlCenterTheme.Current.Brush("Raised");list.Foreground=ControlCenterTheme.Current.Brush("Text");list.BorderThickness=new Thickness(0);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);preview.Text=sample.Text;VirtualizingPanel.SetIsVirtualizing(list,true);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
  var row=new FrameworkElementFactory(typeof(TextBlock));row.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Name"));row.SetBinding(TextBlock.FontFamilyProperty,new System.Windows.Data.Binding("PreviewFamily"));row.SetValue(TextBlock.FontSizeProperty,16.0);row.SetValue(TextBlock.PaddingProperty,new Thickness(4,3,4,3));row.SetValue(TextBlock.MinHeightProperty,28.0);row.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);list.ItemTemplate=new DataTemplate{VisualTree=row};
  list.IsVisibleChanged+=delegate{if(list.IsVisible)QueueRows();else StopRows();};list.Loaded+=delegate{QueueRows();};list.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((sender,e)=>{if(e.VerticalChange!=0||e.ViewportHeightChange!=0||e.ExtentHeightChange!=0)QueueRows();}));rowDelay.Tick+=async delegate{rowDelay.Stop();await LoadRows();};
  search.TextChanged+=delegate{Filter();};sample.TextChanged+=delegate{preview.Text=sample.Text;};browse.Click+=async delegate{await Browse();};list.SelectionChanged+=async delegate{await Select();};download.Click+=async delegate{await Download();};
  Unloaded+=delegate{StopRows();selected=null;download.IsEnabled=false;preview.FontFamily=RiceFont.Current;++revision;++loadRevision;browse.IsEnabled=true;if(lifetime!=null)lifetime.Cancel();if(selection!=null)selection.Cancel();loading=false;System.Threading.Tasks.Task.Run((Action)GoogleFonts.PrunePreviews);};
 }
 void StopRows(){rowDelay.Stop();if(rows!=null){rows.Cancel();rows.Dispose();rows=null;}}
 void QueueRows(){StopRows();if(lifetime!=null&&!lifetime.IsCancellationRequested&&list.IsVisible)rowDelay.Start();}
 internal GoogleFontEntry[] VisibleRows(){if(list.ActualHeight<=0)return new GoogleFontEntry[0];var found=new List<GoogleFontEntry>();for(int i=0;i<list.Items.Count;i++){var row=list.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement;if(row==null)continue;var bounds=row.TransformToAncestor(list).TransformBounds(new Rect(row.RenderSize));if(bounds.Bottom>0&&bounds.Top<list.ActualHeight){var entry=list.Items[i] as GoogleFontEntry;if(entry!=null)found.Add(entry);}}return found.Take(12).ToArray();}
 void Remember(GoogleFontEntry entry,GoogleFontPreview value){rowCache[entry.Folder]=value;entry.PreviewFamily=value.Family;var prior=recentRows.First;while(prior!=null&&prior.Value.Folder!=entry.Folder)prior=prior.Next;if(prior!=null){if(prior.Value!=entry)prior.Value.PreviewFamily=null;recentRows.Remove(prior);}recentRows.AddLast(entry);while(recentRows.Count>24){var old=recentRows.First.Value;recentRows.RemoveFirst();old.PreviewFamily=null;rowCache.Remove(old.Folder);}}
 internal async Task LoadRows(){if(lifetime==null||lifetime.IsCancellationRequested||!list.IsVisible&&PresentationSource.FromVisual(list)!=null)return;StopRows();rows=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);var token=rows.Token;await Task.WhenAll(VisibleRows().Select(async entry=>{bool acquired=false;try{GoogleFontPreview cached;if(rowCache.TryGetValue(entry.Folder,out cached)){Remember(entry,cached);return;}await rowSlots.WaitAsync(token);acquired=true;token.ThrowIfCancellationRequested();var value=await LoadPreview(entry,token);if(!token.IsCancellationRequested)Remember(entry,value);}catch(OperationCanceledException){}catch{/* Keep a readable name when a font cannot be previewed; selecting it shows details. */}finally{if(acquired)rowSlots.Release();}}));}
 async Task Browse(){if(loading)return;int ticket=++loadRevision;if(lifetime==null||lifetime.IsCancellationRequested){if(lifetime!=null)lifetime.Dispose();lifetime=new CancellationTokenSource();}browser.Visibility=Visibility.Collapsed;loading=true;browse.IsEnabled=false;status.Text="Loading Google Fonts...";try{var token=lifetime.Token;var entries=await Task.Run(()=>GoogleFonts.Catalog(token),token);if(ticket!=loadRevision)return;catalog=entries;Filter();browser.Visibility=Visibility.Visible;QueueRows();status.Text=catalog.Length+" families. Visible names preview themselves; select one for a larger sample.";}catch(OperationCanceledException){if(ticket==loadRevision&&!lifetime.IsCancellationRequested)status.Text="Google Fonts timed out. Click Browse Google Fonts to retry.";}catch(Exception e){if(ticket!=loadRevision)return;status.Text="Couldn't load Google Fonts: "+Failure(e)+" Click Browse Google Fonts to retry.";}finally{if(ticket==loadRevision){loading=false;browse.IsEnabled=true;}}}
 static string Failure(Exception error){WallpaperSwitcher.Log("Google Fonts: "+error);return error.GetBaseException().Message;}
 void Filter(){if(catalog==null)return;string query=Regex.Replace(search.Text??"",@"\s+","");list.ItemsSource=catalog.Where(f=>Regex.Replace(f.Name,@"\s+","").IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||f.Folder.Split('/')[1].IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(f=>f.Name,StringComparer.OrdinalIgnoreCase).ToArray();noResults.Visibility=list.Items.Count==0?Visibility.Visible:Visibility.Collapsed;QueueRows();}
 async Task Select(){int ticket=++revision;selected=null;download.IsEnabled=false;if(selection!=null){selection.Cancel();selection.Dispose();}previewPanel.Visibility=Visibility.Collapsed;var entry=list.SelectedItem as GoogleFontEntry;if(entry==null){preview.Visibility=Visibility.Collapsed;return;}selection=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);var token=selection.Token;status.Text="Loading regular-style preview for "+entry.Name+"...";preview.Visibility=Visibility.Collapsed;try{GoogleFontPreview value;if(!rowCache.TryGetValue(entry.Folder,out value))value=await LoadPreview(entry,token);if(ticket!=revision)return;Remember(entry,value);selected=value;preview.FontFamily=value.Family;preview.Visibility=Visibility.Visible;previewPanel.Visibility=Visibility.Visible;status.Text=value.Name+" — preview only; your current font has not changed.";download.IsEnabled=true;}catch(OperationCanceledException){if(ticket==revision&&!token.IsCancellationRequested)status.Text="Preview timed out. Select the family again to retry.";}catch(Exception e){if(ticket==revision)status.Text="Preview unavailable: "+Failure(e);}}
 async Task Download(){var value=selected;if(value==null||lifetime==null||lifetime.IsCancellationRequested)return;download.IsEnabled=false;list.IsEnabled=false;status.Text="Saving "+value.Name+"...";try{var token=lifetime.Token;await GoogleFonts.Install(value,token);token.ThrowIfCancellationRequested();RiceFont.Refresh();installed(value.Name);status.Text=value.Name+" downloaded and selected. Saved privately for Rime.";}catch(OperationCanceledException){if(!lifetime.IsCancellationRequested)status.Text="Download timed out. Please retry.";}catch(Exception e){status.Text="Download failed: "+Failure(e);}finally{list.IsEnabled=true;download.IsEnabled=selected!=null;}}
}
