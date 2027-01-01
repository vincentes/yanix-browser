// Isolated shutter-ray tests using the same camera, joints and mirrored
// school root as a rendered frame. No photos are read, written or captured.
import assert from 'node:assert/strict'
import {registerHooks} from 'node:module'
registerHooks({load(url,context,next){
  return next(url,url.endsWith('.js')?{...context,format:'module'}:context)
}})
const T=await import('./BrowserCheck/wwwroot/vendor/three.module.min.js')
const {photoRay}=await import('./BrowserCheck/wwwroot/school-photo-ray.js')
const camera=new T.PerspectiveCamera(60,16/9,.02,80)
const school=new T.Group()
school.scale.z=-1
const volume=(z,depth)=>new T.Matrix4().makeScale(.19,.2,depth).setPosition(0,.05,z).invert().transpose().toArray()
const photoBoxes={face:volume(.1,.05),back:volume(-.025,.2)}
function actor(id,x,y,z,angle=Math.PI){
  const root=new T.Group(),head=new T.Group()
  root.position.set(x,0,z)
  head.position.y=y-.05
  head.rotation.y=angle
  school.add(root)
  root.add(head)
  return {info:{id},rig:{root},proto:{photoBoxes},head}
}
let obstruction=Infinity,cast
const measure=photoRay(camera,()=>({photoRange(origin,forward,length){
  cast=[origin.clone(),forward.clone(),length]
  return obstruction
}}))
function aim(...people){return measure({people})}
const seated=actor(21,0,1.05,2),behind=actor(22,0,1.5,5)
camera.position.set(0,1.5,0)
camera.lookAt(0,1.05,-2)
assert.equal(aim(seated),21,'The lens tracks the lower seated pose')
camera.lookAt(0,1.5,-5)
assert.equal(aim(seated,behind),22,'No phantom standing head above a seat')
seated.head.position.y=1.45
assert.equal(aim(behind,seated),21,'Nearest entry wins regardless of roster order')
seated.head.rotation.y=0
assert.equal(aim(seated,behind),-21,'A turned head occludes the face behind it')
assert.equal(aim(behind,seated),-21)
seated.rig.root.visible=false
assert.equal(aim(seated,behind),22)
seated.rig.root.visible=true
seated.finished=true
assert.equal(aim(seated,behind),22)
const far=actor(23,0,1.5,14)
assert.equal(aim(far),23,'The ray has no fixed 13 m cutoff')
const miss=actor(24,.5,1.5,10)
assert.equal(aim(miss),0,'No screen-space magnetic targeting beside the reticle')
camera.fov=30
camera.updateProjectionMatrix()
assert.equal(aim(miss),0)
assert.equal(aim(far),23)
camera.position.set(.5,1.5,-1)
assert.equal(aim(miss),24,'Use the lens location, including camera offset')
assert.ok(cast[0].distanceTo(new T.Vector3(.5,1.5,1))<1e-6)
assert.ok(cast[1].distanceTo(new T.Vector3(0,0,1))<1e-6)
const distance=cast[2]
assert.ok(distance>8.8&&distance<8.95)
obstruction=distance-.005
assert.equal(aim(miss),0,'A surface in front hides the student')
obstruction=distance+.005
assert.equal(aim(miss),24,'A surface behind the visible face does not hide it')
obstruction=Infinity
camera.position.set(0,1.5,0)
const short=actor(25,0,1.5,4)
short.head.scale.setScalar(.65)
assert.equal(aim(short,behind),25,'Different bone scales preserve world distance')
const elevated=actor(26,0,5.5,9)
camera.lookAt(0,5.5,-9)
assert.equal(aim(elevated),26,'A visible head above a stairwell remains identifiable')
assert.equal(aim(actor(27,0,1.5,-2)),0,'Ignore actors behind the camera')
console.log('School photo aim, animated faces, occlusion and range passed')
