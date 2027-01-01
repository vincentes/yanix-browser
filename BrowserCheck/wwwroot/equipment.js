import * as T from './vendor/three.module.min.js'
import {attributes,release} from './packet.js'
import {createMaterial} from './scenery.js'
import {finishSurface} from './surfaces.js'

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
export function propMesh(meta,initial,joints,root){
  const nodes=new Set(),group=new T.Group()
  const pivot=new T.Matrix4().set(...meta.pivot)
  const spawn=new T.Vector3().setFromMatrixPosition(pivot)
  group.matrixAutoUpdate=false
  group.visible=false
  const handle=new T.Matrix4(),held=new T.Matrix4(),delta=new T.Matrix4()
  let art,flight,recoil=0,visible=initial.active
  const link={attach(obj){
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
  function fall(target,at){
    group.updateWorldMatrix(true,false)
    root.updateWorldMatrix(true,false)
    const start=root.matrixWorld.clone().invert().multiply(group.matrixWorld)
    const from=new T.Vector3(),to=new T.Vector3(),a=new T.Quaternion(),b=new T.Quaternion()
    start.decompose(from,a,group.scale)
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
    if(t===1){set(f.target);flight=null;return}
    group.position.lerpVectors(f.from,f.to,t)
    group.position.y=T.MathUtils.lerp(f.from.y,f.to.y,t*t)
    group.quaternion.slerpQuaternions(f.a,f.b,t)
    group.updateMatrix()
  }
  function update(item,hand,pose){
    if(!art){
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
      const target=new T.Matrix4().makeTranslation(point.x,point.y,point.z).multiply(art.rest)
      if(group.parent&&group.parent!==root)fall(target,point)
      else{flight=null;set(target)}
    }
    if(group.parent!==root)root.add(group)
  }
  return {install,update,group,advance,animate,
    get impact(){if(flight)return {at:flight.at.toArray(),delay:flight.delay}},
    dispose(){
      group.removeFromParent()
      release(group)
      nodes.clear()
    }}
}
