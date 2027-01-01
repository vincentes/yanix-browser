import {Matrix4,Quaternion,Vector3} from './vendor/three.core.min.js'

// Simulate the eleven rigid parts in campus coordinates. A fixed step keeps
// spring stiffness, gravity and release speeds independent of the render rate.
const V=Vector3,Q=Quaternion,M=Matrix4
const step=1/120,epsilon=1e-8,gravity=9.81
const a=new V(),b=new V(),c=new V(),d=new V(),axis=new V(),spin=new V()
const rotation=new Q(),relative=new Q(),frame=new Q()
const clamp=(x,lo,hi)=>Math.min(hi,Math.max(lo,x))
const vec=array=>new V().fromArray(array)
const component=(i,n)=>new V().setComponent(i,n)

function turn(q,vector,amount){
  const length=vector.length()
  if(length>epsilon){
    const half=clamp(length*amount,-.35,.35)*.5,s=Math.sin(half)/length
    rotation.set(vector.x*s,vector.y*s,vector.z*s,Math.cos(half))
    q.premultiply(rotation).normalize()
  }
}
function toVector(q,to){
  const l=Math.sqrt(q.x*q.x+q.y*q.y+q.z*q.z)
  if(l<epsilon)return to.setScalar(0)
  const f=2*Math.atan2(l,Math.abs(q.w))*(q.w<0?-1:1)/l
  return to.set(q.x*f,q.y*f,q.z*f)
}

function makePart(spec,pose){
  const bind=new M().set(...spec.bind)
  const pivot=new V(),q=new Q(),scale=new V()
  ;(pose??bind).decompose(pivot,q,scale)
  const center=vec(spec.center).multiply(scale)
  const p=center.clone().applyQuaternion(q).add(pivot)
  // Sphere samples follow each capsule axis. Use rounded corners on the
  // two torso boxes rather than letting the hips balance on one point.
  let samples=[],radius,length
  if(spec.size){
    const half=vec(spec.size).multiply(scale).multiplyScalar(.5)
    radius=Math.min(half.x,half.y,half.z)*.77
    length=2*half.length()
    half.addScalar(-radius)
    for(const x of [-1,1])for(const y of [-1,1])for(const z of [-1,1])
      samples.push(new V(x,y,z).multiply(half))
  }else{
    radius=spec.radius*Math.max(scale.x,scale.y,scale.z)
    length=spec.height?spec.height*scale.getComponent(spec.axis):radius*2
    const h=Math.max(0,length*.5-radius)
    samples=h>0?[-h,0,h].map(n=>component(spec.axis,n)):[new V()]
  }
  const w=1/spec.mass
  const inertia=12*w/(length*length+4*radius*radius)
  return {spec,bind,p,q,scale,center,radius,samples,w,inertia,
    previous:p.clone(),before:q.clone(),v:new V(),omega:new V(),contact:false}
}

function joint(parent,child,parts){
  const spec=child.spec,rel=parent.bind.clone().invert().multiply(child.bind)
  const bindQ=new Q(),scale=new V()
  rel.decompose(new V(),bindQ,scale)
  const parentAnchor=vec(spec.pivot).applyMatrix4(rel).multiply(parent.scale).sub(parent.center)
  const childAnchor=vec(spec.pivot).multiply(child.scale).sub(child.center)
  const twist=vec(spec.twist).normalize(),swing=vec(spec.swing).normalize()
  const third=twist.clone().cross(swing).normalize()
  let [low,high,first,second]=spec.limits
  // The female right hip stores +135 for both endpoints. That would snap
  // the leg behind the back. Use the opposite hip's range in this case.
  if(low===high&&low!==0){
    const pair=parts.find(p=>p.spec.name===spec.name.replace('Right','Left')&&p!==child)
    if(pair)[low,high]=pair.spec.limits
  }
  const rad=Math.PI/180
  return {parent,child,parentAnchor,childAnchor,bindQ,twist,swing,third,
    low:low*rad,high:high*rad,first:first*rad,second:second*rad}
}

// Position based dynamics. Each projection moves both centers and turns
// the parts about their centers of mass according to the lever arms.
function connect(link){
  const {parent:x,child:y,parentAnchor,childAnchor}=link
  a.copy(parentAnchor).applyQuaternion(x.q)
  b.copy(childAnchor).applyQuaternion(y.q)
  axis.copy(b).add(y.p).sub(x.p).sub(a)
  const length=axis.length()
  if(length<epsilon)return
  axis.multiplyScalar(1/length)
  c.crossVectors(a,axis)
  d.crossVectors(b,axis)
  const impulse=length/(x.w+y.w+x.inertia*c.lengthSq()+y.inertia*d.lengthSq())
  x.p.addScaledVector(axis,x.w*impulse)
  y.p.addScaledVector(axis,-y.w*impulse)
  turn(x.q,c,x.inertia*impulse)
  turn(y.q,d,-y.inertia*impulse)
}
function limit(link){
  const {parent:x,child:y,bindQ,twist,swing,third,low,high,first,second}=link
  frame.copy(x.q).multiply(bindQ)
  relative.copy(frame).invert().multiply(y.q)
  toVector(relative,spin)
  const t=spin.dot(twist),s=spin.dot(swing),r=spin.dot(third)
  // Project to the nearest allowed relative orientation. Taking the
  // quaternion difference avoids injecting twist on a fully folded limb.
  const tu=clamp(t,low,high),su=clamp(s,-first,first),ru=clamp(r,-second,second)
  if(tu===t&&su===s&&ru===r)return
  axis.copy(twist).multiplyScalar(tu).addScaledVector(swing,su).addScaledVector(third,ru)
  const length=axis.length()
  if(length>epsilon)relative.multiply(rotation.setFromAxisAngle(axis.multiplyScalar(1/length),-length))
  toVector(relative,axis).applyQuaternion(frame)
  const share=.7/(x.inertia+y.inertia)
  turn(x.q,axis,x.inertia*share)
  turn(y.q,axis,-y.inertia*share)
}

function push(part,arm,n,depth){
  const torque=spin.crossVectors(arm,n)
  const impulse=depth/(part.w+part.inertia*torque.lengthSq())
  part.p.addScaledVector(n,part.w*impulse)
  turn(part.q,torque,part.inertia*impulse)
  part.contact=true
}
function collide(part,boxes,ground){
  const radius=part.radius
  for(const sample of part.samples){
    a.copy(sample).applyQuaternion(part.q)
    const x=part.p.x+a.x,y=part.p.y+a.y,z=part.p.z+a.z
    b.copy(sample).applyQuaternion(part.before).add(part.previous)
    const groundY=ground?.(x,z,Math.max(y+.08,b.y)+radius)??0
    if(y-radius<groundY)push(part,a,axis.set(0,1,0),groundY+radius-y)
    // Small forearm colliders can cross a thin door in a single fast
    // substep. Check the swept path at intervals no wider than the radius.
    const dx=x-b.x,dy=y-b.y,dz=z-b.z
    const travel=Math.max(Math.abs(dx),Math.abs(dy),Math.abs(dz))
    const checks=clamp(Math.ceil(travel/radius),1,12)
    for(const box of boxes){
      const u=x-box.x,v=z-box.z,h=y-box.y
      if(Math.abs(h)>box.dy+radius+travel||Math.abs(u)>box.r+travel||Math.abs(v)>box.r+travel)continue
      for(let k=checks-1;k>=0;k--){
        const f=k/checks,X=(u-dx*f)*box.a+(v-dz*f)*box.b,Y=h-dy*f,Z=(v-dz*f)*box.a-(u-dx*f)*box.b
        if(Math.abs(X)>box.w+radius||Math.abs(Y)>box.dy+radius||Math.abs(Z)>box.d+radius)continue
        const nx=X-clamp(X,-box.w,box.w),ny=Y-clamp(Y,-box.dy,box.dy),nz=Z-clamp(Z,-box.d,box.d)
        const distance=Math.sqrt(nx*nx+ny*ny+nz*nz)
        if(distance>=radius)continue
        let depth=radius-distance
        if(distance>epsilon)axis.set(nx*box.a-nz*box.b,ny,nx*box.b+nz*box.a).multiplyScalar(1/distance)
        else{
          // A newly closed door can start inside the collider.
          const ax=box.w-Math.abs(X),ay=box.dy-Math.abs(Y),az=box.d-Math.abs(Z)
          if(ay<ax&&ay<az)axis.set(0,Y<0?-1:1,0)
          else if(ax<az)axis.set(box.a,0,box.b).multiplyScalar(X<0?-1:1)
          else axis.set(-box.b,0,box.a).multiplyScalar(Z<0?-1:1)
          depth+=Math.min(ax,ay,az)
        }
        depth-=f*(axis.x*dx+axis.y*dy+axis.z*dz)
        if(depth>0)push(part,a,axis,depth)
        break
      }
    }
  }
}

export class FallenMotion{
  constructor(model,poses,velocity){
    this.parts=model.parts.map((spec,i)=>makePart(spec,poses?.[i]))
    this.hips=this.parts[0]
    this.links=this.parts.filter(p=>p.spec.parent!=null)
      .map(p=>joint(this.parts[p.spec.parent],p,this.parts))
    this.handles=model.handles.map(i=>this.parts[i])
    this.remainder=this.time=0
    this.target=new V()
    this.lastGrip=null
    this.sleeping=this.aligned=false
    this.boxes=[]
    if(velocity)for(const p of this.parts)p.v.copy(velocity)
  }
  origin(part,out){
    return out.copy(part.center).applyQuaternion(part.q).negate().add(part.p)
  }
  project(count,height){
    for(let j=0;j<count;j++){
      for(const link of this.links){limit(link);connect(link)}
      if(j%2===1)for(const p of this.parts)collide(p,this.boxes,height?.below)
    }
  }
  step(dt,geometry,handle){
    if(handle){this.time=0;this.sleeping=false}
    if(this.sleeping)return
    const center=this.hips.p
    const boxes=this.boxes
    boxes.length=0
    // Include nearby moving doors. The school has thousands of distant
    // colliders, so only visit them once per draw, outside the constraints.
    for(const box of geometry.boxes){
      if(box.disabled||Math.abs(center.y-box.y)>box.dy+2.3||
         Math.abs(center.x-box.x)>box.r+2.3||Math.abs(center.z-box.z)>box.r+2.3)continue
      boxes.push(box)
    }
    if(!this.aligned){
      // A keyed animation may curl past the joint stops, or be authored
      // slightly below ground. Resolve those errors without adding impulses.
      this.project(40,geometry.height)
      this.aligned=true
    }
    const prior=this.remainder,elapsed=clamp(dt,0,.1)
    const count=Math.floor((prior+elapsed+1e-10)/step)
    this.remainder=Math.max(0,prior+elapsed-count*step)
    for(let i=0;i<count;i++){
      if(handle){
        const {index,point,anchor,k,tolerance}=handle
        const part=this.handles[index]
        // The first substep's timestamp may predate this render frame's
        // end. This also handles displays that run faster than 120 Hz.
        const grip=this.target.lerpVectors(this.lastGrip??point,point,((i+1)*step-prior)/elapsed)
        a.copy(anchor).multiply(part.scale).sub(part.center).applyQuaternion(part.q)
        b.copy(grip).sub(part.p).sub(a)
        const distance=b.length()
        if(distance>tolerance){
          b.multiplyScalar((distance-tolerance)*k*step/distance)
          part.v.addScaledVector(b,part.w)
          part.omega.addScaledVector(c.crossVectors(a,b),part.inertia)
        }
      }
      for(const p of this.parts){
        p.contact=false
        p.previous.copy(p.p);p.before.copy(p.q)
        p.v.y-=gravity*step
        p.v.multiplyScalar(handle?1/(1+2*step):1).clampLength(0,28)
        p.p.addScaledVector(p.v,step)
        p.omega.multiplyScalar(1/(1+p.spec.angularDrag*step)).clampLength(0,18)
        turn(p.q,p.omega,step)
      }
      this.project(8,geometry.height)
      for(const p of this.parts){
        p.v.copy(p.p).sub(p.previous).multiplyScalar(1/step)
        relative.copy(p.q).multiply(rotation.copy(p.before).invert())
        toVector(relative,p.omega).multiplyScalar(1/step).clampLength(0,12)
        if(p.contact){
          const horizontal=Math.hypot(p.v.x,p.v.z)
          const slip=Math.max(0,1-.65*gravity*step/Math.max(horizontal,epsilon))
          p.v.x*=slip;p.v.z*=slip
          p.omega.multiplyScalar(.91)
        }
      }
      if(!handle){
        this.time+=step
        if(this.time>5&&this.parts.some(p=>p.contact)){this.sleeping=true;break}
      }
    }
    if(handle)this.lastGrip=(this.lastGrip??new V()).copy(handle.point)
    else this.lastGrip=null
  }
  // Keep the previous grip for interpolation on the first tick after load.
  // SchoolHandling.MotionValues mirrors this layout for school checkpoints.
  snapshot(packed=[]){
    const g=this.lastGrip
    packed.push(this.time,this.remainder,+this.sleeping,+!!g,g?.x??0,g?.y??0,g?.z??0)
    for(const p of this.parts){
      p.p.toArray(packed,packed.length);p.q.toArray(packed,packed.length)
      p.v.toArray(packed,packed.length);p.omega.toArray(packed,packed.length)
    }
    return packed
  }
  restore(data){
    if(!data||data.length!==7+13*this.parts.length||!data.every(Number.isFinite))return false
    this.aligned=true
    this.time=data[0];this.remainder=clamp(data[1],0,step);this.sleeping=!!data[2]
    this.lastGrip=data[3]?new V().fromArray(data,4):null
    let i=7
    for(const p of this.parts){
      p.p.fromArray(data,i);p.q.fromArray(data,i+3).normalize()
      p.v.fromArray(data,i+7);p.omega.fromArray(data,i+10)
      i+=13
    }
    return true
  }
}


// The renderer mirrors z at the scene root. Simulate in the original level
// coordinates and write back through each bone's real parent, including the
// unpowered bones between the hips, chest and shoulders.
const mirror=new M().makeScale(1,1,-1),world=new M(),local=new M()
export class FallenRig{
  constructor(model,nodes,velocity,saved){
    const poses=nodes.map(node=>{
      node.updateWorldMatrix(true,false)
      return node.matrixWorld.clone().premultiply(mirror)
    })
    this.nodes=nodes
    this.initial=nodes.map(node=>node.matrix.clone())
    this.motion=new FallenMotion(model,poses,velocity)
    if(saved)this.motion.restore(saved)
  }
  draw(){
    if(this.frozen&&this.motion.sleeping)return
    this.frozen=this.motion.sleeping
    for(let i=0;i<this.nodes.length;i++){
      const node=this.nodes[i],p=this.motion.parts[i]
      node.parent.updateWorldMatrix(true,false)
      world.compose(this.motion.origin(p,a),p.q,p.scale)
      local.copy(node.parent.matrixWorld).invert().multiply(mirror).multiply(world)
        .decompose(node.position,node.quaternion,node.scale)
    }
  }
  release(){
    // The animation mixer only overwrites keyed channels. Clear the rest
    // before returning control to a pickup or a scripted interaction.
    this.nodes.forEach((node,i)=>{
      this.initial[i].decompose(node.position,node.quaternion,node.scale)
    })
  }
}
