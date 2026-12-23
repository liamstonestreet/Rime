using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

/// <summary>Drag a settings section by its header to reorder a tab (Ctrl+Up/Down from the keyboard).
/// The order is kept in section-order.json, which updates never overwrite. A tab still in its default order
/// has no entry there, so it follows the defaults.</summary>
sealed class SectionOrder {
 internal static bool Dragging {get;private set;} // keeps the panel open while the pointer is outside it
 static readonly JavaScriptSerializer json=new JavaScriptSerializer();
 static string StorePath {get{return Path.Combine(AppCatalog.Folder,"section-order.json");}}
 static Dictionary<string,string[]> Read(){try{return json.Deserialize<Dictionary<string,string[]>>(File.ReadAllText(StorePath))??new Dictionary<string,string[]>();}catch{return new Dictionary<string,string[]>();}}

 /// <summary>The saved order, without names that no longer exist. A section it does not know (added by an update)
 /// goes after the one it follows by default.</summary>
 internal static List<string> Arrange(IList<string> defaults,IEnumerable<string> saved){
  var order=(saved??new string[0]).Where(defaults.Contains).Distinct().ToList();if(order.Count==0)return defaults.ToList();
  for(int i=0;i<defaults.Count;i++)if(!order.Contains(defaults[i]))order.Insert(i==0?0:order.IndexOf(defaults[i-1])+1,defaults[i]);
  return order;
 }

 readonly StackPanel panel;readonly string page;readonly string[] defaults;readonly Button reset;
 readonly DispatcherTimer edge=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(15)};
 SectionExpander held;bool moving;Point pressed;double heldTop,slot;int from,to;List<SectionExpander> others;double[] tops,heights;ScrollViewer scroll;

 /// <summary>Puts a tab's sections in the saved order and makes them draggable. Sections must be next to each other.</summary>
 internal static SectionOrder Attach(StackPanel panel,string page){return new SectionOrder(panel,page);}
 SectionOrder(StackPanel panel,string page){
  this.panel=panel;this.page=page;var sections=Sections();defaults=sections.Select(s=>s.Name).ToArray();foreach(var section in sections)Wire(section);
  reset=RiceLayout.Button("Reset section order","SectionReset_"+page);reset.HorizontalAlignment=HorizontalAlignment.Left;reset.Margin=new Thickness(0,8,0,4);reset.ToolTip="Put these sections back in their default order";reset.Click+=delegate{Move(defaults);};panel.Children.Add(reset);
  edge.Tick+=delegate{EdgeScroll();};string[] saved;Read().TryGetValue(page,out saved);Place(Arrange(defaults,saved));
 }
 List<SectionExpander> Sections(){return panel.Children.OfType<SectionExpander>().ToList();}
 internal string[] Order {get{return Sections().Select(s=>s.Name).ToArray();}}
 static TranslateTransform Shift(UIElement section){var shift=section.RenderTransform as TranslateTransform;if(shift==null)section.RenderTransform=shift=new TranslateTransform();return shift;}
 static void Glide(UIElement section,double start,double end){
  var shift=Shift(section);shift.BeginAnimation(TranslateTransform.YProperty,null);shift.Y=end;var time=SystemParameters.ClientAreaAnimation?Motion.Time(170):TimeSpan.Zero;
  if(Math.Abs(start-end)>.5&&time>TimeSpan.Zero)shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(start,end,time){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
 }
 void Place(IList<string> order){
  var now=Order;var byName=Sections().ToDictionary(s=>s.Name);if(now.Length==0)return;int first=panel.Children.IndexOf(byName[now[0]]);
  Action<string,int> put=(name,at)=>{panel.Children.Remove(byName[name]);panel.Children.Insert(first+at,byName[name]);};
  // One section moved: take out only that one, since leaving the page ends previews and saves edits.
  var moved=now.SequenceEqual(order)?null:now.FirstOrDefault(name=>now.Where(n=>n!=name).SequenceEqual(order.Where(n=>n!=name)));
  if(moved!=null)put(moved,order.IndexOf(moved));else for(int i=0;i<order.Count;i++)if(panel.Children[first+i]!=byName[order[i]])put(order[i],i);
  reset.Visibility=order.SequenceEqual(defaults)?Visibility.Collapsed:Visibility.Visible;
 }
 /// <summary>Applies and saves an order; every section glides from where it was on screen.</summary>
 internal void Move(IList<string> order){
  order=order.ToArray();var before=Sections().ToDictionary(s=>s,s=>s.TranslatePoint(new Point(),panel).Y);var focus=Sections().FirstOrDefault(s=>Toggle(s)!=null&&Toggle(s).IsKeyboardFocused);
  Place(order);panel.UpdateLayout();
  foreach(var section in before.Keys){Glide(section,0,0);Glide(section,before[section]-section.TranslatePoint(new Point(),panel).Y,0);}
  if(focus!=null)Toggle(focus).Focus();
  try{var all=Read();if(order.SequenceEqual(defaults))all.Remove(page);else all[page]=order.ToArray();string temp=StorePath+".tmp";File.WriteAllText(temp,json.Serialize(all));if(File.Exists(StorePath))File.Replace(temp,StorePath,null);else File.Move(temp,StorePath);}
  catch(Exception e){reset.ToolTip="The order could not be saved: "+e.Message;}
 }
 static FrameworkElement Toggle(SectionExpander section){return section.Template==null?null:section.Template.FindName("SectionToggle",section) as FrameworkElement;}

 void Wire(SectionExpander section){
  var title=(UIElement)section.Header;section.Header=null;var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition());
  var dots=new GeometryGroup();for(int x=0;x<2;x++)for(int y=0;y<3;y++)dots.Children.Add(new EllipseGeometry(new Point(1.2+x*5,1.2+y*5),1.2,1.2));
  row.Children.Add(new Border{Name=section.Name+"Grip",Background=Brushes.Transparent,Padding=new Thickness(2,6,11,6),VerticalAlignment=VerticalAlignment.Center,Cursor=Cursors.SizeAll,ToolTip="Drag to reorder (Ctrl+Up / Ctrl+Down)",Child=new System.Windows.Shapes.Path{Data=dots,Fill=ControlCenterTheme.Current.Brush("Muted"),Opacity=.75}});
  Grid.SetColumn(title,1);row.Children.Add(title);section.Header=row;
  section.PreviewMouseLeftButtonDown+=(o,e)=>{var toggle=Toggle(section);if(toggle==null||!toggle.IsMouseOver||moving)return;held=section;pressed=e.GetPosition(panel);};
  section.PreviewMouseMove+=(o,e)=>{if(held!=section)return;if(e.LeftButton!=MouseButtonState.Pressed){if(!moving)held=null;return;}double y=e.GetPosition(panel).Y;
   if(!moving){if(Math.Abs(y-pressed.Y)<Math.Max(5,SystemParameters.MinimumVerticalDragDistance))return;
    Start(section);if(!Mouse.Capture(section)){Drop(false);return;} // takes the press from the header, so letting go does not open it
    edge.Start();section.Cursor=Cursors.SizeAll;}
   DragTo(y-pressed.Y);e.Handled=true;};
  section.PreviewMouseLeftButtonUp+=(o,e)=>{if(held!=section)return;if(!moving){held=null;return;}e.Handled=true;Drop(true);};
  section.LostMouseCapture+=(o,e)=>{if(held==section&&moving&&e.OriginalSource==section)Drop(false);}; // interrupted, for example by Escape
  section.PreviewKeyDown+=(o,e)=>{var toggle=Toggle(section);if(toggle==null||!toggle.IsKeyboardFocused||Keyboard.Modifiers!=ModifierKeys.Control||(e.Key!=Key.Up&&e.Key!=Key.Down))return;e.Handled=true;Step(section,e.Key==Key.Up?-1:1);};
 }
 internal void Step(SectionExpander section,int by){if(moving)return;var order=Order.ToList();int at=order.IndexOf(section.Name),next=at+by;if(next<0||next>=order.Count)return;order.RemoveAt(at);order.Insert(next,section.Name);Move(order);panel.UpdateLayout();section.BringIntoView(new Rect(0,0,section.ActualWidth,60));}

 internal void Start(SectionExpander section){
  var all=Sections();foreach(var each in all)Glide(each,0,0); // measure settled positions
  held=section;moving=true;Dragging=true;from=to=all.IndexOf(section);slot=section.ActualHeight+section.Margin.Top+section.Margin.Bottom;heldTop=section.TranslatePoint(new Point(),panel).Y;
  others=all.Where(s=>s!=section).ToList();heights=others.Select(s=>s.ActualHeight).ToArray();tops=others.Select((s,i)=>s.TranslatePoint(new Point(),panel).Y-(i>=from?slot:0)).ToArray(); // as if the held section were gone
  for(DependencyObject node=panel;node!=null&&scroll==null;node=VisualTreeHelper.GetParent(node))scroll=node as ScrollViewer;
  Panel.SetZIndex(section,1);var frame=Frame(section);if(frame!=null){frame.Background=ControlCenterTheme.Current.Brush("Surface");frame.BorderBrush=ControlCenterTheme.Current.Brush("Accent");}
 }
 static Border Frame(SectionExpander section){return section.Template==null?null:section.Template.FindName("SectionFrame",section) as Border;}
 /// <summary>Moves the held section by the pointer's travel; the others make room once it passes their middle.</summary>
 internal void DragTo(double travel){
  if(others.Count==0)return;double low=Math.Min(heldTop,tops[0]),high=Math.Max(heldTop,tops[others.Count-1]+heights[others.Count-1]);
  double y=Math.Max(low-8,Math.Min(high+8,heldTop+travel));Shift(held).Y=y-heldTop;int now=0;while(now<others.Count&&y>tops[now]+heights[now]/2)now++;
  if(now==to)return;to=now;for(int i=0;i<others.Count;i++){double goal=i<from&&i>=to?slot:i>=from&&i<to?-slot:0;if(goal!=(double)(others[i].Tag??0.0)){others[i].Tag=goal;Glide(others[i],Shift(others[i]).Y,goal);}}
 }
 internal void Drop(bool keep){
  var section=held;edge.Stop();held=null;moving=false;Dragging=false;scroll=null;if(section.IsMouseCaptured)section.ReleaseMouseCapture();section.ClearValue(FrameworkElement.CursorProperty);
  Panel.SetZIndex(section,0);var frame=Frame(section);if(frame!=null){frame.ClearValue(Border.BackgroundProperty);frame.ClearValue(Border.BorderBrushProperty);}
  foreach(var other in others)other.Tag=null;
  if(!keep||to==from){foreach(var each in others.Concat(new[]{section}))Glide(each,Shift(each).Y,0);return;}
  var order=others.Select(s=>s.Name).ToList();order.Insert(to,section.Name);Move(order);
 }
 // Near the top or bottom of the visible part of the tab, scrolls on, faster closer to the edge.
 void EdgeScroll(){
  if(!moving||scroll==null)return;double y=Mouse.GetPosition(scroll).Y,by=y<40?(y-40)/4:y>scroll.ActualHeight-40?(y-scroll.ActualHeight+40)/4:0;if(by==0||scroll.ScrollableHeight<=0)return;
  scroll.ScrollToVerticalOffset(scroll.VerticalOffset+Math.Max(-14,Math.Min(14,by)));scroll.UpdateLayout();DragTo(Mouse.GetPosition(panel).Y-pressed.Y);
 }
}
