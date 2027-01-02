import * as T from './vendor/three.module.min.js'
import {placeCollider} from './collision.js'
import {attributes,release} from './packet.js'
import {createMaterial} from './scenery.js'
import {finishSurface} from './surfaces.js'
import {joint} from './school-handling.js'
import {releasePoint} from './school-item-physics.js'

function unityRotation(degrees){
  const [x,y,z]=degrees.map(T.MathUtils.degToRad)
  return new T.Matrix4().makeRotationFromEuler(new T.Euler(x,y,z,'YXZ'))
}

// A tool can be picked up before its campus cell streams, or reappear in a
// different cell after loading a save. Keep its renderers with the tool.
export function equipment(source,classic){
  const {data,read,texture}=source
  const geometries=new Map(),materials=new Map()
  function mesh(index,part,id){
    const key=index+'/'+part
    if(!geometries.has(key)){
      const [vertices,indices,ranges,morph]=data.equipment.meshes[index]
      const [start,count]=ranges[part]
      const g=attributes(new T.InterleavedBuffer(read(vertices,Float32Array),8))
      g.setIndex(new T.BufferAttribute(read(indices,Uint32Array).subarray(start,start+count),1))
      if(morph?.length){
        g.morphTargetsRelative=true
        g.morphAttributes.position=[new T.BufferAttribute(read(morph[0],Float32Array),3)]
        g.morphAttributes.normal=[new T.BufferAttribute(read(morph[1],Float32Array),3)]
      }
      geometries.set(key,g)
    }
    if(!materials.has(id))materials.set(id,createMaterial(data.materials[id],texture))
    const child=new T.Mesh(geometries.get(key),materials.get(id))
    child.matrixAutoUpdate=false
    finishSurface(child)
    if(child.userData.outline&&child.morphTargetInfluences)child.userData.outline.morphTargetInfluences=child.morphTargetInfluences
    return child
  }
  return (id,group)=>{
    const item=data.equipment?.items[id]
    if(!item)return
    const version=classic&&item.classic||item.modern
    const rotor=[]
    for(const [index,transform,mats,blade] of version.parts){
      const ranges=data.equipment.meshes[index][2]
      for(let part=0;part<ranges.length;part++){
        const child=mesh(index,part,mats[Math.min(part,mats.length-1)])
        child.matrix.set(...transform)
        if(blade)rotor.push({child,base:child.matrix.clone()})
        group.add(child)
      }
    }
    const unravel=item.unravel&&{
      offset:new T.Vector3().fromArray(item.unravel[0]),
      rotation:unityRotation(item.unravel[1]),
      meshes:group.children.filter(child=>child.morphTargetInfluences)
    }
    return {rest:new T.Matrix4().set(...version.rest),rotation:unityRotation(item.rotation),rotor,unravel}
  }
}

// One group follows the same object through storage, hands, drops and returns.
// Ordinary collectibles keep their original streamed renderers.
export function propMesh(meta,initial,joints,root,boxes){
  const nodes=new Set(),group=new T.Group()
  const pivot=new T.Matrix4().set(...meta.pivot)
  const spawn=new T.Vector3().setFromMatrixPosition(pivot)
  const colliders=[]
  if(boxes){
    const inverse=pivot.clone().invert()
    for(const box of boxes){
      if(!meta.ids.includes(box.id)||box.acousticDoor)continue
      const local=new T.Matrix4().set(...box.m).premultiply(inverse)
      colliders.push({box,local,world:new T.Matrix4()})
    }
  }
  function collide(active,matrix){
    for(const {box,local,world} of colliders){
      box.disabled=!active
      if(active&&matrix)placeCollider(boxes,box,world.multiplyMatrices(matrix,local).elements)
    }
  }
  group.matrixAutoUpdate=false
  group.visible=false
  const handle=new T.Matrix4(),held=new T.Matrix4(),delta=new T.Matrix4()
  let art,flight,recoil=0,visible=initial.active
  // Deliveries use the original campus mesh, even if the delivery arrived
  // before its cell. The joint retains the last transform for late attaches.
  const delivery=meta.delivery?joint():null
  function deliver(item){
    const [x,y,z]=item.at
    delivery.move(delta.makeTranslation(x-spawn.x,y-spawn.y,z-spawn.z),item.active)
    collide(item.active,held.copy(pivot).setPosition(x,y,z))
  }
  if(delivery)deliver(initial)
  const link=delivery??{attach(obj){
    nodes.add(obj)
    obj.visible=!art&&visible
    obj.userData.unregister=()=>nodes.delete(obj)
  }}
  for(const id of meta.ids)joints.set(id,link)
  function install(build){
    art=build(initial.id,group)
    if(art){
      group.userData.visionProp=initial.id
      for(const obj of nodes)obj.visible=false
    }
  }
  function set(matrix){
    group.matrix.copy(matrix)
    group.matrixWorldNeedsUpdate=true
  }
  function restPose(point,scene){
    const target=new T.Matrix4().makeTranslation(point.x,point.y,point.z)
    const height=scene?.height
    if(height){
      // Rotate the fitted support plane onto the local ramp. Disregard a
      // drop-off or a different floor on the other side of an edge.
      const sample=(x,z)=>height(point.x+x,point.z+z,point.y)??point.y
      const dx=sample(-.1,0)-sample(.1,0),dz=sample(0,-.1)-sample(0,.1)
      if(Math.hypot(dx,dz)<.2){
        const normal=new T.Vector3(dx,.2,dz).normalize()
        const tilt=new T.Quaternion().setFromUnitVectors(new T.Vector3(0,1,0),normal)
        target.multiply(delta.makeRotationFromQuaternion(tilt))
      }
    }
    return target.multiply(art.rest)
  }
  function fall(target,at,scene){
    group.updateWorldMatrix(true,false)
    root.updateWorldMatrix(true,false)
    const start=root.matrixWorld.clone().invert().multiply(group.matrixWorld)
    const from=new T.Vector3(),to=new T.Vector3(),a=new T.Quaternion(),b=new T.Quaternion()
    start.decompose(from,a,group.scale)
    // Native inaccessible-zone relocations are teleports. Never interpolate
    // a hand across the pool or through several walls to the new location.
    if(from.distanceToSquared(at)>9){flight=null;set(target);return}
    if(scene){
      from.fromArray(releasePoint({...scene,pos:at},from.toArray(),.04))
      start.setPosition(from)
    }
    target.decompose(to,b,group.scale)
    const delay=T.MathUtils.clamp(Math.sqrt(2*Math.max(0,from.y-to.y)/9.81),.12,.8)
    flight={from,to,a,b,at,target,delay,time:0}
    set(start)
  }
  function animate({turn,blade,open,extension},complete){
    if(!art||!group.visible)return
    if(turn)set(delta.makeRotationY(turn).premultiply(held))
    for(const {child,base} of art.rotor){
      child.matrix.copy(base).multiply(delta.makeRotationX(blade))
      child.matrixWorldNeedsUpdate=true
    }
    const coil=art.unravel
    if(coil){
      for(const mesh of coil.meshes)mesh.morphTargetInfluences[0]=open
      const v=coil.offset
      set(delta.makeTranslation(extension*v.x,extension*v.y,extension*v.z)
        .multiply(coil.rotation).premultiply(handle))
      recoil=complete?open:0
    }
  }
  function advance(dt){
    if(recoil>0){
      recoil=Math.max(0,recoil-2*dt)
      for(const mesh of art.unravel.meshes)mesh.morphTargetInfluences[0]=recoil
      if(!recoil)set(held)
    }
    if(!flight)return
    const f=flight
    f.time+=dt
    const t=Math.min(1,f.time/f.delay)
    if(t===1){
      set(f.target)
      collide(true,f.target)
      flight=null
      return {at:f.at.toArray(),delay:0}
    }
    group.position.lerpVectors(f.from,f.to,t)
    group.position.y=T.MathUtils.lerp(f.from.y,f.to.y,t*t)
    group.quaternion.slerpQuaternions(f.a,f.b,t)
    group.updateMatrix()
  }
  function update(item,hand,pose,scene){
    collide(false)
    if(!art){
      if(delivery)return deliver(item)
      if(item.active)collide(true,pivot)
      if(visible!==item.active)for(const obj of nodes)obj.visible=item.active
      visible=item.active
      return
    }
    if(!hand||item.holder){
      recoil=0
      if(art.unravel)for(const mesh of art.unravel.meshes)mesh.morphTargetInfluences[0]=0
    }
    group.visible=!!hand||item.active
    if(!group.visible){flight=null;group.removeFromParent();return}
    if(hand){
      flight=null
      if(group.parent!==hand)hand.add(group)
      if(item.holder)group.matrix.identity()
      else{
        handle.set(...pose.offset)
        held.copy(handle).multiply(item.turn?delta.makeRotationZ(-Math.PI/2):art.rotation)
        if(!recoil)group.matrix.copy(held)
      }
      group.matrixWorldNeedsUpdate=true
      return
    }
    const point=new T.Vector3().fromArray(item.at)
    if(spawn.distanceToSquared(point)<.000001){
      flight=null
      set(pivot)
    }else{
      // Carry() stores an interaction point 8 cm above the floor. Place the
      // fitted support plane at floor height, including on upper storeys.
      point.y-=.08
      if(flight&&flight.at.distanceToSquared(point)<.000001)return
      const target=restPose(point,scene)
      if(group.parent&&group.parent!==root)fall(target,point,scene)
      else{flight=null;set(target)}
    }
    if(!flight)collide(true,group.matrix)
    if(group.parent!==root)root.add(group)
  }
  return {install,update,group,advance,animate,
    get falling(){return !!flight},
    dispose(){
      group.removeFromParent()
      release(group)
      nodes.clear()
    }}
}

// Some carried tools have no HUD sprite. Use the broad side of their own
// mesh for a silhouette, in local space so it doesn't follow hand motion.
// Cached per model, with no extra WebGL context or texture download.
const silhouettes=new WeakMap()
export function weaponSilhouette(group){
  if(!group?.children.length)return null
  if(silhouettes.has(group))return silhouettes.get(group)
  const bounds=new T.Box3(),v=new T.Vector3(),points=[]
  for(const part of group.children){
    const {attributes,index}=part.geometry
    for(let i=0;i<index.count;i++){
      v.fromBufferAttribute(attributes.position,index.getX(i)).applyMatrix4(part.matrix)
      bounds.expandByPoint(v)
      points.push(v.x,v.y,v.z)
    }
  }
  const span=bounds.getSize(v).toArray()
  const [a,b]=[0,1,2].sort((x,y)=>span[y]-span[x])
  if(!span[b])return null
  const canvas=document.createElement('canvas')
  canvas.width=320;canvas.height=160
  const ctx=canvas.getContext('2d')
  const center=bounds.getCenter(v).toArray(),scale=Math.min(312/span[a],152/span[b])
  ctx.translate(160,80)
  ctx.scale(scale,-scale)
  ctx.translate(-center[a],-center[b])
  ctx.fillStyle='#fff'
  ctx.beginPath()
  for(let i=0;i<points.length;i+=9){
    const x=points[i+a],y=points[i+b]
    const u=points[i+a+3],v=points[i+b+3],p=points[i+a+6],q=points[i+b+6]
    // Project both sides with the same winding, so faces never cancel.
    ctx.moveTo(x,y)
    if((u-x)*(q-y)>(v-y)*(p-x)){ctx.lineTo(u,v);ctx.lineTo(p,q)}
    else{ctx.lineTo(p,q);ctx.lineTo(u,v)}
    ctx.closePath()
  }
  ctx.fill()
  silhouettes.set(group,canvas)
  return canvas
}
