using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

/// <summary>An app the user can pick: its friendly name and the executable name the settings store.</summary>
sealed class AppSuggestion {public string Name,Exe,Path;public bool Running;}

/// <summary>
/// Type-ahead for Control Center fields. App lists suggest running apps first, then installed ones,
/// matching the friendly name or the executable; a click or Enter puts "name.exe" in the field.
/// Font lists filter as you type. Keyboard focus never leaves the field, so its own save behavior holds.
/// </summary>
static class Suggestions {
 static readonly object gate=new object();static List<AppSuggestion> apps=new List<AppSuggestion>();static DateTime built=DateTime.MinValue;static bool building;

 /// <summary>Running windowed apps, then Start menu apps; rebuilt in the background when older than 30 seconds.</summary>
 internal static List<AppSuggestion> Apps(Action ready){
  lock(gate){
   if(!building&&DateTime.UtcNow-built>TimeSpan.FromSeconds(30)){
    building=true;
    Task.Run(()=>{List<AppSuggestion> next;try{next=Collect();}catch{next=null;}lock(gate){if(next!=null){apps=next;built=DateTime.UtcNow;}building=false;}if(ready!=null&&next!=null)ready();});
   }
   return apps;
  }
 }
 static List<AppSuggestion> Collect(){
  var result=new Dictionary<string,AppSuggestion>(StringComparer.OrdinalIgnoreCase);
  var own=Process.GetCurrentProcess().Id;
  EnumWindows((h,p)=>{
   try{
    if(!IsWindowVisible(h)||GetWindow(h,4)!=IntPtr.Zero||GetWindowTextLength(h)==0||(GetWindowLong(h,-20)&0x80)!=0)return true;
    uint pid;GetWindowThreadProcessId(h,out pid);if(pid==0||pid==own)return true;
    var path=ProcessList.Path(pid);if(path.Length==0)return true;var exe=System.IO.Path.GetFileName(path);
    if(result.ContainsKey(exe)||exe.Equals("explorer.exe",StringComparison.OrdinalIgnoreCase)||exe.Equals("ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase))return true;
    result[exe]=new AppSuggestion{Name=Friendly(path),Exe=exe,Path=path,Running=true};
   }catch{}
   return true;
  },IntPtr.Zero);
  foreach(var entry in AppCatalog.Load()){
   try{
    if(String.IsNullOrEmpty(entry.Executable)||!entry.Executable.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))continue;
    var exe=System.IO.Path.GetFileName(entry.Executable);if(result.ContainsKey(exe))continue;
    result[exe]=new AppSuggestion{Name=entry.Name,Exe=exe,Path=entry.Executable};
   }catch{}
  }
  return result.Values.OrderByDescending(a=>a.Running).ThenBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).ToList();
 }
 static string Friendly(string path){try{var description=FileVersionInfo.GetVersionInfo(path).FileDescription;if(!String.IsNullOrWhiteSpace(description))return description.Trim();}catch{}return System.IO.Path.GetFileNameWithoutExtension(path);}

 /// <summary>Best matches for one typed name: starts-with before contains, running before installed.</summary>
 internal static List<AppSuggestion> Match(IEnumerable<AppSuggestion> source,string typed,IEnumerable<string> already,int limit){
  typed=(typed??"").Trim();if(typed.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))typed=typed.Substring(0,typed.Length-4);
  var taken=new HashSet<string>(already.Select(Bare),StringComparer.OrdinalIgnoreCase);
  return source.Where(a=>!taken.Contains(Bare(a.Exe)))
   .Select(a=>new{a,score=Score(a,typed)}).Where(x=>x.score>=0)
   .OrderBy(x=>x.score).ThenByDescending(x=>x.a.Running).ThenBy(x=>x.a.Name,StringComparer.OrdinalIgnoreCase)
   .Take(limit).Select(x=>x.a).ToList();
 }
 static int Score(AppSuggestion a,string typed){
  if(typed.Length==0)return a.Running?0:-1;
  var exe=Bare(a.Exe);var name=a.Name??"";
  if(exe.StartsWith(typed,StringComparison.OrdinalIgnoreCase)||name.StartsWith(typed,StringComparison.OrdinalIgnoreCase))return 0;
  if(name.Split(' ','-','_','.').Any(word=>word.StartsWith(typed,StringComparison.OrdinalIgnoreCase)))return 1;
  if(exe.IndexOf(typed,StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf(typed,StringComparison.OrdinalIgnoreCase)>=0)return 2;
  return -1;
 }
 static string Bare(string value){value=(value??"").Trim();return value.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?value.Substring(0,value.Length-4):value;}

 /// <summary>The span of the name being typed in a comma, semicolon or line separated list.</summary>
 internal static void Token(string text,int caret,out int start,out int end){
  caret=Math.Max(0,Math.Min(caret,text.Length));
  start=caret;while(start>0&&",;\r\n|".IndexOf(text[start-1])<0)start--;
  end=caret;while(end<text.Length&&",;\r\n|".IndexOf(text[end])<0)end++;
 }
 /// <summary>Replaces the name being typed with the chosen executable and leaves the caret ready for the next.</summary>
 internal static string Insert(string text,int caret,string exe,out int newCaret){
  int start,end;Token(text,caret,out start,out end);
  string before=text.Substring(0,start).TrimEnd(' ');string after=text.Substring(end).TrimStart(' ');
  string lead=before.Length>0?(before.EndsWith("\n")?"":" "):"";
  string tail=after.Length>0?"":", ";
  if(after.Length>0&&!after.StartsWith(",")&&!after.StartsWith(";")&&!after.StartsWith("\r")&&!after.StartsWith("\n"))after=", "+after;
  string result=before+lead+exe+tail+after;newCaret=(before+lead+exe+tail).Length;return result;
 }

 static int openLists;
 /// <summary>Whether a suggestion list is showing; Control Center does not hide for the mouse leaving its panel then.</summary>
 internal static bool AnyOpen {get{return openLists>0;}}
 static Brush B(string role){return ControlCenterTheme.Current.Brush(role);}

 /// <summary>Adds app suggestions to a text field that holds executable names. Attach before the field's own Enter handler.</summary>
 public static Popup AttachApps(TextBox box){
  var list=new ListBox{Focusable=false,BorderThickness=new Thickness(0),Background=Brushes.Transparent,MaxHeight=280,HorizontalContentAlignment=HorizontalAlignment.Stretch};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  var popup=new Popup{PlacementTarget=box,Placement=PlacementMode.Bottom,StaysOpen=true,AllowsTransparency=true,Focusable=false,
   Child=new Border{Child=list,Background=B("Surface"),BorderBrush=B("Border"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(4),Margin=new Thickness(0,4,0,0)}};
  bool suppress=false;
  // Control Center stays open while a list may hang below its panel and the mouse is on it.
  popup.Opened+=delegate{openLists++;};popup.Closed+=delegate{openLists=Math.Max(0,openLists-1);};
  Action refresh=null;
  refresh=()=>{
   if(!box.IsKeyboardFocused){popup.IsOpen=false;return;}
   int start,end;Token(box.Text,box.CaretIndex,out start,out end);string typed=box.Text.Substring(start,end-start);
   var already=box.Text.Split(new[]{',',';','\r','\n','|'},StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Trim()).ToList();
   if(typed.Trim().Length>0)already.Remove(typed.Trim());
   var source=Apps(()=>box.Dispatcher.BeginInvoke(refresh));
   var matches=Match(source,typed,already,8);
   list.Items.Clear();foreach(var app in matches)list.Items.Add(Row(app));
   if(matches.Count>0)list.SelectedIndex=0;
   popup.MinWidth=box.ActualWidth;popup.IsOpen=matches.Count>0;
  };
  Action<AppSuggestion> accept=app=>{
   int caret;suppress=true;box.Text=Insert(box.Text,box.CaretIndex,app.Exe,out caret);box.CaretIndex=caret;suppress=false;
   popup.IsOpen=false;
  };
  box.TextChanged+=delegate{if(!suppress)refresh();};
  // On focus, suggest only for a fresh entry; a list ending in a finished name stays quiet until typed in.
  box.GotKeyboardFocus+=delegate{int start,end;Token(box.Text,box.CaretIndex,out start,out end);if(box.Text.Substring(start,end-start).Trim().Length==0)refresh();};
  box.LostKeyboardFocus+=delegate{popup.IsOpen=false;};
  CloseOnClickAway(box,()=>popup.IsOpen,()=>popup.IsOpen=false);
  box.PreviewKeyDown+=(sender,e)=>{
   if(!popup.IsOpen||list.Items.Count==0)return;
   if(e.Key==Key.Down){list.SelectedIndex=(list.SelectedIndex+1)%list.Items.Count;list.ScrollIntoView(list.SelectedItem);e.Handled=true;}
   else if(e.Key==Key.Up){list.SelectedIndex=(list.SelectedIndex+list.Items.Count-1)%list.Items.Count;list.ScrollIntoView(list.SelectedItem);e.Handled=true;}
   else if((e.Key==Key.Enter||e.Key==Key.Tab)&&list.SelectedItem!=null){accept((AppSuggestion)((FrameworkElement)list.SelectedItem).Tag);e.Handled=true;}
   else if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;}
  };
  // Mouse picks are handled before the list could take focus, so the field keeps it and does not save early.
  list.PreviewMouseLeftButtonDown+=(sender,e)=>{
   var element=e.OriginalSource as DependencyObject;while(element!=null&&!(element is ListBoxItem))element=VisualTreeHelper.GetParent(element);
   var item=element as ListBoxItem;if(item==null)return;accept((AppSuggestion)((FrameworkElement)item.Content).Tag);e.Handled=true;
  };
  return popup;
 }
 static FrameworkElement Row(AppSuggestion app){
  var row=new DockPanel{Tag=app,Margin=new Thickness(2,3,2,3),LastChildFill=true};
  ImageSource icon=null;try{if(!String.IsNullOrEmpty(app.Path))icon=AppIcons.GetExecutable(app.Path);}catch{}
  var image=new Image{Width=20,Height=20,Source=icon,Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(image,Dock.Left);row.Children.Add(image);
  if(app.Running){var badge=new TextBlock{Text="Running",FontSize=10,Foreground=B("Muted"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,2,0)};DockPanel.SetDock(badge,Dock.Right);row.Children.Add(badge);}
  var text=new StackPanel();text.Children.Add(new TextBlock{Text=app.Name,FontSize=12,Foreground=B("Text"),TextTrimming=TextTrimming.CharacterEllipsis});
  text.Children.Add(new TextBlock{Text=app.Exe,FontSize=10,Foreground=B("Muted"),TextTrimming=TextTrimming.CharacterEllipsis});row.Children.Add(text);
  return row;
 }

 /// <summary>Filters an editable ComboBox of strings to the entries containing what has been typed. Returns a way to replace the entries.</summary>
 public static Action<IList<string>> AttachFilter(ComboBox combo,IList<string> entries){
  // A view source would otherwise select its first entry, replacing the current text with it.
  combo.IsSynchronizedWithCurrentItem=false;
  var text0=combo.Text;var items=entries.ToList();var view=new ListCollectionView(items);combo.ItemsSource=view;combo.Text=text0;bool filtering=false;
  combo.AddHandler(TextBoxBase.TextChangedEvent,new TextChangedEventHandler((sender,e)=>{
   if(!combo.IsKeyboardFocusWithin||filtering)return;
   var edit=combo.Template.FindName("PART_EditableTextBox",combo) as TextBox;if(edit==null)return;
   string text=edit.Text;int caret=edit.CaretIndex;string typed=text.Trim();
   filtering=true;
   try{
    // Filtering can drop the selected entry, which would otherwise clear or replace what was typed.
    if(combo.SelectedIndex>=0)combo.SelectedIndex=-1;
    view.Filter=typed.Length==0||items.Contains(typed)?null:(Predicate<object>)(o=>((string)o).IndexOf(typed,StringComparison.OrdinalIgnoreCase)>=0);
    // A picked or exactly typed font needs no list; anything else opens the matches.
    if(view.Filter!=null&&!combo.IsDropDownOpen&&!view.IsEmpty)combo.IsDropDownOpen=true;
    if(edit.Text!=text)edit.Text=text;edit.SelectionLength=0;edit.CaretIndex=Math.Min(caret,edit.Text.Length);
   }finally{filtering=false;}
  }));
  combo.DropDownClosed+=delegate{view.Filter=null;};
  CloseOnClickAway(combo,()=>combo.IsDropDownOpen,()=>combo.IsDropDownOpen=false);
  return next=>{var text=combo.Text;items=next.ToList();view=new ListCollectionView(items);combo.ItemsSource=view;combo.Text=text;};
 }

 /// <summary>
 /// Closes a list when the user clicks or scrolls anywhere else in the window, switches to another
 /// window, or the owner hides. The list itself is its own window, so clicks inside it never reach here.
 /// </summary>
 internal static void CloseOnClickAway(FrameworkElement owner,Func<bool> isOpen,Action close){
  Window host=null;
  MouseButtonEventHandler down=(sender,e)=>{if(isOpen()&&!Inside(owner,e.OriginalSource as DependencyObject))close();};
  MouseWheelEventHandler wheel=(sender,e)=>{if(isOpen()&&!Inside(owner,e.OriginalSource as DependencyObject))close();};
  EventHandler away=(sender,e)=>{if(isOpen())close();};
  Action detach=()=>{if(host==null)return;host.PreviewMouseDown-=down;host.PreviewMouseWheel-=wheel;host.Deactivated-=away;host.LocationChanged-=away;host=null;};
  Action attach=()=>{var next=Window.GetWindow(owner);if(next==host)return;detach();host=next;if(host==null)return;host.PreviewMouseDown+=down;host.PreviewMouseWheel+=wheel;host.Deactivated+=away;host.LocationChanged+=away;};
  owner.Loaded+=delegate{attach();};owner.Unloaded+=delegate{if(isOpen())close();detach();};
  owner.IsVisibleChanged+=delegate{if(!owner.IsVisible&&isOpen())close();};
  if(owner.IsLoaded)attach();
 }
 internal static bool Inside(DependencyObject owner,DependencyObject source){
  while(source!=null){if(source==owner)return true;source=source is Visual||source is System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(source):LogicalTreeHelper.GetParent(source);}
  return false;
 }
 delegate bool EnumProc(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc proc,IntPtr p);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll")]static extern int GetWindowTextLength(IntPtr h);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
}
