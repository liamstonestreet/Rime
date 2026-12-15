import {test} from 'node:test';
import assert from 'node:assert/strict';
import {retainTaskIdentity, taskDropOrder} from '../src/lib/taskbar-identity.ts';
import {taskbarMotion} from '../src/lib/taskbar-motion.ts';
import {createStore, reconcile} from 'solid-js/store';

test('Solid reconciliation preserves existing proxies while updating title, focus and pin state',()=>{
  const [items,setItems]=createStore([{renderKey:'a',key:'window-a',window:{id:'a',title:'Old',hasFocus:false}},{renderKey:'b',key:'window-b',window:{id:'b'}}]);
  const first=items[0],second=items[1];
  setItems(reconcile([{renderKey:'b',key:'window-b',window:{id:'b'}},{renderKey:'a',key:'pin:a',pin:{id:'pin-a'},window:{id:'a',title:'New',hasFocus:true}}],{key:'renderKey'}));
  assert.equal(items[0],second);assert.equal(items[1],first);
  assert.equal(first.window.title,'New');assert.equal(first.window.hasFocus,true);assert.equal(first.pin.id,'pin-a');
});

test('window updates, reorder, pin, close, reopen and unpin retain the button identity', () => {
  let sequence=0;
  const allocate=()=>String(++sequence);
  const window={id:'youtube'}, pin={id:'yt-pin'};
  let items=retainTaskIdentity([{key:'youtube',window},{key:'browser',window:{id:'browser'}}],[],allocate);
  const youtube=items[0].renderKey, browser=items[1].renderKey;
  items=retainTaskIdentity([{key:'browser',window:{id:'browser'}},{key:'youtube',window:{id:'youtube'}}],items,allocate);
  assert.deepEqual(items.map(x=>x.renderKey),[browser,youtube]);
  items=retainTaskIdentity([{key:'pin:yt-pin',pin,window},{key:'browser',window:{id:'browser'}}],items,allocate);
  assert.equal(items[0].renderKey,youtube);
  items=retainTaskIdentity([{key:'pin:yt-pin',pin}],items,allocate);
  assert.equal(items[0].renderKey,youtube);
  items=retainTaskIdentity([{key:'pin:yt-pin',pin,window:{id:'new-youtube'}}],items,allocate);
  assert.equal(items[0].renderKey,youtube);
  items=retainTaskIdentity([{key:'new-youtube',window:{id:'new-youtube'}}],items,allocate);
  assert.equal(items[0].renderKey,youtube);
});

test('exact pin matches take priority over shared-window fallback; each key stays unique',()=>{
  const old=[{key:'pin:p',pin:{id:'p'},window:{id:'w'},renderKey:'existing'}];
  let sequence=0;
  const next=retainTaskIdentity([{key:'w',window:{id:'w'}},{key:'pin:p',pin:{id:'p'}}],old,()=>`new-${++sequence}`);
  assert.equal(next[1].renderKey,'existing');
  assert.equal(new Set(next.map(x=>x.renderKey)).size,2);
  assert.deepEqual(taskDropOrder([{key:'a',center:15},{key:'b',center:51},{key:'c',center:87}],'a',100),['b','c','a']);
  assert.deepEqual(taskDropOrder([{key:'b',center:15},{key:'c',center:51},{key:'a',center:87}],'a',0),['a','b','c']);
});

test('layout motion handles interruption, exit cleanup, reduced motion and disposal', async()=>{
  const active=new Set(), ghosts=new Set();let nodes=[];let reduced=false;let change;
  const root={querySelectorAll:()=>nodes,parentElement:{appendChild:node=>ghosts.add(node)}};
  function node(key,x,state='loose:running') {
    const value={dataset:{taskKey:key,taskState:state},style:{},classList:{add(){}},inert:false,
      getBoundingClientRect:()=>({left:value.x,top:10,width:30,height:30}),x,
      removeAttribute(name){if(name==='data-task-key')delete this.dataset.taskKey;},setAttribute(){},
      remove(){ghosts.delete(this);},querySelector(){return this.button;},
      animate(frames,options){const animation={frames,options,onfinish:null,cancel(){active.delete(animation);}};active.add(animation);return animation;},
      cloneNode(){return node(key,value.x,state);}
    };
    value.button={animate:value.animate};return value;
  }
  globalThis.window={matchMedia:()=>({get matches(){return reduced;},addEventListener(type,fn){change=fn;},removeEventListener(){}})};
  globalThis.document={documentElement:{dataset:{motion:'on'}}};
  globalThis.getComputedStyle=()=>({getPropertyValue:name=>name==='--motion-time'?'1':''});
  globalThis.MutationObserver=class{observe(){}disconnect(){}};
  const motion=taskbarMotion(()=>root);
  const a=node('a',10),b=node('b',46);
  motion.update(new Set(['a','b']),()=>{nodes=[a,b];});await Promise.resolve();
  assert.equal(active.size,2);
  motion.update(new Set(['b','a']),()=>{nodes=[b,a];b.x=10;a.x=46;});await Promise.resolve();
  assert.equal(active.size,2,'old animations must be cancelled during an interrupted reorder');
  motion.update(new Set(['a']),()=>{nodes=[a];a.x=10;a.dataset.taskState='pinned:running';});await Promise.resolve();
  assert.equal(ghosts.size,1);
  for(const animation of [...active])animation.onfinish?.();
  assert.equal(active.size,0);assert.equal(ghosts.size,0);
  motion.update(new Set(['a','b']),()=>{nodes=[a,b];});await Promise.resolve();
  reduced=true;change();assert.equal(active.size,0);
  motion.update(new Set(['a']),()=>{nodes=[a];});await Promise.resolve();assert.equal(active.size,0);
  reduced=false;
  motion.update(new Set(['b']),()=>{nodes=[b];});motion.dispose();await Promise.resolve();
  assert.equal(active.size,0);assert.equal(ghosts.size,0,'dispose must remove pending exit ghosts');
});


test('taskbar retains transient provider gaps, updates workspace moves, and immediately drops confirmed closes',async()=>{
 const {TaskWindowLedger}=await import('../src/lib/taskbar-windows.ts');
 const ledger=new TaskWindowLedger(3000),app={id:'a',handle:123,processName:'Example',hasFocus:true};
 const initial=ledger.update(new Map([['1',[app]]]),0);assert.equal(initial.get('1')[0],app);
 const gap=ledger.update(new Map(),100);assert.equal(gap.get('1')[0].id,'a');assert.equal(gap.get('1')[0].hasFocus,false);
 assert.equal(ledger.probes(100).length,1);assert.equal(ledger.probes(100).length,0,'Duplicate refreshes must not repeat a probe immediately');assert.equal(ledger.deadline(),200);assert.equal(ledger.probes(199).length,0);assert.equal(ledger.probes(200).length,1,'A missing window must be rechecked after its close animation starts');
 assert.equal(ledger.update(new Map(),1000).get('1').length,1);
 const returned={...app,id:'re-registered'};const back=ledger.update(new Map([['2',[returned]]]),1100);
 assert.equal(back.has('1'),false);assert.equal(back.get('2')[0].id,'re-registered');assert.equal(ledger.deadline(),Infinity);
 assert.equal(ledger.confirm('a',123,false),false,'A stale close reply must not remove a returned/reused HWND');
 ledger.update(new Map(),1200);assert.equal(ledger.confirm('re-registered',123,false),true);assert.equal(ledger.update(new Map(),1201).size,0);
 ledger.update(new Map([['1',[app]]]),2000);ledger.update(new Map(),2100);assert.equal(ledger.update(new Map(),5100).size,0,'Prolonged hide/tray-close must eventually leave the taskbar');
});

test('close during native animation is removed on the next short probe without shortening minimize protection',async()=>{
 const {TaskWindowLedger}=await import('../src/lib/taskbar-windows.ts');
 const app={id:'closing',handle:91,processName:'Example',hasFocus:false};const ledger=new TaskWindowLedger();
 ledger.update(new Map([['1',[app]]]),0);assert.equal(ledger.probes(0).length,0);assert.equal(ledger.deadline(),Infinity,'Known windows need no polling');
 ledger.update(new Map(),10);assert.equal(ledger.probes(10).length,1);assert.equal(ledger.confirm(app.id,app.handle,true),false,'Still-live close animation keeps its icon');
 assert.equal(ledger.deadline(),110);ledger.update(new Map(),110);assert.equal(ledger.probes(110).length,1);assert.equal(ledger.confirm(app.id,app.handle,false),true);assert.equal(ledger.update(new Map(),110).size,0);assert.equal(ledger.deadline(),Infinity,'Confirmed close cancels further polling');
 ledger.update(new Map([['1',[app]]]),200);ledger.update(new Map(),210);ledger.probes(210);ledger.confirm(app.id,app.handle,true);assert.equal(ledger.update(new Map(),1000).get('1').length,1,'A live minimized window must not disappear early');ledger.update(new Map([['1',[app]]]),1100);assert.equal(ledger.deadline(),Infinity,'Returning window stops polling');
});

test('re-registration after native animation preserves unpinned and pinned icon nodes',()=>{
 let seq=0;const allocate=()=>String(++seq),app={id:'before',handle:123,processName:'Example'};
 let previous=retainTaskIdentity([{key:'before',window:app}],[],allocate);
 const next=retainTaskIdentity([{key:'after',window:{...app,id:'after'}}],previous,allocate);
 assert.equal(next[0].renderKey,previous[0].renderKey);
 const pinned=retainTaskIdentity([{key:'pin:app',pin:{id:'app'},window:app}],[],allocate);
 assert.equal(retainTaskIdentity([{key:'pin:app',pin:{id:'app'},window:{...app,id:'after'}}],pinned,allocate)[0].renderKey,pinned[0].renderKey);
});
