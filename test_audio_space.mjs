// Run with node test_audio_space.mjs. Units are metres in the game's +Z space.
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
const js=await readFile(new URL('./BrowserCheck/wwwroot/audio-space.js',import.meta.url))
const {floorMap,acousticSpace}=await import('data:text/javascript;base64,'+js.toString('base64'))

const area=floorMap([
  ['Grass','Lawn',0,0,0,10,0,0,0,0,10],
  ['Wood','Turned ramp',0,.5,0,0,.5,-2,1,0,0],
  ['Concrete','Storey above',0,4,0,6,0,0,0,0,6],
  ['Carpet','EightiesRug',4,0,4,2,0,0,0,0,2],
], 'HomeScene')
assert.equal(area({x:0,y:.85,z:-1.65}),'Wood')
assert.equal(area({x:2,y:0,z:0}),'Grass')
assert.equal(area({x:0,y:4,z:0}),'Concrete')
assert.equal(area({x:4,y:0,z:4}),'Grass')

const portal={center:{x:0,y:1.4,z:0},aperture:0}
const wall=(x,w)=>({x,y:1.5,z:0,w,d:.12,dy:1.5,a:1,b:0,r:w+.2,name:'WallCollider'})
const panel={...wall(0,1),name:'LeftDoor',acousticDoor:portal}
const slab={...wall(0,10),layer:8,y:3.5,dy:.5,d:10,r:20}
const {path,room}=acousticSpace([wall(5.5,4.5),wall(-5.5,4.5),panel,slab],'SchoolScene',[portal])
const point=(x,z,y=1.5)=>({x,y,z})
const closed=path(point(0,2),point(0,-2))
assert.ok(closed.volume<.3&&closed.cut<2000)
const blocked=path(point(2,2),point(2,-2))
assert.ok(blocked.volume<.1&&blocked.cut<1000)
portal.aperture=.5
const half=path(point(0,2),point(0,-2))
assert.ok(half.volume>closed.volume&&half.volume<1)
portal.aperture=1
assert.equal(path(point(0,2),point(0,-2)).volume,1)
const bent=path(point(2,2),point(2,-2))
assert.equal(bent.point,portal.center)
assert.ok(bent.distance>4&&bent.volume>blocked.volume&&bent.volume<1)
assert.ok(path(point(4,3),point(4,3,5.5)).loss>=26)
assert.ok(room(point(1,1),'Concrete').covered)
assert.ok(room(point(1,1),'Wood').decay>room(point(1,1),'Carpet').decay)
assert.ok(!room(point(30,30),'Grass').covered)
assert.ok(path(point(2,-2),point(2,2)).volume===bent.volume)
// A wall with its near face at z=.12. The first reflection must arrive
// from the midpoint along the surface, not a cardinal listener probe.
const fixture=acousticSpace([wall(0,6)])
const ear=point(0,2.12),source=point(3,2.12)
const returns=(scene,ear,source,material='Wood')=>scene.reflections(scene.room(ear,material,0),ear,source)
const spot=returns(fixture,ear,source).find(b=>b.index===2)
assert.ok(Math.abs(spot.length-5)<1e-6)
assert.ok(Math.abs(spot.hit.x-1.5)<1e-6&&Math.abs(spot.hit.z-.12)<1e-6)
assert.ok(returns(fixture,ear,point(3,-2)).length===0)
const floor=type=>returns(fixture,ear,source,type).find(b=>b.index===4)
assert.ok(floor('Carpet').reflect<floor('Wood').reflect&&floor('Carpet').cut<floor('Concrete').cut)
assert.ok(!returns(acousticSpace([wall(0,1)]),ear,source).some(b=>b.index===2))
const blocker={...wall(2.25,.35),z:1.12}
assert.ok(!returns(acousticSpace([wall(0,6),blocker]),ear,source).some(b=>b.index===2))
const k=Math.SQRT1_2
const rotated=acousticSpace([{...wall(0,6),a:k,b:k}])
const rotate=p=>point((p.x-p.z)*k,(p.x+p.z)*k,p.y)
const oblique=returns(rotated,rotate(ear),rotate(source)).filter(b=>b.index<4)
assert.equal(oblique.length,1)
assert.ok(Math.abs(oblique[0].length-5)<1e-6)
portal.aperture=0
const movable=acousticSpace([panel])
const scalar=movable.room(ear,'Wood')
assert.ok(movable.reflections(scalar,ear,point(0,1.5)).some(b=>b.index===2))
portal.aperture=1
assert.ok(!movable.reflections(scalar,ear,point(0,1.5)).some(b=>b.index===2))
console.log('PASS floor, ramps, storeys, diffraction, absorption, oriented and occluded reflection paths')
