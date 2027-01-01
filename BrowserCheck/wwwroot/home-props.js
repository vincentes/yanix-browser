import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {fitSenpai} from './story-senpai.js'
import {framedPortrait} from './story-portrait.js'
import {release} from './packet.js'

const rad=Math.PI/180
// This surface replaces the desktop screenshot file for this playthrough.
let snapshot
export function clearPortrait(){snapshot=null}
export function currentPortrait(){return snapshot}
export function portraitResponse(){
  const canvas=currentPortrait()
  if(canvas)return new Promise(resolve=>canvas.toBlob(blob=>resolve(new Response(blob)),'image/png'))
}

// The cabinet is moved by HomeCameraScript.Start in both eras. Its authored
// close-up cameras are children of that same transform.
export function furnishings(world,renderer,call,get,signal){
  const {data,source,root}=world
  if(!data.cast?.Shrine)return
  const state=call('Bedroom','Decor')
  const entry=data.cast.Shrine
  const rig=makeRig(source,entry)
  const holder=new T.Group()
  holder.matrix.set(...entry.parent)
  holder.matrixAutoUpdate=false
  holder.add(rig.root)
  root.add(holder)
  const origin=rig.bones[0]
  origin.position.fromArray(state.position)
  origin.rotation.set(...state.rotation.map(a=>a*rad),'YXZ')
  const [bone,rgb,intensity,range]=entry.light
  const lamp=new T.PointLight(new T.Color(...rgb),0,range,0)
  rig.bones[bone].add(lamp)
  entry.items.forEach((item,i)=>rig.meshes[i].visible=!item||state.collected[item])
  const picture=framedPortrait(world,[['Shrine',rig]])
  async function prepare(){
    if(state.senpai)await fitSenpai(world,'HomeScene',state.senpai,get,signal)
    if(!signal.aborted){
      picture.render(renderer)
      snapshot=picture.snapshot(renderer)
    }
  }
  function camera(s,target,focus){
    if(s.tag!=='Shrine'||s.shelf<0)return
    rig.bones[entry.Destinations[s.shelf]].getWorldPosition(target)
    rig.bones[entry.Targets[s.shelf]].getWorldPosition(focus)
  }
  let opening=0,books
  function update(s,dt){
    const delta=1-Math.exp(-10*dt)
    const desired=s?.tag==='Shrine'?s.angle:0
    if(desired!==opening){
      opening=T.MathUtils.lerp(opening,desired,delta)
      if(Math.abs(opening-desired)<.01)opening=desired
      entry.doors.forEach((joint,i)=>rig.bones[joint].rotation.y=(i?1:-1)*opening*rad)
      lamp.intensity=intensity*opening/135
    }
    if(s?.tag==='Manga'){
      books??=carousel(world,state.books)
      books.step(s,dt,delta)
    }else books?.close()
  }
  signal.addEventListener('abort',()=>{
    picture.dispose()
    books?.dispose()
  },{once:true})
  return {camera,update,draw:()=>books?.draw(renderer),ready:prepare()}
}

// The book selector is a separate perspective camera over the room. Its
// vertical offset leaves space for the description and reading controls.
function carousel(world,books){
  const {volumes,center,fov,viewport}=world.data.carousel
  const scene=new T.Scene()
  const camera=new T.PerspectiveCamera(fov,1,.01,1000)
  const shelf=new T.Group()
  const origin=new T.Group()
  origin.scale.z=-1
  shelf.position.z=center[2]
  origin.add(shelf)
  scene.add(origin,new T.HemisphereLight(0xfffaff,0xe3c8ff,2.1))
  const light=new T.DirectionalLight(0xffffff,1.2)
  light.position.set(0,1,2)
  scene.add(light)
  const titles=books.map((found,i)=>{
    const volume=volumes[found?i+1:0]
    const rig=makeRig(world.source,volume)
    const angle=2*Math.PI*i/books.length
    const item=rig.bones[0]
    item.position.set(Math.sin(angle),0,-Math.cos(angle))
    item.scale.setScalar(1.45)
    shelf.add(rig.root)
    return {item,speed:volume.speed*rad,turn:0}
  })
  let visible=false,scale=0
  function step(state,dt,k){
    visible=true
    shelf.rotation.y=T.MathUtils.lerp(shelf.rotation.y,state.angle*rad,k)
    scale=T.MathUtils.lerp(scale,1,k)
    shelf.scale.setScalar(scale)
    titles.forEach((slot,i)=>{
      slot.turn=state.choice===i?slot.turn+dt*slot.speed:0
      slot.item.rotation.set(Math.PI/2,slot.turn-shelf.rotation.y,0,'YXZ')
    })
  }
  const old=new T.Vector4()
  function draw(renderer){
    if(!visible)return
    const clear=renderer.autoClear
    renderer.getViewport(old)
    const [x,y,w,h]=viewport
    camera.aspect=old.z*w/(old.w*h)
    camera.updateProjectionMatrix()
    try{
      renderer.autoClear=false
      renderer.setViewport(x*old.z,y*old.w,w*old.z,h*old.w)
      renderer.clearDepth()
      renderer.render(scene,camera)
    }finally{
      renderer.setViewport(old)
      renderer.autoClear=clear
    }
  }
  return {step,draw,close(){visible=false;scale=0},dispose(){release(scene)}}
}
