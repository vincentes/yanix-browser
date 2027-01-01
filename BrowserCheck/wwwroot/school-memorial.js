import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {packet} from './packet.js'

const rad=Math.PI/180

// This service takes place on the actual stage in the campus gym. Only the
// added tables, staff, picture frames and flowers need a separate packet.
export function schoolMemorial({signal,renderer,camera,actor,crowd,level,fetchBytes,call,get,sheet,classic}){
  const canvas=renderer.domElement
  let state,source,finish,head,eye,stage,desks,fade,time=0
  let figures=[],photos=[],pressed=false
  function model(description,parent){
    const rig=makeRig(source,description)
    parent.add(rig.root)
    figures.push(rig)
    return rig
  }

  function position(){
    const [x,y,z]=state.camera,[pitch,yaw,roll]=state.angles
    eye.position.set(x,y,-z)
    eye.rotation.set(-pitch*rad,-yaw*rad,roll*rad,'YXZ')
    eye.aspect=camera.aspect
    eye.updateProjectionMatrix()
  }

  async function portrait(name){
    const blob=await (await get(name,signal)).blob()
    const bmp=await createImageBitmap(blob,{imageOrientation:'flipY',premultiplyAlpha:'none'})
    const texture=new T.Texture(bmp)
    texture.colorSpace=T.SRGBColorSpace
    texture.needsUpdate=true
    return new T.Mesh(new T.PlaneGeometry(100,100),new T.MeshBasicMaterial({map:texture,side:T.DoubleSide}))
  }

  async function arrival(active,onFinish){
    state=call('SchoolMemorial','Enter',0)
    if(!state)return
    finish=onFinish
    const [data,pictures]=await Promise.all([fetchBytes('school-memorial').then(packet),
      Promise.all(state.portraits.map(portrait)),active.refresh(new T.Vector3(...state.camera))])
    source=data
    photos=pictures
    if(signal.aborted){dispose();return}
    const art=source.data
    stage=new T.Group()
    stage.scale.z=-1
    level.add(stage)
    const theatre=model(art.stage,stage)
    const group=theatre.bones[art.portraitRoot]
    if(state.group)group.position.fromArray(state.group)
    photos.forEach((photo,i)=>{
      const frame=art.frames[i]
      model(frame.model,group).bones[frame.anchor].add(photo)
    })
    const staff=classic?art.classic:art.modern
    head=model(staff.head,theatre.bones[0])
    head.play(staff.pose,0)
    model(staff.counselor,theatre.bones[0])
    desks=new T.Group()
    desks.scale.z=-1
    level.add(desks)
    for(const flower of state.flowers){
      const vase=model(art.vase,desks).bones[0]
      vase.position.fromArray(flower.pos)
      vase.rotation.set(...flower.angles.map(n=>n*rad),'YXZ')
    }
    actor().group.visible=crowd().group.visible=false
    eye=camera.clone()
    eye.fov=60
    position()
    sheet.show('assembly',button=>{
      if(button==='A'&&state?.ready)pressed=true
    },{tags:'Controls,Subtitle',advance:true,keepEmpty:true})
    canvas.dataset.assembly='ready'
  }

  function draw(dt){
    if(fade){
      fade=Math.max(0,fade-dt)
      canvas.style.filter=fade?'brightness('+(1+fade*12)+')':''
    }
    if(!state||!eye)return false
    time+=dt*30
    const frames=Math.floor(time)
    if(frames>0){
      state=call('SchoolMemorial',pressed?'A':'',frames)
      pressed=false
      time-=frames
      if(state.finished){
        actor().group.visible=crowd().group.visible=true
        level.remove(stage)
        sheet.close()
        finish(state)
        state=null
        fade=1
        delete canvas.dataset.assembly
        return false
      }
      position()
      if(state.bloom>1)canvas.style.filter='brightness('+(1+state.bloom*.024)+')'
      sheet.repaint()
    }
    head.update(dt)
    renderer.render(level,eye)
    return true
  }
  function dispose(){
    if(stage)level.remove(stage,desks)
    figures.forEach(rig=>rig.dispose())
    photos.forEach(mesh=>mesh.material.map.image.close())
    source?.images.forEach(image=>image.close())
    figures=[]
    photos=[]
    source=null
    canvas.style.filter=''
  }
  signal.addEventListener('abort',dispose,{once:true})
  return {arrival,draw}
}
