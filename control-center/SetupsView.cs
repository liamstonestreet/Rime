using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

/// <summary>Configure > Setups: save the current bar, switch between saved ones, and share them as files.</summary>
static class SetupsView {
 internal static bool DialogOpen {get;private set;} // keeps the panel open behind a file dialog
 const string Filter="Rime setup (*.rimesetup)|*.rimesetup";
 static Brush B(string role){return ControlCenterTheme.Current.Brush(role);}
 static string message="";static Action<string> show; // the newest page: applying a setup rebuilds this one
 public static FrameworkElement Build(){
  var panel=new StackPanel();panel.Children.Add(RiceLayout.Hint("A setup is your whole bar in one file: its look, widgets and layout, and the wallpaper if you include it. App lists, folders, shortcuts, accounts and Discord settings are never included."));
  var row=new Grid{Margin=new Thickness(0,0,0,2)};row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var name=new TextBox{Name="SetupName",MaxLength=40,VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Name for the current bar"};PaletteEditor.Field(name);System.Windows.Automation.AutomationProperties.SetName(name,"Setup name");
  var save=RiceLayout.Button("Save current","SetupSave");save.Margin=new Thickness(6,0,0,0);Grid.SetColumn(save,1);row.Children.Add(name);row.Children.Add(save);
  var hint=new TextBlock{Text="Name this setup",Foreground=B("Muted"),FontSize=12,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};row.Children.Add(hint);name.TextChanged+=delegate{hint.Visibility=name.Text.Length==0?Visibility.Visible:Visibility.Collapsed;};panel.Children.Add(row);
  var wallpaper=new CheckBox{Name="SetupWallpaper",Content="Include my wallpaper (anyone you share the file with gets the picture)",FontSize=11,Foreground=B("Text"),Margin=new Thickness(2,6,0,10)};panel.Children.Add(wallpaper);
  var tools=new WrapPanel{Margin=new Thickness(0,0,0,10)};var import=RiceLayout.Button("Import a file","SetupImport");var folder=RiceLayout.Button("Open setups folder","SetupFolder");tools.Children.Add(import);tools.Children.Add(folder);panel.Children.Add(tools);
  var status=new TextBlock{Name="SetupStatus",FontSize=11,Foreground=B("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,6)};panel.Children.Add(status);show=text=>{status.Text=text;status.Visibility=text.Length==0?Visibility.Collapsed:Visibility.Visible;};show(message);Action<string> say=text=>{message=text;show(text);};
  var list=new System.Windows.Controls.Primitives.UniformGrid{Name="SetupList",Columns=2,Margin=new Thickness(-4,0,-4,0)};panel.Children.Add(list);
  var none=RiceLayout.Hint("No setups yet. Save your current bar, or import a file someone shared.");none.Name="SetupsEmpty";panel.Children.Add(none);
  bool busy=false;Action fill=null;
  Func<Func<Task>,Task> run=async work=>{if(busy)return;busy=true;panel.IsEnabled=false;string error=null;try{await work();}catch(Exception e){error=e.Message;}finally{busy=false;panel.IsEnabled=true;}if(error!=null)say(error);};
  fill=()=>{
   list.Children.Clear();var all=SetupLibrary.All();var current=SetupLibrary.InUse(all);none.Visibility=all.Count==0?Visibility.Visible:Visibility.Collapsed;
   foreach(var each in all){var setup=each;bool on=setup==current;
    var card=new StackPanel();
    double wide=280;var preview=new Viewbox{Stretch=Stretch.Uniform,Child=SetupPreview.Build(setup,wide,96)};card.Children.Add(new Border{Child=preview});
    var title=new DockPanel{Margin=new Thickness(2,8,2,0)};var tag=new TextBlock{Text=on?"IN USE":setup.HasWallpaper?"WITH WALLPAPER":"",FontSize=9,Foreground=B(on?"Accent":"Muted"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};DockPanel.SetDock(tag,Dock.Right);title.Children.Add(tag);title.Children.Add(new TextBlock{Text=setup.Name,FontSize=13,FontWeight=FontWeights.Medium,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=setup.Name});card.Children.Add(title);
    var actions=new WrapPanel{Margin=new Thickness(0,8,0,0)};card.Children.Add(actions);Func<string,string,string,Button> action=(text,id,tip)=>{var button=RiceLayout.Button(text,id);button.Tag=setup;button.FontSize=11;button.Padding=new Thickness(9,5,9,5);button.Margin=new Thickness(0,0,4,4);button.ToolTip=tip;System.Windows.Automation.AutomationProperties.SetName(button,text+" "+setup.Name);actions.Children.Add(button);return button;};
    var use=action("Use","SetupUse","Switch the bar to this setup");use.Click+=async delegate{await run(async()=>{await SetupLibrary.Apply(setup);say("Now using "+setup.Name+"."+MissingFont(setup));});};
    var share=action("Share","SetupShare","Save this setup as a file to send to someone");share.Click+=async delegate{await run(async()=>{
     string target=Choose(()=>{var dialog=new Microsoft.Win32.SaveFileDialog{Title="Share "+setup.Name,Filter=Filter,FileName=Path.GetFileNameWithoutExtension(setup.Path),InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)};return dialog.ShowDialog(Window.GetWindow(panel))==true?dialog.FileNames:null;}).FirstOrDefault();if(target==null)return;
     if(String.Equals(Path.GetFullPath(target),Path.GetFullPath(setup.Path),StringComparison.OrdinalIgnoreCase)){say("That is where Rime keeps it already. Send that file, or choose another folder.");return;}
     await SetupLibrary.Export(setup,target);say("Saved "+Path.GetFileName(target)+(setup.HasWallpaper?" with its wallpaper":"")+". Anyone with Rime can add it with Import a file.");});};
    var update=action("Update","SetupUpdate","Replace this setup with the bar as it is now");update.Click+=async delegate{if(Confirmed(update,"Replace?"))await run(async()=>{await SetupLibrary.Update(setup);say("Updated "+setup.Name+".");});};
    var delete=action("Delete","SetupDelete","Delete this setup");delete.Click+=async delegate{if(Confirmed(delete,"Delete?"))await run(()=>{SetupLibrary.Delete(setup);say("Deleted "+setup.Name+".");return Task.FromResult(0);});};
    list.Children.Add(new Border{Name="SetupCard",Tag=setup,Margin=new Thickness(4,0,4,8),Padding=new Thickness(8),CornerRadius=new CornerRadius(10),Background=B("Raised"),BorderThickness=new Thickness(1),BorderBrush=B(on?"Accent":"Border"),Child=card});
   }
  };
  Action keep=async delegate{await run(async()=>{var saved=await SetupLibrary.Save(name.Text,wallpaper.IsChecked==true);name.Text="";say("Saved "+saved.Name+".");});};save.Click+=delegate{keep();};name.PreviewKeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;keep();}};
  import.Click+=async delegate{await run(async()=>{
   var files=Choose(()=>{var dialog=new Microsoft.Win32.OpenFileDialog{Title="Import setups",Filter=Filter,Multiselect=true,CheckFileExists=true};return dialog.ShowDialog(Window.GetWindow(panel))==true?dialog.FileNames:null;});if(files.Length>0)say(await Import(files));});};
  folder.Click+=delegate{try{Directory.CreateDirectory(SetupLibrary.Folder);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SetupLibrary.Folder){UseShellExecute=true});}catch(Exception e){say(e.Message);}};
  // Other settings change the bar too, so the list (and what is in use) is read whenever it comes into view.
  Action refresh=()=>{if(panel.IsVisible)fill();};panel.IsVisibleChanged+=delegate{refresh();};panel.Loaded+=delegate{SetupLibrary.Changed-=refresh;SetupLibrary.Changed+=refresh;};panel.Unloaded+=delegate{SetupLibrary.Changed-=refresh;};
  panel.Tag=fill;return panel;
 }
 static async Task<string> Import(string[] files){var added=new List<string>();var failed=new List<string>();foreach(var file in files){string error=null;try{var setup=await SetupLibrary.Import(file);added.Add(setup.Name+MissingFont(setup));}catch(Exception e){error=Path.GetFileName(file)+": "+e.Message;}if(error!=null)failed.Add(error);}
  return String.Join(" ",(added.Count>0?new[]{"Added "+String.Join(", ",added)+(added.Count==1&&added[0].EndsWith(".")?" ":". ")+"Press Use to switch."}:new string[0]).Concat(failed));}
 internal static string MissingFont(Setup setup){string font=setup.Look.fontFamily;if(RiceFont.Names.Contains(font,StringComparer.OrdinalIgnoreCase)||Fonts.SystemFontFamilies.Any(f=>String.Equals(f.Source,font,StringComparison.OrdinalIgnoreCase)))return "";return " It uses the font "+font+", which is not on this PC. Appearance > Typography & scale can download Google fonts.";}
 static string[] Choose(Func<string[]> dialog){DialogOpen=true;try{return dialog()??new string[0];}finally{DialogOpen=false;}}
 /// <summary>First press asks, a second within a few seconds goes ahead.</summary>
 static bool Confirmed(Button button,string question){
  if((button.Content as string)==question)return true;var before=button.Content;button.Content=question;button.Foreground=B("Accent");
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};timer.Tick+=delegate{timer.Stop();button.Content=before;button.Foreground=B("Text");};timer.Start();return false;
 }
}
