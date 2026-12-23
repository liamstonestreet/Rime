import {test} from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import {islandRuns,roundedPath,notchPath} from '../src/lib/bar-surface.ts';
import {edgeTime} from '../src/lib/panel-cover.ts';
import {barLooks,barLook} from '../src/lib/bar-looks.ts';
const layout={groups:{'group:apps':{items:['tasks']}},spacers:{'space:a':{width:20}},rowSurfaces:{shelf:{background:true}}};
const runs=(keys,lane='right',hidden=[])=>{const places=islandRuns(lane,keys,key=>!hidden.includes(key),layout);return Object.values(Object.groupBy(Object.keys(places),key=>places[key].id));};
test('related neighbors share an island, others stand alone',()=>{
 assert.deepEqual(runs(['volume','spotify','helium','memory','cpu','rules','power']),[['volume'],['spotify','helium'],['memory','cpu'],['rules','power']]);
 assert.deepEqual(runs(['notifications','workspaces','direction','search','tray']),[['notifications'],['workspaces','direction'],['search','tray']]);
});
test('hidden widgets do not split an island; spacers do',()=>{
 assert.deepEqual(runs(['memory','rules','cpu'],'right',['rules']),[['memory','cpu']]);
 assert.deepEqual(runs(['memory','space:a','cpu']),[['memory'],['cpu']]);
});
test('groups and rows with a background are one island, with one start and one end',()=>{
 assert.deepEqual(runs(['group:apps','clock']),[['group:apps'],['clock']]);
 const row=islandRuns('shelf',['clock','space:a','cpu','power'],()=>true,layout);
 assert.equal(new Set(Object.values(row).map(p=>p.id)).size,1);
 assert.deepEqual(Object.values(row).map(p=>[p.start,p.end]),[[true,false],[false,false],[false,true]]);
});
test('outlines stay finite at any size and radius',()=>{
 for(const width of [0,1,30,400])for(const radius of [0,21,80])for(const inset of [0,.5,3]){
  assert.doesNotMatch(roundedPath([{x:5,y:6,width,height:42}],radius,inset),/NaN|Infinity/);
  assert.doesNotMatch(notchPath(100,100+Math.max(20,width),44,radius*.55,radius,inset),/NaN|Infinity/);
 }
 assert.equal(roundedPath([{x:0,y:0,width:4,height:4}],10,3),'');
});
test('notches of any width share one path structure, so they can animate',()=>{
 assert.equal(notchPath(100,300,44,10,18,1.5).replace(/[^A-Za-z]/g,''),notchPath(80,320,44,10,18,1.5).replace(/[^A-Za-z]/g,''));
});
test('styles match Control Center, and an unknown one is Frost',()=>{
 const native=fs.readFileSync(new URL('../control-center/AppearanceSettings.cs',import.meta.url),'utf8').match(/BarLooks=\{([^}]*)\}/)[1].replaceAll('"','').split(',');
 assert.deepEqual(Object.keys(barLooks),native);
 for(const name of ['wave','toString',undefined])assert.equal(barLook(name),barLooks.frost);
});
test('widgets step aside when the panel edge reaches them, and only those it reaches',()=>{
 const notch={left:840,right:1080},panel={left:540,right:1380},at=(left,right,open=true)=>edgeTime({left,right},notch,panel,300,open);
 assert.equal(at(400,500),undefined);assert.equal(at(1400,1440),undefined);
 assert.ok(at(560,590)>at(760,800));assert.ok(at(1330,1360)>at(1100,1130)); // farther out, later
 assert.ok(at(560,590,false)<at(760,800,false)); // and back sooner
 assert.ok(Math.abs(at(1100,1130)-at(790,820))<1e-9); // both sides alike
 for(const open of [true,false])for(let x=500;x<1420;x+=7){const t=at(x,x+30,open);assert.ok(t===undefined||t>=0&&t<=300);}
});
