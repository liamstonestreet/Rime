/** A running /timer. `due` is the moment it ends, so every bar counts down by itself between updates. */
export interface RunningTimer {id:string;text:string;due:number}
export function readTimers(value:unknown):RunningTimer[] {
 if(!Array.isArray(value))return [];
 return value.filter(t=>t&&typeof t.id==='string'&&Number.isFinite(t.due)).map(t=>({id:t.id,text:typeof t.text==='string'?t.text:'',due:t.due})).sort((a,b)=>a.due-b.due);
}
/** Whole seconds left, rounded up like the /timer list, so it reads 0:01 until it rings. */
export const secondsLeft=(due:number,now:number)=>Math.max(0,Math.ceil((due-now)/1000));
/** How long until the shown second changes. */
export const nextTick=(due:number,now:number)=>{const part=(due-now)%1000;return Math.max(20,(part>0?part:1000+part)+5);};
export function clockText(seconds:number):string {
 const h=Math.floor(seconds/3600),m=Math.floor(seconds/60)%60,two=(v:number)=>v.toString().padStart(2,'0');
 return h?`${h}:${two(m)}:${two(seconds%60)}`:`${m}:${two(seconds%60)}`;
}
