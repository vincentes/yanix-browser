// Spatial stage for cabinets whose source scenes have a physical arena.
import * as T from './vendor/three.module.min.js'
import {scenery} from './scenery.js'
import {makeRig} from './actors.js'
import {skybox} from './title-effects.js'
import {skyMaterials} from './arcade-environment.js'
import {particleSystems} from './arcade-particles.js'
import {arenaFloor,arenaRig,arenaBeams,upperBody} from './arcade-hns.js'

function pose(node,p){
  node.position.fromArray(p)
  node.quaternion.fromArray(p,3)
  node.scale.fromArray(p,7)
}

function actor(world,descriptor,shadow){
  const {source,data}=world
  const rig=makeRig(source,descriptor)
  world.root.add(rig.root)
  const pieces=new Map(descriptor.renderers.map((part,i)=>[part.id,rig.meshes[i]]))
  const updateArena=data.arena&&arenaRig(world,descriptor,pieces)
  const layer=descriptor.upper&&upperBody(source,descriptor,rig)
  const joint=t=>rig.bones[descriptor.ids[t]]
  const origin=joint(descriptor.origin)
  const spot=rig.root.children.find(part=>part.material?.isShaderMaterial)
  function hide(){
    rig.root.visible=false
    if(spot)spot.visible=false
  }
  function draw(item,dt){
    rig.root.visible=true
    // Fold the facing scale into the mesh transform. Mirrored sprites and
    // skeletal actors use the opposite winding when they turn around.
    pose(rig.root,item.p)
    origin.position.set(0,0,0)
    origin.quaternion.identity()
    origin.scale.set(1,1,1)
    if(spot){
      spot.visible=!!shadow
      spot.position.set(0,.009,0)
    }
    if(layer)layer.reset()
    if(item.clip){
      rig.play(item.clip,item.blend,item.t)
      rig.update(dt)
      rig.seek(item.clip,item.t,item.loop)
      if(layer&&item.overlay)layer.apply(item.overlay)
    }
    if(item.active){
      for(const [id,mesh] of pieces)mesh.visible=item.active.includes(id)
      for(const [id,slot,name] of item.maps){
        const idMap=data.maps[name],mesh=pieces.get(id)
        if(!mesh?.material[slot]||idMap==null||idMap<0)continue
        if(mesh.material[slot].userData.source===name)continue
        const old=mesh.material[slot]
        const next=old.clone()
        if(old.userData.base)next.color.copy(old.userData.base)
        if(old.userData.source)old.dispose()
        next.map=source.texture(idMap,[1,1,0,0])
        delete next.userData.base
        next.userData.source=name
        mesh.material[slot]=next
      }
      if(updateArena)updateArena(item.colors,world.time)
      else for(const [id,slot,tint] of item.colors||[]){
        const mesh=pieces.get(id)
        if(!mesh)continue
        for(let i=0;i<mesh.material.length;i++){
          if(slot!==-1&&slot!==i)continue
          let m=mesh.material[i]
          if(!m.userData.base){
            if(tint.every(v=>v===1))continue
            m=mesh.material[i]=m.clone()
            m.userData.base=m.color.clone()
          }
          m.color.copy(m.userData.base).multiply(new T.Color().fromArray(tint))
          m.transparent=tint[3]<1
          m.opacity=tint[3]
        }
      }
      for(const [id,parent,p] of item.changes){
        const here=joint(id),up=parent?joint(parent):rig.root
        if(!here||!up||here===origin)continue
        if(here.parent!==up)up.add(here)
        pose(here,p)
        if(!parent){
          rig.root.updateMatrix()
          here.applyMatrix4(rig.root.matrix.clone().invert())
        }
      }
    }
  }
  hide()
  return {hide,draw,stop:()=>rig.mixer.stopAllAction()}
}

function floorTarget(panels,art,root){
  const desc=panels.nodes.find(n=>n.tag==='Ring'&&n.widgets.some(w=>w.kind==='UITexture'))?.widgets[0]
  const image=desc&&art.images.get(desc.texture)
  if(!image)return
  const map=new T.Texture(image)
  map.needsUpdate=true
  map.colorSpace=T.SRGBColorSpace
  const material=new T.MeshBasicMaterial({map,side:T.DoubleSide,transparent:true,depthWrite:false})
  const target=new T.Mesh(new T.PlaneGeometry(desc.w,desc.h),material)
  root.add(target)
  return target
}

export async function stage3d(host,source,panels,art,signal){
  const world=await scenery(source)
  if(signal.aborted){world.dispose();return}
  const {data}=world
  const beams=data.arena&&arenaBeams(world)
  if(data.arena)arenaFloor(world)
  const ambient=skyMaterials(world)
  const particles=particleSystems(world)
  const scene=new T.Scene()
  const camera=new T.PerspectiveCamera(60,16/9,.01,1000)
  scene.add(world.root)
  if(data.sky)scene.add(skybox(data.sky,world.source))
  else scene.background=data.arena?new T.Color().setRGB(...data.arena.background.slice(0,3),T.SRGBColorSpace):new T.Color(0x26314b)
  scene.add(new T.AmbientLight(new T.Color().fromArray(data.ambient),Math.PI))
  for(const [direction,c,intensity] of data.lights){
    const lamp=new T.DirectionalLight(new T.Color().fromArray(c),Math.PI*intensity)
    lamp.position.set(-direction[0],-direction[1],direction[2])
    scene.add(lamp)
  }
  const cast=new Map(),effects=new Map()
  function drawInstances(pool,templates,items,dt,shadow){
    for(const list of pool.values())for(const entry of list)entry.hide()
    const used=new Map()
    for(const item of items){
      const desc=templates[item.id]
      if(!desc)continue
      if(!pool.has(item.id))pool.set(item.id,[])
      const list=pool.get(item.id),i=used.get(item.id)||0
      used.set(item.id,i+1)
      if(!list[i])list[i]=actor(world,desc,shadow)
      list[i].draw(item,dt)
    }
  }
  const ring=floorTarget(panels,art,world.root)
  const canvas=document.createElement('canvas')
  canvas.className='arcadeStage'
  Object.assign(canvas.style,{position:'absolute',inset:0,width:'100%',height:'100%',display:'block'})
  host.prepend(canvas)
  const renderer=new T.WebGLRenderer({canvas,antialias:true,powerPreference:'high-performance'})
  let last=0
  function draw(state){
    const dt=Math.min(.2,Math.max(0,state.clock-last))
    last=world.time=state.clock
    const {p,fov,near,far}=state.camera
    camera.position.set(p[0],p[1],-p[2])
    camera.quaternion.set(-p[3],-p[4],p[5],p[6])
    if(camera.fov!==fov||camera.near!==near||camera.far!==far){
      camera.fov=fov
      camera.near=Math.max(.001,near)
      camera.far=far
      camera.updateProjectionMatrix()
    }
    const width=Math.min(1920,Math.round(canvas.clientWidth*Math.min(devicePixelRatio,1.5)))
    if(width>0&&canvas.width!==width)renderer.setSize(width,Math.round(width*9/16),false)
    ambient(state)
    particles(state)
    if(beams)beams(state,camera)
    drawInstances(cast,data.cast,state.actors,dt,true)
    drawInstances(effects,data.effects,state.effects,dt,false)
    if(ring){
      ring.visible=!!state.ring
      if(state.ring){pose(ring,state.ring);ring.position.y+=.012}
    }
    renderer.render(scene,camera)
    if(state.photo&&!art.images.has('victory')){
      // The end card is the last rendered frame, kept entirely in this page.
      const shot=document.createElement('canvas')
      shot.width=canvas.width
      shot.height=canvas.height
      shot.getContext('2d').drawImage(canvas,0,0)
      art.images.set('victory',shot)
    }
    canvas.dataset.triangles=renderer.info.render.triangles
  }
  signal.addEventListener('abort',()=>{
    for(const pool of [cast,effects])for(const list of pool.values())for(const entry of list)entry.stop()
    world.dispose()
    renderer.dispose()
    renderer.forceContextLoss()
    canvas.remove()
  },{once:true})
  return draw
}
