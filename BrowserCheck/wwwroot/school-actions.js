import * as T from './vendor/three.module.min.js'
import {particleSystems} from './arcade-particles.js'
import {makeRig} from './actors.js'
import {release} from './packet.js'
import {model} from './school-props.js'
import {evidenceProps} from './school-evidence.js'
import {schoolPools} from './school-pools.js'
import {effect} from './sound.js'

// Reuse the live rigs, environment and controller-selected timelines.
export function schoolActions(source,{actor,crowd,bag,call,level,canvas,signal,notify}){
  const {data}=source
  const root=new T.Group()
  root.scale.z=-1
  root.userData.images=source.images
  level.add(root)
  signal.addEventListener('abort',()=>release(root),{once:true})
  const emitters=Object.keys(data.particles).map(Number)
  const particles=particleSystems({root,source,data})
  const durations=Object.fromEntries(Object.entries(data.poses[0].clips).map(([name,clip])=>[name,clip[0]]))
  actor.extend(source,data.poses[0])
  const evidence=evidenceProps(source,root,actor)
  const pairs=new Map()
  function roofShoes(rows){
    if(!data.roofShoes)return
    for(const pair of pairs.values())pair.visible=false
    for(const row of rows){
      let pair=pairs.get(row.id)
      if(!pair){
        pair=new T.Group()
        for(const part of data.roofShoes)model(source,pair,part)
        root.add(pair)
        pairs.set(row.id,pair)
      }
      pair.visible=true
      pair.position.fromArray(row.position)
      pair.rotation.y=row.yaw
      for(const [i,part] of data.roofShoes.entries()){
        if(part.note)pair.children[i].visible=row.note
      }
    }
  }
  let unit,restTime=0
  function robot(state,pos,dt){
    const model=data.robot
    const resting=state?.stage===0
    const at=resting?model?.bench:state?.at
    if(!model||!at||(!resting&&!state.active)||Math.abs(at[1]-pos.y)>5||
       (at[0]-pos.x)**2+(at[2]-pos.z)**2>32*32){
      if(unit)unit.root.visible=false
      return
    }
    // The unassembled and active versions share one rig. Allocate it only
    // when the lab or the walking actor is close enough to be visible.
    if(!unit){
      unit=makeRig(source,model)
      root.add(unit.root)
    }
    unit.root.visible=true
    unit.root.position.fromArray(at)
    unit.root.rotation.y=resting?at[3]:state.yaw
    if(resting)restTime+=dt
    unit.seek(resting?model.sleep:state.clip,resting?restTime:state.time,resting||state.phase===0)
    const head=unit.bones[model.head]
    if(state.phase===4||state.phase===5)head.scale.setScalar(0)
    else head.scale.fromArray(model.bones[model.head][4])
  }
  function laugh(pos){
    const start=call('Giggle',pos.x,pos.y,pos.z,0)
    if(!start.active)return
    canvas.dataset.listeners=start.listeners
    canvas.dataset.clip=start.clip
    let press=false,prior=start.clip
    // Only successive RB presses advance the laugh. A sustained press
    // before the first giggle belongs to the vision controller.
    return {
      press(){press=true},
      tick(dt){
        const pulse=press
        press=false
        const state=call('LaughStep',pulse,dt)
        if(!state.active)return true
        if(state.listeners)canvas.dataset.listeners=state.listeners
        if(prior!==state.clip){
          prior=canvas.dataset.clip=state.clip
        }
        actor.seek(state.clip,state.age,true)
        return false
      }
    }
  }
  function encounter(person,pos,witnesses,camera,clearance,finish){
    const rig=crowd.show(person)
    rig.extend(source,data.poses[1+Number(person.info.male)])
    const result=call('EncounterMotion',person.info.id,witnesses,durations)
    if(result.blocked){notify(result.message||'Out of reach.');return}
    if(result.defended)return
    const {clip,reply,spacing}=result.motion
    const yaw=Math.atan2(person.x-pos.x,person.z-pos.z)
    const forward=new T.Vector3(Math.sin(yaw),0,Math.cos(yaw))
    const target=new T.Vector3(person.x,person.y,person.z)
    const end=pos.clone().addScaledVector(forward,spacing)
    const focus=pos.clone().addScaledVector(forward,spacing*.5)
    focus.y+=1
    const lens=camera.fov
    const angles=[yaw-1.12,yaw+1.12,yaw]
    const angle=angles.sort((a,b)=>clearance(focus,b)-clearance(focus,a))[0]
    const range=Math.max(.65,clearance(focus,angle))
    const bursts=[]
    actor.group.visible=true
    actor.root.position.copy(pos)
    actor.root.rotation.y=yaw
    rig.root.rotation.y=yaw+(result.motion.rear?0:Math.PI)
    canvas.dataset.clip=clip
    canvas.dataset.reaction=reply
    canvas.dataset.impacts=0
    camera.fov=56
    camera.updateProjectionMatrix()
    let repeat=false
    const again={key:'KeyF',button:'X',label:'Repeat',caption:'Repeat',hold:0,target:person.info.id,
      at:[focus.x,focus.y+.25,focus.z],action:()=>{repeat=true}}
    function step(dt){
      const {age,time,impacts,complete,tool,repeatAvailable}=repeat?
        call('EncounterStepInput',dt,true):call('EncounterStep',dt)
      repeat=false
      step.prompt=repeatAvailable?again:undefined
      rig.root.visible=true
      rig.root.position.lerpVectors(target,end,T.MathUtils.smoothstep(age,0,.2))
      actor.seek(clip,time)
      rig.seek(reply,time)
      bag.animateTool(tool,!!complete)
      while(bursts.length<impacts){
        const weapon=bag.weapon??actor.joint('RightHand')
        const point=weapon.getWorldPosition(new T.Vector3())
        point.addScaledVector(weapon.getWorldDirection(new T.Vector3()),.1)
        bursts.push({start:age,p:[point.x,point.y,-point.z,0,0,0,1,1,1,1]})
        canvas.dataset.impacts=bursts.length
        effect('impact')
      }
      particles({particles:bursts.flatMap(({start,p},n)=>age-start>.65?[]:
        emitters.map(id=>({id,serial:n*65536+id,age:age-start,p})))})
      camera.position.set(focus.x-range*Math.sin(angle),focus.y+range*.28,-focus.z+range*Math.cos(angle))
      camera.lookAt(focus.x,focus.y,-focus.z)
      if(!complete)return false
      particles({particles:[]})
      person.finished=true
      person.fallen=true
      delete canvas.dataset.reaction
      camera.fov=lens
      camera.updateProjectionMatrix()
      finish(complete,yaw)
      return true
    }
    return step
  }
  function restore(fallen){
    for(const {id,position:[x,y,z],yaw,clip,time} of fallen??[]){
      const person=crowd.people.find(p=>p.info.id===id)
      if(!person)continue
      const rig=crowd.show(person)
      rig.extend(source,data.poses[1+Number(person.info.male)])
      rig.setProps([])
      rig.root.position.set(x,y,z)
      rig.root.rotation.y=yaw
      if(clip)rig.seek(clip,time)
      Object.assign(person,{x,y,z,angle:yaw,finished:true,fallen:true})
    }
  }
  return {laugh,encounter,restore,robot,roofShoes,parts:evidence.update,placeHeld:evidence.draw,pools:schoolPools(source,root,signal,call)}
}
