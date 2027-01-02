import * as T from './vendor/three.module.min.js'
import {effect} from './sound.js'
import {packet,release} from './packet.js'
import {place,model} from './school-props.js'
import {cleaningArt} from './school-cleanup.js'
import {particleSystems} from './arcade-particles.js'

function bucketArt(level,source,actor,signal){
  const {data}=source
  const root=new T.Group(),items=new Map()
  root.scale.z=-1
  root.userData.images=source.images
  level.add(root)
  const grip=new T.Group()
  grip.matrixAutoUpdate=false
  grip.matrix.set(...data.hand.offset)
  actor.joint(data.hand.joint).add(grip)
  const cleaning=cleaningArt({source,root,grip,actor})
  const spray=particleSystems({root,source,data})
  function item(key){
    if(!items.has(key)){
      const group=new T.Group()
      model(source,group,data.body)
      const water=model(source,group,data.water)
      for(const material of water.material)material.transparent=true
      items.set(key,{group,water,decorate:cleaning?.decorate(group)})
    }
    return items.get(key)
  }
  signal.addEventListener('abort',()=>{
    for(const {group} of items.values())root.add(group)
    cleaning?.detach()
    grip.removeFromParent()
    root.removeFromParent()
    release(root)
  },{once:true})
  function update(state,dt){
    const particles=[]
    cleaning?.update(state,particles,dt)
    for(const m of state.models){
      const {group,water,decorate}=item(m.key)
      const parent=m.state==='carried'?grip:root
      if(group.parent!==parent)parent.add(group)
      place(group,m.pose)
      group.scale.setScalar(m.scale)
      water.visible=m.opacity>.01
      water.scale.set(m.radius,1,m.radius)
      water.position.y=m.level
      for(const mat of water.material)mat.opacity=m.opacity
      decorate?.(m,particles,dt)
      if(m.spray){
        const add=(ids,p)=>ids.forEach(id=>particles.push({id,p:[...p,1,1,1],serial:m.key*65536+id,age:m.age}))
        add(data.spill,m.spray)
        if(m.hit)add(data.splash,[m.spray[0],(m.ground??0)+1.5,m.spray[2],0,0,0,1])
      }
    }
    spray({particles})
  }
  return {update,point:()=>cleaning?.point(),contact:()=>cleaning?.contact()??[]}
}

export function schoolWater({view,call,keys,signal,get,error,level,ids}){
  const original=new Set()
  let draw,loading,previous,active,keyHeld,extra
  let trapState=''
  const controls={E:'A',R:'Y',Q:'B'}
  function attach(joints){
    const link={attach(mesh){
      original.add(mesh)
      if(draw)mesh.visible=false
      mesh.userData.unregister=()=>original.delete(mesh)
    }}
    for(const id of ids.flat())joints.set(id,link)
  }
  function load(){
    loading??=get('arcade/SchoolBucket',signal).then(r=>r.arrayBuffer()).then(packet).then(source=>{
      if(signal.aborted)return
      draw=bucketArt(level,source,view().actor,signal)
      for(const mesh of original)mesh.visible=false
    }).catch(e=>{if(!signal.aborted)error(e)})
  }
  function key(code){
    return active&&code==='Key'+active||extra&&code==='KeyE'||previous?.dip?.busy&&['KeyE','KeyQ','KeyR','KeyF','Digit1','Digit2','Digit3','Digit4','Digit5','Digit6'].includes(code)
  }
  function gameAction(){
    const dip=previous?.dip
    if(!dip?.busy)return
    const {actor,pos}=view()
    actor.play(dip.clip,.1,dip.time)
    actor.actions.get(dip.clip)?.setEffectiveTimeScale(2)
    return {position:pos.toArray(),yaw:dip.yaw,busy:true,clip:dip.clip}
  }
  function inspect(dt,allowed){
    const {actor,camera,schoolView,blocked,pos,doorSet,bag}=view()
    const primary=active&&(keys.has('Key'+active)||schoolView.holding)
    const secondary=extra&&(keys.has('KeyE')||schoolView.secondaryHolding)
    if(keyHeld&&!keys.has(keyHeld)&&!schoolView.holding&&!schoolView.secondaryHolding)keyHeld=null
    const prior=active
    const request=allowed&&!keyHeld&&!previous?.dip?.busy?(secondary?'A':primary?controls[active]:''):''
    const state=call('SchoolCleaning',request,dt,pos.x,pos.y,pos.z,actor.root.rotation.y,draw?.contact()??[])
    if(!state)return false
    const near=([x,y,z])=>Math.hypot(x-pos.x,y-pos.y,z-pos.z)<13
    if(!draw&&(state.models.some(m=>m.state!=='ground'||near(m.pose))||
      state.cleaners.some(m=>m.held||near(m.at))))load()
    if(previous){
      for(const m of state.models){
        if(!m.spray)continue
        const old=previous.models.find(p=>p.key===m.key)
        const start=!old?.spray||m.age<old.age
        if(start)effect('spill',{at:m.spray})
        if(m.hit&&(start||!old.hit))effect('drench',{at:[m.spray[0],m.ground??0,m.spray[2]]})
      }
    }
    draw?.update(state,dt)
    if(state.dip?.splash)effect('dipMop',{at:state.dip.splash})
    if(state.sweeping||previous?.sweeping){
      const at=draw?.contact().slice(0,3)
      effect('sweepMop',{at:at?.length?at:pos.toArray(),active:state.sweeping})
    }
    const traps=state.traps.join(',')
    if(traps!==trapState){doorSet.traps(state.traps);trapState=traps}
    if(state.changed)doorSet.sync(state.changed)
    if(previous&&(previous.carrying!==state.carrying||previous.cleaner!==state.cleaner||
      previous.sweeping!==state.sweeping||!!previous.dip?.busy!==!!state.dip?.busy||state.changedGear))bag.refresh()
    if(request&&(secondary?!state.extra:!state.available&&!(active==='E'&&state.extra)))keyHeld='Key'+(secondary?'E':active)
    previous=state
    active=null
    extra=false
    let choice
    if(state.available&&allowed&&draw){
      const [x,,z]=state.at,dx=x-pos.x,dz=z-pos.z
      if(state.key==='Q'||!blocked(dx,dz,Math.hypot(dx,dz))){
        choice={at:state.at,key:state.key,button:state.key==='E'?'':controls[state.key],
          label:state.label,held:state.held}
      }
    }
    if(state.extra?.label&&allowed&&draw&&choice?.key!=='E'){
      // When the held mop and a nearby item both show an action, place
      // the second prompt under the first at the bucket's button spacing.
      const at=state.extra.at??(choice?[choice.at[0],choice.at[1]-.25,choice.at[2]]:draw.point())
      if(at){
        const prompt={key:'E',label:state.extra.label,held:state.extra.held,at}
        if(choice){choice.secondary=prompt;extra=true}
        else choice=prompt
      }
    }
    if(choice){
      active=choice.key
      schoolView.holdPrompt(choice,camera)
    }else if(prior&&allowed)schoolView.holdPrompt()
    return !!active||!!state.dip?.busy
  }
  signal.addEventListener('abort',()=>{
    if(previous?.sweeping)effect('sweepMop',{active:false})
  },{once:true})
  function reservedKeys(){
    if(!active||previous?.dip?.busy||previous?.sweeping)return
    return extra?['Key'+active,'KeyE']:['Key'+active]
  }
  return {attach,inspect,key,gameAction,reservedKeys,ready:()=>!!active||!!previous?.dip?.busy}
}
