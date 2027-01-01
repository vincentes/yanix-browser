// node test_fallen_motion.mjs [optional scene-data JSON with school.templates]
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'

// The launcher workspace can be under a CommonJS package. Load the exact
// browser modules without a DOM or changes to the package type.
const load=name=>readFile(new URL('./BrowserCheck/wwwroot/'+name,import.meta.url),'utf8')
const url=source=>'data:text/javascript;base64,'+Buffer.from(source).toString('base64')
const core=url(await load('vendor/three.core.min.js'))
const {Matrix4:M,Vector3:V,Bone,Group}=await import(core)
const methods=(await load('fallen-motion.js')).replace('./vendor/three.core.min.js',core)
const {FallenMotion,FallenRig}=await import(url(methods))
const level={boxes:[],height:{below:()=>0}}
const frame=(x,y,z)=>new M().makeTranslation(x,y,z).transpose().toArray()
const model={
  handles:[1],
  parts:[
    {name:'Hips',bind:frame(0,0,0),center:[0,0,0],size:[.24,.22,.28],mass:3,angularDrag:.05},
    {name:'Arm',bind:frame(0,0,.14),center:[0,0,.22],height:.44,radius:.05,axis:2,
      mass:1,angularDrag:.05,parent:0,pivot:[0,0,0],twist:[1,0,0],swing:[0,1,0],limits:[-90,90,30,0]}
  ]
}
function drop(y,v){
  const poses=model.parts.map(p=>new M().set(...p.bind).premultiply(new M().makeTranslation(0,y,0)))
  return new FallenMotion(model,poses,v)
}
function points(m){
  return m.parts.flatMap(p=>p.samples.map(sample=>{
    const center=sample.clone().applyQuaternion(p.q).add(p.p)
    return {center,radius:p.radius}
  }))
}
const low=m=>Math.min(...points(m).map(s=>s.center.y-s.radius))
const edge=m=>Math.max(...points(m).map(s=>s.center.x+s.radius))
function gap(m){
  return Math.max(...m.links.map(l=>{
    const parent=l.parentAnchor.clone().applyQuaternion(l.parent.q).add(l.parent.p)
    const child=l.childAnchor.clone().applyQuaternion(l.child.q).add(l.child.p)
    return parent.distanceTo(child)
  }))
}
function near(a,b,tolerance){
  assert.ok(Math.abs(a-b)<=tolerance,`${a} differs from ${b} by more than ${tolerance}`)
}
function compare(a,b,tolerance=1e-7){
  const values=b.snapshot()
  a.snapshot().forEach((x,i)=>near(x,values[i],tolerance))
}

// Gravity starts at shoulder height. An upper floor must catch a fast
// descending limb even if the next integration point is below the floor.
const falling=drop(1.2,new V(1.6,0,0))
for(let i=0;i<15;i++)falling.step(1/60,level)
near(falling.hips.p.y,1.2-4.905*.25**2,.012)
near(falling.hips.p.x,.4,1e-6)
for(let i=0;i<315;i++)falling.step(1/60,level)
near(low(falling),0,.002)
assert.ok(falling.sleeping)
const fast=drop(5.7,new V(0,-22,0))
for(let i=0;i<60;i++)fast.step(1/60,{boxes:[],height:{below:(x,z,y)=>y>=4?4:0}})
near(low(fast),4,.005)

// A three-centimetre limb can completely traverse a floor or a thin door
// in one tick. Vary the starting phase relative to the integration step.
for(let i=0;i<32;i++){
  const start=1.45+i*.006
  const limb={name:'Limb',radius:.03,mass:1,angularDrag:0,center:[0,0,0]}
  const shot=(bind,v)=>new FallenMotion({parts:[{...limb,bind}],handles:[]},null,v)
  const free=shot(frame(0,4+start,0),new V(0,-22,0))
  const intoDoor=shot(frame(-start,1,0),new V(22,0,0))
  const door={x:0,y:1,z:0,w:.025,d:2,dy:1,r:2.35,a:1,b:0}
  for(let j=0;j<24;j++){
    free.step(1/120,{boxes:[],height:{below:(x,z,y)=>y>=4?4:0}})
    intoDoor.step(1/120,{...level,boxes:[door]})
  }
  near(low(free),4,.0001)
  assert.ok(edge(intoDoor)<=-.0249)
}

// Releasing a moving limb keeps its momentum. The grip is interpolated
// across physics ticks and across the checkpoint boundary.
function drag(hz){
  const m=drop(.12)
  const handle={index:0,point:new V(0,.19,.58),anchor:new V(0,0,.44),k:1000,tolerance:.025}
  m.step(0,level,handle)
  for(let i=1;i<=hz;i++){
    handle.point.x=i/hz
    m.step(1/hz,level,handle)
  }
  const copy=drop(.12)
  assert.ok(copy.restore(m.snapshot()))
  assert.ok(!copy.restore([NaN]))
  handle.point.x+=.05
  for(const sim of [m,copy])sim.step(.05,level,handle)
  compare(m,copy)
  const old=m.hips.p.x
  for(let i=0;i<6;i++)m.step(1/60,level)
  assert.ok(old>.4&&m.hips.p.x>old+.01)
  assert.ok(gap(m)<.005)
  return m
}
const slow=drag(30)
for(const hz of [60,90,120,144])compare(slow,drag(hz),1e-5)

// A closed door impedes the free-moving rig, an open door does not.
for(const disabled of [false,true]){
  const door={x:.75,y:1,z:0,w:.05,d:2,dy:1,r:2.35,a:1,b:0,disabled}
  const body=drop(.35,new V(3,0,0))
  for(let i=0;i<35;i++){
    body.step(1/60,{...level,boxes:[door]})
    if(!disabled)assert.ok(edge(body)<.704)
  }
  if(disabled)assert.ok(body.hips.p.x>1)
}

// Write a pose through a parent chain under the mirrored scene root.
const group=new Group(),root=new Group(),hip=new Bone(),extra=new Bone(),arm=new Bone()
group.scale.z=-1;group.add(root);root.position.set(2,1,3);root.rotation.y=.86
root.add(hip);hip.add(extra);extra.position.z=.04;extra.add(arm);arm.position.z=.1
const rig=new FallenRig(model,[hip,arm],new V(.7,0,.2))
rig.motion.step(.1,level)
root.position.z+=.6
rig.draw()
for(const [i,node] of [hip,arm].entries()){
  const world=node.getWorldPosition(new V())
  world.z=-world.z
  near(world.distanceTo(rig.motion.origin(rig.motion.parts[i],new V())),0,1e-6)
}
rig.release()
near(hip.position.length(),0,1e-8)
near(arm.position.z,.1,1e-8)

if(process.argv[2]){
  const data=JSON.parse(await readFile(process.argv[2],'utf8'))
  for(const {handling} of data.school.templates){
    const skeleton=handling.skeleton
    const poses=skeleton.parts.map(p=>new M().set(...p.bind)
      .premultiply(new M().makeTranslation(0,0,-skeleton.parts[0].bind[11]))
      .premultiply(new M().makeRotationX(Math.PI/2))
      .premultiply(new M().makeTranslation(0,1.2,0)))
    const m=new FallenMotion(skeleton,poses)
    assert.equal(m.snapshot().length,150)
    assert.deepEqual(m.handles.map(p=>p.spec.name),['RightForeArm','LeftForeArm','RightLeg','LeftLeg'])
    for(let i=0;i<320;i++)m.step(1/60,level)
    assert.ok(m.sleeping&&gap(m)<.005)
    near(low(m),0,.002)
  }
}
console.log('PASS falling, articulated drag, momentum, doors, save/load, rig transforms and frame rates')
