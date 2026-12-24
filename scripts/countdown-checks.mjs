import {test} from 'node:test';
import assert from 'node:assert/strict';
import {clockText,nextTick,readTimers,secondsLeft} from '../src/lib/countdown.ts';
test('times read like the /timer list',()=>{
 assert.deepEqual([0,9,60,599,3600,36125].map(clockText),['0:00','0:09','1:00','9:59','1:00:00','10:02:05']);
 assert.equal(secondsLeft(10000,0),10);assert.equal(secondsLeft(10000,1),10);assert.equal(secondsLeft(10000,9999),1);assert.equal(secondsLeft(10000,12000),0);
});
test('each tick shows the next second, without skipping or repeating',()=>{
 for(const start of [0,1,250,999]){let now=start;const seen=[secondsLeft(5000,now)];while(now<5000){now+=nextTick(5000,now);seen.push(secondsLeft(5000,now));}
  for(let i=1;i<seen.length;i++)assert.ok(seen[i-1]-seen[i]<=1,seen.join());assert.deepEqual([...new Set(seen)],[5,4,3,2,1,0]);assert.ok(seen.length<=7);}
});
test('timers are sorted, and anything malformed is dropped',()=>{
 assert.deepEqual(readTimers([{id:'b',text:'tea',due:2},{id:'a',due:1},{id:3,due:1},null,{id:'c',due:'x'}]).map(t=>[t.id,t.text]),[['a',''],['b','tea']]);assert.deepEqual(readTimers('x'),[]);
});
