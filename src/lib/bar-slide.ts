// Switching the bar's style: the old one slides out to the side, the new one slides in from the other, the way
// Control Center's tabs do. Control Center announces the switch, then sends the new look once the bar is out of
// sight, so the window's new height and the new layout are never seen half done.
import {slide} from './bar-surface';
const order=['bar','islands','notch'];
let motion:Animation|undefined,direction=1,out=false,giveUp:ReturnType<typeof setTimeout>|undefined;
const travel=()=>Math.min(window.innerWidth*.3,480);
const still=()=>document.documentElement.dataset.motion==='off'||matchMedia('(prefers-reduced-motion: reduce)').matches;
const time=(ms:number)=>ms*(parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--motion-time'))||1);

slide.offset=()=>motion?new DOMMatrix(getComputedStyle(document.body).transform).m41:0;

/** ms: how long until the new look arrives. */
export function slideOut(way:number,ms:number) {
 if(still())return;
 direction=way<0?-1:1;const from=getComputedStyle(document.body),start={transform:from.transform,opacity:from.opacity};motion?.cancel();out=true;
 motion=document.body.animate([start,{transform:`translateX(${-direction*travel()}px)`,opacity:0}],{duration:ms,easing:'cubic-bezier(.4,0,1,1)',fill:'forwards'});
 clearTimeout(giveUp);giveUp=setTimeout(slideIn,ms+500); // the new look never came
}
function slideIn() {
 clearTimeout(giveUp);motion?.cancel();out=false;
 for(const change of document.getAnimations())if(change instanceof CSSTransition)change.finish(); // the new style arrives finished
 const arriving=motion=document.body.animate([{transform:`translateX(${direction*travel()}px)`,opacity:0},{transform:'none',opacity:1}],{duration:time(280),easing:'cubic-bezier(.2,.8,.2,1)'});
 arriving.onfinish=()=>{if(motion===arriving)motion=undefined;};
}
/** Call right after a new style is applied. */
export function styleChanged(from:string|undefined,to:string) {
 if(!from||from===to||still())return;
 if(!out){direction=order.indexOf(to)<order.indexOf(from)?-1:1;slideIn();return;}
 // The window changes height with the style; it comes back once that is done.
 clearTimeout(giveUp);let ready=false;const go=()=>{if(ready)return;ready=true;window.removeEventListener('resize',go);requestAnimationFrame(()=>{if(out)slideIn();});};
 window.addEventListener('resize',go);giveUp=setTimeout(go,120);
}
