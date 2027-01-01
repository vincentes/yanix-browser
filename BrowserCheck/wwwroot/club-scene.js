import * as T from './vendor/three.module.min.js'
import {packet,release} from './packet.js'
import {makeRig} from './actors.js'
import {studentMotion} from './crowd.js'

// Keep the campus lighting and the existing character rigs while the original
// manager controls the participants, assignments and activity camera.
export function clubScene({scene,actor,crowd,call,camera,active,canvas,level,fetchBytes,signal,error}){
  const [x,y,z,yaw]=scene.camera
  // The sports camera is eight metres above the deck. Stream the floor
  // occupied by the participants, including models below the water surface.
  const heights=scene.actors.filter(a=>a.position&&a.id&&Math.hypot(x-a.position[0],z-a.position[2])<48)
    .map(a=>a.position[1]).sort((a,b)=>a-b)
  const region=new T.Vector3(x,heights[heights.length>>1]??y,z)
  const cast=[],swimmers=new Map(),wardrobe=[]
  camera.clearViewOffset()
  camera.position.set(x,y,-z)
  camera.rotation.set(-scene.pitch,-yaw,0,'YXZ')
  // The modern science room has a double-sided corner brace between
  // the camera and the activity. Keep its back face outside the frustum.
  camera.near=scene.club===8 ? .75 : .1
  camera.fov=60
  camera.updateProjectionMatrix()
  active.tick(region)
  actor.group.visible=false
  for(const child of crowd.group.children)child.visible=false
  for(const entry of scene.actors){
    if(!entry.position)continue
    const [px,py,pz,heading]=entry.position
    if(Math.hypot(x-px,y-py,z-pz)>70)continue
    const p=entry.id?crowd.people.find(p=>p.info.id===entry.id):null
    if(entry.id&&!p)continue
    const rig=p?crowd.show(p):actor
    if(!p)actor.group.visible=true
    rig.root.position.set(px,py,pz)
    rig.root.rotation.y=entry.yaw?entry.yaw*Math.PI/180:heading
    if(scene.club===6&&entry.attire)rig.costume("martial")
    else if(!p&&scene.club===4&&entry.attire)rig.costume("art")
    else if(scene.club===9)rig.costume("gym")
    const male=!!p?.info.male
    if(scene.club===1&&p)wardrobe.push([rig,male?'MaleCookingApron':'FemaleCookingApron'])
    if(scene.club===4&&p&&entry.attire)wardrobe.push([rig,male?'PainterApron':'PainterApronFemale'])
    if(scene.club===6&&entry.attire)wardrobe.push([rig,male?'MaleWristWrappings':'FemaleWristWrappings'])
    if(scene.club===8&&entry.attire)wardrobe.push([rig,male?'LabcoatMale':'LabcoatFemale'])
    if(entry.props)rig.setProps(entry.props)
    if(p&&scene.club===9)swimmers.set(entry.id,p)
    if(p&&scene.club===10&&entry.id>71){
      p.watering=false
      studentMotion(p,11,'Club')
      cast.push(rig)
      continue
    }
    let name=entry.clip
    if(p){
      // Cooking plays a social animation over a separate seated base layer.
      if(scene.club===1||scene.club===7)name=rig.seated(entry.seat,entry.clip)
      if(scene.club===11&&!name)name=p.proto.names.GameAnim
      if(scene.club===2||scene.club===9||scene.club===8)name=entry.club
      name=[name,entry.pose,entry.club,p.proto.names.idle].find(n=>p.proto.clips[n])
    }
    rig.play(name,0,scene.club===6?0:entry.id*.217)
    cast.push(rig)
  }
  async function props(){
    const source=await packet(await fetchBytes('activities'))
    if(signal.aborted){source.images.forEach(i=>i?.close());return}
    const group=new T.Group()
    group.scale.z=-1
    group.userData.images=source.images
    level.add(group)
    signal.addEventListener('abort',()=>{release(group);group.removeFromParent()},{once:true})
    for(const [rig,key] of wardrobe){
      const model=source.data.outfits?.[key]
      if(!model)continue
      rig.accessory(source,model)
      if(key.startsWith('Labcoat'))rig.costume('coat')
    }
    for(const key of scene.objects){
      const item=source.data.roles[key]
      if(!item)continue
      const view=makeRig(source,item.rig)
      const frame=new T.Group()
      frame.matrixAutoUpdate=false
      frame.matrix.set(...item.parent)
      frame.add(view.root)
      group.add(frame)
      if(item.motion){
        view.play(item.motion,0)
        cast.push(view)
      }
    }
    canvas.dataset.clubProps=group.children.length
  }
  if(scene.objects?.length||wardrobe.length)props().catch(e=>{if(!signal.aborted)error(e)})
  canvas.dataset.activity=scene.club
  return dt=>{
    active.tick(region)
    if(swimmers.size){
      for(const [id,x,y,z,yaw,pose,time] of call('ClubSportFrame',dt)){
        const p=swimmers.get(id)
        if(!p)continue
        p.rig.root.position.set(x,y,z)
        p.rig.root.rotation.y=yaw
        studentMotion(p,pose,pose===1?'walk':pose===2?'run':'Club',time)
        if(p.outfit!=='gym'){p.rig.costume('gym');p.outfit='gym'}
      }
    }
    for(const rig of cast)rig.update(dt)
  }
}
