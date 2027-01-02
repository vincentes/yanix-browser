import * as T from './vendor/three.module.min.js'
import {FallenRig} from './fallen-motion.js'

// School geometry is streamed in world space. Transform each original mesh
// around its own hinge and apply the current pose to late-arriving chunks.
export function joint(){
  const nodes=new Map(),change=new T.Matrix4()
  let visible=true,occluded=false
  function apply(node,base){
    node.matrix.multiplyMatrices(change,base)
    node.matrixWorldNeedsUpdate=true
    node.visible=visible&&!occluded
  }
  return {
    attach(node){
      node.matrixAutoUpdate=false
      nodes.set(node,node.matrix.clone())
      apply(node,nodes.get(node))
      node.userData.unregister=()=>nodes.delete(node)
    },
    occlude(value){
      if(value===occluded)return
      occluded=value
      for(const node of nodes.keys())node.visible=visible&&!occluded
    },
    move(matrix,show=true){
      if(visible===show&&change.equals(matrix))return
      change.copy(matrix)
      visible=show
      nodes.forEach((base,node)=>apply(node,base))
    }
  }
}

const keys=['KeyE','KeyQ','KeyF','KeyR'],buttons=['','B','X','Y']
const up=new T.Vector3(0,1,0)
const partAt=(bone,offset=new T.Vector3())=>{
  bone.localToWorld(offset)
  offset.z=-offset.z
  return offset
}
const bone=(p,name)=>p.rig.bones[p.proto.bones.findIndex(b=>b[1].split('/').pop()===name)]
const rad=T.MathUtils.degToRad
const point=(x,y,z)=>new T.Vector3(x,y,z)

export function schoolHandling({settings,classic,bag,call,canvas,geometry,clearGuide,notify}){
  const spec=settings.handling
  if(!spec)return
  const stations=Object.entries(spec.stations).filter(([,s])=>s.classic==null||!!s.classic===!!classic)
    .map(([id,s])=>({...s,id:Number(id)}))
  const parts=new Map(),identity=new T.Matrix4()
  const attachments=new Map()
  let actor,crowd,source,hand,armed,active,previous,reset=false
  function bind(joints){
    for(const station of stations){
      function attach(name,ids){
        const part=joint()
        for(const id of ids)if(!joints.has(id))joints.set(id,part)
        parts.set(station.id+name,part)
        return part
      }
      for(const [key,part] of Object.entries(station.doors)){
        const panel=attach(key,part.ids)
        panel.parent=new T.Matrix4().set(...part.parent)
        panel.inverse=new T.Matrix4().set(...part.pivot).invert()
        panel.scale=point(...part.scale)
      }
      if(station.cover)attach('cover',[station.cover])
      if(station.plants)attach('plants',[station.plants])
    }
  }
  function moveParts(state){
    const updated=new Set()
    for(const {id,poses} of state.parts){
      for(const {name,move,rotation} of poses){
        const panel=parts.get(id+name)
        if(!panel)continue
        const [x,y,z]=rotation.map(rad)
        const turn=new T.Quaternion().setFromEuler(new T.Euler(x,y,z,'YXZ'))
        const pose=new T.Matrix4().compose(point(...move),turn,panel.scale)
        panel.move(pose.premultiply(panel.parent).multiply(panel.inverse))
        updated.add(panel)
      }
    }
    for(const {id,at} of state.covers){
      const part=parts.get(id+'cover')
      if(!part)continue
      const delta=point(...at).sub(point(...spec.stations[id].at))
      part.move(new T.Matrix4().makeTranslation(delta.x,delta.y,delta.z))
      updated.add(part)
    }
    for(const {id} of state.holes){
      const plants=parts.get(id+'plants')
      plants?.move(identity,false)
      updated.add(plants)
    }
    for(const item of previous??[])if(item&&!updated.has(item))item.move(identity)
    previous=updated
  }
  function bodyRig(person){
    const rig=person.rig??crowd.show(person)
    const gender=Number(person.info.male)
    let record=attachments.get(person.info.id)
    if(!record||record.rig!==rig){
      rig.extend(source,source.data.poses[1+gender])
      const {RagdollScript:fields,handling}=settings.templates[gender]
      const limbs=handling.limbs.map(name=>bone(person,name))
      const nodes=handling.skeleton.parts.map(part=>bone(person,part.name))
      record={rig,limbs,nodes,fields,handling,velocity:new T.Vector3()}
      attachments.set(person.info.id,record)
    }
    return record
  }
  function motionFrame(dt){
    const extra=[]
    const held=attachments.get(active?.held)
    if(held?.carried)partAt(held.nodes[0]).toArray(extra)
    let scene
    for(const body of active?.bodies??[]){
      const record=attachments.get(body.id),motion=record?.dynamic?.motion
      if(!motion||!body.physics)continue
      let handle
      if(body.id===active.held&&active.dragging&&hand){
        const {x,y,z}=record.fields.LimbAnchor[body.limb]
        handle={index:body.limb,point:partAt(hand,point(...spec.anchor).applyMatrix4(armed)),
          anchor:point(x,y,z),k:spec.spring,tolerance:spec.tolerance}
      }else if(motion.sleeping)continue
      scene??=geometry()
      motion.step(dt,scene,handle)
      const hip=motion.origin(motion.hips,new T.Vector3())
      const floor=scene.height.below(hip.x,hip.z,hip.y+.1)??0
      extra.push(body.id,hip.x,hip.y,hip.z,floor)
      motion.snapshot(extra)
    }
    return extra
  }
  function sample(person,body,dt){
    const record=bodyRig(person)
    const {rig,fields,handling}=record
    person.hip=body.visible?body.hip:null
    const held=body.id===active.held
    const carried=held&&(!active.dragging||!!active.phase)
    const pos=rig.root.position
    if(record.dynamic&&(!body.physics||carried)){
      record.dynamic.release()
      record.dynamic=null
    }
    if(!body.visible){
      record.hidden=true
      record.carried=person.fallen=false
      rig.root.visible=false
      return
    }
    person.fallen=true
    if(carried){
      if(record.carried&&dt>0)record.velocity.subVectors(actor.root.position,pos).divideScalar(dt).clampLength(0,5)
      else record.velocity.setScalar(0)
      pos.copy(actor.root.position)
      rig.root.rotation.y=actor.root.rotation.y
      const clip=canvas.dataset.clip
      const role=clip==='f02_carryLiftA_00'?'LiftAnim':clip==='f02_carryDisposeA_00'?'DumpedAnim':
        clip==='f02_rooftopDumping_00'?'RoofDumpAnim':clip==='f02_carryRunA_00'?'RunAnim':
        clip==='f02_carryWalkA_00'?'WalkAnim':'IdleAnim'
      rig.seek(fields[role],actor.actions.get(clip)?.time??0)
      if(person.info.male){
        const pelvis=bone(person,'PelvisRoot')
        if(pelvis)pelvis.position.y=.2
      }
    }else{
      if(!record.dynamic){
        // Keep the last carry pose at release. A roof throw has its own
        // release key at frame 40, even when resuming partway down.
        if(body.airborne){
          rig.root.rotation.y=body.yaw
          pos.fromArray(body.at).add(point(0,.3,0)).sub(point(...handling.release.offset).applyAxisAngle(up,body.yaw))
          rig.seek(fields.RoofDumpAnim,4/3)
          record.velocity.fromArray(body.flight)
        }else if(!record.carried||!body.physics){
          pos.fromArray(body.at)
          rig.root.rotation.y=body.yaw
          if((record.hidden||record.carried)&&body.rest)rig.seek(body.rest,body.time)
          record.velocity.setScalar(0)
        }
        if(body.physics)record.dynamic=new FallenRig(handling.skeleton,record.nodes,record.velocity,body.motion)
      }
      pos.fromArray(body.at)
      rig.root.rotation.y=body.yaw
      record.dynamic?.draw()
    }
    record.hidden=false
    record.carried=carried
    Object.assign(person,{x:body.at[0],y:body.at[1],z:body.at[2],angle:body.yaw})
  }
  function sync(result){
    if(!result)return
    if(active?.held!==result.held||active?.dragging!==result.dragging||!!active?.action!==!!result.action){
      reset=true
    }
    active=result
    moveParts(result)
  }
  function invoke(id,index,dt,pos,extra=[]){
    return call('Handling',id,index,dt,[pos.x,pos.y,pos.z,actor.root.rotation.y,...extra])
  }
  function prompt(index,text,target,at,pos,person){
    return {key:keys[index],button:buttons[index],hold:.5,target,caption:text,label:text,at,
      action(){
        clearGuide()
        const extra=person?bodyRig(person).limbs.flatMap(node=>node?partAt(node).toArray():[person.x,person.y,person.z]):[]
        const next=invoke(target,index,0,pos,extra)
        if(!next)return
        sync(next)
        bag.refresh()
        if(next.message)notify(next.message)
      }}
  }
  function nearest(pos){
    if(active?.action)return
    const candidates=[]
    for(const s of stations){
      const [x,y,z]=s.at,dist=Math.hypot(x-pos.x,y-pos.y,z-pos.z)
      if(s.bounds){
        if(!active?.carrying||pos.x<s.bounds[0][0]||pos.x>s.bounds[1][0]||pos.z<s.bounds[0][2]||pos.z>s.bounds[1][2]||Math.abs(y-pos.y)>.01)continue
      }else if(dist>s.Prompt.MinimumDistance+.02)continue
      candidates.push({s,dist})
    }
    const list=[]
    for(const {s} of candidates.sort((a,b)=>a.dist-b.dist)){
      const near=invoke(s.id,-1,0,pos)?.near
      if(!near)continue
      for(const {index,text} of near.choices){
        const [x,y,z]=near.at
        const at=s.bounds?[pos.x,pos.y+1.66666,pos.z]:[x,y+(s.Prompt.OffsetY[index]||.9),z]
        list.push(prompt(index,text,s.id,at,pos))
      }
      break
    }
    if(!list.length&&active?.bodies.length){
      let focus,closest=Infinity
      for(const b of active.bodies){
        if(!b.visible||!b.drag&&!b.lift||active.held&&active.held!==b.id)continue
        const person=crowd.people.find(p=>p.info.id===b.id)
        if(!person)continue
        const template=settings.templates[Number(person.info.male)].handling.prompt
        const dist=point(...b.at).distanceTo(pos)
        if(dist>template.MinimumDistance+.02&&b.id!==active.held||dist>=closest)continue
        focus={b,person,template};closest=dist
      }
      if(focus){
        const {b,person,template}=focus
        for(const i of [1,3]){
          const text=i===1?b.drag:b.lift
          if(!text)continue
          const [x,y,z]=b.hip
          list.push(prompt(i,text,b.id,[x,y+template.OffsetY[i],z],pos,person))
        }
      }
    }
    if(!list.length)return
    const [first,...alternates]=list
    return {...first,alternates}
  }
  function step(dt,pos){
    if(!active?.action&&!active?.parts.length&&!active?.covers.length&&!active?.holes.length&&
       !active?.bodies.some(b=>b.visible)&&!crowd.people.some(p=>p.fallen))return
    sync(invoke(0,-1,dt,pos,motionFrame(dt)))
    if(!active)return
    if(active.action)return {...active.action,busy:true,handling:true}
    if(reset){
      reset=false
      const move=call('Move',pos.x,pos.y,pos.z,actor.root.rotation.y,0,0,false,0)
      return {position:pos.toArray(),yaw:actor.root.rotation.y,clip:move[3]}
    }
  }
  function draw(dt){
    if(!active)return
    for(const body of active.bodies){
      const person=crowd.people.find(p=>p.info.id===body.id)
      if(person)sample(person,body,dt)
    }
  }
  function restore(pos){
    attachments.clear()
    active=undefined
    sync(invoke(0,-1,0,pos))
    draw(0)
  }
  function init(player,students,tracks){
    actor=player;crowd=students;source=tracks
    hand=actor.joint(settings.hands[0].joint)
    armed=new T.Matrix4().set(...settings.hands[0].offset)
  }
  return {bind,init,restore,step,draw,nearest,refresh(pos){sync(invoke(0,-1,0,pos))},get busy(){return !!active?.action}}
}
