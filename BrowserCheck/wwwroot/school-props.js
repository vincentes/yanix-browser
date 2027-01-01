import * as T from './vendor/three.module.min.js'
import {attributes} from './packet.js'

export function local(parent,[,p,r,s],node=new T.Group()){
  node.position.fromArray(p)
  node.quaternion.fromArray(r)
  node.scale.fromArray(s)
  parent.add(node)
  return node
}

export function model(source,parent,part,{texture,unlit=false}={}){
  if(!part.vertices)return local(parent,part.local)
  const geometry=attributes(new T.InterleavedBuffer(source.read(part.vertices,Float32Array),8))
  geometry.setIndex(new T.BufferAttribute(source.read(part.indices,Uint32Array),1))
  part.groups.forEach(([start,count],i)=>geometry.addGroup(start,count,i))
  const materials=part.materials.map(i=>{
    const [image,tint,uv,transparent]=source.data.materials[i]
    const Material=unlit?T.MeshBasicMaterial:T.MeshLambertMaterial
    return new Material({map:source.texture(texture??image,uv),side:T.DoubleSide,
      transparent:!!transparent,opacity:tint[3],alphaTest:.02,
      color:new T.Color().setRGB(...tint.slice(0,3),T.SRGBColorSpace)})
  })
  const object=local(parent,part.local,new T.Mesh(geometry,materials))
  object.userData.visionId=part.id
  return object
}

export function place(node,p){
  node.position.fromArray(p)
  node.quaternion.fromArray(p,3)
}

export function aim(camera,state){
  const p=state.camera
  camera.position.set(p[0],p[1],-p[2])
  camera.quaternion.set(-p[3],-p[4],p[5],p[6])
  if(camera.near!==state.near||camera.fov!==state.fov){
    camera.near=state.near
    camera.fov=state.fov
    camera.updateProjectionMatrix()
  }
}
