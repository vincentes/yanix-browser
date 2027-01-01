import * as T from './vendor/three.module.min.js'
import {effect} from './sound.js'
import {model,local} from './school-props.js'

// Water and cleaning equipment share a scene root, hand pivots and emitters.
// Convert all renderer coordinates back into the school's positive-Z space.
export function cleaningArt({source,root,grip,actor}){
  const art=source.data.cleaning
  if(!art)return
  const tools=new Map(),sparks=new Map(),splashes=[]
  const vector=new T.Vector3(),size=new T.Vector3(),rotation=new T.Quaternion()
  const identity=new T.Quaternion(),relative=new T.Matrix4(),inverse=new T.Matrix4()
  const left=new T.Group()
  left.matrixAutoUpdate=false
  left.matrix.set(...art.left.offset)
  actor.joint(art.left.joint).add(left)
  let serial=0,held,contact
  function world(node){
    node.updateWorldMatrix(true,false)
    return relative.multiplyMatrices(inverse,node.matrixWorld)
  }
  function make(m){
    const group=new T.Group(),parts=new Map()
    function add(node,part){
      const obj=model(source,node,part)
      obj.name=part.name||''
      parts.set(part.id,obj)
      for(const child of part.children??[])add(obj,child)
      return obj
    }
    if(m.model==='washer')return {group,door:add(group,art.washer.Door),drum:add(group,art.washer.Tumbler)}
    const body=add(group,art.tools[m.model])
    body.position.setScalar(0)
    body.quaternion.identity()
    body.scale.setScalar(1)
    const pivot=new T.Matrix4().set(...art.pivots[m.id])
    pivot.decompose(group.position,group.quaternion,group.scale)
    const head=parts.get(art.head),blood=parts.get(art.blood)
    if(blood)for(const mat of blood.material){mat.transparent=true;mat.depthWrite=false}
    const spark=head&&local(group,art.mopSpark[1])
    // Fit each dropped mesh's support plane. The long mop rests on its side.
    const tilt=head?Math.PI/2:0
    group.position.setScalar(0)
    group.rotation.set(tilt,0,0,'YXZ')
    const lift=-new T.Box3().setFromObject(group,true).min.y
    return {group,parts,pivot,tilt,lift,head,blood,spark,lens:group.getObjectByName('RobotLens')}
  }
  function position(entry,m,dt){
    const {group,pivot,lift,tilt}=entry
    const parent=m.held?(m.left?left:grip):root
    if(m.held){
      entry.fall=null
      group.position.fromArray(m.hold)
      group.rotation.set(...m.turn.map(T.MathUtils.degToRad),'YXZ')
    }else if(m.home){
      entry.fall=null
      pivot.decompose(group.position,group.quaternion,group.scale)
    }else{
      if(group.parent&&group.parent!==root&&m.active){
        const from=new T.Vector3(),angle=new T.Quaternion()
        world(group).decompose(from,angle,size)
        const delay=T.MathUtils.clamp(Math.sqrt(2*Math.max(0,from.y-m.at[1]-lift)/9.81),.1,.8)
        entry.fall={from,angle,delay,time:0}
        effect('drop',{at:m.at,delay})
      }
      group.position.fromArray(m.at)
      group.position.y+=lift
      group.rotation.set(tilt,m.yaw,0,'YXZ')
      const fall=entry.fall
      if(fall){
        fall.time+=dt
        const t=Math.min(1,fall.time/fall.delay)
        group.position.lerp(fall.from,1-t*t)
        group.quaternion.slerp(fall.angle,1-t)
        if(t>=1)entry.fall=null
      }
    }
    if(group.parent!==parent)parent.add(group)
  }
  function emitter(id,key,node,active,particles,dt){
    if(!active){sparks.delete(key);return}
    const age=(sparks.get(key)??0)+dt
    sparks.set(key,age)
    world(node).decompose(vector,rotation,size)
    particles.push({id,serial:key,age,p:[...vector,...rotation,...size]})
  }
  function decorate(group){
    const spark=local(group,art.bucketSpark[1])
    const surfaces=['Blood','Gas','Brown'].map(key=>{
      const part=model(source,group,art.fluids[key])
      for(const mat of part.material){mat.transparent=true;mat.depthWrite=false}
      return part
    })
    return (m,particles,dt)=>{
      for(const [i,obj] of surfaces.entries()){
        const [alpha,y,r]=m.fluids[i]
        obj.visible=alpha>.01
        if(!obj.visible)continue
        obj.position.y=y
        obj.scale.set(r,1,r)
        for(const mat of obj.material)mat.opacity=alpha
      }
      emitter(art.bucketSpark[0],m.key,spark,m.bleached&&m.full,particles,dt)
    }
  }
  function mopHead({head,blood,spark},m,sweeping,dt,particles){
    blood.visible=m.blood>.01
    if(blood.visible)for(const mat of blood.material)mat.opacity=m.blood
    if(m.held&&sweeping){
      // MopScript tilts the head to the floor in its parent's local frame.
      world(head.parent).decompose(vector,rotation,size)
      vector.set(0,-1,0).applyQuaternion(rotation.invert())
      head.rotation.set(Math.PI/2-Math.asin(T.MathUtils.clamp(vector.y,-1,1)),
        Math.atan2(vector.x,vector.z),Math.PI,'YXZ')
      const matrix=world(head)
      matrix.decompose(vector,rotation,size)
      vector.fromArray(art.center).applyMatrix4(matrix)
      size.multiplyScalar(.5).multiply(new T.Vector3(...art.size))
      contact=[...vector,...size,...rotation]
    }else head.quaternion.slerp(identity,Math.min(1,dt*10))
    emitter(art.mopSpark[0],m.id,spark,m.spark&&m.active,particles,dt)
  }
  function update(state,particles,dt){
    root.updateWorldMatrix(true,false)
    inverse.copy(root.matrixWorld).invert()
    contact=held=null
    for(const m of state.cleaners){
      if(!tools.has(m.id))tools.set(m.id,make(m))
      const entry=tools.get(m.id),{group}=entry
      if(m.model==='washer'){
        if(!group.parent)root.add(group)
        group.position.fromArray(m.at)
        group.rotation.y=m.yaw
        entry.door.rotation.y=T.MathUtils.degToRad(m.rotation)
        if(m.washing)entry.drum.rotateZ(dt*Math.PI*2)
        continue
      }
      group.visible=m.active||m.held
      position(entry,m,dt)
      if(entry.head)mopHead(entry,m,state.sweeping,dt,particles)
      if(entry.lens)entry.lens.visible=m.lens
      if(m.model==='uniform')for(const [id,obj] of entry.parts){
        if(art.uniforms.includes(id))obj.visible=id===art.uniforms[m.uniform]
      }
      if(m.held)held=group
    }
    if(state.dip?.splash){
      const q=rotation.setFromEuler(new T.Euler(-Math.PI/2,state.dip.yaw,0,'YXZ'))
      const p=[...state.dip.splash,...q,1,1,1]
      for(const id of art.dip)splashes.push({id,p,serial:++serial,age:0})
    }
    for(let i=splashes.length-1;i>=0;i--){
      const part=splashes[i]
      part.age+=dt
      if(part.age<2)particles.push(part)
      else splashes.splice(i,1)
    }
  }
  function detach(){
    for(const {group} of tools.values())if(group.parent!==root)root.add(group)
    left.removeFromParent()
  }
  function point(){
    if(!held)return
    return vector.setFromMatrixPosition(world(held)).toArray()
  }
  return {decorate,update,detach,point,contact:()=>contact??[]}
}
