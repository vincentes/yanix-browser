import assert from 'node:assert/strict'
import {Group} from './BrowserCheck/wwwroot/vendor/three.module.min.js'
import {campusActions,selectCampusOptions} from './BrowserCheck/wwwroot/campus-actions.js'
import {joint} from './BrowserCheck/wwwroot/school-handling.js'
import {schoolMecha,mechaWalls} from './BrowserCheck/wwwroot/school-mecha.js'
import {snapInput} from './BrowserCheck/wwwroot/school-snap.js'
import {evidenceProps} from './BrowserCheck/wwwroot/school-evidence.js'

const pos={x:0,y:0,z:0}
const free=()=>true
const drop={key:'DropPart',site:1,target:22,range:1,at:[0,0,0],label:'Drop',hold:.25}
const take={...drop,key:'TakePart',site:2,at:[0,0,.6],label:'Pick Up'}
assert.deepEqual(selectCampusOptions([drop,take],pos,0,free),{site:[take],hand:[drop]})
const ui=campusActions({call:()=>({options:[drop]}),clear:free})
const nearby=ui.nearest(pos,0,()=>({key:'KeyE',label:'Open',alternates:[{key:'KeyQ',label:'Close'}]}))
assert.deepEqual(nearby.alternates.map(a=>[a.key,a.label]),[['KeyQ','Close'],['KeyR','Drop']])
assert.equal(ui.nearest(pos,0,()=>null).key,'KeyQ')

// Two covered pickups can occupy the same spot. Reuse their shared geometry
// through a transfer, reload and reset without mutating the unused template.
{
  const level=new Group(),hand=new Group(),hero=new Group()
  const source={data:{partCover:{vertices:[0,8],indices:[8,1],materials:[],groups:[],
    local:[0,[0,0,0],[0,0,0,1],[1,1,1]]}},read:([start],Type)=>new Type(start?[0]:[0,.25,0,0,1,0,0,0])}
  const items=evidenceProps(source,level,{root:hero,joint:()=>hand})
  const rows=[1,2].map(type=>({id:22,type,at:[1,0,2],yaw:.28,held:false}))
  const visible=()=>level.children.filter(m=>m.visible)
  items.update(rows)
  assert.equal(visible().length,2)
  assert.equal(visible()[0].geometry,visible()[1].geometry)
  rows[0].held=true
  hand.position.set(6,1,3)
  items.update(rows)
  assert.deepEqual(visible()[0].position.toArray(),[6,.75,3])
  hand.position.x=8
  items.draw()
  assert.equal(visible()[0].position.x,8)
  items.update([rows[1]])
  assert.deepEqual(visible()[0].position.toArray(),[1,0,2])
  items.update([])
  assert.equal(visible().length,0)
  items.update(rows)
  assert.equal(level.children.length,3)
}

// The cover should be reachable around its own collider, never through
// a closed wall. The riding camera hides the exterior in tight spaces.
{
  const wall={x:0,y:1,z:.6,a:1,b:0,w:1,d:.1,r:1.3,dy:1,id:11}
  const fixtures={1:{ids:[11]},2:{ids:[21]},3:{ids:[31]}}
  const handling={fixtures,mecha:{tarp:{tid:1},vehicle:{tid:2},wheels:[{tid:3}]}}
  const parts=new Map([11,21,31].map(id=>[id,joint()]))
  const canvas={dataset:{}},level=new Group(),boxes=[wall],calls=[]
  const rider=schoolMecha({canvas,level,handling,geometry:()=>({boxes}),joint:id=>parts.get(id),
    mount:()=>calls.push('mount'),dismount:()=>calls.push('dismount'),
    call:(name,value)=>{calls.push([name,value]);return true}})
  const target={at:[0,0,1],range:1.6}
  assert(rider.reach(pos,target))
  boxes.push({...wall,id:44})
  assert(!rider.reach(pos,target))
  boxes[1].disabled=true
  assert(!rider.reach(pos,{...target,at:[0,4,1]}))
  assert.deepEqual(mechaWalls([...boxes,{...wall,layer:8},{...wall,acousticDoor:{}}]),[0,1,.6,1,0,1,.1,1])
  const mounted={riding:true,shots:[],destructive:false}
  rider.update(mounted)
  rider.update(mounted)
  assert.equal(calls.length,2)
  assert.equal(canvas.dataset.vehicle,'standard')
  const body=new Group(),wheel=new Group()
  parts.get(21).attach(body)
  assert(rider.cockpit(1.3))
  parts.get(31).attach(wheel)
  assert(!body.visible&&!wheel.visible)
  assert(rider.cockpit(2.35))
  assert(!rider.cockpit(3.8))
  assert(body.visible&&wheel.visible)
  rider.update({...mounted,destructive:true,shots:[[1,2,3,1]]})
  assert.equal(canvas.dataset.vehicle,'alternate')
  assert.equal(level.children[0].children[0].position.y,2)
  rider.cockpit(1.2)
  rider.update(null)
  assert(body.visible&&wheel.visible)
  assert.equal(canvas.dataset.vehicle,undefined)
  assert.equal(calls.at(-1),'dismount')
  rider.dispose()
  assert(!level.children.length)
}

// The loss controller owns its own input as the game pauses. Releasing
// one finger cannot cancel the other finger or leave walking latched.
{
  globalThis.window=new EventTarget()
  globalThis.document=new EventTarget()
  const view=Object.assign(new EventTarget(),{
    style:{touchAction:'auto'},clientHeight:360,clientWidth:800,
    setPointerCapture(){},getBoundingClientRect:()=>({left:0,width:800})})
  const control=snapInput(view)
  const pointer=(type,id,x,y)=>view.dispatchEvent(Object.assign(new Event('pointer'+type),{
    pointerType:'touch',pointerId:id,clientX:x,clientY:y,button:0}))
  pointer('down',1,125,170)
  pointer('down',2,560,165)
  pointer('move',1,125,90)
  pointer('move',2,710,165)
  assert.deepEqual(control.sample(1),['',1,0,1,5.625])
  pointer('up',2,710,165)
  assert.deepEqual(control.sample(1),['',1,0,1,0])
  pointer('cancel',1,125,90)
  assert.deepEqual(control.sample(2),['',2,0,0,0])
  pointer('down',3,660,160)
  pointer('up',3,660,160)
  assert.equal(control.sample(1)[0],'LB')
  assert.equal(control.sample(1)[0],'')
  control.setPrompt(true)
  pointer('down',4,660,160)
  pointer('up',4,660,160)
  assert.equal(control.sample(1)[0],'X')
  control.key('Up',{code:'KeyW'})
  control.key('Right',{code:'ArrowRight'})
  const [,,x,z]=control.sample(1)
  assert(Math.abs(Math.hypot(x,z)-1)<1e-6&&x===z)
  window.dispatchEvent(Object.assign(new Event('keyup'),{code:'KeyW'}))
  assert.deepEqual(control.sample(1),['',1,1,0,0])
  document.dispatchEvent(new Event('visibilitychange'))
  assert.deepEqual(control.sample(1),['',1,0,0,0])
  control.dispose()
  assert.equal(view.style.touchAction,'auto')
  delete globalThis.window
  delete globalThis.document
}
console.log('Optional school actions, held props, close camera and loss controls passed')
