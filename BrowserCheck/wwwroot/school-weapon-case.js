import * as T from './vendor/three.module.min.js'
import {pickupReach} from './school-item-physics.js'

// The key and lid arrive with the office cell, sometimes after the lock has
// been opened or a save restored. Retain each original baked transform.
export function weaponCase(source,joints,scene,initial){
  const keyNodes=new Set(),panels=new Map()
  const pivot=new T.Matrix4().set(...source.pivot),inverse=pivot.clone().invert()
  const transform=new T.Matrix4(),turn=new T.Matrix4()
  const key=scene?.boxes.find(b=>b.id===source.key.id)
  const lid=scene?.boxes.find(b=>b.id===source.door)
  const center=lid&&new T.Vector3(lid.x,lid.y,lid.z),moved=new T.Vector3()
  const w=lid?.w,dy=lid?.dy
  let state=initial,angle=initial.rotation
  function place(node,base){
    node.matrix.multiplyMatrices(transform,base)
    node.matrixWorldNeedsUpdate=true
  }
  function pose(){
    const rad=T.MathUtils.degToRad(angle-source.rotation)
    transform.copy(pivot).multiply(turn.makeRotationZ(rad)).multiply(inverse)
    panels.forEach((base,node)=>place(node,base))
    if(lid){
      moved.copy(center).applyMatrix4(transform)
      const c=Math.abs(Math.cos(rad)),s=Math.abs(Math.sin(rad))
      lid.x=moved.x;lid.y=moved.y;lid.z=moved.z
      lid.w=c*w+s*dy;lid.dy=c*dy+s*w
      lid.r=lid.w+lid.d+.3
    }
  }
  function sync(next){
    state=next
    for(const node of keyNodes)node.visible=state.visible
    if(key)key.disabled=!state.visible
    if(!state.open&&angle!==state.rotation){angle=state.rotation;pose()}
  }
  joints.set(source.key.id,{attach(node){
    keyNodes.add(node)
    node.visible=state.visible
    node.userData.unregister=()=>keyNodes.delete(node)
  }})
  joints.set(source.door,{attach(node){
    panels.set(node,node.matrix.clone())
    place(node,panels.get(node))
    node.userData.unregister=()=>panels.delete(node)
  }})
  sync(initial)
  pose()
  function tick(dt){
    if(angle===state.rotation)return
    angle=T.MathUtils.lerp(angle,state.rotation,Math.min(1,10*dt))
    if(Math.abs(angle-state.rotation)<.1)angle=state.rotation
    pose()
  }
  function nearby(pos,geometry){
    if(state.open)return
    const p=state.steal&&pickupReach(geometry,pos,source.key,[source.key.id])?source.key:
      (state.unlocked||state.pick)&&pickupReach(geometry,pos,source.latch,[source.latch.id])?source.latch:null
    if(!p)return
    const [x,y,z]=p.at
    const buttons=p===source.key?[0]:state.unlocked?state.pick?[1,2]:[1]:[2]
    return buttons.map(id=>{
      const button=id===2?2:0
      return {id,button,at:[x,y+p.offset[button],z],label:p.labels[button].trim()}
    })
  }
  return {tick,sync,nearby}
}
