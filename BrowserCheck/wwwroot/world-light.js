import {mobile} from './device.js'
import * as T from './vendor/three.module.min.js'
import {floorOcclusion} from './soft-contact.js'
import {skybox} from './title-effects.js'
import {worldVideo} from './world-video.js'

const color=([r,g,b])=>new T.Color().setRGB(r,g,b,T.SRGBColorSpace)
const clamp=T.MathUtils.clamp

export function worldLighting(scene,camera,renderer,prefs,{home,school,town,night}){
  const sun=new T.DirectionalLight(0xffffff,0)
  const ambient=new T.HemisphereLight(0xffffff,0xffffff,0)
  const dir=new T.Vector3(),focus=new T.Vector3()
  const fog=new T.Fog(0xffffff,0,350)
  let sky,source,directional,contacts,weather,day,skyExposure=1
  let atmosphere=1
  const dynamic=new WeakSet()
  const actorLight=school?{sky:new T.Vector3(),sun:new T.Vector3()}:null
  if(actorLight)scene.userData.actorLight=actorLight
  const enabled=()=>school?prefs.EnableShadows!==0:town&&!night
  scene.add(sun,sun.target,ambient)
  // The active shadow volume follows the player rather than the bounds
  // of an entire school. Quantize its centre to the shadow-map texels.
  const shadow=sun.shadow
  const right=new T.Vector3(Math.SQRT1_2,0,-Math.SQRT1_2),up=new T.Vector3()
  const radius=school?17:13
  const resolution=!mobile&&renderer.capabilities.maxTextureSize>=2048?2048:1024
  shadow.mapSize.set(resolution,resolution)
  Object.assign(shadow.camera,{left:-radius,right:radius,top:radius,bottom:-radius,near:.4,far:85})
  shadow.camera.updateProjectionMatrix()
  const texel=radius*2/resolution
  // Keep the caster offset below one shadow texel so shoes, chairs and
  // thin leaf cards meet their own shadows at both supported resolutions.
  shadow.normalBias=texel*.82
  shadow.bias=-texel*.68/(shadow.camera.far-shadow.camera.near)
  shadow.radius=2
  renderer.shadowMap.enabled=enabled()
  renderer.shadowMap.type=T.PCFSoftShadowMap
  renderer.shadowMap.autoUpdate=false

  function point(s,factor,offset=0){
    if(!s)return
    const light=new T.PointLight(color(s.color),s.power*factor,s.range,2)
    light.position.set(s.at[0],s.at[1]+offset,-s.at[2])
    scene.add(light)
  }
  function bind(model){
    source=model.data.lighting
    if(!source)return
    camera.userData.video=worldVideo(model,prefs)
    const lights=source.lights
    if(home&&night){
      point(lights.CeilingLight,.42)
      point(lights.NightLight,3.96)
      point(lights.MonitorLight,1.2)
      ambient.color.set(0x7271a2)
      ambient.groundColor.set(0x535173)
      ambient.intensity=.42
    }else if(home){
      directional=lights.DayLight
      ambient.intensity=2.02
      ambient.color.set(0xfff9f7)
      ambient.groundColor.set(0xc9bfd0)
      sun.intensity=directional.power*.88
    }else if(town){
      if(model.pedestrians)actor(model.root)
      directional=lights.Sun
      ambient.color.copy(color(source.ambient))
      ambient.groundColor.copy(ambient.color)
      ambient.intensity=night?1.98:4.65
      sun.color.set(night?0xadb6ff:0xfff8f2)
      sun.intensity=directional.power*(night?.68:2.1)
      shadow.intensity=directional.shadow
      if(night){
        const light=new T.PointLight(0x9496ff,3.2,4)
        light.position.set(.7,1.45,1.9)
        scene.add(light)
      }
    }else{
      weather=scene.userData.weather=model.weather
      contacts=floorOcclusion(scene,model)
      camera.userData.schoolDisplay=model.display
      directional=lights.Light
      ambient.intensity=Math.PI
      sun.intensity=Math.PI*directional.power
      shadow.intensity=directional.shadow
    }
    if(source.sky&&source.sky.every(i=>model.source.images[i])&&!night){
      sky=skybox(source.sky,model.source)
      sky.frustumCulled=false
      sky.rotation.y=-(source.rotation??0)*Math.PI/180
      // Draw the cube at infinity for the primary and witness cameras.
      for(const m of sky.material){
        m.map.wrapS=m.map.wrapT=T.ClampToEdgeWrapping
        m.map.needsUpdate=true
        m.onBeforeCompile=shader=>{
          shader.vertexShader=shader.vertexShader.replace('#include <project_vertex>',
            'vec4 mvPosition=vec4(mat3(viewMatrix)*mat3(modelMatrix)*position,1.0); gl_Position=(projectionMatrix*mvPosition).xyww;')
        }
      }
      skyExposure=source.exposure??1
      scene.add(sky)
    }
    settings()
  }
  function settings(){
    renderer.shadowMap.enabled=sun.castShadow=enabled()
    if(school){
      const far=clamp(prefs.DrawDistance||350,10,350)
      fog.near=0
      fog.far=far
      scene.fog=prefs.Fog===0?null:fog
      if(sky)sky.visible=prefs.Fog===0||far>=150
      camera.far=far
      camera.updateProjectionMatrix()
    }
  }
  function actor(model){
    if(!model||dynamic.has(model))return
    dynamic.add(model)
    model.traverse(m=>{
      if(!m.isSkinnedMesh||m.userData.actorEdge)return
      const list=Array.isArray(m.material)?m.material:[m.material]
      if(list.some(q=>!q.isMeshBasicMaterial)){
        m.castShadow=true
        m.receiveShadow=true
      }
    })
  }
  function update(hour,pos,hero,crowd){
    if(!source)return
    if(school){
      // ClockScript rotates the parent of the overhead light from -45 to
      // +45 degrees. The colour shift begins at 3:30 pm.
      if(camera.userData.schoolDisplay)camera.userData.schoolDisplay.hero=hero?.group
      const phase=clamp((hour-7)/11,0,1)
      const angle=Math.PI*.25*(1-2*phase)
      dir.set(Math.SQRT1_2*Math.sin(angle),Math.cos(angle),Math.SQRT1_2*Math.sin(angle))
      weather.update(hour,day,dir,atmosphere)
      contacts?.update(pos,hero,crowd,!prefs.DisableObscurance&&!camera.userData.friday,sun.castShadow)
      const {x:cloud,y:late}=weather.sky
      // The skylight stays cool after the direct beam turns amber. Keep
      // enough blue in shaded uniforms and the sky for the late walk home.
      const r=1-.04*cloud,g=.99-.33*late,b=.97-.54*late+.03*cloud
      const fill=source.ambient[0]-.035*cloud
      actorLight.sky.set(fill+.045*late,fill-.052*late,fill+.055*cloud-.087*late)
      ambient.color.setRGB(actorLight.sky.x,actorLight.sky.y,actorLight.sky.z,T.SRGBColorSpace)
      ambient.groundColor.copy(ambient.color).multiplyScalar(.88)
      sun.color.setRGB(r,g,b,T.SRGBColorSpace)
      sun.intensity=Math.PI*directional.power*(1-.67*cloud)
      shadow.intensity=directional.shadow*(1-.23*cloud)
      // Original actor ramps sample 50% gray. Three supplies this sun in
      // linear light. Carry the RGB correction without changing its shadows.
      actorLight.sun.set(r/sun.color.r,g/sun.color.g,b/sun.color.b).multiplyScalar(.5)
      if(sky){
        const exposure=skyExposure*atmosphere*(1-.23*cloud)
        for(const m of sky.material)m.color.setRGB(1+.09*late,1-.15*late,1-.23*late,T.SRGBColorSpace).multiplyScalar(exposure)
      }
      fog.color.setRGB(1-.09*cloud,1-.14*late-.06*cloud,1-.23*late,T.SRGBColorSpace).multiplyScalar(atmosphere*atmosphere)
      scene.background.copy(fog.color)
    }else if(town){
      dir.fromArray(directional.forward)
      dir.set(-dir.x,-dir.y,dir.z)
    }else if(!night){
      dir.set(0,0,1).applyQuaternion(camera.quaternion)
    }
    focus.set(pos.x,pos.y,-pos.z)
    if(sun.castShadow){
      // Snap in the light's image plane. World-axis rounding moves shadows
      // by fractional texels at oblique sun angles. A fixed east/west axis
      // also prevents the shadow camera flipping as the sun crosses noon.
      if(!school&&Math.abs(dir.x)+Math.abs(dir.z)>1e-6)right.set(dir.z,0,-dir.x).normalize()
      up.crossVectors(dir,right).normalize()
      shadow.camera.up.copy(up)
      const x=focus.dot(right),y=focus.dot(up)
      focus.addScaledVector(right,Math.round(x/texel)*texel-x)
        .addScaledVector(up,Math.round(y/texel)*texel-y)
    }
    sun.target.position.copy(focus)
    sun.position.copy(focus).addScaledVector(dir,40)
    if(sun.castShadow){
      actor(hero?.root)
      if(crowd)for(const p of crowd.people)if(p.rig?.root.visible)actor(p.rig.root)
      renderer.shadowMap.needsUpdate=true
    }
  }
  function dispose(){
    if(sky){
      sky.geometry.dispose()
      for(const m of sky.material){m.map.dispose();m.dispose()}
    }
    camera.userData.video?.dispose()
    delete camera.userData.video
    delete camera.userData.schoolDisplay
    delete scene.userData.actorLight
    delete scene.userData.weather
    contacts?.dispose()
    shadow.dispose()
  }
  return {sun,bind,settings,update,dispose,set day(value){day=value},get mood(){return atmosphere},set mood(value){if(Number.isFinite(value))atmosphere=clamp(value,0,1)}}
}

