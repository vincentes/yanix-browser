// Rendering regressions with synthetic meshes and animation tracks.
import assert from 'node:assert/strict'
import {registerHooks} from 'node:module'
registerHooks({load(url,context,next){
  return next(url,url.endsWith('.js')?{...context,format:'module'}:context)
}})
const source=name=>import('./BrowserCheck/wwwroot/'+name+'.js')
const T=await source('vendor/three.module.min')
const {schoolWeather}=await source('school-weather')
const {windowLight}=await source('window-light')
const {floorOcclusion}=await source('soft-contact')
const {expressionDetail}=await source('actor-expression')
const near=(a,b,tolerance=1e-5)=>assert.ok(Math.abs(a-b)<tolerance,`${a} != ${b}`)

const prefs={}
const box=(name,x,y,z,w,d)=>[name,[w,0,0,x,0,1,0,y,0,0,d,z,0,0,0,1]]
const weather=schoolWeather([
  box('FloorCollider',-12,3.5,-26,12,8),
  box('WindowWallCollider',-12,5.5,-30,12,.24),
  box('FloorCollider',0,-.5,-20,36,4),
  box('FloorCollider',0,3.5,-20,36,4)
],prefs)
const {cover,wind,sky,sun}=weather
near(cover(-12,4,-26),1)
near(cover(-12,0,-26),0)
near(cover(-12,8,-26),0)
near(cover(0,0,-20),1)
near(cover(0,0,0),0)
near(cover(0,0,-75),0)
near(cover(0,0,-18),.5,.01)
const field=weather.uniforms.roomField.value.image
const sample=(x,y,z)=>{
  const i=Math.floor(field.width/2+x*2),j=Math.floor(field.width/2+z*2)
  const start=(i+field.width*(j+field.width*y/4))*4
  return field.data.subarray(start,start+4)
}
assert.ok(sample(-12,4,-29)[1]>sample(-12,4,-24)[1])
assert.equal(sample(-12,4,-29)[3],0)
assert.equal(sample(0,0,-19)[1],0)
assert.equal(sample(0,4,-19)[3],255)
const direction=new T.Vector3(.5,Math.SQRT1_2,.5)
weather.update(7,'MONDAY, WEEK 1',direction)
const clear=sky.x,initial=wind.clone()
near(sun.z,-.5)
near(sky.y,0)
near(sky.z,1)
weather.advance(0)
weather.update(7,'MONDAY, WEEK 1',direction)
assert.deepEqual(wind,initial)
weather.advance(1)
weather.update(7,'MONDAY, WEEK 1',direction)
assert.notEqual(wind.x,initial.x)
near(sky.x,clear)
weather.update(7,'TUESDAY, WEEK 1',direction)
assert.notEqual(sky.x,clear)
prefs.reducedEffects=true
weather.update(18,'MONDAY, WEEK 1',direction)
near(sky.y,1)
near(sky.z,0)

const dress=windowLight(weather)
const shader=()=>({...T.ShaderLib.lambert,uniforms:{}})
const floor=new T.MeshLambertMaterial({name:'Floor_Corridor_Mat'})
floor.onBeforeCompile=s=>{s.uniforms.custom={value:7}}
dress(floor)
dress(floor)
const floorShader=shader()
floor.onBeforeCompile(floorShader)
assert.equal(floorShader.uniforms.custom.value,7)
assert.equal(floorShader.uniforms.roomField,weather.uniforms.roomField)
assert.equal(floorShader.fragmentShader.match(/float throughWindow/g).length,1)
assert.match(floorShader.fragmentShader,/#define POLISHED/)
const leaf=new T.MeshLambertMaterial({name:'Optimized Leaf Material'})
const leafShader=shader()
dress(leaf)
leaf.onBeforeCompile(leafShader)
assert.match(leafShader.vertexShader,/campusWind/)
assert.doesNotMatch(leafShader.fragmentShader,/throughWindow/)
leaf.dispose()
floor.dispose()

const scene=new T.Scene()
const contacts=floorOcclusion(scene,{weather,data:{furniture:true},source:{read:()=>[-12,4,-26,.243,.365,0]}})
const student={root:new T.Group()}
const at=student.root.position.set(-12,4,-26)
contacts.update(at,student,null,true)
const shadows=scene.children[0]
assert.equal(shadows.geometry.instanceCount,2)
prefs.reducedEffects=false
weather.update(7,'MONDAY, WEEK 1',direction)
contacts.update(at,student,null,true)
assert.equal(shadows.geometry.instanceCount,6)
contacts.update(at.set(0,0,-75),student,null,true)
assert.equal(shadows.geometry.instanceCount,2)
contacts.update(at,student,null,false)
assert.equal(shadows.visible,false)
contacts.dispose()
assert.equal(scene.children.length,0)
weather.dispose()

const names=['Neck','Head','eyerid_Left','eyerid_Right','eye_Left','eye_Right','jaw','lip_Left','lip_Right']
const paths=names.map((name,i)=>[0,i===0?'rig/Spine3/Neck':i===1?'rig/Spine3/Neck/Head':'rig/face/atama_n/'+name])
const handsOff={eyes:[1,0,0]}
const times=[0,.1,.2]
const track=(i,y)=>[i,'position',times,[0,.005,0,0,y,0,0,.005,0]]
const idle=[1,[track(2,-.018),track(3,-.018),track(4,-.006)]]
const rotation=theta=>[0,0,Math.sin(theta/2),Math.cos(theta/2)]
const talk=[1,[[6,'quaternion',times,[...rotation(.706),...rotation(.85),...rotation(.706)]],
  [7,'position',times,[0,0,-.02,0,0,-.017,0,0,-.02]]]]
const actor={bones:paths,clips:{idle_01:idle,talking_00:talk}}
function rig(id){
  const bones=paths.map(()=>new T.Bone())
  for(let i=2;i<=5;i++)bones[i].position.y=.005
  bones[6].rotation.z=.706
  bones[7].position.z=-.02
  bones[8].position.z=.02
  const detail=expressionDetail({read:x=>new Float32Array(x)},actor,bones,id)
  return {bones,...detail}
}
const a=rig(11),b=rig(12)
const jaw=a.bones[6],mouth=a.bones[7]
a.apply(.016,null,1,0)
near(jaw.rotation.z,.85)
near(mouth.position.z,-.017)
a.restore()
near(jaw.rotation.z,.706)
near(mouth.position.z,-.02)
a.apply(.016,null,1,1)
assert.ok(jaw.rotation.z>.706&&jaw.rotation.z<.76)
a.restore()
jaw.rotation.z=1
a.apply(.016,null,1,0)
near(jaw.rotation.z,1)
a.restore()

function firstBlink(r,locked){
  for(let i=0;i<400;i++){
    r.apply(1/60,{...locked,gaze:[.6,.2]})
    const low=r.bones[2].position.y<-.012
    const head=r.bones[1]
    assert.ok(head.rotation.y>0&&head.rotation.x<0)
    r.restore()
    near(head.rotation.y,0)
    near(r.bones[4].position.y,.005)
    near(r.bones[4].position.z,0)
    if(low)return i
  }
  return -1
}
const one=firstBlink(a),two=firstBlink(b)
assert.ok(one>0&&two>0&&one!==two)
assert.equal(firstBlink(a,handsOff),-1)
for(let i=0;i<120;i++){
  b.apply(1/60)
  assert.ok(Math.abs(b.bones[1].rotation.y)<.41)
  b.restore()
}
b.apply(1/60)
near(b.bones[1].rotation.y,0)
console.log('PASS room light, weather, shader integration, contact shadows, eye movement and speech poses')
