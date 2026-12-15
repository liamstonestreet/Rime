import {build} from 'vite';
import solid from 'vite-plugin-solid';
import tailwind from '@tailwindcss/postcss';
import autoprefixer from 'autoprefixer';
import {fileURLToPath} from 'node:url';
import {createRequire} from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import assert from 'node:assert/strict';
const require=createRequire(import.meta.url);
let playwright;
try{playwright=require('playwright');}catch{if(!process.env.RIME_PLAYWRIGHT_MODULE)throw new Error('Install playwright or set RIME_PLAYWRIGHT_MODULE for browser checks.');playwright=require(process.env.RIME_PLAYWRIGHT_MODULE);}
const directory=path.dirname(fileURLToPath(import.meta.url)),root=path.resolve(directory,'../..'),output=path.join(root,'dist/shell-polish-check');
await build({configFile:false,root,base:'./',plugins:[solid()],resolve:{alias:{zebar:path.join(directory,'zebar.ts')}},css:{postcss:{plugins:[tailwind,autoprefixer]}},build:{outDir:output,target:'esnext',rollupOptions:{input:path.join(directory,'index.html')}}});
const browser=await playwright.chromium.launch({headless:true,channel:'msedge'});
async function checkQuickSpacing(page){
 const geometry=await page.locator('.rime-layout-right [data-widget="quickActions"]').evaluate(el=>{
  const next=[...el.parentElement.children].slice([...el.parentElement.children].indexOf(el)+1).find(node=>node.getBoundingClientRect().width>0);
  return {right:el.getBoundingClientRect().right,next:next?.getBoundingClientRect().left,gap:parseFloat(getComputedStyle(el.parentElement).columnGap)};
 });
 assert(geometry.next!==undefined&&Math.abs(geometry.next-geometry.right-geometry.gap)<1,'Quick actions must follow the same configured row gap as other widgets');
}
try{
 for(const [width,scale] of (process.argv.includes('--hover-only')?[[1920,1.25]]:process.argv.includes('--height-only')?[[800,1],[1920,1.25],[2560,2]]:process.argv.includes('--scale-only')?[[800,1],[1280,1.25],[1920,1],[2560,1.5],[3840,2]]:process.argv.includes('--layout-only')?[[1280,1],[1920,1],[2560,1.25],[3840,1.5]]:[[1920,1],[2560,1.25]])){
  const page=await browser.newPage({viewport:{width,height:50},deviceScaleFactor:scale});const errors=[];page.setDefaultTimeout(5000);
  await page.clock.install();
  page.on('pageerror',e=>errors.push(e.message));
  await page.route('**/*',route=>{const url=new URL(route.request().url());if(url.hostname!=='shell.local')return route.fulfill({body:'',contentType:'text/css'});const file=path.join(output,decodeURIComponent(url.pathname));return route.fulfill({body:fs.readFileSync(file),contentType:file.endsWith('.html')?'text/html':file.endsWith('.css')?'text/css':'text/javascript'});});
  await page.addInitScript(()=>{
   window.shellCalls=[];window.bridgeMessages=[];window.centerSockets=[];window.searchMessages=[];window.searchSockets=[];
   window.WebSocket=class {
    static CONNECTING=0;static OPEN=1;static CLOSED=3;readyState=0;
    constructor(url){this.url=url;if(url.includes(':6138'))window.centerSockets.push(this);else window.searchSockets.push(this);queueMicrotask(()=>{this.readyState=1;this.onopen?.({});});}
    emit(value){this.onmessage?.({data:JSON.stringify(value)});}
    send(message){if(!this.url.includes(':6138')){const request=JSON.parse(message);window.searchMessages.push(request);this.emit({ok:true,id:request.id,action:request.action,query:request.action==='complete'?'/calc ':request.query});return;}window.bridgeMessages.push(message);if(message==='subscribe'){
     this.emit({font:{family:'Segoe UI',revision:0,data:null}});
     this.emit({appearance:{transparency:15,wallpaperColors:false,grainOpacity:0,radius:75,frame:14,motion:100,motionStyle:'smooth',edgeStyle:'flat',bars:[{x:0,y:0,width:Math.round(innerWidth*devicePixelRatio),height:Math.ceil(innerHeight*devicePixelRatio)}]}});
     this.emit({workspaceRules:{action:'status',enabled:true}});this.emit({audio:{name:'Headphones',volume:68,isMuted:false}});
    }}
    close(){this.readyState=3;this.onclose?.({});}
   };
  });
  await page.goto('http://shell.local/checks/shell-polish/index.html');await page.locator('.rime-workspace-button').first().waitFor();
  await page.waitForFunction(()=>window.centerSockets.length&&window.bridgeMessages.includes('subscribe'));
  if(process.argv.includes('--spacing-only')){
   await page.evaluate(()=>window.centerSockets[0].emit({quickActions:true,spotify:true,helium:true,layout:{left:['workspaces','search','tray'],right:['quickActions','spotify','helium','memory','cpu','rules','power']}}));
   await page.clock.runFor(500);await checkQuickSpacing(page);
   console.log(`PASS: ${width}px/${scale}: quick actions use configured row spacing, without implicit centering.`);await page.close();continue;
  }
  if(process.argv.includes('--hover-only')){
   await page.mouse.move(1,49);await page.clock.runFor(3000);
   await page.evaluate(()=>{window.centerSockets[0].readyState=0;window.bridgeMessages=[];});
   await page.locator('.rime-clock-button').hover();
   assert.equal(await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('center-hover:')).length),0,'Offline hover must wait for connection');
   await page.evaluate(()=>{const socket=window.centerSockets[0];socket.readyState=1;socket.onopen({});});
   assert(await page.evaluate(()=>window.bridgeMessages.some(m=>m.startsWith('center-hover:'))),'Reconnect must replay hover without moving cursor');
   await page.evaluate(()=>window.bridgeMessages=[]);await page.clock.runFor(2800);
   assert((await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('center-hover:')).length))>=3,'Missed entry must retry during helper startup');
   await page.mouse.move(1,49);await page.evaluate(()=>window.bridgeMessages=[]);await page.clock.runFor(4000);
   await page.evaluate(()=>{const socket=window.centerSockets[0];socket.onopen({});});
   assert.equal(await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('center-hover:')).length),0,'Leaving clock must cancel pending hover and retries');
   assert.deepEqual(errors,[]);console.log('PASS: disconnected clock hover replays on connection, startup retries while stationary, leaving cancels stale requests.');await page.close();continue;
  }
  if(process.argv.includes('--height-only')){
   await page.evaluate(()=>{window.heightCalls=[];window.__TAURI_INTERNALS__={invoke:async(command,args)=>{window.heightCalls.push({command,args});throw Error('Browser must not relaunch or resize native bars');}};});
   for(const guiScale of [75,100,105,125,100]){
    const height=Math.round(50*guiScale/100);await page.setViewportSize({width,height});
    await page.evaluate(({height,guiScale})=>window.centerSockets[0].emit({appearance:{barHeight:96,guiScale,transparency:15,wallpaperColors:false,radius:75,frame:14,motion:100,bars:[{x:0,y:0,width:innerWidth*devicePixelRatio,height:50*devicePixelRatio}]}}),{height,guiScale});await page.clock.runFor(50);
    const geometry=await page.evaluate(()=>({bar:document.querySelector('.rime-frost-bar').getBoundingClientRect().toJSON(),slots:[...document.querySelectorAll('.rime-layout-slot')].map(e=>e.getBoundingClientRect().toJSON()),edge:parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--edge-snap'))}));
    assert(Math.abs(geometry.bar.height-height)<.5);for(const box of geometry.slots)assert(box.top>=-.6&&box.bottom<=height+.6,`Clipping at ${width}/${height}/${guiScale}`);assert(geometry.edge<1,'Stale native bounds must not pull the bottom edge to the original height');
    await page.mouse.move(1,height-1);await page.locator('.rime-clock-button').hover();const anchor=await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('center-hover:')).at(-1)?.slice(13).split(' '));assert(anchor&&Number(anchor[7])===Math.floor(height*scale),'CC hover must report the drawable bottom at the current scale');
   }
   assert.deepEqual(await page.evaluate(()=>window.heightCalls),[],'Native reservation/resize belongs to one backend owner, never WebView relaunch');assert.deepEqual(errors,[]);console.log(`PASS: ${width}px/${scale} DPI: unified GUI/height grow/shrink, fractional-DPI hover edge, no clipping, ignored legacy height, and zero browser relaunch/resize calls.`);await page.close();continue;
  }
  if(process.argv.includes('--scale-only')){
   await page.evaluate(()=>window.centerSockets[0].emit({volume:true,layout:{left:['notifications','workspaces','search'],center:['clock'],right:['tasks','quickActions','volume','spotify','helium','memory','cpu','power']}}));
   for(let gui=75;gui<=125;gui+=5){
    await page.evaluate(gui=>window.centerSockets[0].emit({appearance:{guiScale:gui,transparency:15,wallpaperColors:false,radius:75,frame:14,motion:100}}),gui);await page.clock.runFor(150);
    const geometry=await page.evaluate(()=>{
     const rect=el=>{const r=el.getBoundingClientRect();return {left:r.left,right:r.right,top:r.top,bottom:r.bottom,width:r.width,height:r.height};};
     return {bar:rect(document.querySelector('.rime-frost-bar')),content:rect(document.querySelector('.rime-scaled-content')),regions:[...document.querySelectorAll('.rime-row-region')].map(rect),slots:[...document.querySelectorAll('.rime-layout-slot')].map(rect),target:rect(document.querySelector('.rime-notification-bell')),clock:rect(document.querySelector('.rime-clock-button'))};
    });
    assert(Math.abs(geometry.bar.height-50)<.1&&Math.abs(geometry.content.width-width)<1,JSON.stringify({width,gui,geometry}));
    assert(Math.abs(geometry.target.width-30*gui/100)<1,`Every click target must scale: ${width}/${gui}: ${geometry.target.width}`);
    for(const r of geometry.slots)assert(r.top>=-.7&&r.bottom<=50.7,`Vertical clip at ${width}/${gui}: ${JSON.stringify(r)}`);
    for(let i=1;i<geometry.regions.length;i++)assert(geometry.regions[i-1].right<=geometry.regions[i].left+1,`Regions overlap at ${width}/${gui}`);
    await page.locator('.rime-notification-bell').click();assert(await page.evaluate(()=>window.bridgeMessages.some(m=>m.startsWith('notifications-open:'))),'Scaled bell click must work');
    await page.locator('.rime-clock-button').hover();
    const bounds=await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('center-hover:')).at(-1)?.slice(13).split(' '));const clock=await page.locator('.rime-clock-button').boundingBox();
    assert(bounds&&Math.abs(Number(bounds[4])-Math.round(clock.x*scale))<=1,'Scaled CC hover anchor must use physical screen coordinates');
   }
   if(width===1280)await page.screenshot({path:path.join(output,'gui-scale-125.png')});
   assert.deepEqual(errors,[]);console.log(`PASS: ${width}px/${scale} DPI: all eleven GUI scales, fixed dock, scaled hit targets, no overlap/clipping, bell click and CC hover anchors.`);await page.close();continue;
  }
  // Widget visibility uses notifications:boolean; badge packets use notifications:object.
  // Applying a full saved layout must not get swallowed by the badge handler.
  const beforeLayout=await page.evaluate(()=>JSON.parse(localStorage.getItem('rime-display-widgets')));
  await page.evaluate(()=>window.centerSockets[0].emit({volume:false,notifications:true,direction:true,layout:{left:['direction','workspaces','search'],right:['rules','power']}}));
  assert.equal(await page.locator('.rime-layout-left [data-widget="direction"]').count(),1,'Apply must enable/move direction when Notifications is enabled');
  const adjacent=await page.locator('.rime-layout-left [data-widget="direction"]').evaluate(el=>({margin:getComputedStyle(el).marginLeft,gap:el.nextElementSibling.getBoundingClientRect().left-el.getBoundingClientRect().right}));
  assert.equal(adjacent.margin,'0px','Direction must not act as an implicit spacer');
  assert(Math.abs(adjacent.gap-5)<1,'Direction must have the same gap to neighbors as ordinary widgets');
  assert.equal(await page.locator('[data-widget="volume"]').count(),0,'Apply must still honor disabled widgets');
  await page.evaluate(()=>window.centerSockets[0].emit({notifications:{unread:3,bell:true}}));
  assert.equal(await page.locator('.rime-notification-count').innerText(),'3','Badge packets must remain independent of layout');
  console.log(`PASS: ${width}px/${scale}: saved widget visibility/layout and notification badge messages remain independent.`);
  await page.evaluate(()=>window.centerSockets[0].emit({volume:false,notifications:true,clock:true,tasks:true,layout:{version:2,left:['clock','space:gap','group:tools','space:flex'],center:['tasks'],right:['workspaces','search'],groups:{'group:tools':{name:'Tools',items:['direction','rules'],align:'center',gap:12,background:true,stretch:false}},spacers:{'space:gap':{width:20,flexible:false},'space:flex':{width:0,flexible:true}}}}));
  assert.equal(await page.locator('.rime-layout-left [data-widget="clock"]').count(),1,'Clock must move into an ordinary zone');
  assert.equal(await page.locator('.rime-layout-center [data-widget="tasks"]').count(),1,'Taskbar must move into the center zone');
  const group=page.getByRole('group',{name:'Tools',exact:true});assert.equal(await group.locator('[data-widget]').count(),2);
  await page.evaluate(()=>window.centerSockets[0].emit({volume:false,direction:true,rules:true,notifications:true,layout:{left:['notifications'],center:['clock'],right:['power'],groups:{'group:tools':{name:'Tools',items:['direction','rules'],gap:12}},rowOrder:['left','group:tools','center','right'],rowAlign:{'group:tools':'between'}}}));
  await page.clock.runFor(250);
  const custom=page.getByRole('group',{name:'Tools',exact:true});
  const metrics=await custom.evaluate(el=>{const [a,b]=el.querySelectorAll('[data-widget]');return {gap:b.getBoundingClientRect().left-a.getBoundingClientRect().right,mid:(a.getBoundingClientRect().left+b.getBoundingClientRect().right)/2,center:(el.getBoundingClientRect().left+el.getBoundingClientRect().right)/2};});
  assert(Math.abs(metrics.gap-12)<1);assert(Math.abs(metrics.mid-metrics.center)<1,'Custom row contents must center in their allocated space');
  await page.locator('.rime-row-region-center [data-widget="clock"]').waitFor();
  const clockBounds=await page.locator('[data-widget="clock"]').boundingBox();assert(Math.abs(clockBounds.x+clockBounds.width/2-width/2)<1,'Fixed center must remain at monitor center');
  assert.equal(await page.locator('[data-widget="direction"]').count(),1);
  await page.evaluate(()=>window.centerSockets[0].emit({volume:false,layout:{left:['notifications','workspaces','search'],center:['clock'],right:['power'],groups:{'group:empty':{name:'Empty',items:[]},'group:small':{name:'Small',items:['direction']}},backgrounds:['direction'],rowOrder:['left','group:empty','group:small','center','right']}}));
  await page.clock.runFor(100);
  assert.equal(await page.getByRole('group',{name:'Empty',exact:true}).count(),0,'Empty rows must not reserve bar space');
  if(width>=1920){const fit=await page.locator('.rime-row-region-left .rime-layout-lane').evaluateAll(els=>els.map(el=>({width:el.clientWidth,needed:el.scrollWidth})));assert(fit.every(b=>b.needed<=b.width+1),'Rows must fit natural widget widths when sufficient side space exists');}
  await page.evaluate(()=>document.documentElement.style.setProperty('--round','0.5'));
  const bg=await page.locator('[data-widget="direction"]').evaluate(el=>({radius:getComputedStyle(el).borderRadius,background:getComputedStyle(el).backgroundColor}));assert.equal(bg.radius,'9px');assert.notEqual(bg.background,'rgba(0, 0, 0, 0)');
  for(const selector of ['.rime-task-icons.has-apps','.rime-search-button','.rime-player.is-playing']){const elements=page.locator(selector);if(await elements.count())assert.equal(await elements.first().evaluate(el=>getComputedStyle(el).backgroundColor),'rgba(0, 0, 0, 0)','Intrinsic background must be transparent: '+selector);}
  await page.evaluate(()=>window.centerSockets[0].emit({volume:false,layout:{left:['direction'],center:['clock'],right:['power'],backgrounds:['direction'],hoverBackgrounds:['direction']}}));await page.clock.runFor(100);
  await page.mouse.move(0,49);const hoverSlot=page.locator('[data-widget="direction"]');assert.equal(await hoverSlot.evaluate(el=>getComputedStyle(el).backgroundColor),'rgba(0, 0, 0, 0)');await hoverSlot.hover();assert.notEqual(await hoverSlot.evaluate(el=>getComputedStyle(el).backgroundColor),'rgba(0, 0, 0, 0)');assert.equal(await hoverSlot.locator('.rime-direction').evaluate(el=>getComputedStyle(el).backgroundColor),'rgba(0, 0, 0, 0)','Only one surface should paint on hover');
  await page.evaluate(()=>window.centerSockets[0].emit({volume:false,workspaces:false,search:false,rules:false,tasks:false,quickActions:false,spotify:false,helium:false,tray:false,memory:false,cpu:false,vpn:false,layout:{left:['notifications'],center:['clock'],right:['power'],groups:{'group:test':{name:'Surface test',items:['direction']}},rowOrder:['left','group:test','center','right'],rowSurfaces:{'group:test':{background:true,compact:true,hover:true}}}}));await page.clock.runFor(100);
  const rowSurface=page.locator('[data-row="group:test"]');await page.mouse.move(0,49);const content=rowSurface.locator('.rime-row-content');assert.equal(await content.evaluate(el=>getComputedStyle(el).backgroundColor),'rgba(0, 0, 0, 0)');
  const sizes=await rowSurface.evaluate(el=>({row:el.getBoundingClientRect().width,content:el.firstElementChild.getBoundingClientRect().width}));assert(sizes.content<sizes.row,'Compact surface must hug widgets in a stretched group');
  const rowBox=await rowSurface.boundingBox();await page.mouse.move(rowBox.x+1,rowBox.y+2);assert.notEqual(await content.evaluate(el=>getComputedStyle(el).backgroundColor),'rgba(0, 0, 0, 0)','Hovering group area must reveal its compact surface');
  await page.evaluate(()=>window.centerSockets[0].emit({volume:false,layout:{left:['quickActions','tasks'],center:['clock'],right:['power'],backgrounds:['quickActions','tasks'],hoverBackgrounds:[]}}));await page.clock.runFor(1500);await page.evaluate(()=>document.getAnimations().forEach(a=>{try{a.finish();}catch{}}));
  for(const [key,selector] of [['quickActions','.rime-quick-action'],['tasks','.rime-task-icon']]){
   const surface=page.locator('[data-widget="'+key+'"]');const inset=await surface.evaluate((el,selector)=>{const outer=el.getBoundingClientRect(),icons=[...el.querySelectorAll(selector)].map(e=>e.getBoundingClientRect());return {top:icons[0].top-outer.top,bottom:outer.bottom-icons[0].bottom,left:icons[0].left-outer.left,right:outer.right-icons.at(-1).right};},selector);
   for(const edge of Object.values(inset))assert(Math.abs(edge-4)<1,'Compound group inset must be 4px: '+key+' '+JSON.stringify(inset));
  }
  await page.evaluate(()=>{window.centerSockets[0].emit({gameWindows:[{id:'00000000-0000-0000-0000-000000000006',handle:606,title:'Geometry Dash',processName:'GeometryDash',hasFocus:false,nativeGame:true,workspace:'6'}]});window.fixtureWorkspace('6');});await page.clock.runFor(100);
  const gameTask=page.getByRole('button',{name:'Restore / focus Geometry Dash',exact:true});await gameTask.waitFor();await gameTask.click();assert(await page.evaluate(()=>window.bridgeMessages.some(m=>m.startsWith('task-toggle:00000000-0000-0000-0000-000000000006:606:0'))),'Ignored game must use native-capable task action');
  await page.evaluate(()=>window.fixtureWorkspace('1'));await page.clock.runFor(100);assert.equal(await gameTask.count(),0,'Ignored games belong to workspace 6 taskbar only');
  await page.evaluate(()=>{window.fixtureManagedGame('8');window.fixtureWorkspace('6');});await page.clock.runFor(100);assert.equal(await gameTask.count(),0,'Managed games moved elsewhere must not remain in the native workspace 6 fallback');
  await page.evaluate(()=>window.fixtureWorkspace('8'));await page.clock.runFor(100);assert.equal(await gameTask.count(),1,'Managed floating games must follow their real workspace');
  await gameTask.click();assert(await page.evaluate(()=>window.bridgeMessages.some(m=>m.startsWith('task-toggle:00000000-0000-0000-0000-000000000007:606:'))),'Managed game activation must use its GlazeWM identity, not the native fallback');
  await page.evaluate(()=>{window.fixtureManagedGame('');window.fixtureWorkspace('1');});await page.clock.runFor(100);

  await page.evaluate(()=>{window.fixtureWorkspace('2');window.centerSockets[0].emit({volume:false,tasks:true,layout:{left:[],center:['clock'],right:['power'],groups:{'group:task':{name:'Task group',items:['tasks']}},rowOrder:['left','group:task','center','right'],rowSurfaces:{'group:task':{background:true,compact:true,hover:false}},backgrounds:[],hoverBackgrounds:[]}});});await page.clock.runFor(250);await page.getByRole('img',{name:'No apps in this workspace',exact:true}).waitFor();
  await page.evaluate(()=>window.fixtureWorkspace('1'));await page.clock.runFor(250);await page.evaluate(()=>document.getAnimations().forEach(a=>{try{a.finish();}catch{}}));assert.equal(await page.getByRole('img',{name:'No apps in this workspace',exact:true}).count(),0);
  const centered=await page.locator('[data-row="group:task"] .rime-row-content').evaluate(el=>{const box=el.getBoundingClientRect(),icon=el.querySelector('.rime-task-icon').getBoundingClientRect();return {left:icon.left-box.left,right:box.right-icon.right,top:icon.top-box.top,bottom:box.bottom-icon.bottom};});for(const edge of Object.values(centered))assert(Math.abs(edge-4)<1,'Single Discord icon must have symmetric 4px margins: '+JSON.stringify(centered));
  await page.locator('.rime-clock-button').hover();await page.waitForFunction(()=>window.bridgeMessages.some(m=>m.startsWith('center-hover:')&&m.slice(13).split(' ').length===8));
  const hoverBounds=await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('center-hover:')).at(-1).slice(13).split(' '));const clockRect=await page.locator('.rime-clock-button').boundingBox();assert.equal(Number(hoverBounds[4]),Math.round(clockRect.x*scale));assert.equal(Number(hoverBounds[6]),Math.round((clockRect.x+clockRect.width)*scale),'Clock hover must send current physical bounds');
  if(process.argv.includes('--layout-only')){await page.close();continue;}
  await page.evaluate(value=>window.centerSockets[0].emit(value),beforeLayout??{volume:true});
  assert(await page.evaluate(()=>Math.abs(parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--edge-snap'))-(innerHeight-Math.floor(innerHeight*devicePixelRatio)/devicePixelRatio))<.001),'Bar edge must use the physical bar bounds at this scale');
  if(process.argv.includes('--zoom-taskbar')){await page.evaluate(()=>window.centerSockets[0].emit({appearance:{guiScale:125,transparency:15,wallpaperColors:false,radius:75,frame:14,motion:100}}));await page.clock.runFor(100);}
  const appGroup=page.locator('.rime-task-icons.has-apps');await appGroup.waitFor();assert.equal(await appGroup.evaluate(el=>getComputedStyle(el).backgroundColor),'rgba(0, 0, 0, 0)','Taskbar must not paint an intrinsic group background');
  await appGroup.locator('button').first().click({button:'right'});
  let taskMenu=await page.evaluate(()=>JSON.parse(window.bridgeMessages.filter(m=>m.startsWith('task-context:')).at(-1).slice(13)));
  assert.equal(taskMenu.workspace,'1');assert.equal(taskMenu.id,'sample-app');assert.equal(taskMenu.handle,100);
  await page.evaluate(()=>window.centerSockets[0].emit({workspacePins:[{id:'closed-test',workspace:'1',name:'Closed test',processPattern:'^ClosedTest$'}]}));
  await page.getByRole('button',{name:'Launch Closed test',exact:true}).click({button:'right'});
  taskMenu=await page.evaluate(()=>JSON.parse(window.bridgeMessages.filter(m=>m.startsWith('task-context:')).at(-1).slice(13)));
  assert.equal(taskMenu.pinId,'closed-test');assert.equal(taskMenu.workspace,'1');assert.equal(taskMenu.handle,0);
  const runningTask=appGroup.locator('[data-order-key="app:discord:0"]'),closedTask=appGroup.locator('[data-order-key="pin:closed-test"]');
  await page.clock.runFor(350);await page.evaluate(()=>document.getAnimations().forEach(a=>{try{a.finish();}catch{}}));
  await appGroup.scrollIntoViewIfNeeded();
  const runningBox=await runningTask.boundingBox(),closedBox=await closedTask.boundingBox();

  const focusBefore=await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('task-toggle:')).length);
  await page.mouse.move(runningBox.x+runningBox.width/2,runningBox.y+runningBox.height/2);await page.mouse.down();await page.mouse.move(closedBox.x+2,closedBox.y+closedBox.height/2,{steps:8});await page.mouse.up();
  assert.equal(await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('task-toggle:')).length),focusBefore,'Dragging must not focus the app');  const savedOrder=await page.evaluate(()=>JSON.parse(window.bridgeMessages.filter(m=>m.startsWith('task-order:')).at(-1).slice(11)));
  assert.equal(savedOrder.workspace,'1');assert.deepEqual(savedOrder.keys,['app:discord:0','pin:closed-test']);
  await page.evaluate(order=>window.centerSockets[0].emit({taskOrders:{'1':order}}),savedOrder.keys);
  assert.equal(await appGroup.locator('.rime-task-slot').first().getAttribute('data-order-key'),'app:discord:0');
  const orderCount=await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('task-order:')).length);
  const from=await runningTask.boundingBox(),to=await closedTask.boundingBox();await page.mouse.move(from.x+from.width/2,from.y+from.height/2);await page.mouse.down();await page.mouse.move(to.x+to.width-2,to.y+to.height/2,{steps:8});await page.keyboard.press('Escape');await page.mouse.up();
  assert.equal(await appGroup.locator('.rime-task-slot').first().getAttribute('data-order-key'),'app:discord:0','Escape must restore the saved order');assert.equal(await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('task-order:')).length),orderCount,'Cancelled drag must not save');
  // The bar taking focus between pointer-down and click must not lose minimize intent.
  await page.evaluate(()=>window.fixtureTaskFocus(true));
  const pressed=await runningTask.boundingBox();await page.mouse.move(pressed.x+pressed.width/2,pressed.y+pressed.height/2);await page.mouse.down();
  await page.evaluate(()=>window.fixtureTaskFocus(false));await page.mouse.up();
  assert(await page.evaluate(()=>window.bridgeMessages.at(-1)==='task-toggle:sample-app:100:1'),'Pointer-down must preserve the pre-click focused state');
  await runningTask.click();assert.equal(await page.evaluate(()=>window.bridgeMessages.filter(m=>m.startsWith('task-toggle:')).length),focusBefore+2,'Normal click must toggle the app');  await page.getByRole('button',{name:'Launch Closed test',exact:true}).click();assert(await page.evaluate(()=>window.bridgeMessages.includes('pin-launch:closed-test')));
  await page.evaluate(()=>{window.fixtureTaskVisibility(true);window.taskNode=document.querySelector('[data-order-key="app:discord:0"]');});await page.clock.runFor(50);
  await page.evaluate(()=>window.fixtureTaskVisibility(false));await page.clock.runFor(400);
  assert.equal(await runningTask.count(),1,'Unpinned icon must remain through a temporary provider hide');
  assert.equal(await runningTask.getAttribute('data-task-state'),'loose:running');
  await page.evaluate(()=>window.fixtureTaskVisibility(true,'re-registered'));await page.clock.runFor(50);
  assert(await page.evaluate(()=>window.taskNode===document.querySelector('[data-order-key="app:discord:0"]')),'Re-registration must preserve the icon DOM node');
  await page.evaluate(()=>window.centerSockets[0].emit({workspacePins:[{id:'retained',workspace:'1',name:'Discord pin',processPattern:'^Discord$'}]}));await page.clock.runFor(50);
  await page.evaluate(()=>window.fixtureTaskVisibility(false));await page.clock.runFor(400);
  const retained=page.locator('[data-order-key="pin:retained"]');assert.equal(await retained.getAttribute('data-task-state'),'pinned:running');
  assert.equal(await retained.locator('button.is-closed').count(),0,'Pinned icon must not show the closed/dimmed state while its window animates');
  await page.evaluate(()=>window.centerSockets[0].emit({taskPresence:[{id:'re-registered',handle:100,alive:false}]}));await page.clock.runFor(50);
  assert.equal(await retained.getAttribute('data-task-state'),'pinned:closed','Confirmed native close must update the pin without waiting for the grace deadline');
  await page.evaluate(()=>{window.centerSockets[0].emit({workspacePins:[]});window.fixtureTaskVisibility(true);});await page.clock.runFor(50);
  if(process.argv.includes('--taskbar-only')){console.log(`PASS: ${width}px/${scale}: taskbar native-toggle routing, pre-click focus capture, ignored games, drag/cancel, order persistence and closed-pin launch.`);await page.close();continue;}
  await page.evaluate(()=>window.centerSockets[0].emit({workspacePins:[]}));
  const actions=page.getByRole('group',{name:'Quick actions'});await actions.waitFor();assert.equal(await actions.getByRole('button').count(),3);
  assert.equal(await page.locator('.rime-layout-right .rime-layout-slot').first().getAttribute('data-widget'),'quickActions','Quick actions must migrate into the space before right widgets');
  await page.getByRole('button',{name:"Open today's reflection",exact:true}).click();assert(await page.evaluate(()=>window.bridgeMessages.includes('quick-action:reflection')));
  await page.getByRole('button',{name:'Open GitHub',exact:true}).click();assert(await page.evaluate(()=>window.bridgeMessages.includes('quick-action:github')));
  const discord=page.getByRole('button',{name:'Mute Discord microphone',exact:true});await discord.hover();assert(await page.evaluate(()=>window.bridgeMessages.includes('quick-discord-status')));
  await discord.click();assert(await page.evaluate(()=>window.bridgeMessages.includes('quick-discord-mute')));
  assert(!(await page.evaluate(()=>window.bridgeMessages)).some(m=>m.startsWith('quick-discord-menu:')),'Discord must be a direct toggle, without hover menus');
  await page.evaluate(()=>{window.centerSockets[0].emit({discordVoice:{available:true,muted:true,deafened:false}});window.centerSockets[0].emit({quickAction:{action:'discord',ok:true}});});
  await page.getByRole('button',{name:'Unmute Discord microphone',exact:true}).waitFor();assert.equal(await page.locator('.rime-discord-action').getAttribute('aria-pressed'),'true');assert(await page.locator('.rime-discord-action').evaluate(el=>el.classList.contains('is-muted')));
  await page.clock.runFor(250);assert.equal(await page.locator('.discord-mute-slash').evaluate(el=>{getComputedStyle(el).strokeDashoffset;el.getAnimations().forEach(a=>a.finish());return parseFloat(getComputedStyle(el).strokeDashoffset);}),0,'Mute slash should finish drawing');
  const rules=page.getByRole('button',{name:'Automatic workspace assignments',exact:true});assert.equal(await rules.evaluate(el=>getComputedStyle(el).backgroundColor),'rgba(0, 0, 0, 0)','Wayfinder icon should not have a filled highlight');assert.equal(await rules.locator('svg rect').count(),0,'App rules should use the new folded-map icon');
  const playerWidths=()=>page.locator('.rime-player').evaluateAll(elements=>elements.map(el=>el.getBoundingClientRect().width));
  const activeWidths=await playerWidths();assert.equal(activeWidths.length,2);await page.evaluate(()=>window.fixtureMedia(false));await page.waitForFunction(()=>document.querySelectorAll('.rime-player.has-session').length===0);await page.clock.runFor(500);assert.deepEqual(await playerWidths(),activeWidths,'Spotify and Helium must keep their normal width with no session');assert.equal(await page.getByText('Nothing playing',{exact:true}).count(),2);await page.evaluate(()=>window.fixtureMedia(true));await page.waitForFunction(()=>document.querySelectorAll('.rime-player.has-session').length===2);
  assert.equal(await page.locator('.rime-volume span').textContent(),'68');
  const clock=page.getByRole('button',{name:'Control center',exact:true});await clock.click();
  await page.waitForFunction(()=>window.bridgeMessages.some(m=>m.startsWith('center-pin:')));
  assert(!/\d{2}\/\d{2}\/\d{2}/.test(await clock.textContent()),'Clock should use compact date');
  await page.evaluate(()=>window.centerSockets[0].emit({audio:{name:'Headphones',volume:42,isMuted:true}}));
  await page.getByRole('button',{name:'Unmute',exact:true}).waitFor();assert.equal(await page.locator('.rime-volume span').textContent(),'42');
  await page.getByRole('button',{name:'Unmute',exact:true}).click();assert(await page.evaluate(()=>window.bridgeMessages.includes('audio-mute:0')));
  // Appearance changes must leave the separate font stylesheet intact.
  // Explicit surfaces belong to layout slots, not intrinsic search/task fills.
  const surfaceSlots=page.locator('[data-widget="search"],[data-widget="tasks"]');
  const surfaceClasses=await surfaceSlots.evaluateAll(els=>els.map(el=>el.className));
  await surfaceSlots.evaluateAll(els=>els.forEach(el=>{el.classList.add('has-clear-background');el.classList.remove('background-on-hover');}));
  const surfaceColors=()=>surfaceSlots.evaluateAll(els=>els.map(el=>getComputedStyle(el).backgroundColor));
  await page.mouse.move(0,0);
  const originalSurfaces=await surfaceColors();
  await page.evaluate(()=>window.centerSockets[0].emit({appearance:{transparency:15,surfaceContrast:30,wallpaperColors:false,radius:75,frame:14,motion:100,edgeStyle:'flat'}}));
  await page.clock.runFor(500);
  assert.equal(await page.evaluate(()=>getComputedStyle(document.documentElement).getPropertyValue('--surface-idle').trim()),'8.8%');
  const liftedSurfaces=await surfaceColors();
  assert.equal(liftedSurfaces.length,2);liftedSurfaces.forEach((color,i)=>assert.notEqual(color,originalSurfaces[i],'Contrast must change search and app-group fills'));
  const hoverWidgets=page.locator('.rime-clock-button,.rime-search-button,.rime-direction,.rime-tray,.rime-power,.rime-volume,.rime-vpn,.workspace-rules-button,.rime-status,.rime-task-icon,.rime-player,.rime-quick-action');
  const hoverCheckStyle=await page.addStyleTag({content:'.rime-frost-bar * {transition:none !important}'});
  assert.equal(await page.locator('.rime-status').count(),2,'Exercise both CPU and memory');
  let sharedHover;
  for(let i=0;i<await hoverWidgets.count();i++){
   const widget=hoverWidgets.nth(i);await widget.hover({force:true});
   const color=await widget.evaluate(el=>{const slot=el.closest('.has-clear-background');if(slot&&!slot.classList.contains('background-on-hover'))return null;return getComputedStyle(slot??el).backgroundColor;});
   // Transparent inner controls are intentional when the row/slot owns the fill.
   if(color&&color!=='rgba(0, 0, 0, 0)'){sharedHover??=color;assert.equal(color,sharedHover,'Hover surfaces must share the contrast-aware fill: '+await widget.getAttribute('class'));}
  }
  await page.mouse.move(0,0);await page.clock.runFor(500);
  await page.evaluate(()=>window.centerSockets[0].emit({appearance:{transparency:30,wallpaperColors:false,radius:75,frame:14,motion:100,edgeStyle:'flat'}}));
  await page.clock.runFor(500);assert.deepEqual(await surfaceColors(),originalSurfaces,'Missing/zero contrast restores original fills');
  await surfaceSlots.evaluateAll((els,classes)=>els.forEach((el,i)=>el.className=classes[i]),surfaceClasses);
  await hoverCheckStyle.evaluate(el=>el.remove());
  assert.equal(await page.evaluate(()=>getComputedStyle(document.documentElement).getPropertyValue('--rice-font').trim()),'"Segoe\\ UI", sans-serif');
  const search=page.getByRole('textbox',{name:'Search apps',exact:true});await search.fill('/cal');await page.clock.runFor(30);await search.press('Tab');await page.waitForFunction(()=>document.querySelector('input[aria-label="Search apps"]').value==='/calc ');
  await page.evaluate(()=>window.searchSockets.at(-1).emit({ok:true,id:0,action:'complete',query:'/stale '}));assert.equal(await search.inputValue(),'/calc ','Old responses must not overwrite the current query');
  await page.evaluate(()=>window.searchSockets.at(-1).emit({completion:true,source:'0_0',query:'/files '}));await page.waitForFunction(()=>document.querySelector('input[aria-label="Search apps"]').value==='/files ');
  await page.evaluate(()=>window.searchSockets.at(-1).emit({completion:true,source:'another-monitor',query:'/wrong '}));assert.equal(await search.inputValue(),'/files ','Completion should affect its originating monitor only');
  await search.fill('sqrt(144)');await search.press('Control+Enter');assert.equal(await page.evaluate(()=>window.searchMessages.at(-1).action),'web');
  await search.press('Escape');
  for(const widget of await page.locator('.rime-status').all()){
    await widget.hover();await page.clock.runFor(350);const box=await widget.locator('.rime-status-value').boundingBox();const label=await widget.locator('.rime-status-label').boundingBox();assert(Math.abs(box.x+box.width/2-label.x-label.width/2)<.5,'Metric hover text must be centered over the meter');
  }
  // Advance virtual time to verify the ten-second heartbeat without waiting in real time.
  const heartbeatsBefore=await page.evaluate(()=>window.bridgeMessages.filter(m=>m==='ping').length);
  await page.clock.runFor(21000);
  const heartbeats=(await page.evaluate(()=>window.bridgeMessages.filter(m=>m==='ping').length))-heartbeatsBefore;
  assert(heartbeats>=2&&heartbeats<=3,`Heartbeat should be ten seconds, not one second (received ${heartbeats})`);
  // Reconnection must subscribe again, with no old per-monitor status polling.
  await page.evaluate(()=>window.centerSockets[0].close());await page.clock.runFor(1100);await page.waitForFunction(()=>window.centerSockets.length===2&&window.bridgeMessages.filter(m=>m==='subscribe').length===2);
  assert(!(await page.evaluate(()=>window.bridgeMessages)).some(m=>['widgets','focus-status','audio-status','vpn-status','appearance'].includes(m)));
  await page.evaluate(()=>window.centerSockets.at(-1).emit({focus:{active:true,themeActive:false,session:true,phase:'work',paused:false,waiting:false,remainingSeconds:1499,goal:'Finish three problems',completedSessions:0,notice:'',endsUtc:'',settings:{disabledWorkspaces:[],fallbackWorkspace:'1',edge:'#315C45',background:'#151816',accent:'#81A990'}}}));
  await page.waitForFunction(()=>document.querySelector('.rime-focus-countdown')?.textContent==='Focus 24:59');
  assert.equal(await page.locator('.rime-focus-countdown').getAttribute('title'),'Finish three problems');
  assert.equal(await page.evaluate(()=>document.documentElement.classList.contains('locked-in')),false,'Gentle focus must keep the current palette');
  await clock.click();assert((await page.evaluate(()=>window.bridgeMessages)).some(m=>m.startsWith('focus-open:')),'Active countdown must open the Focus tab');
  await page.evaluate(()=>{const socket=window.centerSockets.at(-1),focus={active:false,themeActive:false,session:true,phase:'break',paused:false,waiting:true,remainingSeconds:600,goal:'Finish three problems',settings:{disabledWorkspaces:[],fallbackWorkspace:'1',edge:'#315C45',background:'#151816',accent:'#81A990'}};socket.emit({focus});});
  await page.waitForFunction(()=>document.querySelector('.rime-focus-countdown')?.textContent==='Break ready');
  assert.deepEqual(errors,[]);
  await page.mouse.move(0,49);
  const borders=await page.locator('.rime-volume').evaluate(el=>({border:getComputedStyle(el).borderColor,background:getComputedStyle(el).backgroundColor}));
  assert.equal(borders.border,'rgba(0, 0, 0, 0)','Idle volume should not retain a capsule outline');
  await page.screenshot({path:path.join(directory,`bar-${width}-${scale}.png`)});
  // Every monitor uses absolute time rather than starting a fresh animation on arrival.
  await page.clock.pauseAt(new Date(await page.evaluate(()=>Date.now()+1000)));
  await page.evaluate(()=>{
   const startsAt=Date.now()+180;window.themeFixture={revision:'theme-one',startsAt,duration:450,from:{'--edge':'#000000'},to:{'--edge':'#ffffff'}};
   window.centerSockets.at(-1).emit({appearance:{transparency:30,wallpaperColors:true,palette:window.themeFixture.to,transition:window.themeFixture}});
  });
  const edge=()=>page.evaluate(()=>parseInt(getComputedStyle(document.documentElement).getPropertyValue('--edge').trim().slice(1,3),16));
  assert.equal(await edge(),0,'Theme must wait for the common start');
  await page.clock.runFor(405);assert(Math.abs(await edge()-128)<15,'Midpoint must use the common cosine ease: '+JSON.stringify(await page.evaluate(()=>({edge:getComputedStyle(document.documentElement).getPropertyValue('--edge'),elapsed:Date.now()-window.themeFixture.startsAt}))));
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{transparency:30,wallpaperColors:true,palette:window.themeFixture.to,transition:window.themeFixture}}));
  await page.clock.runFor(300);assert.equal(await edge(),255,'Duplicate updates must not restart the transition');
  assert.equal(await page.evaluate(()=>document.documentElement.classList.contains('theme-transition')),false,'Palette animation must stop at completion');
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{transparency:30,wallpaperColors:true,palette:{'--edge':'#000000'},transition:{revision:'stale',startsAt:window.themeFixture.startsAt-100,duration:450,from:null,to:{'--edge':'#000000'}}}}));
  assert.equal(await edge(),255,'Out-of-order snapshots must never restore an old palette');
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{transparency:30,wallpaperColors:true,palette:{'--edge':'#000000'},transition:{revision:'late',startsAt:Date.now()-225,duration:450,from:{'--edge':'#ffffff'},to:{'--edge':'#000000'}}}}));
  assert(Math.abs(await edge()-128)<3,'Late receivers must join at the existing midpoint');
  await page.clock.runFor(300);assert.equal(await edge(),0);
  // The user's current arrangement has a deliberate gap after CC; preserve the player widths.
  // Late initial snapshots and old socket callbacks must never restore the default blue palette.
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{revision:1000,transparency:30,wallpaperColors:true,palette:{'--edge':'#10ad44'},transition:null}}));assert.equal(await edge(),16);
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{revision:999,transparency:30,wallpaperColors:false,palette:null,transition:null}}));assert.equal(await edge(),16,'Late startup snapshot must not clear the newer palette');
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{revision:1001,transparency:30,wallpaperColors:true,palette:null,transition:null}}));assert.equal(await edge(),16,'Temporary missing palette while matching is enabled must retain the last good colors');
  await page.evaluate(()=>{window.oldThemeMeta={revision:'same-descriptor',startsAt:Date.now(),duration:0,from:null,to:{'--edge':'#0000ff'}};window.centerSockets.at(-1).emit({appearance:{revision:1002,transparency:30,wallpaperColors:true,palette:{'--edge':'#10ad44'},transition:window.oldThemeMeta}});});assert.equal(await edge(),16,'Snapshot palette must win over stale transition metadata');
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{revision:1003,transparency:30,wallpaperColors:false,palette:null,transition:window.oldThemeMeta}}));assert.notEqual(await edge(),16,'Explicitly disabling matching must still restore the normal theme');
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{revision:1004,transparency:30,wallpaperColors:true,palette:{'--edge':'#d07030'},transition:window.oldThemeMeta}}));assert.equal(await edge(),208);
  await page.evaluate(()=>window.centerSockets.at(-1).emit({appearance:{revision:1005,transparency:30,wallpaperColors:true,palette:{'--edge':'#10ad44'},transition:window.oldThemeMeta}}));assert.equal(await edge(),16,'Palette correction must apply even when transition ID is unchanged');
  await page.evaluate(()=>window.centerSockets[0].emit({appearance:{revision:99999,transparency:30,wallpaperColors:false,palette:null}}));assert.equal(await edge(),16,'Disconnected socket must not repaint the current bar');
  await page.evaluate(()=>{
   window.centerSockets.at(-1).emit({volume:false,spotify:true,helium:true,tray:true,rules:true,search:true,workspaces:true,direction:false,memory:true,cpu:true,vpn:false,power:true,layout:{left:['workspaces','search','tray'],right:['volume','spotify','helium','memory','cpu','vpn','direction','rules','power']}});
   document.querySelector('.rime-layout-right').scrollLeft=0;
  });
  await page.clock.runFor(500);
  const quickBox=await actions.boundingBox(),clockBox=await clock.boundingBox(),powerBox=await page.getByRole('button',{name:'Open power menu',exact:true}).boundingBox(),playerBox=await page.locator('.rime-player').first().boundingBox();
  assert(quickBox.x>=clockBox.x+clockBox.width&&quickBox.x+quickBox.width<=playerBox.x,'Quick actions must use the gap between CC and media widgets');
  await checkQuickSpacing(page);
  assert(powerBox.x+powerBox.width<=width,'The added actions must not push Power off-screen in the current layout');
  await page.screenshot({path:path.join(directory,`bar-actions-${width}-${scale}.png`)});
  console.log(`PASS: ${width}px at ${scale*100}%: initial push, live audio/mute, clock pin, separate font, reconnect, idle/full media widths, wayfinder icon, gentle Focus countdown/goal/ready state and routing, no repeated status requests or runtime errors.`);
  await page.close();
 }
}finally{await browser.close();}





