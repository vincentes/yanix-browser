import assert from 'node:assert/strict'
import * as T from './BrowserCheck/wwwroot/vendor/three.module.min.js'
import {cameraTracks} from './BrowserCheck/wwwroot/story-camera.js'

// The tutorial tracks the animated subject, even when the camera is turned
// and the level origin is far behind her. A side step is not a focus pull.
const camera=new T.PerspectiveCamera(60,16/9,.1,100)
camera.position.set(0,1,20)
camera.rotation.y=-Math.PI/2
const head=new T.Bone(),body=new T.Group()
body.add(head)
body.position.set(5,1,20)
const world={data:{cast:{AyanoAnim:{bones:[[0,'Hips/Neck/Head']]}}}}
const rigs=[['AyanoAnim',{bones:[head]}]]
const track=cameraTracks('KokonaTutorialScene',world,rigs,camera,{})
const frame={optics:{lens:[20,5.6,50,1]}}
function check(depth){
  track.set(frame)
  assert.ok(Math.abs(camera.userData.storyFocus-depth)<1e-5)
  assert.equal(frame.optics.lens[0],20,'the shared camera profile must remain intact')
}
check(5)
camera.position.x=4
head.position.set(-.05,.4,.25)
check(.95)
head.position.x=-2
track.set(frame)
assert.equal(camera.userData.storyFocus,null)
console.log('PASS tutorial subject stays in focus across camera and character movement')
