import * as T from './vendor/three.module.min.js'
import {packet,attributes,release} from './packet.js'
import {particleSystems} from './arcade-particles.js'

// Reuse the current campus, residents and lighting. Only the short combat
// motions, the practice baton and its impact particles need a separate packet.
export async function sparringArt(bytes){
  const source=await packet(bytes)
  const {data,read}=source
  const root=new T.Group()
  root.scale.z=-1
  root.userData.images=source.images
  const effects=particleSystems({root,source,data})
  const emitters=Object.keys(data.particles).map(Number)
  const {vertices,indices,groups,materials,position,rotation,scale}=data.baton
  const geometry=attributes(new T.InterleavedBuffer(read(vertices,Float32Array),8))
  geometry.setIndex(new T.BufferAttribute(read(indices,Uint32Array),1))
  groups.forEach(([start,count],index)=>geometry.addGroup(start,count,index))
  const mesh=new T.Mesh(geometry,materials.map(i=>{
    const [image,tint,uv]=data.materials[i]
    return new T.MeshLambertMaterial({map:source.texture(image,uv),side:T.DoubleSide,
      color:new T.Color().setRGB(...tint.slice(0,3),T.SRGBColorSpace)})
  }))
  mesh.position.fromArray(position)
  mesh.quaternion.fromArray(rotation)
  mesh.scale.fromArray(scale)
  const baton=new T.Group()
  baton.add(mesh)
  root.add(baton)

  function start(level,{actor,crowd,camera,active}){
    const actors=new Map()
    const toRestore=[]
    const original={visible:actor.group.visible,fov:camera.fov}
    function assign(pose,student){
      const person=student?crowd.people.find(p=>p.info.id===pose.id):null
      if(student&&!person)return
      const rig=person?crowd.show(person):actor
      if(pose.attire){
        rig.costume('martial')
        toRestore.push(rig)
      }
      rig.extend(source,data.poses[person?Number(person.info.male)+1:0])
      actors.set(person?pose.id:0,rig)
      return rig
    }
    function move(pose,student=false){
      const rig=actors.get(student?pose.id:0)??assign(pose,student)
      if(!rig)return
      rig.root.position.fromArray(pose.position)
      rig.root.rotation.y=pose.position[3]
      rig.seek(pose.clip,pose.age,true)
    }
    const center=new T.Vector3()
    function draw(state){
      if(!actors.size){
        level.add(root)
        actor.group.visible=true
        for(const item of crowd.group.children)item.visible=false
        camera.clearViewOffset()
        camera.fov=state.fov
        camera.updateProjectionMatrix()
      }
      move(state.hero)
      for(const pose of state.students)move(pose,true)
      active.tick(center.fromArray(state.position))
      const p=state.camera
      camera.position.set(p[0],p[1],-p[2])
      camera.quaternion.set(-p[3],-p[4],p[5],p[6])
      baton.position.fromArray(state.baton)
      baton.quaternion.fromArray(state.baton,3)
      effects({particles:state.effects.flatMap(([x,y,z,age],n)=>emitters.map(id=>({
        id,serial:n*65536+id,age,p:[x,y,z,0,0,0,1,1,1,1]
      })))})
    }
    function finish(){
      effects({particles:[]})
      root.removeFromParent()
      for(const rig of toRestore)rig.costume('')
      actor.group.visible=original.visible
      camera.fov=original.fov
      camera.updateProjectionMatrix()
    }
    return {draw,finish}
  }
  return {start,dispose(){release(root)}}
}
