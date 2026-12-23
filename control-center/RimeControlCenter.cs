using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Automation;

class RimeControlCenter : Window,IDisposable {
 static readonly string Request=ControlCenterRequests.Position;
 EventWaitHandle signal;bool interacting,disposed,hasClosed;
 internal bool HasClosed {get{return hasClosed;}}Action appearanceChanged,frostRendered,barGeometryChanged;Action<string> hoverAction,pinAction,focusAction;


 readonly List<string[]> anchors=new List<string[]>();
 // Anchor files are named center-anchor-<barX>_<barY>.txt (the bar window's physical origin), so a
 // re-registering bar overwrites its own file. Entries are the 7 file values plus that key.
 // Older files keyed by the clock position (some with wrong second-monitor coordinates) are removed.
 static readonly System.Text.RegularExpressions.Regex AnchorKey=new System.Text.RegularExpressions.Regex(@"^-?\d{1,6}_-?\d{1,6}$");
 void LoadAnchors(){RemoveBarBorder();anchors.Clear();foreach(var f in Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory,"center-anchor-*.txt")){try{var key=Path.GetFileNameWithoutExtension(f).Substring(14);if(!AnchorKey.IsMatch(key)){File.Delete(f);continue;}var v=File.ReadAllText(f).Split(' ');if(v.Length==7)anchors.Add(v.Concat(new[]{key}).ToArray());}catch{}}ScreenFrame.Refresh();RefreshBarAnchor();}
 // The clock/outer HWND can round up (63 for 62 drawable pixels at 125%). Use the drawable edge so the
 // control center's outline lands on the same pixel rows as the bar's bottom line. Measured at each
 // open (not at registration, when a restarting bar's window may still be mid-resize). Returns a copy.
 string[] SnapToBar(string[] v){RemoveBarBorder();v=(string[])v.Clone();var c=System.Globalization.CultureInfo.InvariantCulture;double cx=(double.Parse(v[3],c)+double.Parse(v[5],c))/2,top=double.Parse(v[4],c),bottom=double.Parse(v[6],c);
  var r=bars.Where(bar=>cx>=bar.left&&cx<bar.right).OrderBy(bar=>Math.Abs(top-bar.top)).FirstOrDefault();
  if(r.right>r.left){var drawable=BarDocking.Drawable(new System.Drawing.Rectangle(r.left,r.top,r.right-r.left,r.bottom-r.top),double.Parse(v[2],c),BarAppearance.Settings.BarHeight,(int)Math.Round(bottom));v[1]=v[6]=drawable.Bottom.ToString(c);if(v.Length>7)v[7]=r.left+"_"+r.top;}return v;}

 // Bar-edge outline: Edge is the band above the panel; it holds the line (up to 6). 8 DIPs is a whole
 // number of physical pixels at 100/125/150/175%, so the window top never lands between pixels.
 public const double Edge=8,Wing=24;
 // Line = floor(outline thickness x scale) physical pixels, in DIPs. Chromium snaps the bar's line to whole pixels
 // (a 3px line is 3 rows at 125%, not 3.75), so a fractional WPF stroke would add a faint extra row at the joint.
 double Line=3;System.Windows.Shapes.Path shell;PathFigure figure;
 void SetLine(double scale){double v=BarAppearance.Settings.EdgeLine(scale);if(Math.Abs(v-Line)<1e-6)return;Line=v;shell.StrokeThickness=v;UpdateShape(true);}
 readonly List<WindowRect> bars=new List<WindowRect>();
 // One shape draws the line, the wing fillets and the panel outline and fill, so the line follows
 // the panel edge as it moves. Its points change only while an animation runs; idle cost is zero.
 readonly LineSegment flatL=new LineSegment(),sideL=new LineSegment(),floor=new LineSegment(),sideR=new LineSegment(),flatR=new LineSegment(),coverR=new LineSegment{IsStroked=false},coverL=new LineSegment{IsStroked=false};
 readonly ArcSegment wingL=new ArcSegment{SweepDirection=SweepDirection.Clockwise},cornerL=new ArcSegment{SweepDirection=SweepDirection.Counterclockwise},cornerR=new ArcSegment{SweepDirection=SweepDirection.Counterclockwise},wingR=new ArcSegment{SweepDirection=SweepDirection.Clockwise};
 double shapeDepth=-1;
 static System.Windows.Point P(double x,double y){return new System.Windows.Point(x,y);}
 UIElement BuildShell(){
  // Nothing is painted above the line except across the opening. An opaque fill reaches the line's top
  // there to hide the bar's own line; a see-through one stops at the bar's bottom, because the bar
  // hides its line under the panel (ShowGap) and a second translucent layer would show as a strip.
  // (Window shadows can tint the bar, so a wider cover strip would show.)
  figure=new PathFigure{StartPoint=P(0,Edge-Line/2),IsClosed=false,IsFilled=true};
  glass.Figures.Add(figure);rim.Figures.Add(figure);UpdateShape(true);
  return shell=new System.Windows.Shapes.Path{Data=glass,Fill=B("Panel"),Stroke=B("Edge"),StrokeThickness=Line,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
 }
 // Depth h = visible panel height. Flat line at h=0; fillets and corners grow as it opens. The corners
 // follow the Rice tab's corner radius (24 at 100%); the wing fillets too, but no wider than the panel's
 // inset from the window edge (Wing), which they would otherwise overrun.
 double roundness=1;
 // Under an islands bar there is no line to continue, so the panel is an island of its own: a closed outline, with
 // the Edge band as the space between them. The window still starts at the bar, so the cursor can cross that space.
 static bool Detached {get{return BarAppearance.Settings.Islands;}}
 // Under a notch the panel pours out of it and comes free (NotchPour), ending where it does under Islands. This window
 // then reaches up to the top of the screen and draws the outline of both, leaving a hole where the bar's own glass,
 // clock and media show through. One window draws every moving edge, so nothing can drift apart.
 // At rest (rested) the two have nothing in common any more: the bar draws its notch and this window only the panel.
 static bool Notched {get{return BarAppearance.Settings.Notch;}}
 readonly ArcSegment flareL=new ArcSegment{SweepDirection=SweepDirection.Clockwise},flareR=new ArcSegment{SweepDirection=SweepDirection.Clockwise};string shapeKind;bool stays;
 // Each side of the pour from the top of the screen down: the notch's corner and bottom, the neck, the panel's top and side.
 readonly ArcSegment[] notchCorner=Arcs(SweepDirection.Counterclockwise),neck=Arcs(SweepDirection.Clockwise),topCorner=Arcs(SweepDirection.Counterclockwise);
 readonly LineSegment[] notchSide=Lines(),notchFloor=Lines(),panelTop=Lines();
 static ArcSegment[] Arcs(SweepDirection way){return new[]{new ArcSegment{SweepDirection=way},new ArcSegment{SweepDirection=way}};}
 static LineSegment[] Lines(){return new[]{new LineSegment(),new LineSegment()};}
 readonly PathGeometry glass=new PathGeometry(),rim=new PathGeometry(); // the panel's surface (less the hole), and its outline
 readonly LineSegment holeSideL=new LineSegment{IsStroked=false},holeFloor=new LineSegment{IsStroked=false},holeSideR=new LineSegment{IsStroked=false};
 readonly ArcSegment holeFlareL=new ArcSegment{SweepDirection=SweepDirection.Clockwise,IsStroked=false},holeCornerL=new ArcSegment{SweepDirection=SweepDirection.Counterclockwise,IsStroked=false},holeCornerR=new ArcSegment{SweepDirection=SweepDirection.Counterclockwise,IsStroked=false},holeFlareR=new ArcSegment{SweepDirection=SweepDirection.Clockwise,IsStroked=false};
 bool rested;static bool Fades {get{return BarAppearance.Settings.centerAnimation=="fade";}}
 readonly PathFigure hole=new PathFigure{IsClosed=false,IsFilled=true};
 Grid host,cut;readonly RectangleGeometry inside=new RectangleGeometry();LinearGradientBrush notchStroke;
 // The notch in this window, in DIPs (the registered anchor is the whole notch, from the top of the screen).
 bool anchored {get{return placed&&anchorRight>anchorLeft&&anchorBottom>anchorTop;}}
 double NotchLeft {get{return anchored?(anchorLeft-placeX)/placeScale:Width/2-120;}} double NotchRight {get{return anchored?(anchorRight-placeX)/placeScale:Width/2+120;}}
 internal double Head {get{return anchored?(anchorBottom-anchorTop)/placeScale:44;}}
 /// <summary>Where the panel's contents start in this window: below the line band (and the notch, if the bar is one).</summary>
 internal double Inset {get{return Notched?Head+Edge:Edge;}}
 void UseShape(){
  if(host!=null&&host.Margin.Top!=Inset)host.Margin=new Thickness(Wing,Inset,Wing,0);
  var kind=Notched&&!rested?"notch":Notched||Detached?"island":"bar";bool still=Notched;if(kind==shapeKind&&still==stays)return;shapeKind=kind;stays=still;bool notch=kind=="notch";
  wingL.SweepDirection=wingR.SweepDirection=kind=="bar"?SweepDirection.Clockwise:SweepDirection.Counterclockwise;figure.Segments.Clear();
  foreach(var s in notch?new PathSegment[]{flareL,notchSide[0],notchCorner[0],notchFloor[0],neck[0],panelTop[0],topCorner[0],sideL,cornerL,floor,cornerR,sideR,topCorner[1],panelTop[1],neck[1],notchFloor[1],notchCorner[1],notchSide[1],flareR}:new PathSegment[]{flatL,wingL,sideL,cornerL,floor,cornerR,sideR,wingR,flatR,coverR,coverL})figure.Segments.Add(s);
  if(hole.Segments.Count==0)foreach(var s in new PathSegment[]{holeFlareL,holeSideL,holeCornerL,holeFloor,holeCornerR,holeSideR,holeFlareR})hole.Segments.Add(s);
  if(glass.Figures.Contains(hole))glass.Figures.Remove(hole);if(notch)glass.Figures.Add(hole);
  // The contents stay in place and appear as the shape uncovers them, instead of sliding down with it.
  if(cut==null)return;cut.Clip=notch?inside:null;surface.RenderTransform=still?Transform.Identity:slide;if(!notch)host.Opacity=1;
 }
 void UpdateNotch(double open){
  double radius=NotchShape.Radius(roundness,BarAppearance.Settings.guiScale),left=NotchLeft,right=NotchRight,head=Head;
  var s=new NotchPour(open,left,right,head,radius,Wing,Width-Wing,head+Edge-Line,head+Edge+surface.Height,Wing*roundness+Line/2,Line/2);var l=s.Left;var r=s.Right;
  figure.StartPoint=l.Start;flareL.Point=l.Flare;flareL.Size=flareR.Size=l.FlareSize;notchSide[0].Point=l.Down;notchCorner[0].Point=l.Corner;notchFloor[0].Point=l.Neck;neck[0].Point=l.Top;panelTop[0].Point=l.TopEnd;topCorner[0].Point=l.Shoulder;sideL.Point=l.Side;cornerL.Point=l.Floor;
  floor.Point=r.Floor;cornerR.Point=r.Side;sideR.Point=r.Shoulder;topCorner[1].Point=r.TopEnd;panelTop[1].Point=r.Top;neck[1].Point=r.Neck;notchFloor[1].Point=r.Corner;notchCorner[1].Point=r.Down;notchSide[1].Point=r.Flare;flareR.Point=r.Start;
  cornerL.Size=l.BottomCorner;cornerR.Size=r.BottomCorner;for(int i=0;i<2;i++){var half=i==0?l:r;notchCorner[i].Size=half.NotchCorner;neck[i].Size=half.NeckSize;neck[i].IsStroked=!s.Apart;topCorner[i].Size=half.TopCorner;}
  // The hole is a pixel smaller than the notch, so the two surfaces overlap instead of leaving a hairline. Without
  // frost both are see-through and an overlap would show, so there they meet exactly.
  bool solid=BarAppearance.Settings.frost||ControlCenterTheme.Current.Color("Panel").A==255;
  var h=new NotchShape(left,right,head,NotchShape.Shoulder(radius),radius,solid?1/placeScale:0);
  hole.StartPoint=h.Start;holeFlareL.Point=h.FlareLeft;holeFlareL.Size=holeFlareR.Size=h.FlareSize;holeSideL.Point=h.SideLeft;holeCornerL.Point=h.CornerLeft;holeCornerL.Size=holeCornerR.Size=h.CornerSize;holeFloor.Point=h.Floor;holeCornerR.Point=h.CornerRight;holeSideR.Point=h.SideRight;holeFlareR.Point=h.End;
  double x=l.Side.X+Line/2,round=Math.Max(0,l.BottomCorner.Width-Line/2),y=Math.Max(0,s.PanelTop+Line);inside.Rect=new Rect(x,y,Math.Max(0,r.Side.X-Line/2-x),Math.Max(0,s.PanelBottom-Line-y));inside.RadiusX=inside.RadiusY=round;
  if(host!=null)host.Opacity=Math.Max(0,Math.Min(1,(open-.2)/.6));
  if(notchStroke!=null){notchStroke.StartPoint=P(l.Start.X+(Wing-l.Start.X)*open,0);notchStroke.EndPoint=P(r.Start.X+(Width-Wing-r.Start.X)*open,0);}
 }
 void UpdateShape(bool force=false){
  double full=surface.Height,h=Math.Max(0,Math.Min(full,full+slide.Y));
  if(!force&&Math.Abs(h-shapeDepth)<.05)return;shapeDepth=h;
  UseShape();if(shapeKind=="notch"){UpdateNotch(full>0?h/full:1);return;}
  if(notchStroke!=null){notchStroke.StartPoint=P(Wing,0);notchStroke.EndPoint=P(Width-Wing,0);}
  var frame=shapeKind=="island"?PanelFrameGeometry.Detached(Width,h,Inset,Line,Wing,roundness):PanelFrameGeometry.Calculate(Width,h,Edge,Line,Wing,roundness,ControlCenterTheme.Current.Color("Panel").A<255);
  figure.StartPoint=frame.Start;flatL.Point=frame.FlatLeft;wingL.Point=frame.WingLeft;wingL.Size=frame.WingSize;sideL.Point=frame.SideLeft;cornerL.Point=frame.CornerLeft;cornerL.Size=frame.CornerSize;
  floor.Point=frame.Floor;cornerR.Point=frame.CornerRight;cornerR.Size=frame.CornerSize;sideR.Point=frame.SideRight;wingR.Point=frame.WingRight;wingR.Size=frame.WingSize;flatR.Point=frame.FlatRight;
  coverR.Point=frame.CoverRight;coverL.Point=frame.CoverLeft;
 }
 /// <summary>Applies the corner radius to the outline and every rounded element inside.</summary>
 void ApplyRoundness(){roundness=BarAppearance.Settings.radius/100.0;Roundness.Apply(this,roundness);UpdateShape(true);ApplyEdgeStyle();}
 FrameworkElement glow; // EdgeGlow.Inside: shines into the panel only, like the bar's
 /// <summary>
 /// The bar's edge style on the outline, which continues the bar's own line: flat edge color, an
 /// accent-to-partner gradient spanning the whole monitor (so it lines up with the bar's), a soft glow,
 /// or none. Lock-in keeps its flat line.
 /// </summary>
 void ApplyEdgeStyle(){
  if(placeScale>0)SetLine(placeScale);
  var style=FocusMode.State.ThemeActive?"flat":BarAppearance.Settings.edgeStyle;Brush stroke=B("Edge");
  notchStroke=null;if(style=="gradient"&&Notched){stroke=notchStroke=ControlCenterTheme.Current.Gradient("Accent","Partner",P(0,0),P(Width,0));UpdateShape(true);} // spans the shape, as across the notch
  else if(style=="gradient"){
   var monitor=placement.Monitor.Bounds;var theme=ControlCenterTheme.Current;
   stroke=theme.Gradient("Accent","Partner",
    P((monitor.Left-placeX)/placeScale,0),P((monitor.Right-placeX)/placeScale,0));
  }
  shell.Stroke=style=="none"?Brushes.Transparent:stroke;
  EdgeGlow.SetStroke(glow,stroke,Line);glow.Visibility=style=="glow"?Visibility.Visible:Visibility.Collapsed;
 }
 readonly StackPanel menu=new StackPanel();readonly AudioPage audio=new AudioPage(new WindowsAudioEndpointService());
 readonly TextBlock clock=new TextBlock();readonly CalendarView calendar=new CalendarView();
 readonly Button pinCenter=new Button{Name="MenuPin"};bool pinned;string currentAnchor;
 readonly TranslateTransform slide=new TranslateTransform();
 Border surface;
 // Panel heights per tab, measured from their content (Fit); exposed for the checks.
 internal static readonly int MenuTab=ControlCenterTabDefinition.Index(ControlCenterTab.Menu),AudioTab=ControlCenterTabDefinition.Index(ControlCenterTab.Audio),AppearanceTab=ControlCenterTabDefinition.Index(ControlCenterTab.Appearance),RiceTab=ControlCenterTabDefinition.Index(ControlCenterTab.Configure),FocusTab=ControlCenterTabDefinition.Index(ControlCenterTab.Focus);
 ControlCenterTab selected=ControlCenterTab.Menu;
 int selectedTab {get{return ControlCenterTabDefinition.Index(selected);}}
 readonly StackPanel focusPage=new StackPanel();
 public double MenuHeight {get{return Fit(MenuTab);}} public double AudioHeight {get{return Fit(AudioTab);}} public double RiceHeight {get{return Fit(RiceTab);}}
 double tabTransitionMs=220;
 // Include the top edge in the half-monitor limit; monitor bounds and anchors are physical pixels.
 internal static double MonitorPanelLimit(int pixelHeight,double scale,int percent=50){return PanelPlacementController.HeightLimit(pixelHeight,scale,percent,Edge);}
 double maxHeight {get{return placement.MaxHeight(BarAppearance.Settings.centerMaxHeight);}}
 void LoadTabLayout(){try{var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"control-center-layout.json");var settings=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,double>>(File.ReadAllText(file));if(settings.ContainsKey("transitionMs"))tabTransitionMs=Math.Max(0,Math.Min(1000,settings["transitionMs"]));}catch{}}
 /// <summary>
 /// Panel height for tab i: the tab row plus the page measured at the panel's width, so it fits snugly,
 /// but never above maxHeight; a taller page gets a capped frame and scrolls.
 /// </summary>
 double Fit(int i){
  if(i==FocusTab&&focusPage.Children.Count==0)focusPage.Children.Add(new FocusView());
  var available=new Size(Math.Max(1,Width-2*Wing-surface.Padding.Left-surface.Padding.Right),double.PositiveInfinity);
  tabsRow.Measure(available);contents[i].Measure(new Size(Math.Max(1,available.Width-16),available.Height));
  double chrome=surface.Padding.Top+surface.Padding.Bottom+tabsRow.DesiredSize.Height;
  double page=Math.Min(Math.Ceiling(contents[i].DesiredSize.Height),Math.Max(0,maxHeight-chrome));
  pages[i].Height=page;return Math.Ceiling(chrome+page);
 }
 DateTime lastClock, dismissed;
 [StructLayout(LayoutKind.Sequential)] struct Point {public int x,y;}
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
 double anchorLeft,anchorTop,anchorRight,anchorBottom;
 DateTime outsideSince=DateTime.MinValue;
 [StructLayout(LayoutKind.Sequential)] struct WindowRect { public int left,top,right,bottom; }
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out WindowRect r);
 delegate bool WindowVisitor(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor,IntPtr data);
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref uint value,int size);
 void RemoveBarBorder(){bars.Clear();EnumWindows(delegate(IntPtr h,IntPtr d){uint pid;GetWindowThreadProcessId(h,out pid);if(BarDocking.IsOurBar(h)&&ProcessList.Name(pid)=="zebar"){uint none=0xfffffffe;DwmSetWindowAttribute(h,34,ref none,4);WindowRect r;if(IsWindowVisible(h)&&GetWindowRect(h,out r)&&r.bottom-r.top>30)bars.Add(r);}return true;},IntPtr.Zero);}
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 void ReadPosition(string[] position=null){try{
  var values=position??File.ReadAllText(Request).Split(' ');var c=System.Globalization.CultureInfo.InvariantCulture;
  double scale=double.Parse(values[2],c);
  if(values.Length>=7){anchorLeft=double.Parse(values[3],c);anchorTop=double.Parse(values[4],c);anchorRight=double.Parse(values[5],c);anchorBottom=double.Parse(values[6],c);}
  Place(double.Parse(values[0],c),double.Parse(values[1],c),scale);SetLine(scale);
 }catch{} }
 readonly PanelPlacementController placement;PanelAnimationController animations;
 int placeX {get{return placement.X;}}int placeY {get{return placement.Y;}}
 double placeScale {get{return placement.Scale;}}bool placed {get{return placement.IsPlaced;}}
 internal static double CenterWidth(int requested,int monitorWidth,double scale){return PanelPlacementController.ConstrainWidth(requested,monitorWidth,scale);}
 void Place(double centerX,double bottom,double scale){// The window starts a line band above the bar's bottom edge, at that edge (islands) or at the bar's top (notch).
  double above=Notched?(anchorBottom>anchorTop?anchorBottom-anchorTop:Head*scale):Detached?0:Edge*scale;
  placement.Place(centerX,bottom+Edge*scale-above,scale,BarAppearance.Settings.centerWidth);}
 void RefreshBarAnchor(){if(disposed||!IsVisible||closing||String.IsNullOrEmpty(currentAnchor))return;var anchor=anchors.FirstOrDefault(v=>v[7]==currentAnchor);if(anchor==null)return;var snapped=SnapToBar(anchor);if(snapped.Length>7){currentAnchor=snapped[7];var fresh=anchors.FirstOrDefault(v=>v[7]==currentAnchor);if(fresh!=null)snapped=SnapToBar(fresh);}ReadPosition(snapped);if(Math.Abs(Height-surface.Height-Inset)>.1)FitPanel(false);UpdateShape(true);PaintBackdrop();ShowGap(true);}
 void ApplyCenterWidth(){if(!placement.ApplyWidth(BarAppearance.Settings.centerWidth))return;if(IsVisible){FitPanel(false);UpdateShape(true);PaintBackdrop();ShowGap(true);}}
 void KeepPlace(){placement.KeepPosition();}
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
 // True only when the window under the cursor is a Zebar bar, i.e. the clock is actually visible
 // (not covered by a full-screen video or game).
 static bool OverBar(Point p){try{var top=GetAncestor(WindowFromPoint(p),2);uint pid;GetWindowThreadProcessId(top,out pid);return ProcessList.Name(pid)=="zebar";}catch{return false;}}
 void CheckHover(){
  if(GameWindows.ForegroundGame!=IntPtr.Zero){if(IsVisible)Conceal();return;}
  if(calendar.ModalActive){outsideSince=DateTime.MinValue;return;}
  if(FocusMode.Transitioning){outsideSince=DateTime.MinValue;return;}
  if(PowerMenu.IsOpen){if(IsVisible)Conceal();return;}
  Point p;if(!GetCursorPos(out p))return;
  if(!IsVisible||closing)return; // Only a live clock hover event may open the panel.

  WindowRect r;if(!GetWindowRect(new System.Windows.Interop.WindowInteropHelper(this).Handle,out r))return;
  double visibleBottom=r.top+(Inset+surface.ActualHeight)*(r.bottom-r.top)/Math.Max(1,Height);
  bool insidePanel=p.x>=r.left&&p.x<=r.right&&p.y>=(Notched?anchorBottom:r.top)&&p.y<=visibleBottom; // beside a notch is still the bar
  bool insideAnchor=p.x>=anchorLeft-4&&p.x<=anchorRight+4&&p.y>=anchorTop&&p.y<=anchorBottom+5;
  if(insidePanel||insideAnchor||audio.DevicePickerOpen||RiceLayout.FontPickerOpen||Suggestions.AnyOpen||SectionOrder.Dragging||SetupsView.DialogOpen){outsideSince=DateTime.MinValue;return;}
  if((GetAsyncKeyState(1)&0x8000)!=0||(GetAsyncKeyState(2)&0x8000)!=0){Conceal();return;}
  if(pinned){outsideSince=DateTime.MinValue;return;}
  if(outsideSince==DateTime.MinValue)outsideSince=DateTime.UtcNow;
  else if(DateTime.UtcNow-outsideSince>TimeSpan.FromMilliseconds(130))Conceal();
 }
 bool closing;
 static Brush B(string s) {return ControlCenterTheme.Current.Brush(s);}
 public RimeControlCenter():this(new WindowsPanelMonitorSource(),null){}
 internal RimeControlCenter(IPanelMonitorSource monitors,IPanelPositionTarget target) {
  placement=new PanelPlacementController(monitors,target??new WindowsPanelPositionTarget(this),Edge);
  LoadTabLayout();Title="Rime Control Center"; Width=BarAppearance.Settings.centerWidth; Height=400+Edge; LocationChanged+=delegate{KeepPlace();}; SizeChanged+=delegate{KeepPlace();}; WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
  AllowsTransparency=true; Background=Brushes.Transparent; Topmost=true; ShowInTaskbar=false; ShowActivated=false; FontFamily=RiceFont.Current;RiceFont.SmoothText(this); FontSize=14; Foreground=B("Text");
  var panel=new Border { Background=Brushes.Transparent,CornerRadius=new CornerRadius(0,0,24,24),Padding=new Thickness(24,8,8,24), BorderBrush=B("SoftEdge"),BorderThickness=new Thickness(0),ClipToBounds=true };
  panel.VerticalAlignment=VerticalAlignment.Top;panel.Height=400;surface=panel;panel.RenderTransform=slide;animations=new PanelAnimationController(this,panel,slide,force=>UpdateShape(force));
  // The shell (fill + outline, replaces the old fixed wings) sits behind; the panel content slides in a
  // host clipped below the line band so it never paints over the bar edge.
  var root=new Grid {ClipToBounds=true};var shellShape=BuildShell();backdrop=new CenterBackdrop(shell.Data);root.Children.Add(backdrop.Layer);root.Children.Add(shellShape);glow=EdgeGlow.Inside(rim,null,Line,rim);glow.Visibility=Visibility.Collapsed;root.Children.Add(glow);grain=new System.Windows.Shapes.Rectangle{IsHitTestVisible=false,Clip=shell.Data};root.Children.Add(grain);host=new Grid {Margin=new Thickness(Wing,Edge,Wing,0),VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true};host.Children.Add(panel);cut=new Grid();cut.Children.Add(host);shapeKind=null;UpdateShape(true);root.Children.Add(cut);Content=root;
  PreviewMouseWheel+=delegate(object sender,System.Windows.Input.MouseWheelEventArgs e){
   var node=e.OriginalSource as DependencyObject;
   while(node is System.Windows.Media.Visual){
    var dropdown=node as ComboBox;
    if(dropdown!=null){
     if(!dropdown.IsDropDownOpen){
      e.Handled=true;
      var parent=System.Windows.Media.VisualTreeHelper.GetParent(dropdown) as UIElement;
      if(parent!=null)parent.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(e.MouseDevice,e.Timestamp,e.Delta){RoutedEvent=System.Windows.Input.Mouse.MouseWheelEvent});
     }
     break;
    }
    node=System.Windows.Media.VisualTreeHelper.GetParent(node);
   }
  };
  Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(System.Xml.XmlReader.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"control-center-styles.xaml")));ScrollChrome.Install(Resources);ControlCenterTheme.Current.Install(Resources);appearanceChanged=()=>{ApplyCenterWidth();if(IsVisible){RefreshBarAnchor();FitPanel(false);ApplyRoundness();}};barGeometryChanged=RefreshBarAnchor;
  frostRendered=()=>{if(IsVisible)PaintBackdrop();};
   var content=new StackPanel();panel.Child=content;
  // Tabs: the panel fits the selected page (Fit), up to maxHeight, beyond which the page scrolls. Pages
  // share one cell and slide sideways on a switch, under a single accent underline that glides along.
  var definitions=ControlCenterTabDefinition.All;contents=definitions.Select(tab=>BuildPage(tab.Id)).ToArray();pages=new FrameworkElement[contents.Length];
  var tabs=new Grid{Margin=new Thickness(0,0,16,0)};tabsRow=tabs;content.Children.Add(tabs);var pager=new Grid();content.Children.Add(pager);
  for(int i=0;i<pages.Length;i++){
   int index=i;tabs.ColumnDefinitions.Add(new ColumnDefinition());
   var tab=new Button{Content=definitions[i].Title,Padding=new Thickness(0,8,0,8),Background=Brushes.Transparent,Foreground=Foreground,BorderThickness=new Thickness(0,0,0,2),BorderBrush=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand};
   Grid.SetColumn(tab,i);tabs.Children.Add(tab);tab.Click+=delegate{SelectTab(definitions[index].Id);};
   // Each page sits in a scroll frame (the frame is what slides); content that changes size re-fits the panel.
   // A fixed 6px scrollbar gutter plus 10px padding keeps page width stable and aligned with tabs.
   pages[i]=new ScrollViewer{Content=contents[i],Style=(Style)FindResource("RiceScrollViewer"),Padding=new Thickness(0,0,10,0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,VerticalAlignment=VerticalAlignment.Top,RenderTransform=new TranslateTransform()};
   if(i>0)pages[i].Visibility=Visibility.Collapsed;pager.Children.Add(pages[i]);
   Refits(index);
  }
  underline=new Border{Height=2,Background=B("Accent"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,RenderTransform=new TranslateTransform(),IsHitTestVisible=false};
  Grid.SetColumnSpan(underline,pages.Length);tabs.Children.Add(underline);
  tabs.SizeChanged+=delegate{ResizeUnderline();};
  clock.FontSize=18;clock.FontWeight=FontWeights.Medium;clock.Margin=new Thickness(0,12,0,12);
  var clockRow=new Grid();clockRow.ColumnDefinitions.Add(new ColumnDefinition());clockRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});clockRow.Children.Add(clock);
  pinCenter.FontSize=11;pinCenter.Padding=new Thickness(10,5,10,5);pinCenter.BorderThickness=new Thickness(0);pinCenter.VerticalAlignment=VerticalAlignment.Center;pinCenter.Click+=delegate{SetPinned(!pinned);};Grid.SetColumn(pinCenter,1);clockRow.Children.Add(pinCenter);menu.Children.Add(clockRow);SetPinned(false);
  menu.Children.Add(calendar);
  PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Escape) Conceal();};
  // Programmatic WM focus changes are not a request to dismiss a hover panel.
  // CheckHover still closes immediately on an outside click, or after leaving.
  Deactivated+=delegate {if(IsVisible)CheckHover();};
  hoverTimer=new DispatcherTimer {Interval=Fast};
  hoverTimer.Tick+=delegate {if(disposed)return;if(signal!=null&&signal.WaitOne(0))LoadAnchors(); CheckHover(); if(IsVisible && DateTime.UtcNow-lastClock>TimeSpan.FromSeconds(1)){lastClock=DateTime.UtcNow;UpdateClock();if(selected==ControlCenterTab.Audio){audio.Tick();}} if(IsVisible&&!closing&&selected==ControlCenterTab.Audio)audio.RefreshIfDue(10);Pace();};hoverAction=HoverAnchor;pinAction=PinAnchor;focusAction=OpenFocusAnchor;Closed+=delegate{hasClosed=true;Dispose();};
 }
 // Open: poll to detect leaving. Hidden: live bar events open the panel; only slow anchor-file maintenance remains.
 DispatcherTimer hoverTimer; static readonly TimeSpan Fast=TimeSpan.FromMilliseconds(16);
 void Pace(){var want=IsVisible?Fast:TimeSpan.FromMilliseconds(1000);if(hoverTimer.Interval!=want)hoverTimer.Interval=want;}
 internal static string[] HoverBounds(string message){var parts=(message??"").Split(' ');if(parts.Length!=8||!AnchorKey.IsMatch(parts[0]))return null;var numbers=new double[7];for(int i=0;i<7;i++)if(!double.TryParse(parts[i+1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out numbers[i])||double.IsNaN(numbers[i])||double.IsInfinity(numbers[i])||Math.Abs(numbers[i])>1000000)return null;if(numbers[2]<=0||numbers[2]>8||numbers[5]<=numbers[3]||numbers[6]<=numbers[4])return null;return parts.Skip(1).Concat(new[]{parts[0]}).ToArray();}
 void HoverAnchor(string key){Point p;if(PowerMenu.IsOpen||!GetCursorPos(out p)||!OverBar(p))return;var fresh=HoverBounds(key);if(fresh==null||IsVisible&&!closing&&currentAnchor!=fresh[7])return;{var c=System.Globalization.CultureInfo.InvariantCulture;if(p.x<double.Parse(fresh[3],c)||p.x>double.Parse(fresh[5],c)||p.y<double.Parse(fresh[4],c)||p.y>double.Parse(fresh[6],c))return;key=fresh[7];anchors.RemoveAll(v=>v[7]==key);anchors.Add(fresh);}foreach(var v in anchors)if(v[7]==key){currentAnchor=v[7];ReadPosition(SnapToBar(v));if(IsVisible&&!closing){UpdateShape(true);PaintBackdrop();ShowGap(true);}else Reveal();return;}}
 void FitPanel(bool animate){if(disposed)return;animations.ResizeHeight(Fit(selectedTab),maxHeight,animate,TabMs,Inset);}
 void ResizeUnderline(){if(disposed)return;animations.ResizeUnderline(underline,selectedTab,pages.Length,tabsRow.ActualWidth);}
 FrameworkElement[] pages,contents;Grid tabsRow;Border underline;bool refitQueued;

 /// <summary>
 /// Switches tabs: the old page slides out one way while the new one slides in from the other (by tab
 /// order) with a light fade, the underline glides to the new tab, and the height follows (FitPanel),
 /// all on the same timing. Instant while hidden or with transitions off.
 /// </summary>
 // Retained index entry point for existing characterization checks; UI uses stable IDs.
 void ShowTab(int index){if(index<0||index>=ControlCenterTabDefinition.All.Length)throw new ArgumentOutOfRangeException("index");SelectTab(ControlCenterTabDefinition.All[index].Id);}
 void SelectTab(ControlCenterTab id){
  int index=ControlCenterTabDefinition.Index(id),from=selectedTab;if(id==selected)return;selected=id;
  animations.SwitchTab(pages,from,index,underline,tabsRow.ActualWidth,IsVisible&&TabMs>0,TabMs);
  FitPanel(true);if(id==ControlCenterTab.Audio&&IsVisible){audio.Tick();audio.RefreshIfDue(2);}
 }
 double TabMs {get{return Motion.Ms(tabTransitionMs);}}
 void FreezeTabHeight(){animations.FreezeHeight(Inset);}
 FrameworkElement BuildPage(ControlCenterTab id){switch(id){case ControlCenterTab.Menu:return menu;case ControlCenterTab.Audio:return audio;case ControlCenterTab.Appearance:return RiceLayout.BuildAppearance();case ControlCenterTab.Configure:return BuildRice();case ControlCenterTab.Focus:return focusPage;default:throw new ArgumentOutOfRangeException("id");}}

 void Refits(int index){contents[index].SizeChanged+=(sender,e)=>{if(index==selectedTab&&IsVisible&&!closing&&Math.Abs(e.NewSize.Height-e.PreviousSize.Height)>.5&&!refitQueued){refitQueued=true;Dispatcher.BeginInvoke(new Action(()=>{refitQueued=false;if(!disposed)FitPanel(!SectionExpander.Animating(this));}));}};}
 DispatcherTimer settingsReplaced; // set while the settings pages still show what a setup replaced
 /// <summary>A setup changed settings behind the pages that show them. Hidden, they wait until the bar has settled.</summary>
 void SettingsReplaced(){
  if(disposed)return;if(IsVisible&&!closing){RebuildSettings();return;}
  if(settingsReplaced==null){settingsReplaced=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.5)};settingsReplaced.Tick+=delegate{RebuildSettings();};}settingsReplaced.Stop();settingsReplaced.Start();
 }
 internal void RebuildSettings(){
  if(settingsReplaced!=null){settingsReplaced.Stop();settingsReplaced=null;}if(disposed)return;
  foreach(var id in new[]{ControlCenterTab.Appearance,ControlCenterTab.Configure}){
   int i=ControlCenterTabDefinition.Index(id);var open=new HashSet<string>(Sections(contents[i]).Where(s=>s.IsExpanded).Select(s=>s.Name));var page=BuildPage(id);foreach(var section in Sections(page))section.IsExpanded=open.Contains(section.Name);
   var scroll=(ScrollViewer)pages[i];double at=scroll.VerticalOffset;contents[i]=page;Refits(i);scroll.Content=page;scroll.UpdateLayout();scroll.ScrollToVerticalOffset(at);
  }
  if(IsVisible)FitPanel(false);
 }
 static IEnumerable<SectionExpander> Sections(DependencyObject root){foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()){var section=child as SectionExpander;if(section!=null)yield return section;foreach(var inner in Sections(child))yield return inner;}}
 StackPanel BuildRice(){return RiceLayout.BuildConfigure();}
 StackPanel BuildLayout(){return RiceLayout.BuildLayout();}

 internal void SetPinned(bool value){pinned=value;pinCenter.Content=value?"Pinned":"Pin";pinCenter.ToolTip=value?"Unpin control center":"Keep control center open";pinCenter.Foreground=B(value?"Accent":"Muted");pinCenter.Background=B(value?"Selected":"Raised");}
 void OpenFocusAnchor(string key){foreach(var anchor in anchors)if(anchor[7]==key){currentAnchor=key;ReadPosition(SnapToBar(anchor));SetPinned(true);Reveal();SelectTab(ControlCenterTab.Focus);return;}}
 void PinAnchor(string key){foreach(var anchor in anchors)if(anchor[7]==key){if(IsVisible&&!closing&&currentAnchor==key){SetPinned(!pinned);return;}currentAnchor=key;ReadPosition(SnapToBar(anchor));SetPinned(true);Reveal();return;}}
 void UpdateClock(){ControlCenterTheme.Current.Apply(FocusMode.State);if(backdrop!=null&&IsVisible)PaintBackdrop();if(grain!=null)grain.Opacity=FocusMode.State.ThemeActive?0:BarAppearance.GrainOpacity;var now=DateTime.Now;clock.Text=now.ToString("h:mm tt  \u00b7  MMM d");calendar.RefreshToday();}

 void Reveal(){if(GameWindows.ForegroundGame!=IntPtr.Zero)return;closing=false;outsideSince=DateTime.MinValue;if(settingsReplaced!=null)RebuildSettings();UpdateClock();FitPanel(false);double start=IsVisible?slide.Y:-surface.Height;slide.BeginAnimation(TranslateTransform.YProperty,null);slide.Y=start;rested=Fades;UpdateShape(true);if(grainScale!=placeScale){grain.Fill=Grain.Brush(placeScale);grain.CacheMode=new BitmapCache(placeScale);grainScale=placeScale;}if(!IsVisible)ApplyRoundness();if(!IsVisible)PaintBackdrop();surface.CacheMode=new BitmapCache{RenderAtScale=placeScale,EnableClearType=false};Show();KeepPlace();ShowGap(true);Pace();
 // Refresh audio after opening has settled; all vertical clocks have one owner.
 animations.AnimateVertical(0,Notched?NotchOpenMs:180,EasingMode.EaseOut,()=>{surface.CacheMode=null;Rest();if(!closing&&IsVisible&&selected==ControlCenterTab.Audio){audio.RefreshMedia();audio.RefreshIfDue(2);}});}
 // Free of the notch: the bar draws its own outline first, then this window stops drawing it, so it never blinks.
 void Rest(){if(closing||rested)return;if(Notched)MediaBridge.Broadcast("{\"centerGap\":null}");animations.DelayHide(()=>{if(closing||!IsVisible)return;rested=true;UpdateShape(true);});}
 void Conceal(){if(closing||!IsVisible)return;SetPinned(false);closing=true;FreezeTabHeight();dismissed=DateTime.UtcNow;
 if(Notched&&!Fades){rested=false;UpdateShape(true);ShowGap(true);} // takes the notch's outline back, to pour into
 // Restore the bar line before hiding the panel to keep the join covered.
 if(Notched)surface.CacheMode=new BitmapCache{RenderAtScale=placeScale,EnableClearType=false}; // fades as one picture
 animations.AnimateVertical(-surface.Height,Notched?NotchCloseMs:150,Notched?EasingMode.EaseInOut:EasingMode.EaseIn,()=>{if(!closing)return;ShowGap(false);animations.DelayHide(()=>{if(!closing)return;Hide();surface.CacheMode=null;backdrop.Hide();slide.BeginAnimation(TranslateTransform.YProperty,null);closing=false;});});}
 CenterBackdrop backdrop;System.Windows.Shapes.Rectangle grain;double grainScale;
 // Frost only shows through a see-through panel; lock-in is opaque. Sized for the taller tab, so a
 // tab switch while open stays covered.
 void PaintBackdrop(){
  if(!placed||ControlCenterTheme.Current.Color("Panel").A==255){backdrop.Hide();return;}
  backdrop.Paint(placeX,placeY,Width,maxHeight+Inset,placeScale);
 }
 // Tells the bars to hide their bottom line under this window (physical pixels), or to restore it.
 const int NotchOpenMs=340,NotchCloseMs=240;
 void ShowGap(bool open){
  WindowRect r;
  // Under a notch this window draws the outline of both.
  if(open&&Notched&&!rested)MediaBridge.Broadcast(String.Format("{{\"centerGap\":{{\"left\":{0},\"right\":{1},\"top\":{2}}}}}",(int)anchorLeft,(int)anchorRight,placeY+1));
  else if(open&&!Notched&&!Detached&&GetWindowRect(new System.Windows.Interop.WindowInteropHelper(this).Handle,out r))MediaBridge.Broadcast(String.Format("{{\"centerGap\":{{\"left\":{0},\"right\":{1},\"top\":{2}}}}}",r.left+1,r.right-1,r.top));
  else MediaBridge.Broadcast("{\"centerGap\":null}");
 }
 static void Tray(){var task=AutomationElement.RootElement.FindFirst(TreeScope.Children,new PropertyCondition(AutomationElement.ClassNameProperty,"Shell_TrayWnd"));if(task==null)return;foreach(AutomationElement item in task.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button))){var name=item.Current.Name; if(name.IndexOf("hidden icon",StringComparison.OrdinalIgnoreCase)>=0 || name.IndexOf("Show hidden",StringComparison.OrdinalIgnoreCase)>=0){object pattern;if(item.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))((InvokePattern)pattern).Invoke();return;}}}
 internal void Open(){Reveal();}
 internal void StartInteraction(EventWaitHandle requestSignal){if(disposed||interacting)return;interacting=true;signal=requestSignal;BarAppearance.Changed+=appearanceChanged;SetupLibrary.Applied+=SettingsReplaced;ScreenFrame.GeometryChanged+=barGeometryChanged;FrostMaterial.Rendered+=frostRendered;MediaBridge.Hover=hoverAction;MediaBridge.Pin=pinAction;MediaBridge.OpenFocus=focusAction;LoadAnchors();hoverTimer.Start();Dispatcher.BeginInvoke(new Action(()=>{if(!disposed)audio.RefreshIfDue(0);}));}
 internal void StopInteraction(){audio.Dispose();calendar.Dispose();animations.Dispose();foreach(var child in focusPage.Children){var owner=child as IDisposable;if(owner!=null)owner.Dispose();}if(!interacting)return;interacting=false;hoverTimer.Stop();signal=null;BarAppearance.Changed-=appearanceChanged;SetupLibrary.Applied-=SettingsReplaced;ScreenFrame.GeometryChanged-=barGeometryChanged;FrostMaterial.Rendered-=frostRendered;if(MediaBridge.Hover==hoverAction)MediaBridge.Hover=null;if(MediaBridge.Pin==pinAction)MediaBridge.Pin=null;if(MediaBridge.OpenFocus==focusAction)MediaBridge.OpenFocus=null;ShowGap(false);}
 public void Dispose(){if(disposed)return;disposed=true;StopInteraction();hoverTimer.Stop();audio.Dispose();calendar.Dispose();animations.Dispose();backdrop.Hide();}

}
// Entry point. Runs before any WPF type loads so the helper is per-monitor DPI aware (PMv2) and WPF
// rescales per monitor: the panel renders crisp at the right size on a 100% screen next to a 125% one.
// The switch must be set explicitly: a csc-built exe has no target-framework attribute, so WPF would
// otherwise default to the legacy "do not scale for DPI changes" behaviour.
static class Program {
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
 [STAThread] static void Main(string[] args){
  try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{}
  AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
  Start(args);
 }
 // Kept separate and un-inlined: Main must not mention any WPF type, or the JIT loads PresentationCore
 // while compiling Main and its module initializer makes the process system-DPI aware first.
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static void Start(string[] args){ControlCenterApp.Run(args);}
}
