import * as T from './vendor/three.module.min.js'
import {packet,release} from './packet.js'
import {local,model,place} from './school-props.js'
import {particleSystems} from './arcade-particles.js'

function radioArt(source,actor,level,classic,signal,desk){
  const {data}=source
  const root=new T.Group()
  root.scale.z=-1
  root.userData.images=source.images
  level.add(root)
  desk.mount(source,root,actor)
  const mesh=model(source,root,classic?data.retro:data.body)
  const uv=data.materials[data.body.materials[0]][2]
  const on=source.texture(data.skins.on,uv)
  const off=source.texture(classic?data.skins.retro:data.skins.off,uv)
  const handle=new T.Group()
  handle.matrixAutoUpdate=false
  handle.matrix.set(...data.hand.offset)
  actor.joint(data.hand.joint).add(handle)
  const notes=data.notes&&local(mesh,data.notes.pose)
  const lines=data.giggle&&local(actor.joint('Head'),data.giggle.pose)
  const spray=particleSystems({root,source,data})
  const point=new T.Vector3(),q=new T.Quaternion(),scale=new T.Vector3()
  const inverse=new T.Matrix4(),localPose=new T.Matrix4()
  function emitter(node,id,age){
    node.updateWorldMatrix(true,false)
    inverse.copy(root.matrixWorld).invert()
    localPose.multiplyMatrices(inverse,node.matrixWorld).decompose(point,q,scale)
    return {id,serial:id,age,p:[...point,...q,...scale]}
  }
  signal.addEventListener('abort',()=>{
    root.add(mesh)
    handle.removeFromParent()
    lines?.removeFromParent()
    root.removeFromParent()
    release(root)
    on.dispose()
    off.dispose()
  },{once:true})
  return state=>{
    const parent=state.carrying?handle:root
    if(mesh.parent!==parent)parent.add(mesh)
    place(mesh,state.pose)
    mesh.visible=!state.hidden
    mesh.material[0].map=state.on&&!classic?on:off
    const particles=[]
    if(notes&&state.on)particles.push(emitter(notes,data.notes.id,state.time))
    if(lines&&state.giggle>0)particles.push(emitter(lines,data.giggle.id,1-state.giggle))
    spray({particles})
  }
}

export function schoolRadio({view,call,keys,signal,get,error,level,ids,classic,desk}){
  const original=new Set()
  let draw,loading,previous,active=false,latched
  function attach(joints){
    const link={attach(mesh){
      original.add(mesh)
      if(draw)mesh.visible=false
      mesh.userData.unregister=()=>original.delete(mesh)
    }}
    for(const id of ids)joints.set(id,link)
  }
  function load(){
    loading??=get('arcade/SchoolRadio',signal).then(r=>r.arrayBuffer()).then(packet).then(source=>{
      if(signal.aborted)return
      draw=radioArt(source,view().actor,level,classic,signal,desk)
      for(const mesh of original)mesh.visible=false
    }).catch(e=>{if(!signal.aborted)error(e)})
  }
  function key(code){
    return active&&(code==='KeyE'||code==='KeyR')
  }
  function inspect(dt,allowed){
    const {actor,pos,schoolView,camera,bag,blocked}=view()
    const press=keys.has('KeyR')||schoolView.secondaryHolding?'Y':
      keys.has('KeyE')||schoolView.holding?'A':''
    if(!press)latched=false
    const button=allowed&&active&&!latched?press:''
    const state=call('SchoolRadio',button,dt,pos.x,pos.y,pos.z,actor.root.rotation.y)
    if(!state)return false
    if(!draw)load()
    draw?.(state)
    if(previous&&previous.carrying!==state.carrying)bag.refresh()
    if(button&&!state.available)latched=true
    previous=state
    const prior=active
    active=false
    if(state.available&&allowed&&draw){
      const [toggle,carry]=state.choices
      const dx=toggle.at[0]-pos.x,dz=toggle.at[2]-pos.z
      if(!blocked(dx,dz,Math.hypot(dx,dz))){
        active=true
        schoolView.holdPrompt({...toggle,secondary:carry},camera)
      }
    }
    if(!active&&prior&&allowed)schoolView.holdPrompt()
    return active
  }
  return {attach,inspect,key,ready:()=>active}
}
