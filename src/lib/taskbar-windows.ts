interface TaskWindow {id:string;handle:number;processName:string;hasFocus:boolean}
// Provider removal is not always a window close (native animation hides can unregister it).
// Probe missing HWNDs once, retain short gaps, and expire prolonged hides/tray closes.
export class TaskWindowLedger<T extends TaskWindow> {
 private entries=new Map<number,{window:T;workspace:string;until?:number;probed?:boolean}>();
 private grace:number;
 constructor(grace=3000){this.grace=grace;}
 update(incoming:Map<string,T[]>,now:number){
  const present=new Set<number>();
  for(const [workspace,windows] of incoming)for(const window of windows){present.add(window.handle);this.entries.set(window.handle,{window,workspace});}
  for(const [handle,entry] of this.entries)if(!present.has(handle)){
   if(entry.until===undefined)entry.until=now+this.grace;
   if(now>=entry.until)this.entries.delete(handle);
  }
  const result=new Map<string,T[]>();
  for(const entry of this.entries.values()){const list=result.get(entry.workspace)??[];list.push(entry.until===undefined?entry.window:{...entry.window,hasFocus:false});result.set(entry.workspace,list);}
  return result;
 }
 probes(){const result:T[]=[];for(const entry of this.entries.values())if(entry.until!==undefined&&!entry.probed){entry.probed=true;result.push(entry.window);}return result;}
 confirm(id:string,handle:number,alive:boolean){const entry=this.entries.get(handle);if(entry?.until!==undefined&&entry.window.id===id&&!alive){this.entries.delete(handle);return true;}return false;}
 deadline(){return Math.min(Infinity,...Array.from(this.entries.values(),entry=>entry.until??Infinity));}
 clear(){this.entries.clear();}
}
