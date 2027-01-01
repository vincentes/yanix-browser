// Standalone line-of-sight checks using the school collider format.
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
const source=await readFile(new URL('./BrowserCheck/wwwroot/visibility.js',import.meta.url))
const {visibility,capsuleCast}=await import('data:text/javascript;base64,'+source.toString('base64'))
const mask=115146033 // StudentScript.Mask in both eras
const at=(x,y,z)=>({x,y,z})
function block(layer,x,y,z,w=1,h=3,d=.1,trigger=false,id=0){
  return ['Box',[w,0,0,x,0,h,0,y,0,0,d,z,0,0,0,1],trigger,layer,id]
}
const test=(...boxes)=>visibility([],boxes,mask)
const upper=['FloorCollider',[0,0,-8,26,0,1,0,7.5,12,0,0,-12,0,0,0,1],false,8,2623]
const slope=['Stair',[3.59,.05,0,-23.79,-1.99,.09,0,4.96,0,0,4,-20,0,0,0,1],false,8,15241]
const floor=test(upper,slope)
assert.ok(floor.obscured(at(26,5.5,-12),26,9.5,-12))
assert.ok(floor.obscured(at(26,9.5,-12),26,5.5,-12))
assert.ok(!floor.obscured(at(26,9.5,-12),26,8,-12),'target rests on the floor')
assert.ok(!floor.obscured(at(26,9.5,-12),29,9.5,-12))
assert.ok(!floor.obscured(at(31,5.5,-12),31,9.5,-12),'open side of the stairwell')
assert.ok(floor.obscured(at(-23.79,3,-20),-23.79,7,-20))
assert.ok(!floor.obscured(at(-24.99,6,-20),-22.4,4.6,-20),'eye above the slope')
assert.ok(!floor.obscured(at(-24.99,5,-20),-22.4,3.6,-20),'eye below the slope')

// A trunk has a cylindrical middle and round ends. Camera, photo and
// item casts can skim a corner of its broad-phase bounds without a hit.
const trunk=[.5,0,1,0]
assert.equal(capsuleCast(trunk,0,0,-1,0,0,2),.25)
assert.equal(capsuleCast(trunk,0,0,-1,0,0,2,.25),.125)
assert.equal(capsuleCast(trunk,0,2,0,0,-1,0),.5)
assert.equal(capsuleCast(trunk,0,0,0,0,0,1),0)
assert.equal(capsuleCast(trunk,.45,1.45,-1,0,0,2),Infinity)
assert.equal(capsuleCast([.5,0,0,0],-1,0,0,.4,0,0),Infinity)
assert.equal(capsuleCast([.5,1,0,0],-2,0,0,2,0,0),.25)
const round=test([...block(0,0,1.5,0,1,3,1),0,trunk])
assert.ok(round.obscured(at(0,1.5,-1),0,1.5,1))
assert.ok(!round.obscured(at(.45,2.95,-1),.45,2.95,1))
const plane=block(0,0,1.5,0,4,3,0)
const pane=visibility([{...at(0,1.5,0),id:0,r:2,w:2,dy:1.5,d:0,a:1,b:0,m:plane[1]}],[plane],mask)
assert.ok(pane.obscured(at(0,1.5,-1),0,1.5,1))

const eye=at(0,1.5,-1)
const across=(s,x=0)=>s.obscured({...eye,x},x,1.52,1)
for(const layer of [1,2,17,21])assert.ok(!across(test(block(layer,0,1,0))))
for(const layer of [0,8,26])assert.ok(across(test(block(layer,0,1,0))))
assert.ok(!across(test(block(0,0,1,0,1,3,.1,true))),'interaction trigger')
assert.ok(across(test(block(26,0,1,0,1,3,.1,true))),'privacy curtain')
for(const layer of [15,22])assert.ok(!across(test(block(layer,0,1.5,0,.1,.1,.1))))
assert.ok(!across(visibility([],[block(0,0,1,0,1,3,.1,false,49)],mask,{91:{ids:[49]}})))
assert.ok(!across(test(block(0,0,1.5,-1))),'eye inside an enclosing volume')

// A door becomes a movement trigger immediately. Sight follows the panel
// throughout its travel, including a swing and a change of spatial cell.
const closed={...at(0,1,0),id:3,layer:1,r:1,w:.8,dy:1,d:.05,a:1,b:0,acousticDoor:{}}
const door=visibility([closed],[block(0,0,1,0,1,2,.1,false,3)],mask)
assert.ok(across(door))
closed.disabled=true
assert.ok(across(door))
closed.x=.81
assert.ok(!across(door))
closed.x=16
assert.ok(!across(door))
assert.ok(across(door,16))
Object.assign(closed,{a:0,b:1})
assert.ok(!across(door,16.1))
assert.ok(door.obscured(at(15,1.5,.3),17,1.5,.3))
Object.assign(closed,{x:0,a:1,b:0,disabled:false})
assert.ok(across(door))
const booth={...closed,id:4,acousticDoor:null,sale:true,layer:0}
const sale=visibility([booth],[],mask)
assert.ok(across(sale))
booth.disabled=true
assert.ok(!across(sale))

// The center can miss a vertical post while a corner of a wide lens
// intersects it. A narrow lens can pass, and a linecast is still clear.
const lens={near:.1,fov:60,aspect:16/9}
const post=test(block(0,.1,1.5,0,.03,3,.1))
assert.ok(!across(post))
assert.ok(Math.abs(post.clipCamera(eye,Math.PI,0,2,lens)-.85)<1e-6)
assert.equal(post.clipCamera(eye,Math.PI,0,2,{...lens,aspect:1}),2)
const wall=test(block(0,0,1.5,0))
assert.ok(Math.abs(wall.clipCamera(eye,Math.PI,0,2,lens)-.75)<1e-6)
assert.equal(door.clipCamera(eye,Math.PI,0,2,lens),2)
assert.equal(floor.clipCamera(at(26,5.5,-12),0,-Math.PI/2,2,lens),1.3)
assert.ok(floor.clipCamera(at(-23.79,3.5,-20),0,-Math.PI/2,2,lens)<1.35)
assert.equal(floor.clipCamera(at(31,5.5,-12),0,-Math.PI/2,2,lens),2)

const intoRoom=at(0,0,1)
assert.ok(Math.abs(wall.photoRange(eye,intoRoom)-.95)<1e-6)
assert.equal(wall.photoRange(eye,intoRoom,.9),Infinity)
assert.equal(door.photoRange(eye,intoRoom,2),Infinity)
assert.equal(floor.photoRange(at(26,5.5,-12),at(0,1,0),5),Infinity)
const movable={...booth,x:0,z:0,id:9,sale:false,disabled:false}
const desk=visibility([movable],[block(0,0,1,0,1,2,.1,false,9)],mask,{1:{ids:[9]}})
assert.ok(desk.photoRange(eye,intoRoom,2)<1)
movable.x=20
assert.equal(desk.photoRange(eye,intoRoom,2),Infinity)
assert.ok(desk.photoRange(at(20,1.5,-1),intoRoom,2)<1)
movable.disabled=true
assert.equal(desk.photoRange(at(20,1.5,-1),intoRoom,2),Infinity)

const student={...at(0,0,-1),info:{id:21}}
const player=at(0,0,1)
const counter=test(block(0,0,.65,0,1,1.3))
assert.deepEqual(counter.blindSpots(player,0,[student]),[])
for(const pose of [1,2])assert.deepEqual(counter.blindSpots(player,pose,[student]),[21])
const body={...player,finished:true,fallen:true,info:{id:22}}
const items=[{id:35000,at:[0,.1,1]}]
assert.deepEqual(counter.blindSpots(player,0,[student,body],[],items),[22*256+21,35000*256+21])
body.hip=[2,.3,1]
assert.deepEqual(counter.blindSpots(player,0,[student,body]),[],'moved hips clear of the screen')
body.x=2
body.hip=[0,.3,1]
assert.deepEqual(counter.blindSpots(player,0,[student,body]),[22*256+21],'hips hidden behind the screen')
body.hip=null
assert.deepEqual(counter.blindSpots(player,0,[student,body]),[],'concealed evidence has no target')
const head=[1,0,0,0,0,1,0,0,.6,0,-.8,0,0,.8,1,1]
student.rig={root:{visible:true}}
student.head={matrixWorld:{elements:head}}
const frame=[]
assert.deepEqual(counter.blindSpots(player,0,[student],frame),[21])
assert.deepEqual(frame,[21,.6,0,.8,.9])
student.rig.root.visible=false
assert.deepEqual(counter.blindSpots(player,0,[student],frame),[])
assert.equal(frame.length,5)
assert.deepEqual(test(block(0,0,1,25)).blindSpots(at(0,0,49),0,[student]),[21],'extended sight bonus')
console.log('School sight passed for floors, stairs, layers, panels, stances, evidence and head pose.')
