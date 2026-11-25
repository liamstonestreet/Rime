export const defaultLeft=['notifications','workspaces','direction','search','rules'];
export const defaultRight=['quickActions','volume','spotify','helium','tray','memory','cpu','vpn','power'];
export const widgetKeys=[...defaultLeft,...defaultRight,'clock','tasks'];
export interface LayoutGroup {items:string[];name:string;align:'start'|'center'|'end'|'between';gap:number;background:boolean;stretch:boolean}
export interface LayoutSpacer {flexible:boolean;width:number}
export interface BarLayout {version:2;rowSurfaces:Record<string,{background:boolean;compact:boolean;hover:boolean}>;hoverBackgrounds:string[];backgrounds:string[];rowOrder:string[];rowGap:Record<string,number>;rowAlign:Record<string,string>;balanced:string[];left:string[];center:string[];right:string[];groups:Record<string,LayoutGroup>;spacers:Record<string,LayoutSpacer>}
export function normalizeLayout(value:unknown):BarLayout {
 const raw=(value??{}) as Partial<BarLayout>,seen=new Set<string>(),groups:Record<string,LayoutGroup>={},spacers:Record<string,LayoutSpacer>={};
 const bounded=(n:unknown,max:number,fallback:number)=>typeof n==='number'&&Number.isFinite(n)?Math.max(0,Math.min(max,Math.round(n))):fallback;
 for(const [key,g] of Object.entries(raw.groups??{}))if(key.startsWith('group:')&&g&&typeof g==='object')groups[key]={items:Array.isArray(g.items)?g.items:[],name:typeof g.name==='string'?g.name.slice(0,40):'Group',align:g.align==='center'||g.align==='end'?g.align:'start',gap:bounded(g.gap,24,5),background:g.background===true,stretch:g.stretch===true};
 for(const [key,s] of Object.entries(raw.spacers??{}))if(key.startsWith('space:')&&s&&typeof s==='object')spacers[key]={flexible:s.flexible===true,width:bounded(s.width,200,12)};
 const lane=(items:unknown,nested=false):string[]=>{const result:string[]=[];if(!Array.isArray(items))return result;for(const key of items.slice(0,128)){if(typeof key!=='string'||seen.has(key))continue;if(widgetKeys.includes(key)||Object.hasOwn(spacers,key)){seen.add(key);result.push(key);}else if(!nested&&Object.hasOwn(groups,key)){seen.add(key);groups[key].items=lane(groups[key].items,true);result.push(key);}}return result;};
 for(const [key,g] of Object.entries(groups)){seen.add(key);g.items=lane(g.items,true);}
 const left=lane(raw.left),center=lane(raw.center),right=lane(raw.right);
 if(!seen.has('notifications')){left.unshift('notifications');seen.add('notifications');}
 if(!seen.has('quickActions')){right.unshift('quickActions');seen.add('quickActions');}
 for(const key of defaultLeft)if(!seen.has(key)){left.push(key);seen.add(key);}
 for(const key of defaultRight)if(!seen.has(key)){right.push(key);seen.add(key);}
 if(!seen.has('tasks'))left.push('tasks');if(!seen.has('clock'))center.push('clock');
 for(const key of Object.keys(groups))if(!seen.has(key))delete groups[key];for(const key of Object.keys(spacers))if(!seen.has(key))delete spacers[key];
 const requested=Array.isArray(raw.balanced)?raw.balanced:[];
 const balanced=[left,center,right,...Object.values(groups).map(g=>g.items)].flatMap(items=>items.filter(k=>widgetKeys.includes(k)&&requested.includes(k)).slice(0,1));
 const order=Array.isArray(raw.rowOrder)?raw.rowOrder.filter((k,i,a)=>typeof k==='string'&&(k==='left'||k==='center'||k==='right'||groups[k])&&a.indexOf(k)===i):['left','center','right'];
 for(const k of ['left','center','right'])if(!order.includes(k))order.push(k);
 let anchor=0;const rowOrder=order.map(k=>groups[k]?k:['left','center','right'][anchor++]);
 for(const k of Object.keys(groups))if(!rowOrder.includes(k))rowOrder.splice(rowOrder.indexOf('center'),0,k);
 rowOrder.splice(rowOrder.indexOf('left'),1);rowOrder.unshift('left');rowOrder.splice(rowOrder.indexOf('right'),1);rowOrder.push('right');
 const rowAlign=Object.fromEntries(rowOrder.map(k=>[k,['start','center','end','between'].includes(raw.rowAlign?.[k]??'')?raw.rowAlign![k]:k==='left'?'start':k==='right'?'end':k==='center'?'center':'between']));
 const rowGap=Object.fromEntries(Object.entries(raw.rowGap??{}).map(([key,value])=>[key,bounded(value,24,5)]));
 const backgrounds=Array.isArray(raw.backgrounds)?[...new Set(raw.backgrounds.filter(k=>widgetKeys.includes(k)))]:[];
 const hoverBackgrounds=Array.isArray(raw.hoverBackgrounds)?[...new Set(raw.hoverBackgrounds.filter(k=>widgetKeys.includes(k)))]:['spotify','helium','memory','cpu'];
 if(!Array.isArray(raw.hoverBackgrounds))for(const key of hoverBackgrounds)if(!backgrounds.includes(key))backgrounds.push(key);
 const rowSurfaces=Object.fromEntries(rowOrder.map(key=>{const surface=raw.rowSurfaces?.[key];return [key,{background:surface?surface.background===true:groups[key]?.background===true,compact:surface?.compact===true,hover:surface?.hover===true}];}));
 return {version:2,rowSurfaces,hoverBackgrounds,backgrounds,rowGap,rowOrder,rowAlign,balanced,left,center,right,groups,spacers};
}
