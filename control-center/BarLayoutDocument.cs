using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
sealed class BarGroup {
 public List<string> items {get;set;}
 public string name {get;set;}
 public string align {get;set;}
 public int gap {get;set;}
 public bool background {get;set;}
 public bool stretch {get;set;}
 public BarGroup(){items=new List<string>();name="Group";align="start";gap=5;}
}
sealed class BarSpacer {public bool flexible {get;set;}public int width {get;set;}public BarSpacer(){width=12;}}
sealed class RowSurface {public bool background {get;set;}public bool compact {get;set;}public bool hover {get;set;}}
sealed class BarLayoutDocument {
 public Dictionary<string,RowSurface> rowSurfaces {get;set;}
 public List<string> hoverBackgrounds {get;set;}
 public List<string> backgrounds {get;set;}
 public List<string> balanced {get;set;}
 public List<string> rowOrder {get;set;}
 public Dictionary<string,string> rowAlign {get;set;}
 public Dictionary<string,int> rowGap {get;set;}
 public int version {get;set;}
 public List<string> left {get;set;}
 public List<string> center {get;set;}
 public List<string> right {get;set;}
 public Dictionary<string,BarGroup> groups {get;set;}
 public Dictionary<string,BarSpacer> spacers {get;set;}
 public BarLayoutDocument(){version=2;rowSurfaces=new Dictionary<string,RowSurface>();backgrounds=new List<string>();rowGap=new Dictionary<string,int>();rowOrder=new List<string>{"left","center","right"};rowAlign=new Dictionary<string,string>();balanced=new List<string>();left=new List<string>();center=new List<string>();right=new List<string>();groups=new Dictionary<string,BarGroup>();spacers=new Dictionary<string,BarSpacer>();}
 public static BarLayoutDocument Parse(object value){BarLayoutDocument model=null;try{var serializer=new JavaScriptSerializer();model=serializer.Deserialize<BarLayoutDocument>(serializer.Serialize(value));}catch{}model=model??new BarLayoutDocument();
  if(model.hoverBackgrounds==null){model.hoverBackgrounds=new List<string>{"spotify","helium","memory","cpu"};model.backgrounds=model.backgrounds??new List<string>();foreach(var key in model.hoverBackgrounds)if(!model.backgrounds.Contains(key))model.backgrounds.Add(key);}
  model.hoverBackgrounds=model.hoverBackgrounds.Where(k=>RiceSettings.Keys.Contains(k)).Distinct().ToList();
  model.backgrounds=(model.backgrounds??new List<string>()).Where(k=>RiceSettings.Keys.Contains(k)).Distinct().ToList();
  model.groups=model.groups??new Dictionary<string,BarGroup>();model.spacers=model.spacers??new Dictionary<string,BarSpacer>();var seen=new HashSet<string>();
  foreach(var key in model.groups.Keys.ToArray()){var g=model.groups[key];if(!key.StartsWith("group:")||g==null){model.groups.Remove(key);continue;}g.name=String.IsNullOrWhiteSpace(g.name)?"Group":g.name.Substring(0,Math.Min(40,g.name.Length));if(g.align!="between"&&g.align!="center"&&g.align!="end")g.align="start";g.gap=Math.Max(0,Math.Min(24,g.gap));}
  foreach(var key in model.spacers.Keys.ToArray()){var s=model.spacers[key];if(!key.StartsWith("space:")||s==null){model.spacers.Remove(key);continue;}s.width=Math.Max(0,Math.Min(200,s.width));}
  Func<List<string>,bool,List<string>> clean=null;clean=(items,nested)=>{var result=new List<string>();foreach(var key in (items??new List<string>()).Take(128)){if(key==null||seen.Contains(key))continue;if(RiceSettings.Keys.Contains(key)||model.spacers.ContainsKey(key)){seen.Add(key);result.Add(key);}else if(!nested&&model.groups.ContainsKey(key)){seen.Add(key);model.groups[key].items=clean(model.groups[key].items,true);result.Add(key);}}return result;};
  var order=(model.rowOrder??new List<string>()).Where(k=>k=="left"||k=="center"||k=="right"||model.groups.ContainsKey(k)).Distinct().ToList();
  if(!order.Contains("left"))order.Insert(0,"left");if(!order.Contains("center"))order.Add("center");if(!order.Contains("right"))order.Add("right");
  var custom=order.Where(k=>model.groups.ContainsKey(k)).ToList();foreach(var key in model.groups.Keys)if(!custom.Contains(key))custom.Add(key);
  // Fixed anchor order is never changed; retain custom row positions where valid.
  int anchor=0;var anchors=new[]{"left","center","right"};order=order.Select(k=>model.groups.ContainsKey(k)?k:anchors[anchor++]).ToList();foreach(var key in custom)if(!order.Contains(key))order.Insert(order.IndexOf("center"),key);order.Remove("left");order.Insert(0,"left");order.Remove("right");order.Add("right");model.rowOrder=order;
  model.rowSurfaces=model.rowSurfaces??new Dictionary<string,RowSurface>();foreach(var key in model.rowSurfaces.Keys.Where(k=>!order.Contains(k)||model.rowSurfaces[k]==null).ToArray())model.rowSurfaces.Remove(key);foreach(var key in order)if(!model.rowSurfaces.ContainsKey(key))model.rowSurfaces[key]=new RowSurface{background=model.groups.ContainsKey(key)&&model.groups[key].background};
  model.rowGap=model.rowGap??new Dictionary<string,int>();foreach(var key in model.rowGap.Keys.ToArray())model.rowGap[key]=Math.Max(0,Math.Min(24,model.rowGap[key]));
  model.rowAlign=model.rowAlign??new Dictionary<string,string>();foreach(var key in order)if(!model.rowAlign.ContainsKey(key)||!new[]{"start","center","end","between"}.Contains(model.rowAlign[key]))model.rowAlign[key]=key=="left"?"start":key=="right"?"end":key=="center"?"center":"between";
  foreach(var key in model.groups.Keys){seen.Add(key);model.groups[key].items=clean(model.groups[key].items,true);}
  model.left=clean(model.left,false);model.center=clean(model.center,false);model.right=clean(model.right,false);
  if(seen.Add("notifications"))model.left.Insert(0,"notifications");if(seen.Add("quickActions"))model.right.Insert(0,"quickActions");
  foreach(var key in RiceSettings.Left)if(seen.Add(key))model.left.Add(key);foreach(var key in RiceSettings.Right)if(seen.Add(key))model.right.Add(key);if(seen.Add("tasks"))model.left.Add("tasks");if(seen.Add("clock"))model.center.Add("clock");
  foreach(var key in model.groups.Keys.Where(k=>!seen.Contains(k)).ToArray())model.groups.Remove(key);foreach(var key in model.spacers.Keys.Where(k=>!seen.Contains(k)).ToArray())model.spacers.Remove(key);model.balanced=(model.balanced??new List<string>()).Where(k=>RiceSettings.Keys.Contains(k)).Distinct().ToList();foreach(var list in model.Lists()){var choices=list.Where(k=>model.balanced.Contains(k)).Skip(1).ToArray();foreach(var key in choices)model.balanced.Remove(key);}model.version=2;return model;
 }
 public IEnumerable<List<string>> Lists(){yield return left;yield return center;yield return right;foreach(var group in groups.Values)yield return group.items;}
 public void Move(string key,List<string> destination,int index){var source=Lists().FirstOrDefault(l=>l.Contains(key));if(source==null)return;if(key.StartsWith("group:")&&groups.Values.Any(g=>ReferenceEquals(g.items,destination)))return;int old=source.IndexOf(key);source.Remove(key);if(source==destination&&old<index)index--;if(balanced.Contains(key))balanced.RemoveAll(k=>destination.Contains(k));destination.Insert(Math.Max(0,Math.Min(index,destination.Count)),key);}
 public void Remove(string key){if(groups.ContainsKey(key)&&rowOrder.Contains(key)){left.AddRange(groups[key].items);groups.Remove(key);rowOrder.Remove(key);rowAlign.Remove(key);rowSurfaces.Remove(key);return;}var source=Lists().FirstOrDefault(l=>l.Contains(key));if(source==null)return;int at=source.IndexOf(key);source.RemoveAt(at);if(groups.ContainsKey(key)){source.InsertRange(at,groups[key].items);groups.Remove(key);}spacers.Remove(key);}
 public string Label(string key){return groups.ContainsKey(key)?groups[key].name:spacers.ContainsKey(key)?spacers[key].flexible?"Flexible space":"Gap "+spacers[key].width+" px":RiceSettings.Labels[key];}
}
