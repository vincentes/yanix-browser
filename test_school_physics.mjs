// Controller, floor and panel regression tests. No game files or saves required.
import assert from 'node:assert/strict'
import {registerHooks} from 'node:module'
registerHooks({load(url,context,next){
  if(url.endsWith('/sound.js'))return {shortCircuit:true,format:'module',source:'export function effect(){}'}
  return next(url,url.endsWith('.js')?{...context,format:'module'}:context)
}})
const source=path=>import('./BrowserCheck/wwwroot/'+path)
const {ground}=await source('ground.js')
const {collisionBoxes,slide,followPath,schoolShapes,canOccupy,distanceToWall,placeCollider}=await source('collision.js')
const {Matrix4}=await source('vendor/three.module.min.js')
const {doors}=await source('doors.js')
const {propMesh}=await source('equipment.js')
const {Group}=await source('vendor/three.module.min.js')
const close=(a,b,tol=1e-5)=>assert.ok(Math.abs(a-b)<tol,a+' != '+b)
const [stand,crouch,crawl]=schoolShapes
const point=(x,z,y=0)=>({x,y,z})
const floor=(x,z,y)=>0
const matrix=(x,y,z,w,h,d,yaw=0)=>{
  const a=Math.cos(yaw),b=Math.sin(yaw)
  return [a*w,0,-b*d,x,0,h,0,y,b*w,0,a*d,z,0,0,0,1]
}
const row=(id,m)=>['surface',m,false,0,id]
const unit=matrix(0,0,0,1,1,1)
const wall=collisionBoxes([row(10,matrix(0,1,0,10,2,.02))])
// Long steps cannot tunnel. The parallel component survives at all rates.
for(const hz of [1,20,30,60,120,144]){
  const p=point(0,-1)
  for(let i=0;i<hz;i++)slide(p,wall,2/hz,5/hz,floor)
  close(p.x,2)
  close(p.z,-.21)
  assert.ok(canOccupy(p,wall,stand))
}
// A desk imported Z-up has its height in matrix column 2. A window
// pane or closed sliding leaf can have just one horizontal axis.
for(const [m,end] of [
  [[1,0,0,0, 0,0,2,1, 0,-.6,0,0, 0,0,0,1],-.5],
  [[0,1,0,0, 2,0,0,1, 0,0,.6,0, 0,0,0,1],-.5],
  [matrix(0,1,0,5,2,0),-.2],
  [matrix(0,1,0,0,2,5,Math.PI/2),-.2],
]){
  const boxes=collisionBoxes([row(50,m)])
  assert.equal(boxes.length,1)
  const p=point(0,-1)
  slide(p,boxes,0,3,floor)
  close(p.z,end)
  const pose=new Matrix4().set(...m)
  placeCollider(boxes,boxes[0],pose.elements)
  assert.ok(!canOccupy(point(0,end+.01),boxes,stand))
  assert.ok(canOccupy(point(0,end),boxes,stand))
}
assert.equal(collisionBoxes([['prompt',unit,true,1,3]]).length,0)
assert.equal(collisionBoxes([row(51,matrix(0,1,0,0,2,0))]).length,0)

// Broad-phase bounds are not the collision shape. The round corners of a
// tree, a suspended sphere and a horizontal capsule stay walkable.
const curved=(m,axis)=>collisionBoxes([[...row(52,m),0,axis]])
const tree=curved(matrix(0,1,0,1.5,5,1.5),[.75,0,1.75,0])
assert.ok(canOccupy(point(.7,.7),tree,stand))
const trunk=point(0,-1.4)
slide(trunk,tree,0,3,floor)
close(trunk.z,-.95)
const hanging=curved(matrix(0,1.1,0,1,1,1),[.5,0,0,0])
assert.ok(!canOccupy(point(0,0),hanging,stand))
assert.ok(canOccupy(point(0,0),hanging,crawl))
const rail=curved(matrix(0,.8,0,2,.2,.2),[.1,.9,0,0])
assert.ok(!canOccupy(point(.6,.29),rail,stand))
assert.ok(canOccupy(point(1.14,.2),rail,stand))
const railApproach=point(.6,-1)
slide(railApproach,rail,0,2,floor)
close(railApproach.z,-.3)
const trapped=point(1,0)
slide(trapped,wall,0,0,floor)
close(Math.abs(trapped.z),.21)
const turned=collisionBoxes([row(15,matrix(0,1,0,6,2,.02,Math.PI/4))])
const p=point(-1,1)
slide(p,turned,3,-3,floor)
close((p.z-p.x)*Math.SQRT1_2,.21)
assert.ok(distanceToWall(point(0,1,1),wall,0,0,5)<1)
const ledge=point(-.4,0)
slide(ledge,[],1,1,(x,z)=>x<=0?0:undefined)
assert.ok(ledge.x<=0&&ledge.x>-.06)
close(ledge.z,1)
// A low shelf permits crawling but prevents standing up inside it.
const shelf=collisionBoxes([row(18,matrix(0,.83,0,1,.16,2))])
assert.ok(!canOccupy(point(0,0),shelf,stand))
assert.ok(!canOccupy(point(0,0),shelf,crouch))
assert.ok(canOccupy(point(0,0),shelf,crawl))
for(const [pose,expected] of [[stand,-.7],[crouch,-.7],[crawl,2]]){
  const a=point(-2,0)
  slide(a,shelf,4,0,floor,pose)
  close(a.x,expected)
}
const lowStep=collisionBoxes([row(11,matrix(0,.08,0,.5,.16,2))])
const crossing=point(-1,0)
slide(crossing,lowStep,2,0,floor)
close(crossing.x,1)

// A dropped frame grazing a rounded furniture corner should follow the
// same side as a steady stream of small movements.
const chair=collisionBoxes([row(19,matrix(0,.5,0,.5,1,.4))])
function skim(parts){
  const p=point(-.525,.19)
  for(const dt of parts){
    slide(p,chair,.47*dt,.07*dt,floor)
    assert.ok(canOccupy(p,chair,stand))
  }
  return p
}
const steady=skim(Array(60).fill(1/60))
for(const parts of [[1],[.16,.33,.11,.4],[.05,.7,.25]]){
  const p=skim(parts)
  assert.ok(Math.hypot(p.x-steady.x,p.z-steady.z)<.023)
}

function heights(columns){
  const grid={nodeSize:.5,unclampedSize:{x:columns.length*.5,y:.5},
    center:{x:(columns.length-1)*.25,z:0},layerCount:3,maxClimb:.8}
  const data=Uint16Array.from(columns.flatMap(col=>Array.from({length:3},(_,i)=>
    i<col.length?16384+col[i]:65535)))
  return ground(grid,new Uint8Array(data.buffer))
}
const layers=heights([[0,4000,8000],[0,4000,8000]])
close(layers.below(0,0,7),4)
close(layers.above(0,0,4.2),8)
assert.equal(layers.below(0,0,-1),undefined)
assert.equal(layers(99,0,0),undefined)
assert.ok(!canOccupy(point(0,0),[],stand,heights([[0,1200]])))
// A second floor can overhang a route even without a matching side wall.
// Crossing it requires a pose with clearance, just like rising beneath it.
const overhang=heights([[0],[0,1200],[0,1200],[0]])
const approach=point(0,0)
slide(approach,[],1.5,0,overhang,stand)
assert.ok(approach.x>.18&&approach.x<.25)
assert.ok(canOccupy(approach,[],stand,overhang))
slide(approach,[],1.5-approach.x,0,overhang,crouch)
close(approach.x,1.5)
// Gym stair junction. The ground reappears underneath the second riser.
const ramp=heights([[0],[264],[0,586],[0,907],[0,1229],[0,1551]])
const climbing=point(0,0)
for(let i=1;i<=50;i++){
  const previous=climbing.y
  slide(climbing,[],.05,0,ramp)
  assert.ok(climbing.y>=previous-1e-5&&climbing.y-previous<.05)
}
close(climbing.y,1.551)
slide(climbing,[],-2.5,0,ramp)
close(climbing.y,0)

// The side of the second riser is a drop, not a ramp to the flat ground
// beneath it. The profile also allows a normal sill but rejects a high step.
const edge=heights([[0,586],[0]])
for(const hz of [10,30,60,120]){
  const a=point(0,0,.586)
  for(let i=0;i<hz;i++)slide(a,[],.5/hz,0,edge)
  close(a.y,.586)
  assert.ok(a.x>.21&&a.x<.25)
}
const sill=point(-.4,0),high=point(-.4,0)
slide(sill,[],.8,0,x=>x<0?0:.07)
slide(high,[],.8,0,x=>x<0?0:.24)
close(sill.y,.07)
assert.ok(high.x<0&&high.x>-.03)
const restored=point(0,0,.16)
slide(restored,[],.12,0,floor)
close(restored.x,.12)
close(restored.y,0)
const diagonalGrid={nodeSize:.5,unclampedSize:{x:1,y:1},center:{x:.25,z:.25},layerCount:1,maxSlope:45,maxClimb:.8}
const diagonal=ground(diagonalGrid,Uint16Array.from([0,320,320,640],v=>v+16384))
const diagonalWalker=point(0,0)
slide(diagonalWalker,[],.5,.5,diagonal)
close(diagonalWalker.y,.64)

// Real panel transforms, render nodes and a managed animation stream.
const hero=point(0,-.5)
const input={at:[0,0,0,0],name:'Classroom',key:24,swing:true,opened:false,locked:false,
  opener:matrix(0,.15,0,1,.3,1),
  panels:[{ids:[24],pivot:matrix(-.5,0,0,1,1,1),position:[-.5,0,0],parent:unit,travel:90}]}
const panel=collisionBoxes([row(24,matrix(0,1,0,1,2,.06))])
let open=0,by,frames=[]
const calls=(method,...args)=>{
  if(method==='Door'){by=args[1];open=1-open;return [open,0]}
  assert.equal(method,'Panels')
  return frames
}
// The automatic exit is a physical panel, even before its mesh arrives.
// The proximity sensor must not be mistaken for a manual classroom door.
{
  const leaf=collisionBoxes([row(83,matrix(1,1,0,2,2,.06))])
  const fail=()=>assert.fail('Unexpected manual door animation')
  const gate=doors([],leaf,fail,{dataset:{}},false,{id:83,pivot:unit,at:[1,0,0]})
  const at=point(1,0)
  assert.equal(gate.nearest(at),undefined)
  assert.ok(!canOccupy(at,leaf,stand))
  assert.equal(gate.update(.1,[],point(1,0,4)),false)
  const moved=gate.update(.1,[],point(1,1))
  assert.equal(moved[0],leaf[0])
  assert.ok(canOccupy(at,leaf,stand))
  assert.ok(!canOccupy(point(0,-1),leaf,stand))
  close(gate.portals[0].aperture,1)
  const object=new Group()
  gate.joints.get(83).attach(object)
  close(object.matrix.elements[2],-1)
  gate.update(.1,[at],point(1,3))
  gate.update(.5,[],point(1,3))
  close(gate.portals[0].aperture,1)
  gate.update(.6,[],point(1,3))
  close(object.matrix.elements[2],0)
  close(gate.portals[0].aperture,0)
  assert.ok(!canOccupy(at,leaf,stand))
  object.userData.unregister()
}
// The freezer mesh was baked in its open position. A fresh scene and a
// pre-fix closed checkpoint must agree with the visible leaf.
const cold=collisionBoxes([row(24,matrix(-2,1,0,2,2,.1))])
const freezer=doors([{...input,swing:false,panels:[{
  ids:[24],pivot:unit,parent:unit,position:[1,0,0],bakedX:-1,travel:2,
}]}],cold,calls,{dataset:{}})
const pane={matrix:new Matrix4().set(...cold[0].m),userData:{}}
freezer.joints.get(24).attach(pane)
close(cold[0].x,0)
close(pane.matrix.elements[12],0)
freezer.restore([[24,0,0,[-1,0,0],false]])
assert.ok(!canOccupy(point(0,0),cold,stand))
freezer.restore([[24,1,0,[0,0,0],true]])
close(cold[0].x,-1)
close(freezer.portals[0].aperture,.5)
freezer.restore([[24,1,0,[-1,0,0],false]])
assert.ok(canOccupy(point(0,0),cold,stand))
close(cold[0].x,-2)
close(pane.matrix.elements[12],-2)
const set=doors([input],panel,calls,{dataset:{}})
const node={matrix:new Matrix4().set(...panel[0].m),userData:{}}
set.joints.get(24).attach(node)
const leaf=panel[0]
assert.equal(set.nearest(point(0,-1.01)),undefined)
assert.equal(set.nearest(point(0,-.35,4)),undefined)
assert.equal(set.nearest(hero).caption,'Open')
assert.equal(distanceToWall(point(0,1,1),panel,0,0,2),2)
const student={...point(.31,-.7),info:{id:9},role:'idle'}
set.update(.1,[student])
assert.equal(by,undefined)
student.z=-.4
student.finished=true
set.update(.1,[student])
assert.equal(by,undefined)
student.finished=false
frames=[[24,false,1,[-.5,0,45]]]
assert.ok(set.update(.1,[student]).includes(leaf))
assert.equal(by,9)
assert.ok(leaf.disabled)
close(leaf.x,-.5+.5*Math.SQRT1_2)
close(leaf.z,-.5*Math.SQRT1_2)
close(leaf.x,node.matrix.elements[12])
close(leaf.z,node.matrix.elements[14])
close(set.portals[0].aperture,.5)
const swept=point(leaf.x,leaf.z)
assert.ok(!canOccupy(swept,panel,stand))
slide(swept,panel,0,0,floor)
assert.ok(canOccupy(swept,panel,stand))
const guided=point(0,-1.34),gateRoute={i:0,points:[point(0,1.34)]}
assert.ok(followPath(guided,gateRoute,.5,panel,floor,stand,set))
close(guided.z,-1.34)
assert.equal(gateRoute.i,0)
frames=[[24,true,1,[-.5,0,90]]]
set.update(.1,[])
close(leaf.x,-.5)
close(leaf.z,-.5)
assert.ok(!canOccupy(point(-.5,-.7),panel,stand))
for(let i=0;i<6;i++)assert.ok(followPath(guided,gateRoute,.5,panel,floor,stand,set))
close(guided.z,1.34)
set.nearest(hero).action()
frames=[[24,true,0,[-.5,0,0]]]
assert.ok(set.update(.1,[]).includes(leaf))
assert.ok(!leaf.disabled)
// A wall on the nearest side makes the ordinary separation point invalid.
const jamb=collisionBoxes([row(29,matrix(0,1,.43,1,2,.08))])
const narrow=[...panel,...jamb]
const caught=point(0,.05)
slide(caught,narrow,0,0,floor)
assert.ok(canOccupy(caught,narrow,stand))
close(caught.z,-.23)
const resumed=point(0,.05)
slide(resumed,narrow,.01,0,floor)
assert.ok(canOccupy(resumed,narrow,stand))
const sealed=point(0,.05)
slide(sealed,[...narrow,...collisionBoxes([row(30,matrix(0,1,-.43,1,2,.08))])],0,0,floor)
close(sealed.z,.05)
for(let i=0;i<50;i++){
  set.restore([[24,1,0,[-.5,0,-45],true]])
  close(leaf.z,.5*Math.SQRT1_2)
  close(set.portals[0].aperture,.5)
  set.restore([[24,0,0,[-.5,0,0],false]])
}
close(leaf.x,0)
close(leaf.z,0)
close(leaf.b,0)
assert.equal(set.ahead(hero,point(2,0)),true)
assert.equal(set.nearest(hero).caption,'Open')
set.lock(24,true)
assert.equal(set.ahead(hero,point(0,1)),false)
assert.equal(set.nearest(hero).caption,'Locked')
set.lock(24,false)
set.traps([24])
assert.equal(set.nearest(hero),undefined)
assert.equal(set.ahead(hero,point(0,1)),false)
const alternate={...input,alternative:{era:2,name:'Old classroom',panels:[{...input.panels[0],ids:[25]}]}}
const era=doors([alternate],[],calls,{dataset:{}},true)
assert.equal(era.nearest(hero).room,'Old classroom')
assert.ok(era.joints.has(25)&&!era.joints.has(24))
const sliding=doors([{...input,swing:false,panels:[{ids:[24],pivot:unit,position:[0,0,0],parent:unit,travel:1}]}],panel,calls,{dataset:{}})
sliding.restore([[24,1,0,[.75,0,0],true]])
close(leaf.x,.75)
close(sliding.portals[0].aperture,.75)
sliding.restore([[24,0,0,[0,0,0],false]])
close(leaf.x,0)

// A held or stored object must not leave the original collider behind.
const rows=[row(9,matrix(0,.4,0,.5,.8,.3)),...Array.from({length:110},(_,k)=>
  row(100+k,matrix(k,1,80,1,2,1)))]
const models=collisionBoxes(rows),root=new Group(),holder=new Group()
const original={id:1,at:[0,0,0],active:true}
const object=propMesh({ids:[9],pivot:unit},original,new Map(),root,models)
object.install(()=>({rotation:new Matrix4(),rest:new Matrix4(),rotor:[]}))
const pose={offset:unit}
object.update(original,null,pose)
assert.ok(!canOccupy(point(0,0),models,stand))
object.update({...original,active:false},holder,pose)
assert.ok(canOccupy(point(0,0),models,stand))
object.update({...original,at:[12,.08,0]},null,pose)
assert.ok(!object.falling)
assert.ok(!canOccupy(point(12,0),models,stand))
assert.ok(canOccupy(point(0,0),models,stand))
object.update(original,null,pose)
assert.ok(canOccupy(point(12,0),models,stand))
assert.ok(!canOccupy(point(0,0),models,stand))
const laid=new Matrix4().makeRotationZ(Math.PI/2).multiply(new Matrix4().set(...models[0].m))
placeCollider(models,models[0],laid.elements)
close(models[0].dy,.25)

// A phone delivery can become active before the pickup cell arrives. Its
// mesh and collider must follow the saved location exactly once.
{
  const joints=new Map()
  const boxes=collisionBoxes([row(32,matrix(-4,.4,-3,.25,.8,.25))])
  const waiting={id:30,active:false,at:[-4,0,-3]}
  const bottle=propMesh({delivery:true,ids:[32],pivot:matrix(-4,0,-3,1,1,1)},waiting,joints,root,boxes)
  const saved={...waiting,active:true,at:[8,0,2]}
  assert.ok(boxes[0].disabled)
  bottle.update(saved)
  const node=new Group()
  node.matrix.makeTranslation(-3.9,.2,-3)
  joints.get(32).attach(node)
  assert.ok(node.visible)
  close(node.matrix.elements[12],8.1)
  close(node.matrix.elements[14],2)
  assert.ok(!canOccupy(point(8,2),boxes,stand))
  assert.ok(canOccupy(point(-4,-3),boxes,stand))
  bottle.update(saved)
  close(node.matrix.elements[12],8.1)
  bottle.update({...saved,at:[9,0,3]})
  close(node.matrix.elements[12],9.1)
  close(node.matrix.elements[14],3)
  bottle.update(waiting)
  assert.ok(!node.visible&&boxes[0].disabled)
  node.userData.unregister()
  bottle.dispose()
}

// Guided movement keeps its distance budget at corners and respects gates.
for(const fps of [20,30,60,120]){
  const path={i:0,points:[point(.5,0),point(.5,.75),point(3,.75)]}
  const q=point(0,0)
  for(let i=0;i<fps;i++)assert.ok(followPath(q,path,2/fps,[],floor,stand))
  close(q.x,1.25,.025)
  close(q.z,.75,.015)
}
const crest=point(0,0)
assert.ok(followPath(crest,{i:0,points:[point(1,0,.26)]},.45,[],x=>Math.min(.65*x,.26),stand))
close(Math.hypot(crest.x,crest.y),.45,.0001)
const barrier=collisionBoxes([row(77,matrix(0,.4,0,.5,.8,.4))])
const walk={i:0,points:[point(3,0)]}
const traveller=point(-1,0)
for(let i=0;i<150&&walk.i<walk.points.length;i++){
  assert.ok(followPath(traveller,walk,.055,barrier,floor,stand))
  assert.ok(canOccupy(traveller,barrier,stand))
}
assert.ok(walk.bypasses>0)
close(traveller.x,3,.02)
const paused=point(0,-.5)
assert.equal(followPath(paused,{i:0,points:[point(0,.65)]},.4,panel,floor,stand,set),false)
close(paused.z,-.5)
console.log('Controller, floors, slopes, moving doors, prop colliders and guided movement passed.')

// With a browser export, also sweep both layouts against actual scene data.
// This is independent of streamed render cells, animation timing and saves.
if(process.argv[2]){
  const {readFile}=await import('node:fs/promises')
  const {gunzipSync}=await import('node:zlib')
  const {unpack}=await source('packet.js')
  const {pickupReach}=await source('school-item-physics.js')
  const root=process.argv[2]
  const index=JSON.parse(await readFile(root+'/index.json'))
  async function asset(path){
    const entry=index['/runtime/'+path]
    const bytes=await readFile(root+'/blobs/'+entry.sha256)
    return entry.encoding?gunzipSync(bytes):bytes
  }
  const settings=JSON.parse(await asset('scene')).school
  const bytes=await asset('world/SchoolScene')
  const {data,read}=unpack(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.length))
  const furniture=read(data.furniture,Float32Array)
  for(const era of [1,2]){
    const layout=data.boxes.filter(r=>!r[5]||r[5]===era)
    const solids=collisionBoxes(layout)
    const height=ground(settings.grid,read(era===1?data.grid:data.classicGrid))
    const gate=doors(settings.doors,solids,()=>assert.fail('Unexpected manual door'),{dataset:{}},era===2,data.emergencyExit)
    // The open face of each cabinet must be reachable from a standing
    // position. Its back wall must stop the same pickup at the same range.
    const scene={boxes:solids,slabs:collisionBoxes(layout,true)}
    for(const [id,at,front,back] of [
      [275504,[27.94,4.86,-6.635],point(27.94,-7.435,4),point(27.94,-5.835,4)],
      [282270,[24.06,4.86,-6.65],point(24.06,-7.45,4),point(24.06,-5.85,4)],
      [279416,[29.46,1.18,-17.4957],point(29.46,-16.6957),point(29.46,-18.2957)]
    ]){
      const item={id,at,type:'CraftableItemScript',distance:1}
      const ids=settings.props[id].reachIds??settings.props[id].ids
      assert.ok(canOccupy(front,solids,stand,height),'Standing at supply '+id)
      assert.ok(pickupReach(scene,front,item,ids),'Open shelf '+id)
      assert.ok(!pickupReach(scene,back,item,ids),'Wall behind '+id)
    }
    // Solid divider in the locker building, with a clear path around its end.
    for(const sign of [-1,1]){
      const p=point(-22+sign,46)
      const aisle=point(p.x,43)
      for(const start of [p,aisle]){
        assert.ok(canOccupy(start,solids,stand,height))
        slide(start,solids,-2*sign,0,height)
      }
      assert.ok((p.x+22)*sign>.29)
      close(aisle.x,-22-sign)
    }
    // The distant-view wall must never seal this landing at close range.
    const landing=point(19.5,24,4)
    slide(landing,solids,0,3,height)
    close(landing.z,27)
    for(const p of [point(-23.97,-6.39),point(-27.39,12),point(-23.73,12),
                    point(-38,43),point(-18.404,5.37),point(62.905,26)])
      assert.ok(!canOccupy(p,solids,stand),'Unblocked prop at '+JSON.stringify(p))
    if(era===1){
      for(const p of [point(-1.68,27.87,8),point(1.5,28.36,8),point(-4.87,29.29,8),
                      point(23.75,10.37,4)])assert.ok(!canOccupy(p,solids,stand))
      const aisle=point(0,26,8)
      slide(aisle,solids,0,3,height)
      close(aisle.z,29)
    }else assert.ok(!canOccupy(point(-19.63,28.62,8),solids,stand))
    assert.ok(!canOccupy(point(11.26,-50),solids,stand))
    for(const fps of [10,30,60,144])for(const dir of [1,-1]){
      const player=point(11.25,-50-dir*2.8)
      for(let i=0;i<fps*1.2;i++){
        const moving=gate.update(1/fps,[],player)
        if(moving&&!canOccupy(player,moving,stand))slide(player,solids,0,0,height)
        slide(player,solids,0,dir*5/fps,height)
      }
      assert.ok(dir*(player.z+50)>2,'Failed to pass automatic exit at '+fps+' fps')
      gate.update(.12,[],player)
      assert.ok(!canOccupy(point(11.26,-50),solids,stand))
    }
    let pieces=0,panels=0
    for(let i=0;i<furniture.length;i+=6){
      if(furniture[i+5]&&furniture[i+5]!==era)continue
      const p=point(furniture[i],furniture[i+2],furniture[i+1])
      assert.ok(!canOccupy(p,solids,stand),'Unblocked furniture at '+JSON.stringify(p))
      pieces++
    }
    for(const raw of settings.doors){
      const d=raw.alternative?.era===era?{...raw,...raw.alternative}:raw
      if(d.inactive||d.opened)continue
      const [x,y,z,angle]=d.at
      const a=Math.sin(angle),b=Math.cos(angle)
      for(const side of [-1,1])for(const offset of [-.3,0,.3]){
        const p=point(x+b*offset-a*.65*side,z-a*offset-b*.65*side,y)
        if(!canOccupy(p,solids,stand,height))continue
        slide(p,solids,1.3*a*side,1.3*b*side,height)
        assert.ok(side*((p.x-x)*a+(p.z-z)*b)<.04,'Crossed a closed door at '+d.name+' '+d.key)
        panels++
      }
    }
    assert.ok(pieces>900&&panels>500)
    console.log('PASS era',era,pieces,'furniture centers and',panels,'closed door approaches')
  }
}
