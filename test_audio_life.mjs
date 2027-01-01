// No installation required. Test the timing and spatial choices independent
// of the renderer or whichever recordings are installed.
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
const js=await readFile(new URL('./BrowserCheck/wwwroot/audio-life.js',import.meta.url))
const {socialGroups,crowdVoices,heartMonitor,nearbyLesson,classroomSounds}=
  await import('data:text/javascript;base64,'+js.toString('base64'))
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
const lunch=[a,b].map(p=>({...p,role:'Eat',pose:4}))
assert.equal(socialGroups(lunch,listener,12.99).length,0)
assert.equal(socialGroups(lunch,listener,13)[0].y,1.13)
assert.equal(socialGroups(lunch,listener,13.5).length,0)
const levels=[]
const chatter=crowdVoices((slot,name,gain)=>levels.push(gain))
for(const hour of [7.5,8.5,13,13.5,16,17.5])chatter([a,b],listener,1,hour)
assert.ok(levels[1]<levels[0]&&levels[2]>levels[0]&&levels[3]===levels[1])
assert.ok(levels[4]===levels[0]&&levels[5]<levels[4])
chatter([a,b],listener,1,7.5,0)
assert.equal(levels.at(-1),levels[0]/2)
const inClass=(x,number=21,teacher=false)=>{
  const p=student(x,4)
  const job=teacher?[13,'Podium','Teach']:[13,'Seat','Sit']
  return {...p,phase:1,info:{id:p.info.id,class:number,plan:[[],job]}}
}
const teacher=inClass(4,21,true)
const room=[teacher,inClass(2),inClass(3),inClass(4)]
for(const time of [8.49,13,13.49,15.5])assert.equal(nearbyLesson(room,listener,time),null)
for(const time of [8.5,12.99,13.5,15.49])assert.equal(nearbyLesson(room,listener,time).teacher,teacher)
assert.equal(nearbyLesson(room.slice(1),listener,10),null)
assert.equal(nearbyLesson([teacher,inClass(1),inClass(2),inClass(3,22)],listener,10),null)
assert.equal(nearbyLesson(room,{...listener,y:4},10),null)
assert.equal(nearbyLesson(room,{...listener,x:18},10),null)
for(const state of ['finished','fallen','alarmed','chat','response']){
  assert.equal(nearbyLesson([{...teacher,[state]:true},...room.slice(1)],listener,10),null)
}
const roomNoise=[],paper=[]
const lesson=classroomSounds((slot,name,gain,args)=>roomNoise.push({slot,name,gain,...args}),
  (name,args)=>paper.push({name,...args}),()=>.2)
lesson(room,listener,10,0,false)
assert.deepEqual(roomNoise[0].point,{x:4,y:1.48,z:0})
assert.equal(paper.length,0)
lesson(room,listener,10,2.4,false)
assert.equal(paper[0].name,'UI_Paper')
assert.equal(paper[0].bus,'ambience')
assert.deepEqual(paper[0].point,{x:2,y:.8,z:0})
lesson(room,listener,10,10,true)
assert.equal(roomNoise.at(-1).gain,0)
lesson(room,listener,10,20,false)
lesson(room,listener,13,28,false)
assert.equal(roomNoise.at(-1).gain,0)
assert.equal(paper.length,1,'Classroom sounds continued across a break or pause')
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
console.log('PASS heart sounds, pause, recovery, crowd culling, lunch and occupied classroom audio')
