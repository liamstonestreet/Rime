// Under the Notch style the control center grows across the top of the screen, over the widgets beside the clock.
// Those fade out as its edge reaches them and return as it leaves, so none is ever cut in half by it. The helper
// sends where the panel's sides end up and how long they take (RimeControlCenter.ShowGap); both easings match its own.
export interface PanelCover {left:number;right:number;ms:number;open:boolean;instant?:boolean}
interface Span {left:number;right:number}
const near=8;

/** When the panel's edge is at this item, in ms from the start: opening eases out, closing eases in and out.
 *  Undefined when the panel never gets there. */
export function edgeTime(item:Span,notch:Span,panel:Span,ms:number,open:boolean):number|undefined {
 if(item.right<=panel.left-near||item.left>=panel.right+near)return undefined;
 const reach=item.right<=notch.left?(notch.left-item.right-near)/Math.max(1,notch.left-panel.left):item.left>=notch.right?(item.left-notch.right-near)/Math.max(1,panel.right-notch.right):0;
 const at=Math.max(0,Math.min(1,reach)),back=1-at;
 return ms*(open?1-Math.cbrt(1-at):back<.5?Math.cbrt(back/4):1-Math.cbrt(2*(1-back))/2);
}

const faded=new Map<HTMLElement,Animation>();
// Each app and quick action is its own item, any other widget is one. What shares a background goes with it.
function items(bar:HTMLElement):Set<HTMLElement> {
 const found=new Set<HTMLElement>();
 for(const lane of bar.querySelectorAll<HTMLElement>('.rime-layout-lane:not(.rime-layout-center)'))for(const widget of lane.querySelectorAll<HTMLElement>('[data-widget]')){
  const parts=widget.querySelectorAll<HTMLElement>('.rime-task-slot,.rime-quick-action');
  for(const part of parts.length?parts:[widget]){
   let item=part;for(let up=part.parentElement;up&&up!==lane;up=up.parentElement){const s=getComputedStyle(up);if(s.backgroundImage!=='none'||!/^(transparent|rgba\(.*, 0\))$/.test(s.backgroundColor))item=up;}
   found.add(item);
  }
 }
 return found;
}
function fade(item:HTMLElement,hide:boolean,delay:number,duration:number) {
 const from=getComputedStyle(item).opacity;faded.get(item)?.cancel();
 const motion=item.animate([{opacity:from},{opacity:hide?0:getComputedStyle(item).opacity}],{delay,duration,easing:'ease-out',fill:'both'});
 if(hide){faded.set(item,motion);return;}
 faded.set(item,motion);motion.onfinish=()=>{if(faded.get(item)===motion){faded.delete(item);motion.cancel();}};
}
let current:PanelCover|undefined,watch:MutationObserver|undefined;
/** Client pixels. Null: the panel is gone. */
export function coverWidgets(notch:Span,cover:PanelCover|null) {
 const bar=document.querySelector<HTMLElement>('.rime-frost-bar');if(!bar)return;
 if(!cover){
  // Usually already on their way back; without a closing message (the helper stopped) they return at once.
  if(current?.open)for(const item of [...faded.keys()])fade(item,false,0,120);
  current=undefined;watch?.disconnect();watch=undefined;return;
 }
 current=cover;for(const item of [...faded.keys()])if(!item.isConnected)faded.delete(item);
 const under=new Set<HTMLElement>();
 if(cover.open)for(const item of items(bar)){
  const at=edgeTime(item.getBoundingClientRect(),notch,cover,cover.instant?0:cover.ms,true);if(at===undefined)continue;under.add(item);
  if(!faded.has(item)||faded.get(item)!.onfinish)fade(item,true,Math.max(0,at-70),cover.instant?0:Math.min(70,cover.ms/3));
 }
 for(const item of [...faded.keys()])if(!under.has(item)){
  const at=cover.open?0:edgeTime(item.getBoundingClientRect(),notch,cover,cover.ms,false)??0;if(cover.open&&faded.get(item)!.onfinish)continue;
  fade(item,false,at,Math.min(120,cover.ms*.6));
 }
 // An app that opens or moves while the panel is there is covered too.
 watch?.disconnect();watch=undefined;
 if(cover.open){watch=new MutationObserver(()=>{if(current?.open)coverWidgets(notch,{...current,instant:true});});watch.observe(bar.querySelector('.rime-scaled-content')!,{childList:true,subtree:true});}
}
