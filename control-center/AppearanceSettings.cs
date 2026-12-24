using System;

sealed class AppearanceSettings {
 public string paletteMode {get;set;}
 public System.Collections.Generic.Dictionary<string,string> customPalette {get;set;}
 public System.Collections.Generic.Dictionary<string,System.Collections.Generic.Dictionary<string,string>> wallpaperPalettes {get;set;}
 public bool discordColorSync {get;set;}
 public string discordMaterial {get;set;}
 public int discordGlassTint {get;set;}
 public int discordGlassBlur {get;set;}
 public int discordGlassGrain {get;set;}
 public string discordAccent {get;set;}
 public string discordCustomColor {get;set;}
 public string centerAnimation {get;set;}
 public string notificationAnimation {get;set;}
 public static readonly string[] PanelAnimations={"slide","fade"};
 public string fontFamily {get;set;}
 [System.Web.Script.Serialization.ScriptIgnore] public int BarHeight {get{return BarHeightForScale(guiScale,Islands?42:Notch?44:50)+(Floating&&!Notch?barMarginTop:0);}} // the bar window: a floating bar's top margin is part of it
 [System.Web.Script.Serialization.ScriptIgnore] public bool Floating {get{return Islands||Notch||barStyle=="floating";}}
 [System.Web.Script.Serialization.ScriptIgnore] public bool Islands {get{return barLook=="islands";}} // separate pieces, so always floating
 [System.Web.Script.Serialization.ScriptIgnore] public bool Notch {get{return barLook=="notch";}} // hangs from the top of the screen, so no top margin
 // The screen frame continues an edge-to-edge bar's line, so a floating bar has none. The saved thickness is kept.
 [System.Web.Script.Serialization.ScriptIgnore] public int FrameWidth {get{return Floating?0:frame;}}
 public int guiScale {get;set;}          // 75-125%, in 5% steps; bar content only, docking stays fixed
 public int fontRevision {get;set;}
 public bool frost {get;set;}           // frosted glass: the blurred wallpaper behind every surface
 public int blur {get;set;}             // 0-100, frost blur radius
 public int brightness {get;set;}       // 0-100, frost brightness lift (50 = neutral)
 public int surfaceContrast {get;set;}  // 0-100, separation of controls from their containing surface
 public int transparency {get;set;}     // 0 = opaque tint, 100 = no tint (plain frost or desktop)
 public bool appWindowTint {get;set;}
 public bool appWindowTintRich {get;set;}
 public string appWindowTintExcluded {get;set;}
 public string notificationShortcut {get;set;}
 public bool wallpaperColors {get;set;}
 public int grain {get;set;}            // 0-100, film grain over the bar and control center
 public int radius {get;set;}           // 0-200, corner radius as a % of each element's designed radius
 public string edgeStyle {get;set;}     // the bar's bottom line: flat, gradient, glow or none
 public int edgeWidth {get;set;}        // 1-6 px, outline thickness of the bar, Control Center, notifications and screen frame
 /// <summary>The outline in whole physical pixels, in DIPs, as Chromium draws it (src/lib/edge-metrics.ts).</summary>
 internal double EdgeLine(double scale){return Math.Floor(edgeWidth*scale+1e-6)/scale;}
 public int motion {get;set;}           // 0-200, animation speed (100 = designed timing, 0 = off)
 public string motionStyle {get;set;}   // smooth or springy
 public string indicatorStyle {get;set;} // classic, gallery or ribbon
 public string wallpaperIndicatorStyle {get;set;} // classic, showcase or filmstrip
 public int borderWidth {get;set;}      // 1-8 px focus border (1 = Windows' own border only)
 public int mediaPlayerHeight {get;set;}
 public string mediaStyle {get;set;}     // ribbons, spectrum or halo
 public bool lockScreenSync {get;set;}
 public int lockScreenBlur {get;set;}
 public int ribbonSensitivity {get;set;}
 public bool calendarCompact {get;set;}
 public int centerWidth {get;set;}
 public int centerMaxHeight {get;set;}
 public int frame {get;set;}            // 0-24 px screen frame around each monitor (0 = off)
 public bool syncCorners {get;set;}     // GlazeWM window corners follow the corner radius
 public string barLook {get;set;}        // the bar's style: frost (one surface), islands or notch (src/lib/bar-looks.ts)
 public string barStyle {get;set;}       // attached (edge to edge) or floating (rounded, inset by the margins)
 public int barMarginLeft {get;set;}     // 0-32 px, floating bar only
 public int barMarginRight {get;set;}
 public int barMarginTop {get;set;}
 public string workspaceShape {get;set;} // the bar's workspace numbers: circle, pill, square or underline
 public string workspaceShow {get;set;}  // standard (1-5 and the one on screen), occupied or all
 public int workspaceSize {get;set;}     // 80-140, % of the designed workspace number size
 public int workspaceGap {get;set;}      // 0-12 px between workspace numbers
 public int notchShadowStrength {get;set;} // 0-100 %, the shadow of the icons beside a notch (0 = none)
 public int notchShadowBlur {get;set;}    // 0-16 px
 public int notchShadowDrop {get;set;}    // 0-10 px, downward
 public int notchShadowSide {get;set;}    // -10 (left) to 10 (right) px
 public AppearanceSettings(){discordMaterial="material";discordGlassTint=55;discordGlassBlur=55;discordGlassGrain=15;guiScale=100;notificationShortcut="win+shift+n";fontFamily="Rubik";blur=50;brightness=50;radius=100;edgeStyle="flat";edgeWidth=3;motion=100;motionStyle="smooth";indicatorStyle="classic";wallpaperIndicatorStyle="classic";borderWidth=1;centerWidth=759;centerMaxHeight=50;ribbonSensitivity=200;mediaPlayerHeight=100;mediaStyle="ribbons";lockScreenSync=true;lockScreenBlur=45;barLook="frost";barStyle="attached";barMarginLeft=barMarginRight=barMarginTop=6;workspaceShape="circle";workspaceShow="standard";workspaceSize=100;workspaceGap=4;notchShadowStrength=60;notchShadowBlur=3;notchShadowDrop=1;}
 public static readonly string[] WallpaperIndicatorStyles={"classic","showcase","filmstrip"};
 public static readonly string[] IndicatorStyles={"classic","gallery","ribbon","zebar"};
 public static readonly string[] MediaStyles={"ribbons","spectrum","halo"};
 public static readonly string[] BarLooks={"frost","islands","notch"};
 public static readonly string[] BarStyles={"attached","floating"};
 public static readonly string[] WorkspaceShapes={"circle","pill","square","underline"},WorkspaceShows={"standard","occupied","all"};
 public static readonly string[] EdgeStyles={"flat","gradient","glow","none"},MotionStyles={"smooth","springy"};
 internal AppearanceSettings Copy(){return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<AppearanceSettings>(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(this));}
 internal void Normalize(){
  if(paletteMode!="adjusted"&&paletteMode!="custom")paletteMode="wallpaper";
  if(discordMaterial!="frost"&&discordMaterial!="liquid")discordMaterial="material";
  discordGlassTint=Math.Max(10,Math.Min(90,discordGlassTint));discordGlassBlur=Math.Max(0,Math.Min(100,discordGlassBlur));discordGlassGrain=Math.Max(0,Math.Min(100,discordGlassGrain));
  if(discordAccent!="secondary"&&discordAccent!="custom")discordAccent="primary";
  if(Array.IndexOf(PanelAnimations,centerAnimation)<0)centerAnimation="slide";
  if(Array.IndexOf(PanelAnimations,notificationAnimation)<0)notificationAnimation="slide";
  notificationShortcut=notificationShortcut==null?"win+shift+n":notificationShortcut.Trim().ToLowerInvariant();
  fontFamily=String.IsNullOrWhiteSpace(fontFamily)?"Rubik":fontFamily.Trim();
  if(Array.IndexOf(IndicatorStyles,indicatorStyle)<0)indicatorStyle="classic";
  if(Array.IndexOf(WallpaperIndicatorStyles,wallpaperIndicatorStyle)<0)wallpaperIndicatorStyle="classic";
  if(Array.IndexOf(MediaStyles,mediaStyle)<0)mediaStyle="ribbons";
  guiScale=NormalizeGuiScale(guiScale);
  Func<int,int> pct=v=>Math.Max(0,Math.Min(100,v));
  surfaceContrast=pct(surfaceContrast);lockScreenBlur=pct(lockScreenBlur);mediaPlayerHeight=Math.Max(75,Math.Min(175,mediaPlayerHeight));ribbonSensitivity=Math.Max(25,Math.Min(400,ribbonSensitivity));centerMaxHeight=Math.Max(25,Math.Min(90,centerMaxHeight));centerWidth=Math.Max(480,Math.Min(1200,centerWidth));
  transparency=pct(transparency);grain=pct(grain);blur=pct(blur);brightness=pct(brightness);radius=Math.Max(0,Math.Min(200,radius));if(Array.IndexOf(EdgeStyles,edgeStyle)<0)edgeStyle="flat";edgeWidth=Math.Max(1,Math.Min(6,edgeWidth));motion=Math.Max(0,Math.Min(200,motion));borderWidth=Math.Max(1,Math.Min(8,borderWidth));frame=Math.Max(0,Math.Min(24,frame));if(Array.IndexOf(MotionStyles,motionStyle)<0)motionStyle="smooth";
  if(Array.IndexOf(BarLooks,barLook)<0)barLook="frost";if(Array.IndexOf(BarStyles,barStyle)<0)barStyle="attached";Func<int,int> margin=v=>Math.Max(0,Math.Min(32,v));barMarginLeft=margin(barMarginLeft);barMarginRight=margin(barMarginRight);barMarginTop=margin(barMarginTop);
  if(Array.IndexOf(WorkspaceShapes,workspaceShape)<0)workspaceShape="circle";if(Array.IndexOf(WorkspaceShows,workspaceShow)<0)workspaceShow="standard";
  workspaceSize=workspaceSize==0?100:Math.Max(80,Math.Min(140,workspaceSize));workspaceGap=Math.Max(0,Math.Min(12,workspaceGap));
  notchShadowStrength=pct(notchShadowStrength);notchShadowBlur=Math.Max(0,Math.Min(16,notchShadowBlur));notchShadowDrop=Math.Max(0,Math.Min(10,notchShadowDrop));notchShadowSide=Math.Max(-10,Math.Min(10,notchShadowSide));
 }
 internal static int BarHeightForScale(int scale,int height=50){return (int)Math.Round(height*NormalizeGuiScale(scale)/100.0,MidpointRounding.AwayFromZero);}
 internal static int NormalizeGuiScale(int value){return (int)(Math.Round(Math.Max(75,Math.Min(125,value))/5.0,MidpointRounding.AwayFromZero)*5);}
 public static AppearanceSettings Load(){return new AppearanceSettingsStore(System.IO.Path.Combine(AppCatalog.Folder,"bar-appearance.json")).Load();}
 public void Save(){new AppearanceSettingsStore(System.IO.Path.Combine(AppCatalog.Folder,"bar-appearance.json")).Save(this);}
}
