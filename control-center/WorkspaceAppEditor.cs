using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

sealed class WorkspaceAppEditor : SectionExpander {
 readonly StackPanel rows=new StackPanel(), results=new StackPanel(), details=new StackPanel();
 readonly SectionExpander addPicker;
 readonly ComboBox picker=new ComboBox();
 readonly TextBox search=new TextBox();
 readonly TextBlock status=RiceLayout.Hint("");
 readonly Button apply=RiceLayout.Button("Save changes","ApplyWorkspaceApps");
 WorkspaceDefinition[] workspaces;
 AppEntry[] catalog;
 string original;
 readonly SemaphoreSlim saveGate=new SemaphoreSlim(1);
 readonly System.Windows.Threading.DispatcherTimer autosave=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
 bool updatingPicker;
 bool routingEnabled;
 static System.Windows.Media.Brush Brush(string role){return ControlCenterTheme.Current.Brush(role);}

 public WorkspaceAppEditor(){
  Header=RiceLayout.SectionHeader("Workspace editor","Names, monitor placement, app assignments and taskbar pins.");
  Foreground=Brush("Text");
  var panel=new StackPanel();
  Content=panel;
  panel.Children.Add(RiceLayout.Hint("Workspace to edit"));
  picker.DisplayMemberPath="FriendlyName";

  picker.SelectionChanged+=delegate{if(!updatingPicker)Render();};
  panel.Children.Add(picker);
  panel.Children.Add(details);
  apply.HorizontalAlignment=HorizontalAlignment.Left;
  apply.Margin=new Thickness(0,8,0,5);
  panel.Children.Add(apply);
  panel.Children.Add(status);
  panel.Children.Add(rows);
  addPicker=new SectionExpander{Header=RiceLayout.SectionHeader("Add an installed app","Search your apps or create a custom rule."),Margin=new Thickness(0,8,0,8)};
  var body=new StackPanel();
  body.Children.Add(RiceLayout.Hint("Search installed apps, or add a custom process rule."));
  RiceLayout.StyleSearch(search);
  body.Children.Add(search);
  search.TextChanged+=delegate{FindApps();};
  body.Children.Add(RiceLayout.Hint("Installed app results"));
  body.Children.Add(results);
  var custom=RiceLayout.Button("Add custom rule","AddCustomWorkspaceApp");
  custom.Click+=delegate{Add(null);};
  body.Children.Add(custom);
  addPicker.Content=body;
  addPicker.Expanded+=delegate{FindApps();};
  panel.Children.Add(addPicker);
  apply.Click+=async delegate{autosave.Stop();await Save();};
  autosave.Tick+=async delegate{autosave.Stop();await Save();};
  Unloaded+=async delegate{if(autosave.IsEnabled){autosave.Stop();await Save();}};
  Expanded+=delegate{if(workspaces==null)Reload();};
  var reload=RiceLayout.Button("Discard unsaved edits and reload","ReloadWorkspaceApps");
  reload.ToolTip="Reload saved workspace settings into this editor. Saved pins update Zebar automatically.";
  reload.Click+=delegate{Reload();};
  panel.Children.Add(reload);
 }

 void Reload(){
  if(saveGate.CurrentCount==0)return;
  try{
   autosave.Stop();
   original=File.ReadAllText(AppCatalog.WorkspacesPath);
   workspaces=WorkspaceConfig.Parse(original);
   catalog=AppCatalog.Load();
   routingEnabled=WorkspaceConfig.RoutingEnabled();
   UpdatePicker(0);
   status.Text="";
   Render();
  }catch(Exception ex){status.Text=ex.Message;}
 }

 void UpdatePicker(int index){
  updatingPicker=true;
  try{picker.ItemsSource=workspaces.Select(w=>new {FriendlyName=WorkspaceLabel(w)}).ToArray();picker.SelectedIndex=index;}
  finally{updatingPicker=false;}
 }
 static string WorkspaceLabel(WorkspaceDefinition workspace){return "Workspace "+workspace.name+(String.IsNullOrWhiteSpace(workspace.label)?"":" - "+workspace.label);}
 WorkspaceDefinition Selected {get{return workspaces!=null&&picker.SelectedIndex>=0?workspaces[picker.SelectedIndex]:null;}}

 void Render(){
  rows.Children.Clear();
  details.Children.Clear();
  var workspace=Selected;
  if(workspace==null)return;
  var nameField=new StackPanel();
  Field(nameField,"Workspace name",workspace.label,value=>workspace.label=value);
  var monitorField=new StackPanel();
  monitorField.Children.Add(RiceLayout.Hint("Preferred monitor"));
  var monitors=new ComboBox{DisplayMemberPath="FriendlyName",ItemsSource=Enumerable.Range(0,Math.Max(System.Windows.Forms.Screen.AllScreens.Length,workspace.monitor??0)+1).Select(i=>new {FriendlyName=i==0?"Automatic":"Monitor "+i}).ToArray(),SelectedIndex=workspace.monitor??0};
  monitors.SelectionChanged+=delegate{workspace.monitor=monitors.SelectedIndex>0?(int?)monitors.SelectedIndex:null;ScheduleSave();};
  monitors.Margin=new Thickness(0,3,0,5);monitorField.Children.Add(monitors);
  details.Children.Add(RiceLayout.Pair(nameField,monitorField));
  details.Children.Add(RiceLayout.Hint("Keep workspace visible when empty"));
  var keep=new ComboBox{DisplayMemberPath="FriendlyName",ItemsSource=new[]{"Automatic","Always","Only when occupied"}.Select(value=>new {FriendlyName=value}).ToArray(),SelectedIndex=workspace.keepAlive.HasValue?(workspace.keepAlive.Value?1:2):0};
  keep.SelectionChanged+=delegate{workspace.keepAlive=keep.SelectedIndex==0?(bool?)null:keep.SelectedIndex==1;ScheduleSave();};
  keep.Margin=new Thickness(0,3,0,5);details.Children.Add(keep);
  rows.Children.Add(new TextBlock{Text="Assigned apps ("+(workspace.apps??new WorkspaceApp[0]).Length+")",Foreground=Brush("Text"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,14,0,4)});
  rows.Children.Add(RiceLayout.Hint(routingEnabled?"Startup routing is on. Pins appear in this workspace's taskbar.":"Startup routing is off globally. Taskbar pins still work."));
  foreach(var rule in workspace.apps??new WorkspaceApp[0]){
   var app=WorkspacePins.Resolve(rule,catalog);
   var title=AppLabel(rule.name??(app==null?rule.id:app.Name),app);
   var summary=new TextBlock{Foreground=Brush("Muted"),FontSize=11,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(25,3,0,0)};
   Action paint=()=>summary.Text=(String.IsNullOrWhiteSpace(rule.processPattern)?"Routing needs a process pattern":rule.route==false?"Routing off":routingEnabled?"Routes on launch":"Routing paused")+"  |  "+(rule.pinned==false?"Unpinned":app==null?"Pin configured":"Pinned")+(app==null?"  |  App unavailable in catalog":"");
   paint();
   var header=new StackPanel();header.Children.Add(title);header.Children.Add(summary);
   var entry=new SectionExpander{Header=header,Margin=new Thickness(0,3,0,3)};
   var fields=new StackPanel();
   Field(fields,"Name",rule.name??(app==null?rule.id:app.Name),value=>rule.name=value);
   var processField=Field(fields,"Process pattern (required only for routing)",rule.processPattern,value=>rule.processPattern=value);
   var pinned=new CheckBox{Content="Pin to workspace taskbar",IsChecked=rule.pinned!=false};
   pinned.Foreground=Brush("Text");pinned.Margin=new Thickness(0,3,0,8);
   pinned.Click+=delegate{rule.pinned=pinned.IsChecked==true;paint();ScheduleSave();};
   var route=new CheckBox{Content="Route new windows here",IsChecked=rule.route!=false,Foreground=Brush("Text"),Margin=new Thickness(0,6,0,6)};
   Action paintRouting=()=>{
    route.IsEnabled=!String.IsNullOrWhiteSpace(rule.processPattern);
    route.IsChecked=route.IsEnabled&&rule.route!=false;
    paint();
   };
   paintRouting();
   processField.TextChanged+=delegate{paintRouting();};
   route.Click+=delegate{rule.route=route.IsChecked==true;paint();ScheduleSave();};
   fields.Children.Add(route);
   fields.Children.Add(pinned);
   var remove=RiceLayout.Button("Remove assignment","RemoveWorkspaceApp");remove.HorizontalAlignment=HorizontalAlignment.Left;remove.Margin=new Thickness(0,3,0,5);
   remove.Click+=delegate{workspace.apps=workspace.apps.Where(a=>a!=rule).ToArray();Render();ScheduleSave();};
   fields.Children.Add(remove);
   entry.Content=fields;
   rows.Children.Add(entry);
  }
  if(rows.Children.Count==2)rows.Children.Add(RiceLayout.Hint("No apps assigned to this workspace."));
  if(addPicker.IsExpanded)FindApps();
 }

 void ScheduleSave(){status.Text="Saving changes automatically…";autosave.Stop();autosave.Start();}
 TextBox Field(Panel panel,string label,string value,Action<string> set){
  panel.Children.Add(RiceLayout.Hint(label));
  var field=new TextBox{Text=value??""};
  PaletteEditor.Field(field);
  field.TextChanged+=delegate{set(field.Text.Trim());ScheduleSave();};
  field.Margin=new Thickness(0,3,0,5);
  panel.Children.Add(field);
  return field;
 }

 static StackPanel AppLabel(string name,AppEntry app){
  var label=new StackPanel{Orientation=Orientation.Horizontal};
  var icon=app==null?null:app.Icon;
  if(icon!=null)label.Children.Add(new Image{Source=icon,Width=18,Height=18,Margin=new Thickness(0,0,7,0)});
  else label.Children.Add(new TextBlock{Text="□",Foreground=Brush("Muted"),Width=25});
  label.Children.Add(new TextBlock{Text=name,Foreground=Brush("Text"),TextTrimming=TextTrimming.CharacterEllipsis});
  return label;
 }

 void FindApps(){
  results.Children.Clear();
  if(catalog==null)return;
  var assigned=(Selected==null?null:Selected.apps)??new WorkspaceApp[0];
  var matches=catalog.Where(a=>a.Name.IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0 && !assigned.Any(rule=>WorkspacePins.Resolve(rule,catalog)==a)).OrderBy(a=>a.Name).Take(12).ToArray();
  if(matches.Length==0)results.Children.Add(RiceLayout.Hint("No unassigned apps match this search."));
  foreach(var app in matches){
   var button=RiceLayout.Button("","AddInstalledWorkspaceApp");
   button.Margin=new Thickness(0,3,0,3);
   button.Content=AppLabel("+  "+app.Name,app);
   button.Click+=delegate{Add(app);};
   results.Children.Add(button);
  }
 }

 void Add(AppEntry app){
  var workspace=Selected;
  if(workspace==null)return;
  var executable=app==null?null:app.Executable;
  if(!String.IsNullOrEmpty(executable)&&Path.GetExtension(executable).Equals(".lnk",StringComparison.OrdinalIgnoreCase)){
   var shortcut=AppShortcuts.Read(executable);
   if(shortcut!=null)executable=shortcut.Target;
  }
  var process=String.Equals(Path.GetExtension(executable),".exe",StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(executable):null;
  var rule=new WorkspaceApp{
   id="editor-"+Guid.NewGuid().ToString("N"),name=app==null?"Custom app":app.Name,
   catalogPattern=app==null?null:"^"+Regex.Escape(app.Name)+"$",appId=app==null?null:app.AppID,
   executable=app==null?null:app.Executable,windowAppId=app==null?null:app.WindowAppId,
   processPattern=String.IsNullOrEmpty(process)?null:"^"+Regex.Escape(process)+"$",pinned=app!=null,
   route=app!=null&&String.IsNullOrEmpty(process)?(bool?)false:null
  };
  workspace.apps=(workspace.apps??new WorkspaceApp[0]).Concat(new[]{rule}).ToArray();
  Render();
  ScheduleSave();
 }

 async Task Save(){
  if(workspaces==null)return;
  await saveGate.WaitAsync();
  try{
   var json=new JavaScriptSerializer().Serialize(new WorkspaceFile{workspaces=workspaces});
   WorkspaceConfig.Parse(json);
   var expected=original;
   if(json!=expected)await Task.Run(()=>{
    using(var mutex=new Mutex(false,"Local\\LiamRimeWorkspaceRules")){
     bool acquired=false;
     try{
      try{acquired=mutex.WaitOne(5000);}catch(AbandonedMutexException){acquired=true;}
      if(!acquired)throw new IOException("Workspace rules are busy. Try again.");
      var path=AppCatalog.WorkspacesPath;
      if(File.ReadAllText(path)!=expected)throw new IOException("Assignments changed elsewhere. Reload before applying.");
      var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
      try{File.WriteAllText(temp,json);File.Replace(temp,path,path+".before-editor.bak");}
      finally{if(File.Exists(temp))File.Delete(temp);}
     }finally{if(acquired)mutex.ReleaseMutex();}
    }
   });
   original=json;
   UpdatePicker(Math.Max(0,picker.SelectedIndex));
   try{
    await Task.Run(()=>WorkspacePins.Refresh());
    if(!autosave.IsEnabled)status.Text="Saved workspace settings. Zebar pins updated.";
   }catch(Exception ex){WorkspaceSync.Log(ex.Message);status.Text="Saved, but could not update Zebar pins. Click Save changes to retry.";}
  }catch(Exception ex){status.Text=ex.Message;}
  finally{saveGate.Release();}
 }
}
