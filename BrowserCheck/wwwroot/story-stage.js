import {storyOptics} from './story-optics.js'
import {skybox} from './title-effects.js'
import {release} from './packet.js'
import {storyEffects} from './story-effects.js'
import {storyPose} from './story-pose.js'
import {storyLayers} from './story-layers.js'
import {framedPortrait} from './story-portrait.js'
import {corridorProjector,introduction} from './story-intro.js'
import {expressions} from './story-faces.js'
import {sampleScalar} from './story-curves.js'
import * as T from './vendor/three.module.min.js'
import {cameraTracks} from './story-camera.js'
import {courtyardLight} from './story-sequence.js'
import {legacyStage} from './story-legacy.js'

// Keep cinematic sets attached to the level for their whole lifetime. Only
// visibility, Transform properties and AnimationState times cross on a tick.
export const storyStages=['GenocideScene','IntroScene','SuicideScene','OsanaJokeScene','AbductionScene','ConfessionScene','CourtroomScene','TrueEndingScene','NewIntroScene','KokonaTutorialScene','WalkToSchoolScene','PhoneScene','OsanaWarningScene','LivingRoomScene','BusStopScene','PostCreditsScene','PostAmaiScene','VisualNovelScene','ThanksForPlayingScene']
let durations
export function sendDurations(call){
  if(!durations)return
  call('StoryDurations',durations)
  durations=null
}
const rad=Math.PI/180
const rotation=a=>new T.Euler(a[0]*rad,a[1]*rad,a[2]*rad,'YXZ')
export function glassPieces(scene,world,rows){
  const parts=new Set(world.data.shards)
  const templates=new Map()
  for(const obj of world.root.children){
    if(!parts.has(obj.userData.era))continue
    obj.visible=false
    templates.set(obj.userData.era,obj)
  }
  const group=new T.Group()
  group.scale.z=-1
  scene.add(group)
  const material=new T.MeshPhongMaterial({
    side:T.DoubleSide,color:0xb7d2e4,specular:0xffffff,shininess:22,
    opacity:.42,transparent:true,depthWrite:false
  })
  const shards=[]
  for(const [i,row] of rows.entries()){
    const ref=templates.get(row.id)
    if(!ref)continue
    const obj=new T.Mesh(ref.geometry,material)
    obj.scale.fromArray(row.s)
    obj.position.fromArray(row.p)
    obj.rotation.copy(rotation(row.r))
    group.add(obj)
    shards.push([obj,row.p[1],obj.quaternion.clone(),i])
  }
  const spin=new T.Quaternion()
  return {
    set(s){
      group.visible=!!s.glass
      if(!group.visible)return
      spin.fromArray(s.glassSpin)
      for(const [obj,y,initial,i] of shards){
        obj.quaternion.multiplyQuaternions(initial,spin)
        obj.position.y=s.glassY?.[i]??y
      }
    },
    dispose(){material.dispose()}
  }
}
export function storyStage({name,canvas,world,rigs,scene,camera,hemi,sun,s}){
  const {picture}=world.data
  const intro=name==='NewIntroScene'
  const walk=name==='WalkToSchoolScene'
  const tutorial=name==='KokonaTutorialScene'
  const novel=name==='VisualNovelScene'
  const gallery=name==='ThanksForPlayingScene'
  const backdrops=new Map()
  if(novel){
    durations=JSON.stringify(Object.fromEntries(Object.entries(world.data.cast).map(([key,actor])=>[
      key,Object.fromEntries(Object.entries(actor.clips).map(([clip,[seconds]])=>[clip,seconds]))])))
    for(const [key,index] of Object.entries(world.data.backdrops))
      backdrops.set(key,world.source.texture(index,[1,1,0,0]))
  }
  const actorInfo=new Map()
  let overlay,silhouette
  const track=cameraTracks(name,world,rigs,camera,canvas)
  if(picture){
    scene.background=new T.Color().setRGB(...picture.background,T.SRGBColorSpace)
    camera.fov=picture.fov
  }
  const sky=picture?.sky?skybox(picture.sky,world.source):null
  if(sky)scene.add(sky)
  scene.fog=picture?.fog?new T.FogExp2(new T.Color().setRGB(...picture.fog[0],T.SRGBColorSpace),picture.fog[1]):null
  if(tutorial)scene.background=new T.Color(0xcce5ff)
  hemi.intensity=2.7
  sun.intensity=1.55
  if(name==='StreetScene'){
    camera.near=picture.near
    camera.far=picture.far
    hemi.color.set(0xbfc7ff)
    hemi.groundColor.set(0xa89dae)
    hemi.intensity=1.84
    sun.color.set(0xffefe5)
    sun.intensity=1.2
    scene.background=new T.Color(0x191736)
    if(sky)sky.visible=false
  }
  if(world.data.keyLight){
    const [color,strength,direction]=world.data.keyLight
    sun.position.fromArray(direction)
    sun.intensity=strength
    sun.color.setRGB(...color)
    hemi.color.setRGB(...picture.background)
  }
  if(world.data.trilight)courtyardLight(scene,world.data.trilight,hemi)
  const optics=s.optics?storyOptics(scene,camera,picture):null
  const effects=storyEffects(scene,world)
  const sets=[]
  for(const mesh of world.root.children){
    const id=mesh.userData.era
    if(!id||world.data.shards?.includes(id)||id===world.data.stove?.water||id===world.data.stove?.heat)continue
    if(mesh.matrixAutoUpdate)mesh.updateMatrix()
    const origin=mesh.matrix.clone()
    mesh.matrixAutoUpdate=false
    sets.push({mesh,origin,id})
  }
  for(const [id,rig] of rigs){
    const entry=world.data.cast[id]
    const parent=rig.root.parent
    const shadow=rig.root.children.find(m=>m.material?.isShaderMaterial)
    if(shadow){
      shadow.visible=tutorial||walk
      rig.bones[0].add(shadow)
    }
    // The casual outfit's opaque face shader ignores its hair atlas's
    // cutout channel. Rendering both materials as cutouts hides the face.
    const casual=entry.novel?3:entry.outfits?.[1][0]??(id==='SecondKizana'?0:null)
    if(casual!=null)rig.meshes[casual].material[2].alphaTest=0
    if(entry.seated){
      silhouette??=new T.MeshBasicMaterial({color:0,transparent:true,opacity:entry.renderers[0].materials[0][1][3]})
      for(const mesh of rig.meshes)mesh.material=mesh.material.map(()=>silhouette)
    }
    if(entry.overlay){
      // ScaleCamera clears depth, retaining the pixels of the trial camera.
      for(const mesh of rig.meshes)mesh.layers.set(1)
      hemi.layers.enable(1)
      sun.layers.enable(1)
      overlay=renderer=>{
        if(!rig.root.visible)return
        const background=scene.background,clear=renderer.autoClear
        renderer.autoClear=false
        scene.background=null
        camera.layers.set(1)
        renderer.clearDepth()
        renderer.render(scene,camera)
        camera.layers.set(0)
        scene.background=background
        renderer.autoClear=clear
      }
    }
    const faces=[]
    entry.renderers.forEach((part,i)=>{
      if(part.expressions)faces.push(expressions(world.source,part,rig.meshes[i]))
    })
    const layers=novel||gallery||name==='BusStopScene'||name==='ConfessionScene'||(intro&&id==='Stalker')?storyLayers(world.source,entry,rig):null
    let lamp
    if(id==='Shrine'){
      const [bone,color,intensity,range]=entry.light
      lamp=new T.PointLight(new T.Color(...color),intensity,range,0)
      rig.bones[bone].add(lamp)
    }
    actorInfo.set(rig,{entry,parent,base:parent.matrix.clone(),faces,layers,lamp})
  }
  const disposeProjector=intro&&!s.hideStains?corridorProjector(world):null
  const background=scene.background
  const white=intro?new T.Color(0xffffff):null
  const flip=new T.Matrix4().makeScale(1,1,-1)
  const cameraParent=new T.Matrix4()
  const opening=intro?introduction(world,rigs,camera):null
  const corrections=intro||walk||['BusStopScene','ConfessionScene','TrueEndingScene'].includes(name)?storyPose(world,rigs):null
  const legacy=legacyStage(name,world,sets,rigs,camera,canvas)
  const shards=intro&&s.instances?glassPieces(scene,world,s.instances):null
  function set(s){
    corrections?.restore()
    if(name==='GenocideScene'){
      if(sky)sky.visible=!!s.sequence
      sun.visible=!!s.sequence
    }
    if(s.camera&&s.angles){
      camera.position.set(s.camera[0],s.camera[1],-s.camera[2])
      camera.rotation.set(-s.angles[0]*rad,-s.angles[1]*rad,s.angles[2]*rad,'YXZ')
    }
    if(novel)scene.background=backdrops.get(s.second?'second':s.novel)
    if(intro){
      scene.background=background
      const reflection=s.cast?.Reflection
      if(reflection){
        // Keep a neutral eye-height framing for the fitted uniform.
        camera.position.y=1.43
        camera.position.z=1.2+Math.max(0,-s.camera[2])*.55
        camera.lookAt(0,1.31,0)
      }else if(s.cast?.Stalker){
        // Follow the shot's push and turn over the shoulder of the
        // fitted character so the camera never passes through her mesh.
        const turn=Math.max(0,s.camera[0])
        camera.position.set(.39+turn*.5,1.43,.86+Math.max(0,s.camera[2]+.25)*.22)
        camera.lookAt(0,1.3,-4.5)
      }
      const light=s.sets?.[15738]?s.brightness:reflection?0.67:s.cast?.Corridor?0.5:1
      hemi.intensity=2.7*light
      sun.intensity=1.55*light
      const saturation=reflection?0:s.saturation
      canvas.style.filter=optics||saturation===1?'':'saturate('+saturation+')'
    }
    for(const {mesh,origin,id} of sets){
      const xyz=s.sets?.[id]
      mesh.visible=!!xyz
      if(!xyz)continue
      mesh.matrix.copy(origin)
      if(s.environment&&[5304,4885,7902].includes(id)){
        const [p,q,scale]=s.environment
        mesh.matrix.premultiply(new T.Matrix4().compose(new T.Vector3(...p),new T.Quaternion(...q),new T.Vector3(...scale)))
      }
      if(gallery){
        // The gradient quad is a child of the travelling camera. The
        // weapon display revolves around its common parent in the level.
        if(id===4712){
          mesh.matrix.elements[12]+=s.camera[0]
          mesh.matrix.elements[14]+=s.progress
        }
        if(id===4962)mesh.matrix.premultiply(new T.Matrix4().makeRotationZ(-3.6*s.galleryTime*rad))
      }
      if(walk)mesh.matrix.elements[12]+=xyz[0]-(id===4331?160:0)
      if(tutorial&&id===1743)mesh.matrix.elements[12]-=xyz[0]
      mesh.matrixWorldNeedsUpdate=true
    }
    for(const [key,rig,alt] of rigs){
      const entry=world.data.cast[key]
      const pose=entry.seated?[entry.default,s.cast.Judge[1]]:entry.exhibit||entry.overlay?['',0]:track.pose(s,key,s.cast?.[key],entry)
      rig.root.visible=!!pose&&(alt===null||alt===(s.week===2))
      if(entry.cameraRelative&&s.hideInserts)rig.root.visible=false
      if(!rig.root.visible)continue
      if(entry.cameraRelative&&entry.weapon!=null)rig.meshes[entry.weapon].visible=!s.hideWeapons
      const [clip,time,position,angles,p,r]=pose
      if(entry.cup!=null)rig.meshes[entry.cup].visible=!!s.cups?.[key]
      if(entry.outfits){
        const visible=entry.outfits[+(s.week>1)]
        rig.meshes.forEach((mesh,i)=>mesh.visible=visible.includes(i))
      }
      if(entry.novel){
        const visible=entry.novel[s.novel]
        rig.meshes.forEach((mesh,i)=>mesh.visible=visible.includes(i))
      }
      const {parent,base,faces,layers,lamp}=actorInfo.get(rig)
      parent.matrix.copy(base)
      if(entry.overlay||entry.cameraRelative){
        camera.updateMatrixWorld(true)
        cameraParent.copy(flip).multiply(camera.matrixWorld).multiply(flip)
        if(entry.overlay){
          rig.root.visible=s.phase>=66&&s.phase<=68
          parent.matrix.copy(cameraParent)
        }else{
          // The three pairs and their white backdrop travel with the lens.
          scene.background=white
          parent.matrix.premultiply(cameraParent)
        }
      }
      if(entry.turntable){
        const [x,y,z]=entry.bones[0][2]
        parent.matrix.multiply(new T.Matrix4().makeTranslation(x,y,z))
          .multiply(new T.Matrix4().makeRotationY(36*s.galleryTime*rad))
          .multiply(new T.Matrix4().makeTranslation(-x,-y,-z))
      }
      if(novel&&s.placement){
        const at=s.placement[key==='Rival'?1:key==='Sister'?2:0]
        if(at)parent.matrix.setPosition(...at)
      }
      if(name==='HomeScene'&&key==='StaticPhone')rig.meshes[1].visible=!!s.showScreen
      if(key==='Shrine'&&s.shrine){
        const [location,turn,scale]=s.shrine
        const root=rig.bones[0]
        root.position.fromArray(location)
        root.quaternion.fromArray(turn)
        root.scale.fromArray(scale)
        entry.doors.forEach((bone,i)=>rig.bones[bone].rotation.copy(rotation(s.shrineDoors[i])))
        entry.items.forEach((item,i)=>rig.meshes[i].visible=!item||s.shrineItems[item])
        lamp.visible=s.shrineLight
      }
      if(angles)parent.matrix.makeRotationFromEuler(rotation(angles))
      if(position)parent.matrix.setPosition(...position)
      parent.matrixWorldNeedsUpdate=true
      const loop=entry.loops?entry.loops.includes(clip):walk||/idle|walk|pre-intro|peek/i.test(clip)
      layers?.restore()
      rig.seek(clip,time,loop)
      layers?.apply(clip,s.transitions?.[key],s.layers?.[key])
      for(const set of faces){
        const t=loop?time%entry.clips[clip][0]:time
        set(entry.blink?.length?{0:sampleScalar(entry.blink,t)}:s.expression)
      }
      if(p)rig.bones[0].position.fromArray(p)
      if(r)rig.bones[0].rotation.copy(rotation(r))
    }
    track.set(s)
    corrections?.set(s)
    opening?.(s)
    legacy?.set(s)
    shards?.set(s)
    if(name==='LivingRoomScene'&&s.tea&&s.choice){
      // The two tray steam emitters sit at the exact centers of the cup rims.
      // Project these onto the WebGL viewport separately from the NGUI text.
      camera.updateWorldMatrix(true,false)
      s.cupBounds={}
      for(const row of world.data.emitters??[]){
        if(row.name!=='leftTea'&&row.name!=='rightTea')continue
        const point=new T.Vector3(...row.center)
        point.z*=-1
        point.applyMatrix4(camera.matrixWorldInverse)
        if(point.z>=0)continue
        const factor=-.5/Math.tan(camera.fov*rad/2)/point.z
        s.cupBounds[row.name==='leftTea'?'A':'B']=[point.x*factor,-point.y*factor,.042*factor]
      }
    }
    effects.set(s)
  }
  const portrait=framedPortrait(world,rigs,optics?.render)
  return {set,overlay,render:portrait.render,draw(){track.draw?.();if(sky)sky.position.copy(camera.position)},dispose(){portrait.dispose?.();disposeProjector?.();optics?.dispose();if(sky)release(sky);effects.dispose();legacy?.dispose?.();shards?.dispose();silhouette?.dispose();for(const t of backdrops.values())t?.dispose();if(novel)durations=null}}
}
