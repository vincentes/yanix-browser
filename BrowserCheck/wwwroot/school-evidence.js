import * as T from './vendor/three.module.min.js'
import {model} from './school-props.js'

// Keep each pickup identifiable after loading, even when it shares a
// position with another. Always use the game's opaque cover. The browser
// never needs a second, uncovered mesh when content settings change.
export function evidenceProps(source,root,actor){
  const template=source.data.partCover
  const byId=new Map(),spare=[]
  let sample,held
  const point=new T.Vector3()
  function create(){
    if(!sample){
      sample=model(source,root,template)
      sample.visible=false
      sample.geometry.computeBoundingBox()
    }
    const mesh=sample.clone()
    mesh.visible=true
    root.add(mesh)
    return mesh
  }
  function draw(){
    if(!held)return
    const hand=actor.joint('RightHand')
    if(!hand)return
    hand.getWorldPosition(point)
    held.position.copy(root.worldToLocal(point))
    held.position.y-=held.geometry.boundingBox.max.y*held.scale.y
    held.rotation.y=actor.root.rotation.y
  }
  function update(rows){
    if(!template)return
    const present=new Set()
    held=null
    for(const row of rows){
      const key=row.id+'/'+row.type
      present.add(key)
      let mesh=byId.get(key)
      if(!mesh){
        mesh=spare.pop()??create()
        byId.set(key,mesh)
      }
      mesh.visible=true
      mesh.position.fromArray(row.at)
      mesh.rotation.set(0,row.yaw,0)
      if(row.held)held=mesh
    }
    for(const [key,mesh] of byId)if(!present.has(key)){
      mesh.visible=false
      spare.push(mesh)
      byId.delete(key)
    }
    draw()
  }
  return {update,draw}
}
