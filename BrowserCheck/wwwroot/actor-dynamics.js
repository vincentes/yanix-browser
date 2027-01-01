import * as T from './vendor/three.module.min.js'

// Only simulate chains that influence a worn skin. A rig can hold several
// dozen mutually exclusive haircuts and unweighted helper joints.
const weighted=new WeakMap()
function affected(meshes){
  const result=new Set()
  for(const mesh of meshes){
    if(!mesh.isSkinnedMesh)continue
    const geometry=mesh.geometry
    if(!weighted.has(geometry)){
      const indices=geometry.attributes.skinIndex.array
      const weights=geometry.attributes.skinWeight.array
      const used=new Set()
      for(let i=0;i<indices.length;i++)if(weights[i]>0)used.add(indices[i])
      weighted.set(geometry,[...used])
    }
    for(const i of weighted.get(geometry)){
      let node=mesh.skeleton.bones[i]
      while(node?.isBone&&!result.has(node)){
        result.add(node)
        node=node.parent
      }
    }
  }
  return result
}

const V=T.Vector3,Q=T.Quaternion,M=T.Matrix4
const delta=new V(),goal=new V(),axis=new V(),point=new V(),drift=new V(),force=new V()
const from=new V(),to=new V(),q=new Q(),inverse=new M()

function updateFrame(frame){
  const {joint,parent,matrix}=frame
  matrix.compose(joint.position,joint.quaternion,joint.scale)
  if(parent)matrix.premultiply(parent.matrix)
}

function capsule([index,a,b,radius,bound],state){
  const start=new V().fromArray(a),end=new V().fromArray(b)
  return {state:state(index),start,end,radius,bound,a:new V(),ab:new V()}
}
function prepare(c){
  const matrix=c.state.matrix
  c.a.copy(c.start).applyMatrix4(matrix)
  c.ab.copy(c.end).applyMatrix4(matrix).sub(c.a)
  c.radiusNow=c.radius*axis.setFromMatrixColumn(matrix,0).length()
  c.length=c.ab.lengthSq()
}
function project(c,p,radius){
  point.subVectors(p,c.a)
  if(c.length>1e-12)point.addScaledVector(c.ab,-T.MathUtils.clamp(point.dot(c.ab)/c.length,0,1))
  const distance=point.lengthSq()
  const limit=c.bound?Math.max(0,c.radiusNow-radius):c.radiusNow+radius
  if(distance>1e-12&&(c.bound?distance>limit*limit:distance<limit*limit))
    p.addScaledVector(point,limit/Math.sqrt(distance)-1)
}

// DynamicBone runs after the clip mixer. Work in the original left-handed
// scene coordinates, before the view's z reflection, so gravity, collisions
// and the direction of turns all agree with the serialized rig.
function advance(chain,dt,breeze,exposure){
  const {particles,settings,walls}=chain
  const {inertia,damping,stiffness,elasticity,rate,cloth}=settings
  const owner=chain.owner.matrix
  const root=particles[0].frame.matrix
  const scale=axis.setFromMatrixColumn(owner,0).length()
  const radius=settings.radius*scale
  drift.setFromMatrixPosition(owner).sub(chain.previous)
  chain.previous.setFromMatrixPosition(owner)
  const reset=!chain.active||dt>.25||drift.lengthSq()>1.5
  for(const p of particles){
    if(p.frame)p.pose.setFromMatrixPosition(p.frame.matrix)
    else p.pose.copy(p.offset).applyMatrix4(p.parent.frame.matrix)
    if(p.parent){
      p.direction.subVectors(p.pose,p.parent.pose)
      p.length=p.direction.length()
    }
    if(reset){
      p.last.copy(p.pose)
      p.position.copy(p.pose)
    }
  }
  if(reset){
    chain.active=true
    chain.clock=0
    chain.pending.set(0,0,0)
    if(chain.gravity.lengthSq()){
      q.setFromRotationMatrix(inverse.extractRotation(root)).invert()
      chain.localGravity.copy(chain.gravity).applyQuaternion(q)
    }
    return
  }
  force.copy(chain.gravity)
  if(force.lengthSq()){
    q.setFromRotationMatrix(inverse.extractRotation(root))
    point.copy(chain.localGravity).applyQuaternion(q)
    axis.copy(force).normalize()
    force.addScaledVector(axis,-Math.max(0,point.dot(axis))).multiplyScalar(scale)
  }
  // Wind is an input to the fixed-step solver. Stiffness, collisions
  // and the original garment limits still constrain the resulting pose.
  if(exposure>0){
    const push=exposure*(cloth?.00017:.0014)*scale
    force.x+=breeze.x*push
    force.z+=breeze.y*push
  }
  chain.clock+=dt
  const ticks=rate>0?Math.floor(chain.clock*rate+1e-7):1
  chain.clock=rate>0&&ticks<3?chain.clock-ticks/rate:0
  chain.pending.add(drift)
  if(ticks){
    // Preserve the source's 60 Hz carry between 30 Hz hair samples. Count
    // the entire movement since the last sample even on a faster display.
    drift.addScaledVector(chain.pending,(inertia-1)*Math.min(1,(rate||60)/60))
    chain.pending.set(0,0,0)
    for(const wall of walls)prepare(wall)
  }
  for(let pass=0;pass<Math.min(3,ticks||1);pass++){
    particles[0].position.copy(particles[0].pose)
    for(let i=1;i<particles.length;i++){
      const p=particles[i],x=p.position,origin=p.parent.position
      if(ticks){
        delta.subVectors(x,p.last)
        p.last.copy(x).add(drift)
        x.copy(p.last).addScaledVector(delta,1-damping).add(force)
      }else{
        // A 30 Hz chain can be rendered at 60 or 120 Hz. Carry it with
        // the anchor between fixed updates without integrating twice.
        p.last.add(drift)
        x.add(drift)
      }
      goal.addVectors(origin,p.direction)
      if(ticks)x.lerp(goal,elasticity)
      delta.subVectors(x,goal)
      const reach=p.length*(1-stiffness)*2
      if(delta.lengthSq()>reach*reach)x.copy(goal).add(delta.setLength(reach))
      if(ticks)for(const wall of walls)project(wall,x,radius)
      // Keep the animated hem close to its authored, clothed pose even
      // when a sharp direction change happens between two display frames.
      if(cloth){
        delta.subVectors(x,p.pose)
        const limit=Math.min(.028,.27*p.length)
        if(delta.lengthSq()>limit*limit)x.copy(p.pose).add(delta.setLength(limit))
      }
      delta.subVectors(x,origin)
      if(delta.lengthSq()<1e-12)x.copy(goal)
      else x.copy(origin).add(delta.setLength(p.length))
    }
    drift.set(0,0,0)
  }
  for(let i=1;i<particles.length;i++){
    const p=particles[i],parent=p.parent.frame
    if(p.parent.rotate&&p.length>1e-7){
      from.copy(p.frame?p.frame.joint.position:p.offset).normalize()
      to.copy(p.position).applyMatrix4(inverse.copy(parent.matrix).invert()).normalize()
      parent.joint.quaternion.multiply(q.setFromUnitVectors(from,to))
      updateFrame(parent)
    }
    if(p.frame){
      p.frame.joint.position.copy(p.position).applyMatrix4(inverse.copy(parent.matrix).invert())
      updateFrame(p.frame)
    }
  }
}

export function actorDynamics(root,meshes,sources){
  if(!sources.some(([data])=>data?.length))return
  const live=affected(meshes)
  const frames=new Map(),changes=new Set(),seen=new Set(),chains=[]
  function frame(joint){
    if(!frames.has(joint)){
      const parent=joint===root?null:frame(joint.parent)
      frames.set(joint,{joint,parent,matrix:new M()})
    }
    return frames.get(joint)
  }
  for(const [data,lookup,bind] of sources){
    const state=id=>frame(bind(id))
    for(const settings of data??[]){
      const anchor=lookup(settings.nodes[0][1])
      if(!live.has(anchor)||seen.has(anchor))continue
      seen.add(anchor)
      const particles=[]
      for(const [parent,id,rotate,offset] of settings.nodes){
        const item=id<0?null:state(id)
        if(item)changes.add(item)
        particles.push({parent:particles[parent],rotate,frame:item,offset:offset&&new V().fromArray(offset),
          position:new V(),last:new V(),pose:new V(),direction:new V()})
      }
      const walls=settings.walls.map(wall=>capsule(wall,state))
      chains.push({settings,owner:state(settings.anchor),walls,particles,previous:new V(),pending:new V(),
        gravity:new V().fromArray(settings.gravity),localGravity:new V(),active:false})
    }
  }
  if(!chains.length)return
  // Save the current animated pose, including any expression layer. Restore
  // it before the mixer evaluates another frame or starts a cross-fade.
  const saved=[...changes],tree=[...frames.values()]
  for(const item of saved){item.position=new V();item.rotation=new Q()}
  let applied=false
  function before(){
    if(!applied)return
    for(const item of saved){
      item.joint.position.copy(item.position)
      item.joint.quaternion.copy(item.rotation)
    }
    applied=false
  }
  function after(dt,options){
    if(options.disabled||options.squared>400){
      for(const chain of chains)chain.active=false
      return
    }
    for(const item of saved){
      item.position.copy(item.joint.position)
      item.rotation.copy(item.joint.quaternion)
    }
    for(const item of tree)updateFrame(item)
    let owner=root
    while(owner.parent)owner=owner.parent
    const weather=owner.userData.weather
    const {x,y,z}=root.position
    const exposure=weather?.sky.z?1-weather.cover(x,y,z):0
    for(const chain of chains){
      if(options.squared>chain.settings.distance**2)chain.active=false
      else advance(chain,dt,weather?.wind,exposure)
    }
    applied=true
  }
  return {before,after}
}
