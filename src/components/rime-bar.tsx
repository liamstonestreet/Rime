import {For, Show} from 'solid-js';
import {Dynamic} from 'solid-js/web';
import {barLayout,riceWidgets,WidgetKey} from '../lib/rice-widgets';
import Glazewm from './bar/glazewm';
import Direction from './bar/direction';
import Spotlight from './bar/spotlight';
import WorkspaceRules from './bar/workspace-rules';
import Volume from './bar/volume';
import {Player} from './bar/media';
import {defaultBrowser} from '../lib/install-config.generated';
import Tray from './bar/tray';
import Memory from './bar/memory';
import Cpu from './bar/cpu';
import Vpn from './bar/vpn';
import Power from './bar/power';
import Datetime from './bar/datetime';
import WorkspaceTasks from './bar/workspace-tasks';
import QuickActions from './bar/quick-actions';
import NotificationBell from './bar/notification-bell';
const components={clock:Datetime,tasks:WorkspaceTasks,notifications:NotificationBell,quickActions:QuickActions,workspaces:Glazewm,direction:Direction,search:Spotlight,rules:WorkspaceRules,volume:Volume,spotify:()=> <div class="rime-players"><Player source="spotify" label="Spotify" /></div>,helium:()=> <div class="rime-players"><Player source="helium" label={defaultBrowser.name} /></div>,tray:Tray,memory:Memory,cpu:Cpu,vpn:Vpn,power:Power};
export default function RimeBar(){
 const visible=(key:string):boolean=>key==='clock'?true:barLayout().spacers[key]?true:barLayout().groups[key]?barLayout().groups[key].items.some(visible):riceWidgets()[key as WidgetKey]!==false;
 const item=(key:string)=>{
  const group=()=>barLayout().groups[key],space=()=>barLayout().spacers[key];
  return <Show when={visible(key)}><Show when={group()} fallback={<Show when={space()} fallback={<div class={'rime-layout-slot'+(key==='clock'?' rime-layout-clock':'')+(barLayout().balanced.includes(key)?' is-balanced':'')+(barLayout().backgrounds.includes(key)?' has-clear-background':'')+(barLayout().hoverBackgrounds.includes(key)?' background-on-hover':'')} data-widget={key}><Dynamic component={components[key as keyof typeof components]}/></div>}>{s=><div class="rime-layout-spacer" aria-hidden="true" style={{flex:s().flexible?'1 1 0px':'0 0 '+s().width+'px','min-width':s().flexible?'0':s().width+'px'}}/>}</Show>}>{g=><div class="rime-layout-group" onWheel={e=>{const group=e.currentTarget;if(group.scrollWidth>group.clientWidth&&Math.abs(e.deltaY)>Math.abs(e.deltaX)){group.scrollLeft+=e.deltaY;e.preventDefault();e.stopPropagation();}}} role="group" aria-label={g().name} classList={{'has-background':g().background}} style={{gap:g().gap+'px','justify-content':g().align==='center'?'safe center':g().align==='end'?'safe flex-end':'flex-start',flex:g().stretch?'1 1 0px':'0 0 auto'}}><For each={g().items}>{item}</For></div>}</Show></Show>;
 };
 const lane=(keys:()=>string[],side:string,id=side)=><div style={{flex:barLayout().groups[id]?'1 1 auto':'0 1 auto'}} class={'rime-layout-lane rime-layout-'+side} onWheel={e=>{const lane=e.currentTarget;if(lane.scrollWidth>lane.clientWidth&&Math.abs(e.deltaY)>Math.abs(e.deltaX)){lane.scrollLeft+=e.deltaY;e.preventDefault();}}}><div class="rime-layout-items" role="group" aria-label={barLayout().groups[id]?.name??id} data-row={id} classList={{'row-background':barLayout().rowSurfaces[id]?.background,'row-compact':barLayout().rowSurfaces[id]?.compact,'row-hover':barLayout().rowSurfaces[id]?.hover}} style={{gap:(barLayout().groups[id]?.gap??barLayout().rowGap[id]??5)+'px','justify-content':barLayout().rowAlign[id]==='start'?'flex-start':barLayout().rowAlign[id]==='end'?'safe flex-end':'safe center'}}><div class="rime-row-content"><For each={keys()}>{item}</For></div></div></div>;
 return <div class="rime-frost-bar rime-arranged rime-layout-v2">
  <svg class="rime-horizontal-edge" aria-hidden="true"><defs><linearGradient id="rime-horizontal-gradient" x1="0%" x2="100%"><stop offset="0%" stop-color="var(--edge)"/><stop offset="100%" stop-color="var(--nord-7)"/></linearGradient></defs><rect/></svg>
  <div class="rime-scaled-content">{(['left','center','right'] as const).map(side=><div class={'rime-row-region rime-row-region-'+side}><For each={side==='center'?['center']:barLayout().rowOrder.filter((id,i,all)=>side==='left'?i<all.indexOf('center'):i>all.indexOf('center'))}>{id=><Show when={id==='left'?barLayout().left.some(visible):id==='center'?true:id==='right'?barLayout().right.some(visible):barLayout().groups[id]?.items.some(visible)}>{lane(()=>id==='left'?barLayout().left:id==='center'?barLayout().center:id==='right'?barLayout().right:barLayout().groups[id]?.items??[],side,id)}</Show>}</For></div>)}</div>
 </div>;
}