import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {packet} from './packet.js'
import {expressions} from './story-faces.js'
import {aim,place} from './school-props.js'

export function schoolCounselor({view,get,call,canvas,signal,level,renderer,classic,ids}){
  const office=new T.Group()
  office.scale.z=-1
  office.visible=false
  level.add(office)
  let ready,rig,face,current,restore,callback,selected=0
  const laptop=new Set()
  function attach(joints){
    for(const id of ids.laptop)joints.set(id,{attach(mesh){
      laptop.add(mesh)
      mesh.visible=!classic&&!office.visible
      mesh.userData.unregister=()=>laptop.delete(mesh)
    }})
    for(const id of ids.original)joints.set(id,{attach(mesh){mesh.visible=false}})
    joints.set(ids.paper,{attach(mesh){mesh.visible=classic}})
  }
  function artwork(){
    ready??=get('arcade/SchoolCounselor',signal).then(r=>r.arrayBuffer()).then(packet).then(source=>{
      if(signal.aborted){for(const image of source.images)image?.close();return}
      const model=source.data.cast[+classic]
      rig=makeRig(source,model)
      rig.root.userData.images=source.images
      face=expressions(source,model.renderers[0],rig.meshes[0])
      office.add(rig.root)
      view().actor.extend(source,source.data.motion)
    })
    return ready
  }
  function pose(state){
    const {actor,camera}=view()
    actor.group.visible=true
    actor.root.position.fromArray(state.position)
    actor.root.rotation.y=state.position[3]
    actor.seek(state.playerPose.clip,state.playerPose.age,state.playerPose.clip!=='f02_countdown_00')
    place(rig.root,state.body)
    rig.seek(state.pose.clip,state.pose.age,!['CounselorSlamDesk','CounselorRelief','CounselorAnnoyed'].includes(state.pose.clip))
    if(classic)rig.meshes[2].visible=state.pen
    face?.(state.shapes)
    aim(camera,{camera:state.camera,near:.01,fov:60})
    if(state.shake>0){
      camera.position.x+=state.shake*(Math.random()*2-1)
      camera.position.y+=state.shake*(Math.random()*2-1)
    }
    canvas.style.filter=state.dark?'brightness('+(1-state.dark)+')':''
    renderer.render(level,camera)
  }
  async function start(done){
    callback=done
    selected=0
    const {actor,camera,crowd,active}=view()
    current=call('SchoolCounselor','',0,0)
    if(!current)throw Error('Counselor handoff missing')
    restore={fov:camera.fov,near:camera.near,visible:actor.group.visible,crowd:crowd.group.visible}
    canvas.style.filter='brightness(0)'
    await Promise.all([artwork(),active.refresh(new T.Vector3(...current.position.slice(0,3)))])
    if(signal.aborted)return
    crowd.group.visible=false
    office.visible=true
    for(const mesh of laptop)mesh.visible=false
    pose(current)
    return {tags:'Counselor,Controls',keepEmpty:true,advance:true,
      adjust(row,value){
        if(current.angles[row.t])value.r=current.angles[row.t]
      },
      hit({node}){
        if(current.phase!==4||node.name!=='BG')return
        const index=current.options.indexOf(node.parent?.id)
        if(index>=0)return ()=>{selected=index+1}
      }}
  }
  function tick(buttons,dt){
    current=call('SchoolCounselor',buttons,dt,selected)
    selected=0
    if(current.active)pose(current)
    return current
  }
  function finish(state){
    const {actor,camera,crowd,schoolView}=view()
    actor.group.visible=restore.visible
    crowd.group.visible=restore.crowd
    office.visible=false
    for(const mesh of laptop)mesh.visible=!classic
    camera.near=restore.near;camera.fov=restore.fov;camera.updateProjectionMatrix()
    canvas.style.filter=''
    actor.root.position.fromArray(state.position);actor.root.rotation.y=state.position[3]
    schoolView.cinematic(false)
    callback?.(state)
    callback=null
  }
  signal.addEventListener('abort',()=>{
    rig?.dispose()
    office.removeFromParent()
  },{once:true})
  return {attach,start,tick,finish}
}
