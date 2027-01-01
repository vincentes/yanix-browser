import * as T from './vendor/three.module.min.js'
import {packet,release} from './packet.js'
import {aim,model,place} from './school-props.js'
import {particleSystems} from './arcade-particles.js'

function benchArt({source,actor,renderer,level,signal}){
  const {data}=source
  const root=new T.Group()
  root.scale.z=-1
  root.userData.images=source.images
  level.add(root)
  actor.extend(source,data.motion)
  function build(owner,row){
    const mesh=model(source,owner,row)
    mesh.visible=row.active&&row.enabled!==false
    for(const child of row.children)build(mesh,child)
    return mesh
  }
  const supplies=new Map(),models=[]
  for(const [index,row] of Object.entries(data.supplies)){
    const bundle=build(root,row.pack)
    bundle.visible=false
    supplies.set(Number(index),{bundle,row})
  }
  const [right,left]=data.hands.map(hand=>{
    const handle=new T.Group()
    handle.matrixAutoUpdate=false
    handle.matrix.set(...hand.offset)
    actor.joint(hand.joint).add(handle)
    return handle
  })
  const geometry=new T.BufferGeometry()
  const vertices=new T.BufferAttribute(new Float32Array(606),3)
  const faces=[]
  for(let i=0;i<100;i++){
    const a=i*2
    faces.push(a,a+1,a+2,a+2,a+1,a+3)
  }
  geometry.setIndex(faces);geometry.setAttribute('position',vertices)
  const trail=new T.Mesh(geometry,new T.MeshBasicMaterial({side:T.DoubleSide,transparent:true,opacity:.85}))
  trail.frustumCulled=false;trail.visible=false
  root.add(trail)
  const spray=particleSystems({root,source,data})
  const rightHand=new T.Vector3()
  let effects=[],serial=0
  const overlay=new T.Scene(),camera=new T.PerspectiveCamera(data.fov,1,.01,20)
  const resultHolder=new T.Group()
  resultHolder.scale.z=-1
  resultHolder.position.z=-1
  overlay.add(resultHolder,new T.HemisphereLight(0xffffff,0xdcc6c9,2.4))
  const cover=new T.Mesh(new T.PlaneGeometry(12,6),new T.MeshBasicMaterial({color:0,transparent:true,depthWrite:false}))
  cover.position.z=-2;cover.renderOrder=-1
  overlay.add(cover)
  const products=data.products.map(group=>group.map(row=>{
    if(!row)return null
    const model=build(resultHolder,row)
    model.visible=false
    return model
  }))
  let result
  function hand(){
    right.getWorldPosition(rightHand)
    return [rightHand.x,rightHand.y,-rightHand.z]
  }
  function paint(state,dt,view){
    const slot=supplies.get(state.product)
    for(const {bundle} of supplies.values())bundle.visible=false
    const parent=state.carrying?(state.left?left:right):root
    if(state.pose){
      const {bundle}=slot
      if(bundle.parent!==parent)parent.add(bundle)
      bundle.visible=true
      place(bundle,state.pose)
    }
    const impact=state.impact
    const shots=impact?.shots||[]
    for(const model of models)model.visible=false
    for(const shot of shots){
      let model=models.find(m=>!m.visible&&m.userData.product===shot.product)
      if(!model){
        model=build(root,supplies.get(shot.product).row.shot)
        models.push(model)
        model.userData.product=shot.product
      }
      model.visible=true
      place(model,shot.pose)
    }
    effects=effects.filter(e=>(e.age+=dt)<1)
    for(const pos of impact?.flashes||[]){
      effects.push({id:data.flash,serial:++serial,age:0,p:[...pos,0,0,0,1,1,1,1]})
    }
    spray({particles:state.clouds?effects.concat(state.clouds):effects})
    trail.visible=!!impact?.aim
    if(trail.visible){
      const angle=view.look??view.actor.root.rotation.y
      const [x,y,z]=hand()
      const dx=Math.sin(angle),dz=Math.cos(angle)
      let px=x,py=y,pz=z,v=0
      const w=data.width*.5
      for(let n=0;n<=100;n++){
        let end=py<=view.pos.y
        if(n){
          v-=9.81*impact.gravity*.02
          const length=Math.hypot(impact.speed,v)
          const limit=length*.02
          const d=view.sweep?.({x:px,y:py,z:pz},angle+Math.PI,-Math.atan2(v,impact.speed),limit)??limit
          end=d<limit
          px+=dx*impact.speed*d/length;pz+=dz*impact.speed*d/length
          py+=v*d/length
          if(py<view.pos.y){py=view.pos.y;end=true}
        }
        vertices.setXYZ(2*n,px+w*dz,py,pz-w*dx)
        vertices.setXYZ(2*n+1,px-w*dz,py,pz+w*dx)
        if(end||n===100){geometry.setDrawRange(0,n*6);break}
      }
      vertices.needsUpdate=true
    }
  }
  function product(state,aspect){
    if(!state.result)return
    if(result)result.visible=false
    result=products[state.station][state.outcome]
    result.visible=true
    place(result,state.result)
    result.scale.setScalar(state.size)
    camera.aspect=aspect
    camera.updateProjectionMatrix()
    cover.material.opacity=state.darkness
    renderer.autoClear=false
    try{renderer.clearDepth();renderer.render(overlay,camera)}
    finally{renderer.autoClear=true}
  }
  signal.addEventListener('abort',()=>{
    for(const {bundle} of supplies.values())root.add(bundle)
    right.removeFromParent();left.removeFromParent()
    root.removeFromParent()
    release(root);release(overlay)
  },{once:true})
  return {hand,paint,product}
}

export function schoolWorkbench({view,call,keys,signal,canvas,get,error,level,renderer,groups,launch}){
  let loading,art,state,active=false,latched=false,aiming=false,fire=false,wheel=0,shown=false
  const models=groups.map(()=>new Set())
  function attach(joints){
    groups.forEach((ids,index)=>{
      for(const id of ids)joints.set(id,{attach(mesh){
        models[index].add(mesh)
        mesh.visible=!!state?.models?.[index]
        mesh.userData.unregister=()=>models[index].delete(mesh)
      }})
    })
  }
  function load(){
    loading??=get('arcade/SchoolWorkbench',signal).then(r=>r.arrayBuffer()).then(packet).then(source=>{
      if(!signal.aborted)art=benchArt({source,actor:view().actor,renderer,level,signal})
    }).catch(e=>{if(!signal.aborted)error(e)})
  }
  canvas.addEventListener('pointerdown',e=>{
    if(!state?.carrying||state.smoke)return
    if(e.button===2)aiming=true
    if(e.button===0&&aiming)fire=true
  },{signal,capture:true})
  canvas.addEventListener('mousedown',e=>{if(e.button===0&&aiming)fire=true},{signal})
  window.addEventListener('mouseup',e=>{if(e.button===2)aiming=false},{signal})
  window.addEventListener('pointerup',e=>{if(e.button===2)aiming=false},{signal})
  window.addEventListener('blur',()=>{aiming=fire=false;wheel=0},{signal})
  canvas.addEventListener('wheel',e=>{
    if(!aiming||!state?.carrying)return
    wheel-=Math.sign(e.deltaY)*.1
    e.preventDefault();e.stopImmediatePropagation()
  },{signal,capture:true,passive:false})
  function key(code){
    return state?.carrying&&(state.smoke&&code==='KeyE'||aiming&&(code==='KeyE'||code==='KeyQ'))||
      active&&(code==='KeyE'||code==='KeyR')
  }
  function update(button,dt){
    const {pos,actor,sweep,look,camera}=view()
    const yaw=aiming?(look??actor.root.rotation.y):actor.root.rotation.y
    const hits=[]
    if(sweep)for(const shot of state?.impact?.shots||[]){
      const [x,y,z]=shot.pose,[vx,vy,vz]=shot.v
      const d=sweep({x,y,z},Math.atan2(-vx,-vz),-Math.atan2(vy,Math.hypot(vx,vz)),3)
      if(d<3)hits.push(shot.id,d)
    }
    const origin=camera.position
    state=call('SchoolWorkbench',button,dt,[pos.x,pos.y,pos.z,yaw,...(art?.hand()||[]),origin.x,origin.y,-origin.z],hits)
    return state
  }
  let advanced=false
  function gameAction(dt){
    if(!state?.carrying&&!state?.impact?.active)return
    const start=state.carrying
    const pressed=[]
    if(state.smoke){
      if(keys.has('KeyE')||view().schoolView.holding)pressed.push('A')
    }else if(aiming){
      pressed.push('Aim')
      if(fire)pressed.push('Fire')
      if(keys.has('KeyE'))pressed.push('A')
      if(keys.has('KeyQ'))pressed.push('B')
    }
    let button=pressed.join(',')
    if(wheel&&aiming)button+='@0|0|'+wheel
    wheel=0;fire=false
    update(button,dt)
    advanced=true
    if(!state?.carrying&&start){view().bag.refresh();aiming=false}
    if(!state?.impact?.active)return
    const {pos,actor,look}=view()
    return {busy:true,position:[pos.x,pos.y,pos.z],yaw:look??actor.root.rotation.y,clip:state.impact.clip,time:state.impact.age}
  }
  function inspect(dt,allowed){
    const {schoolView,camera,bag,pos,blocked}=view()
    const prior=active
    active=false
    const held=keys.has('KeyR')||schoolView.secondaryHolding?'Y':keys.has('KeyE')||schoolView.holding?'A':''
    if(!held)latched=false
    const button=allowed&&prior&&!latched?held:''
    const carried=!!state?.carrying
    if(!advanced)update(button,dt)
    advanced=false
    if(!state)return false
    if(state.show){launch();latched=true;return true}
    if(button&&!state.available)latched=true
    if(state.pose||state.available||state.carrying||state.clouds)load()
    if(art)art.paint(state,dt,view())
    if(!!state.carrying!==carried)bag.refresh()
    if(state.available&&allowed&&art&&!state.carrying){
      const [x,,z]=state.at
      const dx=x-pos.x,dz=z-pos.z
      if(!blocked(dx,dz,Math.hypot(dx,dz))){
        active=true
        schoolView.holdPrompt({...state,key:state.button?'R':'E',button:state.button?'Y':''},camera)
      }
    }else if(state.carrying&&allowed&&state.impact?.label){
      const [x,y,z]=art?.hand()||[pos.x,pos.y+1,pos.z]
      schoolView.holdPrompt({at:[x,y+.18,z],held:state.impact.held,label:state.impact.label,key:'E'},camera)
    }else if((prior||shown)&&allowed)schoolView.holdPrompt()
    shown=!!state.carrying&&allowed
    return active||state.smoke||state.impact?.active
  }
  let restore
  function tick(button,dt){
    const {actor,camera}=view()
    if(!restore)restore={near:camera.near,fov:camera.fov,visible:actor.group.visible}
    update(button,dt)
    state.models.forEach((visible,index)=>{
      for(const mesh of models[index])mesh.visible=state.show&&visible
    })
    if(state.show){
      actor.group.visible=false
      aim(camera,{camera:state.camera,fov:60,near:.01})
      renderer.render(level,camera)
      art.product(state,camera.aspect)
    }else{
      actor.group.visible=restore.visible
      camera.near=restore.near;camera.fov=restore.fov;camera.updateProjectionMatrix()
      restore=null
    }
    return state
  }
  function throwCamera(){
    const shot=state?.impact?.camera
    if(!shot)return
    const {camera,actor}=view()
    actor.group.visible=true
    aim(camera,{camera:shot,fov:camera.fov,near:camera.near})
  }
  return {key,attach,inspect,gameAction,tick,throwCamera,ready:()=>active||state?.smoke||state?.impact?.active,carrying:()=>state?.carrying}
}
