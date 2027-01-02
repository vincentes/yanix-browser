import * as T from './vendor/three.module.min.js'
import {packet,attributes,release} from './packet.js'

function local(parent,[,p,r,s],node=new T.Group()){
  node.position.fromArray(p)
  node.quaternion.fromArray(r)
  node.scale.fromArray(s)
  parent.add(node)
  return node
}

function attachKeys(source,owner,rig){
  const {read,data}=source
  const male=Number(owner.info.male)
  const model=data.models[male]
  rig.extend(source,data.poses[male+1])
  const hip=owner.proto.bones.findIndex(b=>b[1].split('/').at(-1)==='Hips')
  const root=local(rig.bones[hip],model.chain[0])
  const handle=local(root,model.chain[1])
  const ring=local(handle,model.chain[2])
  for(const part of model.parts){
    const geometry=attributes(new T.InterleavedBuffer(read(part.vertices,Float32Array),8))
    geometry.setIndex(new T.BufferAttribute(read(part.indices,Uint32Array),1))
    part.groups.forEach(([start,count],i)=>geometry.addGroup(start,count,i))
    const materials=part.materials.map(id=>{
      const [image,tint,uv]=data.materials[id]
      return new T.MeshLambertMaterial({map:source.texture(image,uv),side:T.DoubleSide,
        color:new T.Color().setRGB(...tint.slice(0,3),T.SRGBColorSpace)})
    })
    local(ring,part.local,new T.Mesh(geometry,materials))
  }

  // The bar belongs to a small world-space UIPanel attached to the key ring.
  const panel=local(handle,model.panel)
  let bar
  for(const w of model.widgets){
    const color=new T.Color().setRGB(...w.color.slice(0,3),T.SRGBColorSpace)
    const geom=new T.PlaneGeometry(w.w,w.h)
    geom.translate((1-w.pivot%3)*w.w/2,(Math.floor(w.pivot/3)-1)*w.h/2,0)
    const mesh=local(panel,w.local,new T.Mesh(geom,new T.MeshBasicMaterial({
      color,transparent:true,opacity:w.color[3],side:T.DoubleSide,depthWrite:false,
    })))
    if(w.fill){bar=mesh;mesh.renderOrder=2}
    else mesh.renderOrder=1
  }
  const anchor=new T.Vector3()
  return {
    rig,
    apply(state){
      if(state.dropped){
        if(root.parent!==rig.root.parent)rig.root.parent.add(root)
        root.position.fromArray(state.dropped).sub(handle.position)
        root.quaternion.identity()
      }else{
        if(root.parent!==rig.bones[hip])local(rig.bones[hip],model.chain[0],root)
        if(!owner.finished){
          if(state.role)rig.seek(state.role,state.motion,true)
          rig.root.rotation.y=state.angle
        }
      }
      root.visible=state.visible
      panel.visible=state.panel
      bar.scale.x=state.bar
      handle.getWorldPosition(anchor)
      return [anchor.x,anchor.y+(state.dropped ? .22 : -.15),-anchor.z]
    },
    dispose(){root.removeFromParent();release(root)}
  }
}

export function schoolPocket({call,get,signal,error,keys,view,launch,padlock}){
  const locks=new Set()
  let source,loading,gear,leader,prompt,locked=true,collecting=false
  function assets(){
    loading??=get('arcade/SchoolPocket',signal).then(r=>r.arrayBuffer()).then(packet).then(result=>{
      if(!signal.aborted)source=result
    }).catch(e=>{if(!signal.aborted)error(e)})
  }
  function attach(joints){
    const original=joints.get(padlock)
    if(!original)return
    joints.set(padlock,{attach(mesh){
      original.attach(mesh)
      locks.add(mesh);mesh.visible=locked
      const detach=mesh.userData.unregister
      mesh.userData.unregister=()=>{detach();locks.delete(mesh)}
    }})
  }
  function sync(state){
    if(state.pickup)view().schoolView.pickup(state.pickup)
    if(state.locked===locked)return
    locked=state.locked
    for(const mesh of locks)mesh.visible=locked
    view().doorSet.lock(state.door,locked)
  }
  function step(buttons,dt){
    const {actor,pos}=view()
    return call('SchoolPocket',buttons,dt,pos.x,pos.y,pos.z,actor.root.rotation.y)
  }
  function inspect(dt,allowed){
    const {actor,crowd,pos,camera,schoolView,blocked}=view()
    leader=crowd.people.find(p=>p.info.id===71)
    if(!leader?.rig||!leader.finished&&(!leader.rig.root.visible||
       Math.hypot(leader.x-pos.x,leader.y-pos.y,leader.z-pos.z)>15)){
      if(prompt)schoolView.holdPrompt()
      prompt=false
      return
    }
    if(!source){assets();if(!leader.finished)return}
    if(source&&gear?.rig!==leader.rig){
      gear?.dispose()
      gear=attachKeys(source,leader,leader.rig)
      actor.extend(source,source.data.poses[0])
    }
    const held=prompt&&allowed&&(keys.has('KeyR')||schoolView.holding)
    const state=step(held?'Y':'',dt)
    if(!state)return
    sync(state)
    if(state.dropped&&held)collecting=true
    if(!keys.has('KeyR'))collecting=false
    const at=gear?.apply(state)??(state.dropped&&[state.dropped[0],state.dropped[1]+.22,state.dropped[2]])
    const x=(state.dropped?.[0]??leader.x)-pos.x,z=(state.dropped?.[2]??leader.z)-pos.z
    prompt=!!at&&allowed&&state.available&&!blocked(x,z,Math.hypot(x,z))
    schoolView.holdPrompt(prompt?{label:state.label,button:'Y',key:'R',held:state.held,at}:null,camera)
    if(state.active){
      actor.group.visible=true
      launch()
    }
  }
  function tick(input,dt){
    const {actor,camera}=view()
    const state=step(input,dt)
    gear.apply(state)
    sync(state)
    camera.position.x+=state.position[0]-actor.root.position.x
    camera.position.y+=state.position[1]-actor.root.position.y
    camera.position.z-=state.position[2]-actor.root.position.z
    actor.root.position.fromArray(state.position)
    actor.root.rotation.y=state.position[3]
    actor.seek(state.clip,state.age,true)
    return state
  }
  signal.addEventListener('abort',()=>{gear?.dispose();locks.clear()},{once:true})
  return {attach,inspect,tick,canHold:()=>prompt||collecting&&keys.has('KeyR')}
}
