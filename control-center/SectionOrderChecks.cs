using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class SectionOrderChecks {
 static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
 internal static void Run(RimeControlCenter win){
  var defaults=new[]{"a","b","c","d"};Func<string[],string> arrange=saved=>String.Join("",SectionOrder.Arrange(defaults,saved));
  Check(arrange(null)=="abcd"&&arrange(new[]{"gone"})=="abcd"&&arrange(new[]{"d","a","b","c"})=="dabc","Saved section order was not applied");
  Check(arrange(new[]{"d","c","gone","c","b"})=="adcb"&&arrange(new[]{"d","a","c"})=="dabc","A new section must follow its default neighbour, and unknown or repeated names must be ignored");
  string path=Path.Combine(AppCatalog.Folder,"section-order.json");string original=File.Exists(path)?File.ReadAllText(path):null;if(original!=null)File.Delete(path);
  var host=new Border{Width=480,Resources=win.Resources};Action layout=()=>{host.Measure(new Size(480,double.PositiveInfinity));host.Arrange(new Rect(host.DesiredSize));host.UpdateLayout();};
  SectionOrder order=null;StackPanel panel=null;Action build=()=>{panel=new StackPanel();panel.Children.Add(RiceLayout.Hint("Intro"));foreach(var name in defaults)RiceLayout.Section(panel,name,"Section "+name,"Details").Children.Add(new Border{Height=200});order=SectionOrder.Attach(panel,"check");host.Child=panel;layout();};
  Func<string,SectionExpander> section=name=>panel.Children.OfType<SectionExpander>().Single(s=>s.Name==name);Func<string> now=()=>String.Join("",order.Order);Func<Button> reset=()=>panel.Children.OfType<Button>().Single();
  try{
   build();Check(now()=="abcd"&&reset().Visibility==Visibility.Collapsed,"Sections must start in the default order with no reset button");
   double step=section("b").TranslatePoint(new Point(),panel).Y-section("a").TranslatePoint(new Point(),panel).Y;
   order.Start(section("a"));Check(SectionOrder.Dragging,"The panel must stay open during a drag");order.DragTo(step*.3);order.Drop(true);Check(now()=="abcd"&&!SectionOrder.Dragging&&!File.Exists(path),"A short drag must change nothing");
   order.Start(section("a"));order.DragTo(step*2.1);order.Drop(true);layout();Check(now()=="bcad"&&reset().Visibility==Visibility.Visible,"Dragging down failed: "+now());
   order.Start(section("d"));order.DragTo(-9999);order.Drop(true);layout();Check(now()=="dbca","Dragging past the top must stop at the first place: "+now());
   order.Start(section("d"));order.DragTo(9999);order.Drop(false);Check(now()=="dbca","A cancelled drag must keep the order");
   section("b").IsExpanded=true;section("b").Transition(false);layout();order.Start(section("c"));order.DragTo(-step*2);Check(now()=="dbca","The order must change on release only");order.DragTo(-section("b").ActualHeight);order.Drop(true);layout();Check(now()=="dcba"&&section("b").IsExpanded,"Dragging past an open section failed: "+now());
   order.Step(section("a"),1);Check(now()=="dcba","The last section cannot move down");order.Step(section("a"),-1);Check(now()=="dcab","Moving by keyboard failed");
   Check(panel.Children[0] is TextBlock&&panel.Children[panel.Children.Count-1] is Button,"The introduction and reset button must stay in place");
   build();Check(now()=="dcab"&&reset().Visibility==Visibility.Visible,"The order must survive a restart: "+now());
   reset().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Check(now()=="abcd"&&reset().Visibility==Visibility.Collapsed&&!File.ReadAllText(path).Contains("check"),"Reset must restore the default order and forget the saved one");
   var appearance=(StackPanel)RiceLayout.BuildAppearance().Children[0];Check(appearance.Children.OfType<SectionExpander>().First().Name=="AppearanceBar","Bar & Corners must be the first Appearance section");
   // A drag in progress (checks\section-drag.png).
   order.Start(section("a"));order.DragTo(step*1.4);host.Background=ControlCenterTheme.Current.Brush("Surface");layout();var image=new RenderTargetBitmap(960,(int)(host.ActualHeight*2),192,192,PixelFormats.Pbgra32);image.Render(host);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"section-drag.png")))png.Save(file);order.Drop(false);
  }finally{if(original!=null)File.WriteAllText(path,original);else if(File.Exists(path))File.Delete(path);}
  Console.WriteLine("PASS: sections drag, move by keyboard, keep their order after a restart, take in new sections and reset.");
 }
}
