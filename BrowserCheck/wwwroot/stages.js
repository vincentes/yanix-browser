import {mobile} from './device.js'
import {fitSenpai} from './story-senpai.js'
// Draw native game scenes behind their active WebAssembly controllers.
import * as T from './vendor/three.module.min.js'
import {scenery} from './scenery.js'
import {titleResources} from './title-props.js'
import {titleEffects} from './title-effects.js'
import {sizeScreen,watchResolution} from './browser-screen.js'
import {titleCamera} from './title-camera.js'
import {projectTitle} from './skin.js'
import {customizeModel} from './customize.js'
import {sideStages,sideStage} from './side-stage.js'
import {makeRig,playerModel} from './actors.js'
import {storyStages,storyStage} from './story-stage.js'

const available=new Set(['NewTitleScene','SenpaiScene',...storyStages,...sideStages,'WeekSelectScene','MissionModeScene'])
const angle=Math.PI/180
function cameraFromLevel(camera,data){
  const desc=data.cameras.find(([name])=>/^main ?camera$/i.test(name))||data.cameras[0]
  if(!desc)return
  const [,m,fov]=desc
  const flip=new T.Matrix4().makeScale(1,1,-1)
  const view=new T.Matrix4().set(...m).premultiply(flip).multiply(flip)
  view.decompose(camera.position,camera.quaternion,new T.Vector3())
  camera.fov=fov
}

// Retain a single live stage as menu inputs and subtitle frames arrive.
// Dropping a stage aborts its pending response and frees its GPU resources.
let active
export const awaitingStage=()=>!!active&&!active.ready()
export const studioPrints=()=>active?.prints?.()
export const pointedWeek=e=>active?.pickWeek?.(e)
export function updateStage(s,get){
  const stage=!s.next&&s.controller!=='TimelineScript'?(s.storyStage??(available.has(s.scene)?s.scene:null)):null
  const appearance=stage&&s.storySenpai?JSON.stringify(s.storySenpai):null
  if(active?.name!==stage||active&&active.appearance!==appearance){
    active?.dispose()
    active=null
    if(!stage)return
    active=stagePlayer(stage,get)
    active.appearance=appearance
  }
  active?.set(s)
}

function stagePlayer(name,get){
  const host=document.querySelector('#player')
  const title=name==='NewTitleScene'
  let film
  const studio=name==='PortraitScene'
  const setup=name==='SenpaiScene'
  const week=name==='WeekSelectScene'
  const mission=name==='MissionModeScene'
  const shelves=[]
  const canvas=document.createElement('canvas')
  canvas.className='set'
  canvas.dataset.scene=name
  canvas.setAttribute('aria-hidden','true')
  const abort=new AbortController()
  const extra=title?titleResources(get,abort.signal):null
  let s,renderer,effects,world,rigs=[],destroyed=false,frame=0,stamp=0,age=0
  let width=0,height=0,phase=-1,transition=1,pose
  const camera=new T.PerspectiveCamera(60,1,.035,380)
  const scene=new T.Scene()
  scene.background=new T.Color(setup?0xff83ff:0xbbe2ff)
  scene.fog=new T.FogExp2(0xfff6fa,title?.018:.012)
  if(setup)scene.fog=new T.FogExp2(0xff8aff,.055)
  const hemi=new T.HemisphereLight(0xfff7fa,0xb7b3ce,2.35)
  const sun=new T.DirectionalLight(0xfff5eb,2.18)
  sun.position.set(-5,8,-6)
  scene.add(hemi,sun)
  if(week){
    scene.background=new T.Color(0x0000cc)
    scene.fog=null
    hemi.intensity=2.7
    sun.intensity=1.45
  }
  if(mission){
    scene.background=new T.Color(0x090821)
    scene.fog=new T.FogExp2(0x001334,.17)
    sun.intensity=.25
    sun.color.set(0x5252cb)
    hemi.intensity=.93
    const fromScreen=new T.PointLight(0xdb1639,2.6,3)
    fromScreen.position.set(0,1.2,-3.85)
    scene.add(fromScreen)
    const back=new T.PointLight(0x4d7bff,1.1,6)
    back.position.set(.45,2,-1.2)
    scene.add(back)
  }
  function pickWeek(event){
    if(!canvas.isConnected||s.mode!=='week'||s.confirm)return
    const box=canvas.getBoundingClientRect()
    const point=new T.Vector2(
      (event.clientX-box.left)*2/box.width-1,
      1-(event.clientY-box.top)*2/box.height
    )
    const ray=new T.Raycaster()
    ray.setFromCamera(point,camera)
    const nearest=ray.intersectObjects(shelves.map(row=>row.o),false)[0]
    if(nearest)return nearest.object.userData.era%100
  }
  function prepareShelf(){
    for(const o of world.root.children){
      const index=o.userData.era
      if(index===1)o.visible=!s.era
      if(!index||index<100)continue
      const i=index%100
      if(index<200&&!s.era){
        const mat=o.material=o.material.clone()
        mat.map=world.source.texture(world.data.sleeves[i-1],[1,1,0,0])
        mat.color.set(0xffffff)
      }
      const origin=o.matrix.clone()
      const raised=origin.clone()
      raised.elements[12]-=.05
      raised.elements[13]+=.05
      if(index>200)raised.multiply(new T.Matrix4().makeTranslation(0,-.0003,0))
      shelves.push({o,i,origin,raised,alpha:0})
    }
  }

  function set(next){
    s=next
    canvas.dataset.phase=s.phase
    if(!world&&!destroyed&&extra)extra.preload(s.titleDisplay.rival)
    if(!world||destroyed)return
    if(film)return film.set(s)
    if(title){
      if(phase!==s.phase){
        transition=phase===-1?1:0
        phase=s.phase
      }
      host.dataset.title=s.phase
    }
    for(const [id,rig,alt] of rigs){
      const isAlt=title?!!s.era:s.week===2
      rig.root.visible=alt===null||alt===isAlt
      if(id==='RivalAnim'&&s.walk)rig.play(s.walk)
      if(setup)rig.customize(s)
      if(mission){
        const modern=id==='Info'||id==='Chair'
        rig.root.visible=modern?!s.era:!!s.era
        if(id==='Info'&&s.motion)rig.play(s.motion)
        if(id==='Chair')rig.seek('InfoChairWelcome',5)
      }
    }
    if(!title&&s.camera&&s.angles){
      camera.position.set(s.camera[0],s.camera[1],-s.camera[2])
      camera.rotation.set(-s.angles[0]*angle,-s.angles[1]*angle,s.angles[2]*angle,'YXZ')
    }
    if(s.cast){
      for(const [key,rig] of rigs){
        const clip=s.cast[key]
        if(clip)rig.seek(clip[0],clip[1],clip[0]?.includes('Idle'))
      }
    }
  }

  function draw(now){
    if(destroyed)return
    frame=requestAnimationFrame(draw)
    if(document.hidden||now-stamp<1000/45)return
    const dt=Math.min(.12,(now-stamp)*.001)
    stamp=now
    age+=dt
    if(innerWidth!==width||innerHeight!==height){
      width=innerWidth;height=innerHeight
      if(studio)renderer.setSize(512,512,false)
      else sizeScreen(renderer,width,height,1.6)
      camera.aspect=studio?1:width/height
      camera.updateProjectionMatrix()
    }
    if(title&&s.camera&&s.lookAt){
      const moving=transition<1
      ;[transition,pose]=titleCamera(camera,s,dt,transition,pose)
      if(moving)projectTitle(camera)
    }
    if(week){
      for(const row of shelves){
        const {o,i,origin,raised}=row
        const alpha=row.alpha=T.MathUtils.lerp(row.alpha,i===s.week?1:0,1-Math.exp(-12*dt))
        for(let k=12;k<15;k++)o.matrix.elements[k]=T.MathUtils.lerp(origin.elements[k],raised.elements[k],alpha)
        o.matrixWorldNeedsUpdate=true
      }
    }
    if(setup)world.root.position.z=-((age*s.pan)%36)
    film?.draw(s,dt)
    for(const [name,rig] of rigs)if(name!=='Chair'&&rig.root.visible&&!s.cast)rig.update(dt)
    const triangles=effects?effects.draw(s,age):film?.render?.(renderer,s)??(renderer.render(scene,camera),renderer.info.render.triangles)
    film?.overlay?.(renderer)
    if(!canvas.isConnected){
      document.querySelector('#garden').after(canvas)
      host.classList.add('hasStage')
      host.dataset.stage=name
      canvas.dataset.triangles=triangles
      canvas.dataset.cast=rigs.length
    }
  }
  async function load(){
    const res=await get('stage/'+name,abort.signal)
    const packet=await scenery(await res.arrayBuffer())
    if(destroyed){packet.dispose();return}
    if(s.storySenpai){
      try{await fitSenpai(packet,name,s.storySenpai,get,abort.signal)}
      catch(error){packet.dispose();throw error}
      if(destroyed){packet.dispose();return}
    }
    world=packet
    scene.add(world.root)
    if(setup){
      const corridor=world.root.clone()
      corridor.position.z=72
      corridor.scale.z=1
      world.root.add(corridor)
    }
    if(week)prepareShelf()
    if(mission&&s.era)hemi.intensity=1.65
    if(mission)for(const o of world.root.children)if(o.userData.era)o.visible=o.userData.era===(s.era?2:1)
    cameraFromLevel(camera,world.data)
    const group=new T.Group()
    group.scale.z=-1
    scene.add(group)
    for(const [key,entry] of Object.entries(world.data.cast)){
      // Story actors carry a per-renderer outfit selector. Only a scene
      // explicitly using the player's model supplies a string and bone paths.
      const player=typeof entry.wardrobe==='string'
      if(Array.isArray(entry.wardrobe)){
        const [selector,slot,choices]=entry.wardrobe
        const outfit=choices[s.wardrobe?.[selector]??1]
        if(outfit)entry.renderers[slot]=outfit
      }
      for(const alt of entry.classicDay?[false,true]:[null]){
        const fields=alt?entry.classicDay:entry.day
        const rig=player?await playerModel(await (await get('actor',abort.signal)).arrayBuffer(),entry.wardrobe==='night',!!s.era):makeRig(world.source,fields?{...entry,renderers:fields.map(i=>entry.renderers[i])}:entry)
        if(destroyed){rig.dispose();return}
        if(player)rig.extend(world.source,entry)
        const parent=new T.Group()
        parent.matrix.set(...entry.parent)
        parent.matrixAutoUpdate=false
        if(setup)rig.customize=customizeModel(world.source,entry,rig,key)
        parent.add(rig.root)
        group.add(parent)
        rig.play(entry.default,0)
        rigs.push([key,rig,alt])
      }
    }
    if(mission){
      const rigFor=key=>rigs.find(([id])=>key===id)?.[1]
      const chair=rigFor('Chair'),info=rigFor('Info')
      // The chair's first joint is the parent transform of the seated rig.
      chair.bones[0].add(info.root)
      // Keep the final chair transform while the idle clip loops.
      chair.root.rotation.y=Math.PI
      const glass=info.meshes[1].material[1]
      if(glass)glass.emissive.set(0xffffff)
      for(const mesh of info.meshes){
        for(const mat of [mesh.material].flat())mat.color.convertLinearToSRGB()
      }
    }
    renderer=new T.WebGLRenderer({canvas,antialias:!mobile,powerPreference:'high-performance'})
    if(!studio)watchResolution(()=>{width=0},abort.signal)
    if(title)effects=titleEffects(scene,world,camera,renderer,rigs,extra)
    if(sideStages.includes(name))film=sideStage({name,canvas,world,rigs,scene,camera,hemi,sun,s,get})
    if(s.storyStage||storyStages.includes(name))film=storyStage({name,canvas,world,rigs,scene,camera,hemi,sun,s})
    set(s)
    stamp=performance.now()-50
    draw(performance.now())
  }
  function dispose(){
    if(destroyed)return
    destroyed=true
    abort.abort()
    cancelAnimationFrame(frame)
    canvas.remove()
    host.classList.remove('hasStage')
    delete host.dataset.title
    delete host.dataset.stage
    for(const [,rig] of rigs)rig.dispose()
    film?.dispose()
    effects?.dispose()
    world?.dispose()
    renderer?.dispose()
    renderer?.forceContextLoss()
  }
  load().catch(e=>{
    if(destroyed)return
    console.error('Scene renderer',name,e)
    host.dispatchEvent(new CustomEvent('sceneerror', { bubbles: true, detail: e }))
    dispose()
  })
  return {name,set,dispose,pickWeek:week?pickWeek:null,ready:()=>destroyed||canvas.isConnected&&(!studio||film.ready()),prints:()=>film?.prints?.()}
}
