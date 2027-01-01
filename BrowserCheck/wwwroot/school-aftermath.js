import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {packet} from './packet.js'
import {schoolMemorial} from './school-memorial.js'

const rad=Math.PI/180
function place(root,row){
  root.position.fromArray(row.pos)
  root.rotation.set(row.angles[0]*rad,row.angles[1]*rad,row.angles[2]*rad,'YXZ')
}

export function schoolAftermath(options){
  const {signal,renderer,camera,actor,crowd,level,fetchBytes,notify,schoolView}=options
  const opening=schoolMemorial(options)
  const theatre=new T.Scene()
  theatre.background=new T.Color(0)
  const stage=new T.Group()
  stage.scale.z=-1
  theatre.add(stage)
  for(const light of level.children)if(light.isLight)theatre.add(light.clone())
  const eye=new T.PerspectiveCamera()
  const models=new Map(),extended=new WeakSet()
  let shot,loading,source,time=0
  const output=renderer.domElement

  function model(key,description,parent){
    if(models.has(key))return models.get(key)
    const rig=makeRig(source,description)
    if(parent){
      const group=new T.Group()
      group.matrix.set(...parent)
      group.matrixAutoUpdate=false
      stage.add(group)
      group.add(rig.root)
    }else stage.add(rig.root)
    models.set(key,rig)
    return rig
  }

  function load(){
    loading??=fetchBytes('school-aftermath').then(packet).then(data=>{
      if(signal.aborted){data.images.forEach(img=>img.close());return}
      source=data
      const {lens}=data.data
      eye.near=lens.near
      eye.far=lens.far
      eye.fov=lens.fov
      output.dataset.aftermath='ready'
    }).catch(e=>{if(!signal.aborted)notify(e.message)})
    return loading
  }

  function show(state){
    shot=state
    time=0
    if(!shot)return
    load()
    const [x,y,z]=shot.pos,[pitch,yaw,roll]=shot.angles
    eye.position.set(x,y,-z)
    eye.rotation.set(-pitch*rad,-yaw*rad,roll*rad,'YXZ')
  }

  function draw(dt){
    if(signal.aborted)return false
    if(opening.draw(dt))return true
    if(!shot){
      // Start decoding while the police are on their way. An ordinary school
      // day never needs to download or retain the investigation scene.
      if(!loading&&schoolView?.investigation)load()
      return false
    }
    if(!source){
      renderer.render(theatre,eye)
      return true
    }
    const {cast,evidence,poses}=source.data
    eye.aspect=camera.aspect
    eye.updateProjectionMatrix()
    for(const rig of models.values())rig.root.visible=false
    for(const item of cast){
      if(item.group!=='Floor'&&!shot.props.includes(item.group))continue
      const rig=model(item,item.model,item.parent)
      rig.root.visible=true
      if(item.pose)rig.seek(item.pose,time*shot.speeds[item.index],true)
    }
    const object=shot.evidence
    if(object&&evidence[object.key]){
      const rig=model(object.key,evidence[object.key])
      rig.root.visible=true
      place(rig.root,object)
    }
    // Reuse the live student's fully dressed rig, including custom appearance.
    // Restore parent and world pose after the secondary-camera pass.
    const borrowed=[]
    try{
      const students=crowd()
      for(const row of shot.people){
        const p=row.id&&students.people.find(a=>a.info.id===row.id)
        if(row.id&&(!p||p.finished||p.fallen))continue
        const visible=p?p.rig?.root.visible??false:actor().root.visible
        const rig=p?students.show(p):actor()
        if(!extended.has(rig)){
          rig.extend(source,poses[p?1+Number(p.info.male):0])
          extended.add(rig)
        }
        const {root}=rig
        borrowed.push({root,parent:root.parent,visible,position:root.position.clone(),rotation:root.quaternion.clone()})
        stage.add(root)
        root.visible=true
        place(root,row)
        if(!time)rig.setProps([])
        rig.seek(row.clip,row.time+time,true)
      }
      renderer.render(theatre,eye)
    }finally{
      for(const {root,parent,position,rotation,visible} of borrowed){
        parent.add(root)
        root.position.copy(position)
        root.quaternion.copy(rotation)
        root.visible=visible
      }
    }
    time+=dt
    return true
  }

  function dispose(){
    for(const rig of models.values())rig.dispose()
    models.clear()
    source?.images.forEach(img=>img.close())
    source=shot=null
  }
  signal.addEventListener('abort',dispose,{once:true})
  return {show,draw,load,arrival:opening.arrival}
}
