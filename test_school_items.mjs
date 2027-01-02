// Exercise the actual modules under Node without a browser or live save.
import assert from 'node:assert/strict'
import {registerHooks} from 'node:module'
registerHooks({load(url,context,next){
  return next(url,url.endsWith('.js')?{...context,format:'module'}:context)
}})
const {traceThrow,pickupReach,releasePoint,dropRanges}=await import('./BrowserCheck/wwwroot/school-item-physics.js')
const {propMesh}=await import('./BrowserCheck/wwwroot/equipment.js')
const {weaponCase}=await import('./BrowserCheck/wwwroot/school-weapon-case.js')
const T=await import('./BrowserCheck/wwwroot/vendor/three.module.min.js')
const close=(a,b,eps=1e-5)=>assert.ok(Math.abs(a-b)<eps,a+' != '+b)
const wall={x:0,y:1,z:.27,a:1,b:0,w:.8,dy:1,d:.01,layer:0,r:1.11,id:17}
const scene={pos:{x:0,y:0,z:0},boxes:[wall],height:()=>0}
function shot(radius,steps=100,origin=[0,1,0],v=[0,0,5],env=scene){
  let end
  const t=traceThrow(env,origin,v,1,radius,steps,(_,x,y,z)=>{end={x,y,z}})
  return {t,...end}
}
// A bang snap and a gas projectile strike the same plane at different
// center positions. These are the values consumed by hearing bench wall.
for(const r of [.01,.045]){
  const p=shot(r)
  close(p.z,.26-r)
  close(p.t,(.26-r)/.1)
  close(p.y,1-.02*.02*9.81*(3+3*(p.t-2)))
  close(shot(r,6).t,p.t)
  assert.equal(shot(r,2).t,-1)
  close(releasePoint(scene,[0,1,.4],r)[2],.26-r)
}
const actor={position:scene.pos,rotation:{y:0}}
close(dropRanges(scene,actor)[0],.22)
actor.rotation.y=Math.PI
close(dropRanges(scene,actor)[1],.22)
actor.rotation.y=Math.PI/2
close(dropRanges(scene,actor)[2],.22)
wall.disabled=true
assert.deepEqual(dropRanges(scene,actor),[1,1,1])
const free=shot(.01)
close(free.y,.01)
close(free.z,2.19676,.0001)
close(shot(.01,100,[0,1,.2],[0,0,5],{boxes:[{...wall,disabled:false,layer:15}],height:()=>0}).t,free.t)
// Sweeps must not tunnel through narrow walls, and rotating a door changes
// contact continuously. A glancing hit must use the sphere's rounded edge.
const rotated={...wall,disabled:false,a:Math.SQRT1_2,b:Math.SQRT1_2}
close(shot(.01,1,[0,1,0],[0,0,30],{boxes:[rotated]}).z,.27-.02*Math.SQRT2)
const edge={...wall,disabled:false,x:.804}
close(shot(.01,6,[0,1,0],[0,0,5],{boxes:[edge]}).z,.26-Math.sqrt(.01**2-.004**2))
const slope=()=>{throw Error('Used a nearest-storey sample for a projectile')}
slope.below=(x,z,y)=>4+z*.2
const hillside=shot(.01,100,[0,5,0],[0,0,5],{height:slope,slabs:[{...wall,disabled:false,y:5,layer:8,tilted:true}]})
close(hillside.y,4+hillside.z*.2+.01)
const roof=shot(.01,100,[0,9,0],[0,0,5],{slabs:[{...wall,disabled:false,layer:8,y:7.5,dy:.5,z:0,d:5,r:6}]})
close(roof.y,8.01)
const fall=shot(.01,100,[0,5,0],[0,0,5],{height:()=>0})
close(fall.y,.01)
assert.ok(fall.z>free.z*2)

// Original PromptScript tests horizontal distance, posture and visibility.
// A desk must not hide the object resting on it, nor may the item's own
// collider block itself. Closing a door cuts off access immediately.
const target={at:[0,.82,.47],distance:.5}
const desk={...wall,disabled:false,z:.55,y:.4,dy:.4,d:.25,id:31}
const own={...desk,layer:15,y:.87,dy:.08,id:32}
const view={boxes:[desk,own,wall]},pos=scene.pos
for(const [id,support] of [[275504,104053],[282270,103869],[279416,104398]]){
  const material={id,type:'CraftableItemScript',at:[0,1,.65],distance:1}
  const shelf={...wall,id:support,disabled:false,z:.65,d:.2}
  const store={boxes:[shelf]}
  assert.equal(pickupReach(store,pos,material),true)
  assert.equal(pickupReach(store,pos,{...material,id:0}),false)
  assert.equal(pickupReach(store,pos,{...material,type:'WeaponScript'}),false)
  assert.equal(pickupReach(store,pos,{...material,at:[0,1,1.1]}),false)
  assert.ok(shot(.02,10,[0,1,0],[0,0,5],store).t>0)
  store.boxes.push({...wall,disabled:false})
  assert.equal(pickupReach(store,pos,material),false)
}
const book={name:'Manga 14',type:'CollectibleScript',at:[0,.76,1.3],distance:1}
assert.equal(pickupReach({boxes:[]},pos,book),true)
assert.equal(pickupReach({boxes:[]},pos,{...book,name:'Cassette 4'}),false)
assert.equal(pickupReach({boxes:[{...wall,disabled:false}]},pos,book),false)
assert.equal(pickupReach({boxes:[]},pos,{...book,at:[0,.76,1.5]}),false)
assert.equal(pickupReach(view,pos,target,[32]),true)
assert.equal(pickupReach(view,pos,target,[]),false)
assert.equal(pickupReach(view,pos,{...target,at:[0,.82,.51]},[32]),false)
assert.equal(pickupReach(view,pos,{...target,at:[0,4,.3]},[32]),false)
assert.equal(pickupReach({...view,stance:1},pos,target,[32]),false)
wall.disabled=false
assert.equal(pickupReach(view,pos,target,[32]),false)

// Use the actual Three.js group attachment and fitted rest transform. One
// impact follows a completed fall, none after cancellation or a rack snap.
const root=new T.Group(),hand=new T.Group(),unit=new T.Matrix4()
hand.position.y=1
root.add(hand)
const pose={offset:unit.toArray()},home={id:7,active:true,at:[0,0,0]}
const mesh=propMesh({pivot:unit.toArray(),ids:[]},home,new Map(),root)
mesh.install(()=>({rotation:unit,rest:unit,rotor:[]}))
const item={...home,at:[.75,.08,0]},ramp={height:x=>(x-.75)*.5}
mesh.update(home,hand,pose)
mesh.update(item,null,pose,ramp)
assert.equal(mesh.falling,true)
assert.equal(mesh.advance(.2),undefined)
close(mesh.group.matrix.elements[13],1-.5*9.81*.2**2)
const impact=mesh.advance(.3)
assert.deepEqual(impact.at,[.75,0,0])
assert.equal(mesh.advance(.2),undefined)
const up=new T.Vector3(0,1,0).transformDirection(mesh.group.matrix)
close(up.x/up.y,-.5)
mesh.update(home,hand,pose)
mesh.update(item,null,pose,ramp)
mesh.update(home,hand,pose)
assert.equal(mesh.falling,false)
assert.equal(mesh.advance(1),undefined)
mesh.update(home,null,pose)
assert.equal(mesh.falling,false)
assert.ok(mesh.group.matrix.equals(unit))
mesh.update(home,hand,pose)
mesh.update({...item,at:[12,.08,0]},null,pose)
assert.equal(mesh.falling,false)
close(mesh.group.matrix.elements[12],12)

// A streamed case must block the weapon while sealed. Opening it moves
// both the actual mesh and the live box. Reloading a locked state reverses it.
const key={id:51,at:[2,.8,0],distance:.6,offset:[.1],labels:['Key']}
const latch={id:52,at:[.4,1.3,0],distance:1,offset:[0,0,-.2],labels:['Open','','Lockpick']}
const lid={...wall,id:53,x:.5,y:1.4,z:0,w:.01,dy:.2,d:.5}
const hinge={key,latch,door:53,pivot:[1,0,0,.5,0,1,0,1.6,0,0,1,0,0,0,0,1],rotation:0}
const locked={open:false,visible:true,steal:true,unlocked:false,pick:false,rotation:0}
const office={boxes:[lid]},joints=new Map(),tool={at:[.65,1.4,0],distance:1}
const cabinet=weaponCase(hinge,joints,office,locked)
const keyNode=new T.Group(),doorNode=new T.Group()
joints.get(51).attach(keyNode)
joints.get(53).attach(doorNode)
assert.equal(pickupReach(office,pos,tool),false)
assert.equal(cabinet.nearby(pos,office),undefined)
assert.equal(cabinet.nearby({x:2,y:0,z:.1},office)[0].id,0)
cabinet.sync({...locked,pick:true})
assert.equal(cabinet.nearby(pos,office)[0].button,2)
const unlocked={...locked,visible:false,steal:false,unlocked:true}
cabinet.sync(unlocked)
assert.equal(cabinet.nearby(pos,office)[0].id,1)
assert.equal(keyNode.visible,false)
cabinet.sync({...unlocked,open:true,rotation:-180})
for(let i=0;i<60;i++)cabinet.tick(1/60)
close(lid.y,1.8)
assert.equal(pickupReach(office,pos,tool),true)
assert.equal(doorNode.matrix.equals(unit),false)
cabinet.sync(locked)
close(lid.y,1.4)
assert.equal(keyNode.visible,true)
assert.equal(pickupReach(office,pos,tool),false)
console.log('School pickups, gravity, ramps, release and projectile contacts passed')
