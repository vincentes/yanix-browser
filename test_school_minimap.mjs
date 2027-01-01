// Standalone geometry checks, no game installation required.
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
import {Group,Vector3} from './BrowserCheck/wwwroot/vendor/three.module.min.js'
import {schoolTrail} from './BrowserCheck/wwwroot/school-trail.js'
const source=name=>readFile(new URL('./BrowserCheck/wwwroot/'+name+'.js',import.meta.url),'utf8')
const url=s=>'data:text/javascript;base64,'+Buffer.from(s).toString('base64')
const hud=url(await source('school-hud'))
const {hudFrame,positionHud,witnessViewport}=await import(hud)
for(const [w,h,touch,top,width] of [[320,568,true,260,104],[390,844,true,460,120],[844,390,true,128,123],[1024,768,true,320,166],[1280,720,false,490,187],[1920,1080,false,728,281]]){
  const left=touch?12:hudFrame(w,h).marginX
  const map={top,left,right:left+width,bottom:top+width*134/216,width}
  for(const progress of [.1,.35,1]){
    const shot=witnessViewport(w,h,{w:progress/4,h:progress*4/9},map,touch)
    assert.ok(shot.x>=0&&shot.y>=0&&shot.x+shot.w<=1&&shot.y+shot.h<=1)
    assert.ok((1-shot.y)*h<=top-7||shot.x*w>=map.right+7)
    assert.ok(Math.abs(shot.w*w-shot.h*h)<1e-4&&shot.h>0)
  }
}
for(const [w,h] of [[320,568],[390,844],[768,1024]]){
  const frame=hudFrame(w,h,true)
  const landscape=hudFrame(h,w,true)
  assert.equal(frame.sx,frame.sy)
  assert.equal(frame.sy,landscape.sy)
  assert.ok(frame.marginX>=20&&frame.marginY>=14)
  equal([frame.right*frame.sx+frame.marginX,frame.top*frame.sy+frame.marginY],[w/2,h/2])
}
const waypointSource=url(await source('school-waypoint'))
const {approach,schoolWaypoint}=await import(waypointSource)
const placesSource=url(await source('school-places'))
const {campusPlaces,campusLandmarks,levelPlaces}=await import(placesSource)
const keySource=url((await source('school-key')).replace('./school-places.js',placesSource))
const {placeIndex}=await import(keySource)
const {floorAt,mapOffset,edge,visiblePlaces}=await import(url((await source('school-minimap'))
  .replace('./school-hud.js',hud).replace('./school-places.js',placesSource)
  .replace('./school-key.js',keySource).replace('./school-waypoint.js',waypointSource)))
for(const [width,height] of [[1366,768],[1024,768],[1680,780],[2560,1440]]){
  const f=hudFrame(width,height)
  function placed(id,x,y,parent=0){
    const v={p:[x,y,0]}
    positionHud({t:id,parent},v,{},f,0,'')
    return [width/2+f.sx*v.p[0],height/2-f.sy*v.p[1]]
  }
  const [right,day]=placed(172895,1020,455,143649)
  const [rep]=placed(125699,-15,0)
  const [sanity]=placed(129843,827,-540)
  const [dateX,dateY]=placed(141476,0,-564)
  assert.ok(day>f.marginY)
  assert.ok(Math.abs(width-right-f.marginX)<.01)
  assert.ok(Math.abs(sanity-right)<.01)
  assert.ok(Math.abs(rep-980*f.sx-f.marginX)<.01)
  assert.ok(Math.abs(f.mapWidth-f.sx*300)<.01)
  assert.equal(dateX,width/2)
  assert.ok(Math.abs(height-dateY-9*f.sy-f.marginY)<.01)
}
const floors=[0,4,8,12].map(y=>({center:[0,y,22]}))
for(const [y,level] of [[-1,0],[0,0],[3.5,1],[8,2],[10.1,3],[18,3]])
  assert.equal(floorAt(floors,y),level)
for(let i=0;i<3;i++){
  const middle=i*4+2
  assert.equal(floorAt(floors,middle+.05,i),i)
  assert.equal(floorAt(floors,middle-.05,i+1),i+1)
  assert.equal(floorAt(floors,middle+.25,i),i+1)
  assert.equal(floorAt(floors,middle-.25,i+1),i)
}
function equal([x,y],[u,v]){
  assert.ok(Math.abs(x-u)<1e-6&&Math.abs(y-v)<1e-6,[x,y,u,v].join(' '))
}
equal(mapOffset(0,5,0,2),[0,-10])
equal(mapOffset(5,0,Math.PI/2,2),[0,-10])
equal(mapOffset(0,5,Math.PI/2,2),[-10,0])
equal(mapOffset(-5,0,-Math.PI/2,2),[0,-10])
const [cx,cy]=edge(0,0)
equal(edge(11,-5),[cx+11,cy-5])
for(let i=0;i<=360;i++){
  const a=i*Math.PI/180
  const [u,v]=mapOffset(0,800,a,2)
  const [x,y]=edge(u,v)
  assert.ok(x>=11.999&&x<=204.001&&y>=11.999&&y<=122.001)
  assert.ok(Math.abs((x-cx)*v-(y-cy)*u)<1e-6)
  assert.ok(u*(x-cx)+v*(y-cy)>0)
}
console.log('PASS  Floor changes, stair landings, camera bearings and clipped destinations')

// Check the map panel transform, both eras, and clearance at landmark scale.
const room=(id,text,p)=>({tag:'Rooms',active:true,parent:7,p,
  widgets:[{id,text,kind:'UILabel',enabled:true}]})
const fixture={changes:[91,92],nodes:[
  {tag:'Rooms',name:'TopDownPanel',t:7,p:[1,0,0],s:[.01,.01,.01]},
  room(91,"Info-chan's Room",[0,900,2600]),room(92,'Gaming Club',[2600,500,1200]),
  room(93,'Cooking\nClub',[-1200,100,2600]),room(94,'Classroom 1-1',[-1200,100,-2500]),
  room(95,"West Girls' Bathroom",[-2725,100,-2850])
]}
const model=campusPlaces(fixture)
assert.deepEqual(model.map(p=>p.kind),["Info-chan's Room",'Gaming Club','Cooking Club','Classroom','Girls’ restroom'])
assert.deepEqual(model.map(p=>floorAt(floors,p.y)),[2,1,0,0,0])
assert.deepEqual([model[2].x,model[2].z],[-11,26])
const old=campusPlaces(fixture,{classic:true,doors:[
  {name:'Gym Storage Room',at:[15,0,62]},{name:'Gym Storage Room',at:[15,0,82]}]})
assert.deepEqual(old.slice(0,2).map(p=>p.kind),['Newspaper Club','Sociology Classroom'])
assert.equal(old.length,6)
assert.equal(old.at(-1).z,72)
assert.equal(old.at(-1).kind,'Storage Room')
const directory=placeIndex([[{name:'Pool',x:-32,z:72},model[2]],[old[1]],[old[0]],[]])
assert.deepEqual([...directory.keys()],['1F','2F','3F','Grounds'])
assert.equal(directory.get('1F')[0].name,'Cooking Club')
assert.equal(directory.get('Grounds')[0].name,'Pool')
assert.equal(directory.get('3F')[0].name,'Newspaper Club')

const candidates=[[0,0],[1,11],[-28,1],[42,15],[44,16],[0,110],[76,10]].map(([x,z])=>({x,z}))
for(const scale of [1,1.18]){
  const blocked=[[108,134*.61,11],[80,134*.61,10]]
  const lines=[[{x:76,z:-10},{x:76,z:22}]]
  const shown=visiblePlaces(candidates,p=>[p.x,p.z],1,scale,blocked,lines)
  assert.deepEqual(shown.map(s=>s.place),[candidates[3]])
}
console.log('PASS place icons, era and floor changes, doorway grouping and route clearance')

const corridor=[{name:'Drama Club',at:[-4,0,22,Math.PI]},{name:'Drama Club',at:[4,0,22,Math.PI]}]
const club={name:'Drama Club',kind:'Drama Club',x:0,y:1,z:26}
assert.equal(approach(club,0,corridor,{x:9,z:0}).x,4)
const start={x:-8,y:0,z:-20}
let calls=0
const pin=schoolWaypoint((from,to)=>{
  calls++
  assert.equal(to.z,20.75)
  return [[-8,0,0],[-4,0,0],[-4,0,to.z]]
},corridor,p=>0)
assert.equal(pin.update(0,start),undefined)
pin.select(club)
const first=pin.update(0,start)
assert.equal(first.place,club)
assert.equal(first.end.z,20.75)
assert.equal(pin.update(1000,{x:-4,y:0,z:6}).i,2)
assert.equal(pin.update(1200,{x:-8,y:0,z:-5}).i,0)
assert.equal(calls,1)
pin.update(1250,{x:-14,y:0,z:5})
assert.equal(calls,1)
pin.update(1600,{x:-14,y:0,z:5})
assert.equal(calls,2)
assert.equal(pin.update(2200,{x:-4,y:4,z:20.75}).place,club)
assert.equal(pin.update(2300,{x:-4,y:0,z:20.75}),undefined)
assert.equal(pin.place,null)
assert.deepEqual(start,{x:-8,y:0,z:-20})
const missed=schoolWaypoint(()=>[],[],()=>0)
missed.select(club)
assert.deepEqual(missed.update(0,start).points,[])
missed.select(null)
assert.equal(missed.update(100,start),undefined)
console.log('PASS room pins, nearest entry, wrong floors, rerouting, backtracking and arrival')

// A pin draws past the sides of the player. Arrow positions are anchored
// to the next turn, even as the start of the line moves with the player.
{
  const level=new Group(),canvas={dataset:{}},player=new Vector3()
  const controller=new AbortController()
  const guide={place:club,points:[{x:0,y:0,z:9},{x:0,y:0,z:9},{x:8,y:4,z:9}],i:0}
  const trail=schoolTrail({level,canvas,pos:()=>player,signal:controller.signal,
    call:name=>name==='SchoolTrail'?{point:[0,0,9],index:2}:[[0,0,9]]})
  const [mesh]=level.children
  const {position,trail:coords}=mesh.geometry.attributes
  for(const z of [0,1.5,3]){
    player.z=z
    trail.tick(.1,guide)
    assert.equal(canvas.dataset.trail,club.name)
    assert.ok(mesh.visible&&position.getX(1)-position.getX(0)>1)
    assert.ok(Math.abs(coords.getZ(8)-position.getZ(8)-9)<.001)
    assert.ok(position.array.every(Number.isFinite))
    assert.ok(coords.array.every(Number.isFinite))
    assert.ok(position.getY(mesh.geometry.drawRange.count/3)>4)
  }
  trail.tick(.1)
  assert.equal(mesh.visible,false)
  assert.equal(canvas.dataset.trail,undefined)
  trail.trace()
  trail.tick(.1,guide)
  assert.ok(mesh.visible&&coords.getZ(0)<0,'temporary trail keeps its own style')
  controller.abort()
  assert.equal(level.children.length,0)
}
console.log('PASS ground arrows, corners, stairs, clear and temporary trail')

// With a local export, also check every original room label, including both
// renamed locations. The packer stores the map metadata separately from PNGs.
if(process.argv[2]){
  const {gunzipSync}=await import('node:zlib')
  const root=process.argv[2]
  const index=JSON.parse(await readFile(root+'/index.json'))
  async function load(name){
    const entry=index['/runtime/'+name]
    const data=await readFile(root+'/blobs/'+entry.sha256)
    return JSON.parse(entry.encoding?gunzipSync(data):data)
  }
  const view=await load('school-map'),scene=await load('scene'),{school}=scene
  for(const classic of [false,true]){
    const rooms=campusPlaces(view,{classic})
    assert.equal(rooms.length,view.nodes.filter(n=>n.tag==='Rooms'&&n.widgets.some(w=>w.kind==='UILabel')).length)
    assert.equal(rooms.some(p=>p.name==='Newspaper Club'),classic)
    assert.equal(rooms.some(p=>p.name==='Gaming Club'),!classic)
    const landmarks=campusLandmarks(scene,classic)
    assert.equal(landmarks.filter(p=>p.kind==='Sports Club').length,1)
    assert.equal(landmarks.reduce((sum,p)=>sum+(p.count??0),0),7)
    const places=campusPlaces(view,{classic,landmarks,areas:school.areas,gate:{x:0,y:0,z:-75},doors:school.doors,
      locker:school.points[school.anchors.YandereShoeLockerScript]})
    assert.ok(places.every(p=>[p.x,p.y,p.z].every(Number.isFinite)))
    for(const place of places)assert.ok(place.name&&place.kind)
    const levels=view.floors.map((_,i)=>places.filter(p=>floorAt(view.floors,p.y)===i))
    for(const [i,layer] of levels.entries()){
      for(const p of layer){
        const goal=approach(p,view.floors[i].center[1],school.doors,{x:0,z:-70})
        assert.ok([goal.x,goal.y,goal.z].every(Number.isFinite),p.name)
        // The gym's corner doors are about 19 metres from its label.
        const limit=p.kind==='Gymnasium'?21:18
        assert.ok(Math.hypot(goal.x-p.x,goal.z-p.z)<limit,p.name)
      }
    }
    const indexByFloor=placeIndex(levels)
    assert.deepEqual([...indexByFloor.keys()],['1F','2F','3F','Grounds'])
    assert.deepEqual(new Set([...indexByFloor.values()].flat()),new Set(places))
    assert.ok(indexByFloor.get('Grounds').some(p=>p.name==='Swimming Pool'))
    for(const name of ['Sports Club','West drink machine','East drink machines'])
      assert.ok(indexByFloor.get('Grounds').some(p=>p.name===name),name)
    for(const name of ['Snack machine','Drink machines'])
      assert.ok(indexByFloor.get('2F').some(p=>p.name===name),name)
    for(const n of [1,2]){
      const elevated=levelPlaces(levels,n)
      assert.ok(elevated.some(p=>p.kind==='Legendary Cherry Tree'))
      assert.ok(elevated.some(p=>p.kind==='Swimming Pool'))
      assert.ok(!elevated.some(p=>p.kind==='Cooking Club'))
    }
    assert.ok(indexByFloor.get('1F').some(p=>p.name==='Shoe locker'))
    assert.ok(indexByFloor.get('2F').some(p=>p.name===(classic?'Sociology Classroom':'Gaming Club')))
    assert.ok(indexByFloor.get('3F').some(p=>p.name===(classic?'Newspaper Club':"Info-chan's Room")))
    // The gym, team meeting point and adjoining service doors compete for
    // space at outdoor zoom. Each icon must be reachable by approaching it.
    for(const size of [1,1.18]){
      for(const [n,layer] of levels.entries()){
        for(const p of layer){
          const found=[0,Math.PI/2,Math.PI,-Math.PI/2].some(angle=>{
            const x=p.x-Math.sin(angle)*16,z=p.z-Math.cos(angle)*16
            const outside=Math.min(1,Math.max(0,(Math.max(Math.abs(x),Math.abs(z))-31)/30))
            const scale=216/(67+85*outside)
            const items=visiblePlaces(levelPlaces(levels,n),q=>mapOffset(q.x-x,q.z-z,angle,scale),
              scale,size,[[108,134*.61,11]],[])
            return items.some(v=>v.place===p)
          })
          assert.ok(found,p.name+' could never be seen')
        }
      }
    }
    // Each small room must be visible together with the room containing it.
    for(const [x,z,lab,inner] of [[-17,-12,'Announcement Room','Interview Room'],[17,0,'Biology Lab','Freezer Room']]){
      for(const size of [1,1.18]){
        const scale=216/56
        const visible=visiblePlaces(levels[2],p=>mapOffset(p.x-x,p.z-z,0,scale),scale,size,[[108,134*.61,11]],[])
        for(const name of [lab,inner])assert.ok(visible.some(v=>v.place.name===name),name)
      }
    }
    console.log('PASS',classic?1989:2026,rooms.length,'room labels and',places.length,'places')
  }
}
