import * as T from './vendor/three.module.min.js'
import {model,place} from './school-props.js'

export function cake(source,root,view){
  const {data}=source
  const body=model(source,root,data.cake)
  const decoration=model(source,body,data.decoration)
  const cursor=model(source,root,data.cursor,{unlit:true})
  const dollop=model(source,root,data.dollop)
  dollop.visible=false
  const holder=new T.Group()
  root.add(holder)
  const phones=data.actors.map(role=>model(source,root,role.phone,{texture:role.case}))
  const bound=new WeakSet()
  function pose(rig,role,name,time,phone){
    if(!bound.has(rig)){
      rig.extend(source,data.actors[role].motion)
      bound.add(rig)
    }
    rig.seek(name,time)
    if(phone){
      phones[role].visible=true
      place(phones[role],phone)
    }
  }
  return state=>{
    decoration.visible=state.decorated&&!state.phase
    cursor.visible=!!state.cursor
    if(state.cursor)place(cursor,state.cursor)
    place(holder,state.holder)
    holder.scale.setScalar(state.size)
    while(holder.children.length>state.drops.length)holder.children.at(-1).removeFromParent()
    for(const [i,coords] of state.drops.entries()){
      if(!holder.children[i])holder.add(dollop.clone())
      const dot=holder.children[i]
      dot.visible=true
      dot.position.fromArray(coords)
      dot.quaternion.identity()
      dot.scale.setScalar(1)
    }
    const {actor,crowd}=view()
    for(const phone of phones)phone.visible=false
    for(const frame of state.cast){
      const rig=crowd.people.find(p=>p.info.id===frame.id)?.rig
      if(rig?.root.visible)pose(rig,frame.role,frame.clip,frame.age,frame.phone)
    }
    if(state.photo)pose(actor,0,state.photo,state.time,state.phone)
  }
}
