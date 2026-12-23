using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

// One short-lived height clock per interaction, with no rendering subscription.
// Auto height after opening lets responsive controls reflow naturally.
class SectionExpander:Expander {
 static readonly DependencyProperty ActiveCountProperty=DependencyProperty.RegisterAttached("ActiveCount",typeof(int),typeof(SectionExpander),new PropertyMetadata(0));
 internal static bool Animating(Window window){return (int)window.GetValue(ActiveCountProperty)>0;}
 Window trackedOwner;Border details;RotateTransform arrow;int revision;
 // SlideSwap's height moves the panel the same way.
 internal static void Count(Window window,int by){if(window!=null)window.SetValue(ActiveCountProperty,Math.Max(0,(int)window.GetValue(ActiveCountProperty)+by));}
 void StopTracking(){if(trackedOwner==null)return;trackedOwner.SetValue(ActiveCountProperty,Math.Max(0,(int)trackedOwner.GetValue(ActiveCountProperty)-1));trackedOwner=null;}
 void Track(){StopTracking();trackedOwner=Window.GetWindow(this);if(trackedOwner!=null)trackedOwner.SetValue(ActiveCountProperty,(int)trackedOwner.GetValue(ActiveCountProperty)+1);}

 public SectionExpander(){SetResourceReference(StyleProperty,"SettingsSection");Loaded+=delegate{Settle();};Unloaded+=delegate{Settle();};}
 public override void OnApplyTemplate(){Settle();base.OnApplyTemplate();details=GetTemplateChild("Details") as Border;var path=GetTemplateChild("Arrow") as System.Windows.Shapes.Path;arrow=path==null?null:new RotateTransform();if(path!=null)path.RenderTransform=arrow;Settle();}
 protected override void OnExpanded(){base.OnExpanded();Transition(IsLoaded);}
 protected override void OnCollapsed(){base.OnCollapsed();Transition(IsLoaded);}
 void Settle(){++revision;StopTracking();if(details!=null){details.BeginAnimation(HeightProperty,null);details.Height=IsExpanded?Double.NaN:0;details.Visibility=IsExpanded?Visibility.Visible:Visibility.Collapsed;details.IsHitTestVisible=IsExpanded;details.IsEnabled=IsExpanded;}if(arrow!=null){arrow.BeginAnimation(RotateTransform.AngleProperty,null);arrow.Angle=IsExpanded?90:0;}}
 internal void Transition(bool animate){
  if(details==null)return;if(!animate){Settle();return;}
  int ticket=++revision;double from=details.ActualHeight;details.BeginAnimation(HeightProperty,null);details.Height=from;details.Visibility=Visibility.Visible;details.IsHitTestVisible=IsExpanded;details.IsEnabled=IsExpanded;
  double target=0;if(IsExpanded&&details.Child!=null){details.Child.Measure(new Size(Math.Max(1,ActualWidth),Double.PositiveInfinity));target=details.Child.DesiredSize.Height;}
  var duration=SystemParameters.ClientAreaAnimation?Motion.Time(190):TimeSpan.Zero;
  if(duration==TimeSpan.Zero){Settle();return;}
  Track();details.Height=target;var animation=new DoubleAnimation(from,target,duration){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop};
  animation.Completed+=delegate{if(ticket!=revision)return;StopTracking();details.BeginAnimation(HeightProperty,null);details.Height=IsExpanded?Double.NaN:0;if(!IsExpanded)details.Visibility=Visibility.Collapsed;};
  details.BeginAnimation(HeightProperty,animation,HandoffBehavior.SnapshotAndReplace);
  if(arrow!=null){double start=arrow.Angle;arrow.BeginAnimation(RotateTransform.AngleProperty,null);arrow.Angle=IsExpanded?90:0;arrow.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(start,arrow.Angle,duration){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop});}
 }
}
