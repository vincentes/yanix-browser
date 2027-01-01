import * as T from './vendor/three.module.min.js'
import {turntable} from './custom-preview.js'
import {skybox} from './title-effects.js'
import {storyLayers} from './story-layers.js'
import {particleSystems} from './arcade-particles.js'
import {glassPieces} from './story-stage.js'
export const sideStages=['TitleScene','OriginDreamScene','OutlanderDreamScene','StalkerHouseScene',
  'RivalBakeryScene','AsylumScene','BurazaTownScene','SwordScene','PortraitScene','CustomModeScene']
const rad=Math.PI/180
const rotation=a=>new T.Euler(a[0]*rad,a[1]*rad,a[2]*rad,'YXZ')

// Camera values come from the same world-space transform chain that the
// original scripts move. Reflect Unity's Z axis only at the scene boundary.
export function sideStage({name,canvas,world,rigs,scene,camera,hemi,sun,s,get}){
  const studio=name==='PortraitScene'
  const preview=name==='CustomModeScene'||studio?turntable(scene,canvas,get,studio):null
  const data=world.data
  const dream=name.endsWith('DreamScene')
  const night=dream||name==='AsylumScene'||name==='StalkerHouseScene'||name==='SwordScene'
  if(data.picture){
    scene.background=new T.Color().setRGB(...data.picture.background,T.SRGBColorSpace)
    camera.fov=data.picture.fov
  }
  scene.fog=null
  const sky=!(studio&&s.era)&&data.sky?.length===6?skybox(data.sky,world.source):null
  if(sky)scene.add(sky)
  if(data.fog){
    const [rgb,mode,density,start,end]=data.fog
    const color=new T.Color().setRGB(...rgb,T.SRGBColorSpace)
    scene.fog=mode===1?new T.Fog(color,start,end):new T.FogExp2(color,density)
    if(!sky&&dream)scene.background=color
  }
  if(dream){
    hemi.color.set(0xd5e4ff)
    hemi.groundColor.set(0xacb4e6)
    hemi.intensity=2.35
    sun.intensity=1.7
  }else if(night){
    hemi.intensity=1.28
    sun.color.set(0xb9c3ff)
    sun.intensity=.97
  }
  // In the desktop studio the backdrop panel is behind the student.
  // A DOM overlay would obscure the face and be absent in the captured file.
  const background=s.customStudio?data.portraitBackdrop??data.studioGradient:data.studioGradient
  const backdrop=studio&&background!=null?world.source.texture(background,[1,1,0,0]):null
  if(studio){
    for(const o of world.root.children)o.visible=!s.era&&o.userData.era===-5
    if(backdrop)scene.background=backdrop
    scene.fog=null
    sun.intensity=1.75
  }
  const glass=dream&&s.instances?.length?glassPieces(scene,world,s.instances):null
  const baseFog=scene.fog
  const movement=[]
  for(const o of world.root.children){
    if(o.userData.era!==-1)continue
    if(o.matrixAutoUpdate)o.updateMatrix()
    o.matrixAutoUpdate=false
    movement.push([o,o.matrix.clone()])
  }
  const space=new T.Matrix4()
  const base=new Map()
  const layers=new Map()
  const faded=new Map()
  function opacity(rig,alpha){
    if(!rig||rig.appliedAlpha===alpha)return
    rig.appliedAlpha=alpha
    for(const mesh of rig.meshes){
      if(!faded.has(mesh))faded.set(mesh,{normal:mesh.material})
      const record=faded.get(mesh)
      if(alpha>.999||alpha===0){mesh.material=record.normal;continue}
      record.glass??=[record.normal].flat().map(material=>{
        const copy=material.clone()
        copy.transparent=true
        copy.depthWrite=false
        copy.alphaTest=.002
        return copy
      })
      for(const m of record.glass)m.opacity=alpha
      mesh.material=Array.isArray(record.normal)?record.glass:record.glass[0]
    }
  }
  for(const [key,rig] of rigs){
    base.set(rig,rig.root.parent.matrix.clone())
    if(s.bodyAlpha!=null)layers.set(key,storyLayers(world.source,data.cast[key],rig))
    const selection=data.cast[key]?.wardrobes?.[(s.era?2:0)+(s.night?1:0)]
    if(selection)rig.meshes.forEach((m,i)=>m.visible=selection.includes(i))
    const shadow=rig.root.children.find(o=>o.material?.isShaderMaterial)
    if(shadow){
      shadow.visible=key===data.lead||!night
      rig.bones[0].add(shadow)
    }
  }
  // Mesh batches are in the original world frame. Keep the original pivot
  // and local offsets even if a script moves one object or attaches it to a hand.
  const props=[]
  const offsetPosition=new T.Vector3()
  const hand=rigs.find(([id])=>id===data.lead)?.[1].bones[data.hand]
  const poseMatrix=new T.Matrix4(),offset=new T.Matrix4(),inverse=new T.Matrix4()
  const position=new T.Vector3(),scale=new T.Vector3(),orientation=new T.Quaternion()
  if(data.props){
    for(const mesh of world.root.children){
      const id=mesh.userData.era
      if(!data.props[id])continue
      if(mesh.matrixAutoUpdate)mesh.updateMatrix()
      mesh.matrixAutoUpdate=false
      const local=new T.Matrix4().set(...data.props[id]).invert().multiply(mesh.matrix)
      props.push({id,mesh,local})
    }
  }
  function updateObjects(next){
    if(!next.props)return
    if(hand&&next.carried&&next.grip){
      hand.updateWorldMatrix(true,false)
      world.root.updateWorldMatrix(true,false)
      const [p,r,s]=next.grip
      inverse.copy(world.root.matrixWorld).invert()
      offset.compose(position.fromArray(p),orientation.setFromEuler(rotation(r)),scale.fromArray(s))
      offset.premultiply(hand.matrixWorld).premultiply(inverse)
    }
    for(const {id,mesh,local} of props){
      const transform=next.props[id]
      mesh.visible=!!transform
      if(!transform)continue
      if(hand&&next.carried===id&&next.grip)poseMatrix.copy(offset)
      else{
        const [p,q,s]=transform
        poseMatrix.compose(position.fromArray(p),orientation.fromArray(q),scale.fromArray(s))
      }
      mesh.matrix.multiplyMatrices(poseMatrix,local)
      mesh.matrixWorldNeedsUpdate=true
    }
  }
  const effects=data.emitters?particleSystems(world):null
  const emitters=(data.emitters??[]).map(([id,root,m])=>({id,root,local:new T.Matrix4().set(...m),age:0}))
  function particles(next,dt){
    if(!effects)return
    const particles=[]
    for(const item of emitters){
      if(!next.props?.[item.root]){item.age=0;continue}
      const [p,q,s]=next.props[item.root]
      poseMatrix.compose(position.fromArray(p),orientation.fromArray(q),scale.fromArray(s))
      poseMatrix.multiply(item.local).decompose(position,orientation,scale)
      item.age+=next.paused?0:dt
      particles.push({id:item.id,serial:item.id,p:[...position,...orientation,...scale],age:item.age})
    }
    effects({particles})
  }
  // Use the installed arc sprite for the ballistic preview. The motion and
  // first contact are computed in the same coordinate system as the throw.
  const arc=data.particles?.[data.arc]
  let guide,stones
  if(arc){
    guide=new T.InstancedMesh(new T.PlaneGeometry(.045,.045),
      new T.MeshBasicMaterial({map:world.source.texture(arc.map,[1,1,0,0]),side:T.DoubleSide,
        transparent:true,blending:arc.add?T.AdditiveBlending:T.NormalBlending,depthWrite:false}),65)
    stones=new T.InstancedMesh(new T.IcosahedronGeometry(.012,1),new T.MeshLambertMaterial({color:0x93857d}),12)
    for(const batch of [guide,stones]){
      batch.count=0
      batch.frustumCulled=false
      world.root.add(batch)
    }
  }
  function place(batch,list=[]){
    if(!batch)return
    const q=camera.quaternion
    orientation.set(-q.x,-q.y,q.z,q.w)
    scale.set(1,1,1)
    batch.count=Math.min(batch.instanceMatrix.count,list.length)
    for(let i=0;i<batch.count;i++){
      poseMatrix.compose(position.fromArray(list[i]),orientation,scale)
      batch.setMatrixAt(i,poseMatrix)
    }
    batch.instanceMatrix.needsUpdate=true
  }
  function set(next){
    s=next
    if(['StalkerHouseScene','RivalBakeryScene','AsylumScene'].includes(name))
      canvas.style.filter=next.dark>.001?'brightness('+Math.max(0,1-next.dark)+')':''
    if(next.map!==undefined&&!!next.map!==(camera.far===3000)){
      camera.far=next.map?3000:380
      camera.updateProjectionMatrix()
      scene.fog=next.map?null:baseFog
    }
    if(next.view){
      const [p,q]=next.view
      camera.position.set(p[0],p[1],-p[2])
      camera.quaternion.set(-q[0],-q[1],q[2],q[3])
      if(next.fov&&camera.fov!==next.fov){
        camera.fov=next.fov
        camera.updateProjectionMatrix()
      }
      canvas.dataset.position=p.map(v=>v.toFixed(2)).join(',')
    }
    if(sky)sky.position.copy(camera.position)
    if(name==='BurazaTownScene'){
      for(const o of world.root.children)if(o.userData.era===-4)o.visible=!next.map
    }
    if(name==='SwordScene'){
      for(const o of world.root.children){
        if(o.userData.era===-2)o.visible=!next.animated
        if(o.userData.era===-3)o.visible=!!next.blackout
      }
    }
    if(next.environment){
      const env=data.environment
      space.makeTranslation(...next.environment.map((v,i)=>v-env[3+4*i]))
      for(const [obj,m] of movement){
        obj.matrix.multiplyMatrices(space,m)
        obj.matrixWorldNeedsUpdate=true
      }
    }
    for(const [key,rig] of rigs){
      const pose=next.cast?.[key]
      rig.root.visible=!!pose
      if(key===data.lead&&next.bodyAlpha!=null){
        opacity(rig,next.bodyAlpha)
        rig.root.visible=!!pose&&next.bodyAlpha>0
      }
      if(!pose)continue
      const {uniform,choices}=data.cast[key]
      if(uniform){
        const chosen=choices[next[uniform]]??choices[1]
        rig.meshes.forEach((m,i)=>m.visible=i===0||i===chosen)
      }
      const [clip,time,position,angles,p,r]=pose
      const parent=rig.root.parent
      parent.matrix.copy(base.get(rig))
      if(angles){
        // A patrol can turn in place before the script has assigned a position.
        // Keep its serialized translation when changing only its rotation.
        parent.matrix.decompose(offsetPosition,orientation,scale)
        parent.matrix.compose(offsetPosition,orientation.setFromEuler(rotation(angles)),scale)
      }
      if(position)parent.matrix.setPosition(...position)
      parent.matrixWorldNeedsUpdate=true
      layers.get(key)?.restore()
      rig.seek(clip,time,!/jump|climb|cutscene|throw_|enterLocker|exitLocker/i.test(clip))
      layers.get(key)?.apply(clip,next.transitions?.[key],next.layers?.[key])
      if(p)rig.bones[0].position.fromArray(p)
      if(r)rig.bones[0].rotation.copy(rotation(r))
    }
    updateObjects(next)
    place(guide,next.trajectory)
    place(stones,next.stones)
    preview?.set(next)
    glass?.set(next)
  }
  // Never advance past a student until their render has completed. This
  // includes the last portrait, whose shutter and scene change share a tick.
  const images=[]
  let subject=0
  function ready(){return !s.portraitIndex||subject===s.portraitIndex}
  function expose(){
    if(!studio||!s.portraitIndex||ready())return
    const i=s.portraitIndex
    if(!canvas.dataset.preview?.startsWith(i+'-')&&canvas.dataset.preview!=='failed')return
    // Modern mode skips the eight unavailable rivals. Keep their installed portraits.
    if((s.customStudio||s.era||i<13||i>20)&&canvas.dataset.preview!=='failed')
      images[i-1]=canvas.toDataURL('image/jpeg',.93).split(',')[1]
    subject=i
    canvas.dataset.captured=i
  }
  return {set,ready,prints:()=>images,overlay:studio?expose:null,draw(next,dt){particles(next,dt);glass?.draw(next,dt)},dispose(){for(const entry of faded.values())entry.glass?.forEach(m=>m.dispose());backdrop?.dispose();preview?.dispose();glass?.dispose();if(sky){sky.geometry.dispose();sky.material.forEach(m=>m.dispose())}}}
}
