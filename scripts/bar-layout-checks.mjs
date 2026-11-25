import {test} from 'node:test';
import assert from 'node:assert/strict';
import {normalizeLayout,widgetKeys} from '../src/lib/bar-layout.ts';
const flatten=layout=>[...layout.left,...layout.center,...layout.right,...Object.values(layout.groups).flatMap(g=>g.items)];
test('legacy layout preserves widget order, adds movable clock/tasks, and deduplicates across zones',()=>{
 const value=normalizeLayout({left:['search','workspaces','search'],right:['rules','cpu','search']});
 assert.deepEqual(value.left.slice(1,3),['search','workspaces']);assert.deepEqual(value.right.slice(1,3),['rules','cpu']);assert.deepEqual(value.center,['clock']);assert(value.left.includes('tasks'));const items=flatten(value);assert.equal(new Set(items).size,widgetKeys.length);assert.equal(items.length,widgetKeys.length);
});
test('groups/spacers normalize safely, reject nesting/cycles, and round-trip',()=>{
 const value=normalizeLayout({version:2,left:['clock','group:tools','space:gap'],center:['tasks'],right:['direction','space:flex'],groups:{'group:tools':{items:['direction','rules','group:tools','group:other'],align:'center',gap:999,background:true,stretch:true},'group:other':{items:['power']}},spacers:{'space:gap':{width:500},'space:flex':{flexible:true,width:-1}}});
 assert.deepEqual(value.groups['group:tools'].items,['direction','rules']);assert.equal(value.groups['group:tools'].gap,24);assert.equal(value.spacers['space:gap'].width,200);assert.equal(value.spacers['space:flex'].width,0);assert(!value.right.includes('direction'));assert(value.rowOrder.includes('group:other'));assert.deepEqual(normalizeLayout(JSON.parse(JSON.stringify(value))),value);assert.equal(flatten(value).filter(k=>widgetKeys.includes(k)).length,widgetKeys.length);
});
test('malformed entries cannot create arbitrary widgets or unsafe groups',()=>{
 const value=normalizeLayout({left:[null,'unknown','group:broken','space:broken'],groups:{'group:broken':null},spacers:{'space:broken':null}});assert.equal(flatten(value).length,widgetKeys.length);assert.deepEqual(value.groups,{});assert.deepEqual(value.spacers,{});
});

test('balanced widgets persist with one per group and ignore unknown IDs',()=>{
 const value=normalizeLayout({left:['notifications','direction'],center:['clock'],balanced:['notifications','direction','clock','bogus']});
 assert.deepEqual(value.balanced,['notifications','clock']);assert.deepEqual(normalizeLayout(value),value);
});

test('hover background defaults migrate once and explicit empty preferences persist',()=>{
 const first=normalizeLayout({});for(const key of ['spotify','helium','memory','cpu']){assert(first.backgrounds.includes(key));assert(first.hoverBackgrounds.includes(key));}
 const saved=normalizeLayout({...first,backgrounds:[],hoverBackgrounds:[]});assert.deepEqual(saved.backgrounds,[]);assert.deepEqual(saved.hoverBackgrounds,[]);assert.deepEqual(normalizeLayout(saved),saved);
});

test('row surface preferences persist for all anchors and migrate custom backgrounds',()=>{
 const value=normalizeLayout({groups:{'group:test':{items:[],background:true}},rowSurfaces:{left:{background:true,compact:true,hover:true}}});assert.deepEqual(value.rowSurfaces.left,{background:true,compact:true,hover:true});assert.equal(value.rowSurfaces['group:test'].background,true);assert.deepEqual(normalizeLayout(value),value);
});
