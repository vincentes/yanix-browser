// No installation required. Test the timing and spatial choices independent
// of the renderer or whichever recordings are installed.
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
const js=await readFile(new URL('./BrowserCheck/wwwroot/audio-life.js',import.meta.url))
const {socialGroups,crowdVoices,heartMonitor}=await import('data:text/javascript;base64,'+js.toString('base64'))
let index=0
const student=(x,pose=12,z=0,y=0)=>({info:{id:++index},pose,x,y,z})
const listener={x:0,y:0,z:0}
const a=student(-4),b=student(-5,13),c=student(5),d=student(6)
const groups=people=>socialGroups(people,listener)
assert.equal(groups([]).length,0)
assert.equal(groups([a,c]).length,0)
assert.equal(groups([a,b]).length,1)
assert.equal(groups([a,b,c,d]).length,2)
for(const state of ['finished','fallen','alarmed','chat','response']){
  assert.equal(groups([a,{...b,[state]:true}]).length,0)
}
assert.equal(groups([a,{...b,y:4}]).length,0)
assert.equal(groups([a,b].map(p=>({...p,x:p.x+20}))).length,0)
const walkers=Array.from({length:5},(_,i)=>student(i,1))
assert.equal(groups(walkers).length,1)
assert.equal(groups(walkers.slice(0,4)).length,0)
assert.equal(groups(walkers.map(p=>({...p,pose:4}))).length,0)
const narrator=new Map()
const speak=crowdVoices((slot,name,gain,options)=>{
  assert.equal(name,'Walla')
  if(gain)narrator.set(slot,options.point)
  else narrator.delete(slot)
})
speak([a,b,c,d],listener,1)
const first=narrator.get('crowd0')
speak([a,b,c,d],{...listener,x:4},1)
assert.equal(narrator.get('crowd0').id,first.id)
speak([c,d],listener,1)
assert.equal(narrator.size,1)
speak([],listener,1)
assert.equal(narrator.size,0)
const events=[]
const pulse=heartMonitor((name,args)=>{events.push({name,...args});return true})
for(let i=0;i<100;i++)pulse(i/100,0,60)
assert.equal(events.length,0)
for(let i=100;i<180;i++)pulse(i/100,1,60)
assert.deepEqual(events.map(e=>e.name),['heartbeat-1','heartbeat-2'])
assert.ok(events[0].delay===0&&events[1].delay>.23&&events[1].delay<.32)
assert.ok(events[1].gain>0&&events[1].gain<events[0].gain)
pulse(1.8,0,60)
for(let i=180;i<268;i++)pulse(i/100,1,180)
assert.equal(events.length,8)
assert.ok(events.at(-1).delay<.18)
pulse(15,1,180)
assert.equal(events.length,10,'Several beats stacked on a late frame')
console.log('PASS paired heart sounds, pause, recovery, crowd culling and moving voices')
