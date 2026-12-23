import type {BarLayout} from './bar-layout';

// Neighbouring widgets of one family share an island. A user's own group, or a row with a background,
// is always one island; a spacer always starts a new one.
const families:Record<string,string>={workspaces:'workspaces',direction:'workspaces',search:'search',tray:'search',spotify:'media',helium:'media',volume:'system',memory:'system',cpu:'system',vpn:'system',rules:'controls',power:'controls'};
export interface IslandPlace {id:string;start:boolean;end:boolean}
export function islandRuns(lane:string,keys:string[],visible:(key:string)=>boolean,layout:Pick<BarLayout,'groups'|'spacers'|'rowSurfaces'>):Record<string,IslandPlace> {
 const whole=layout.rowSurfaces[lane]?.background===true,runs:string[][]=[];let last='';
 for(const key of keys){
  if(!visible(key))continue;
  if(layout.spacers[key]){if(!whole)last='';continue;}
  const family=whole?lane:layout.groups[key]?key:families[key]??key;
  if(family===last)runs[runs.length-1].push(key);else runs.push([key]);last=family;
 }
 const places:Record<string,IslandPlace>={};
 for(const run of runs)run.forEach((key,i)=>{places[key]={id:lane+'|'+run[0],start:i===0,end:i===run.length-1};});
 return places;
}
export interface Rect {x:number;y:number;width:number;height:number}
export function roundedPath(rects:Rect[],radius:number,inset=0):string {
 return rects.map(r=>{
  const x=r.x+inset,y=r.y+inset,w=r.width-2*inset,h=r.height-2*inset;if(w<=0||h<=0)return '';
  const c=Math.max(0,Math.min(radius-inset,w/2,h/2)),arc=(dx:number,dy:number)=>`a${c} ${c} 0 0 1 ${dx} ${dy}`;
  return `M${x+c} ${y}h${w-2*c}${arc(c,c)}v${h-2*c}${arc(-c,c)}h${2*c-w}${arc(-c,-c)}v${2*c-h}${arc(c,-c)}z`;
 }).join('');
}

/** The notch hangs from the top of the screen: shoulders flare out to it, the bottom corners are round. `inset` moves
 *  the path inside the shape (the middle of its outline). Same shape as control-center/NotchShape.cs, which the control center pours out of. */
export function notchPath(left:number,right:number,height:number,shoulder:number,radius:number,inset=0):string {
 const x0=left+inset,x1=right-inset,s=Math.max(0,Math.min(shoulder,height/2)),flare=s+inset,bottom=height-inset;
 const c=Math.max(0,Math.min(radius-inset,(x1-x0)/2,bottom-s));
 return `M${left-s} ${-inset}A${flare} ${flare} 0 0 1 ${x0} ${s}V${bottom-c}A${c} ${c} 0 0 0 ${x0+c} ${bottom}H${x1-c}A${c} ${c} 0 0 0 ${x1} ${bottom-c}V${s}A${flare} ${flare} 0 0 1 ${right+s} ${-inset}`;
}
let notch:Rect|undefined;
/** How far the bar is from its place while a style slides in or out (bar-slide.ts); measured positions are off by it. */
export const slide={offset:()=>0};
/** What the control center opens from: the whole notch, or the clock. */
export const centerAnchor=(clock:HTMLElement):Rect=>{if(notch)return notch;const r=clock.getBoundingClientRect();return {x:r.x-slide.offset(),y:r.y,width:r.width,height:r.height};};

// The bar keeps one glass surface, grain and outline; a style only cuts them to shape. So frost lines up across
// the pieces, wallpaper fades and the gradient span them all, and nothing is painted twice. Runs only when a
// widget, the layout or a setting changes size (before that frame paints), never on a timer.
export function watchSurface(bar:HTMLElement) {
 const root=document.documentElement,surface=bar.querySelector<HTMLElement>('.rime-bar-surface')!,edge=bar.querySelector<SVGElement>('.rime-horizontal-edge')!,outline=edge.querySelector('path')!;
 let clip='',light='',line='';
 const measure=()=>{
  const kind=root.dataset.surface;let nextClip='',nextLight='',nextLine='',nextNotch:Rect|undefined;
  if(kind==='islands'||kind==='notch'){
   const d=window.devicePixelRatio,snap=(v:number)=>Math.round(v*d)/d,box=bar.getBoundingClientRect(),away=slide.offset(),barLeft=box.left-away,spans=new Map<string,{left:number;right:number;content:number}>();
   const style=getComputedStyle(root),px=(name:string,fallback:number)=>{const v=parseFloat(style.getPropertyValue(name));return Number.isFinite(v)?v:fallback;};
   const radius=px('--bar-radius',16),width=px('--edge-line',3),islandPad=Math.max(6,width+3);
   for(const part of bar.querySelectorAll<HTMLElement>('[data-island]')){
    const lane=part.closest<HTMLElement>('.rime-layout-lane')!,center=lane.classList.contains('rime-layout-center');
    const id=kind==='islands'?part.dataset.island:center?'notch':'';if(!id)continue;
    // Rows scroll when they run out of room; an island ends where its row does.
    const row=lane.getBoundingClientRect(),region=part.closest('.rime-row-region')!.getBoundingClientRect(),r=part.getBoundingClientRect();
    const pad=kind==='islands'?islandPad:0; // the clear space at each end, outside the widgets
    const left=Math.max(r.left-(part.classList.contains('island-start')?pad:0),row.left,region.left),right=Math.min(r.right+(part.classList.contains('island-end')?pad:0),row.right,region.right);
    // A widget cut down to a sliver by a full row would be an empty pill; it shows once scrolled into view.
    if(right<=left||kind==='islands'&&right-left<Math.min(r.width,box.height*.8)-.5)continue;
    let content=0;for(const child of part.children)content+=child.getBoundingClientRect().width;
    const span=spans.get(id);if(span){span.left=Math.min(span.left,left);span.right=Math.max(span.right,right);span.content+=content;}else spans.set(id,{left,right,content});
   }
   // A widget with nothing to show (no tray, a provider still starting) leaves no empty island.
   const rects=[...spans.values()].filter(s=>s.content>=1).map(s=>({x:snap(s.left-away),y:box.top,width:snap(s.right-away)-snap(s.left-away),height:box.height}));
   if(kind==='islands'){
    nextClip=roundedPath(rects.map(r=>({...r,x:r.x-barLeft,y:0})),radius);nextLight=roundedPath(rects,radius);nextLine=roundedPath(rects,radius,width/2);
   }else if(rects.length){
    const r=nextNotch=rects[0],shoulder=radius*.55;
    // The open control center leaves a hole this size for the notch, so it doesn't shrink until that closes.
    if(notch&&root.classList.contains('center-gap')){const right=Math.max(r.x+r.width,notch.x+notch.width);r.x=Math.min(r.x,notch.x);r.width=right-r.x;}
    nextClip=notchPath(r.x-barLeft,r.x+r.width-barLeft,r.height,shoulder,radius);
    nextLight=notchPath(r.x,r.x+r.width,r.height,shoulder,radius);nextLine=notchPath(r.x,r.x+r.width,r.height,shoulder,radius,width/2);
   }
   nextClip=`path("${nextClip||'M0 0'}")`;nextLight=`path("${nextLight||'M0 0'}")`;
  }
  if(nextClip!==clip)surface.style.clipPath=clip=nextClip;
  if(nextLight!==light)edge.style.clipPath=light=nextLight;
  if(nextLine!==line)outline.setAttribute('d',line=nextLine);
  const moved=nextNotch?.x!==notch?.x||nextNotch?.width!==notch?.width||nextNotch?.height!==notch?.height;
  notch=nextNotch;if(moved)window.dispatchEvent(new Event('rime:notch'));
 };
 const sizes=new ResizeObserver(measure);
 const observe=()=>{sizes.disconnect();sizes.observe(bar);for(const part of bar.querySelectorAll('.rime-row-region,.rime-layout-lane,[data-island],[data-island]>*'))sizes.observe(part);measure();};
 const parts=new MutationObserver(observe);parts.observe(bar.querySelector('.rime-scaled-content')!,{childList:true,subtree:true,attributes:true,attributeFilter:['data-island']});
 bar.addEventListener('scroll',measure,{capture:true,passive:true});window.addEventListener('rime:look',measure);observe();
 return ()=>{sizes.disconnect();parts.disconnect();bar.removeEventListener('scroll',measure,{capture:true});window.removeEventListener('rime:look',measure);notch=undefined;};
}
