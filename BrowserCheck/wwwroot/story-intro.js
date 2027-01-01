import * as T from './vendor/three.module.min.js'

const rad=Math.PI/180

// Sample the level's projector in world coordinates. Keep the stain fixed on
// floors and walls as the camera advances, including on instanced wall panels.
export function corridorProjector(world){
  const projector=world.data.corridorProjector
  if(!projector)return
  const map=world.source.texture(projector.texture,[1,1,0,0])
  if(!map)return
  const toLocal=new T.Matrix4().set(...projector.world).invert().multiply(new T.Matrix4().makeScale(1,1,-1))
  const scale=.5/Math.tan(projector.fov*rad/2)
  const lens=new T.Vector4(scale/projector.aspect,scale,projector.near,projector.far)
  const actor=world.data.cast.Corridor
  const floor=new T.Vector3(...actor.bones[0][2]).applyMatrix4(new T.Matrix4().set(...actor.parent))
  floor.z*=-1
  floor.applyMatrix4(toLocal)
  const tint=new T.Vector3(...projector.tint)
  const materials=new Map()
  for(const mesh of world.root.children){
    if(mesh.userData.era!==projector.branch)continue
    // A material can also be shared with other, unprojected sets.
    const base=mesh.material
    if(!materials.has(base)){
      const material=base.clone()
      material.customProgramCacheKey=()=>'intro-corridor'
      material.onBeforeCompile=shader=>{
        shader.uniforms.stain={value:map}
        shader.uniforms.stainCenter={value:floor}
        shader.uniforms.stainTint={value:tint}
        shader.uniforms.toProjector={value:toLocal}
        shader.uniforms.projectorLens={value:lens}
        shader.vertexShader='uniform mat4 toProjector; varying vec3 vProject;\n'+
          shader.vertexShader.replace('#include <project_vertex>',`#include <project_vertex>
            vec4 point=vec4(transformed,1.);
            #ifdef USE_INSTANCING
              point=instanceMatrix*point;
            #endif
            vProject=(toProjector*modelMatrix*point).xyz;`)
        shader.fragmentShader='uniform vec3 stainCenter,stainTint; uniform sampler2D stain; uniform vec4 projectorLens; varying vec3 vProject;\n'+
          shader.fragmentShader.replace('#include <color_fragment>',`#include <color_fragment>
            // At grazing angles a perspective projection stretches each mark
            // down the entire hallway. Unwrap the floor at the subject's feet.
            vec3 d=vProject-stainCenter;
            vec3 axis=abs(normalize(cross(dFdx(d),dFdy(d))));
            if(vProject.z>projectorLens.z && vProject.z<=projectorLens.w){
              vec2 uv=.5+vProject.xy*projectorLens.xy/vProject.z;
              if(all(greaterThanEqual(uv,vec2(0.)))&&all(lessThanEqual(uv,vec2(1.)))){
                bool floorFace=axis.y>.7&&abs(d.y)<.15;
                vec2 plane=floorFace?d.xz:axis.x>axis.z?vec2(d.z,vProject.y):vProject.xy;
                vec2 xy=.5+plane*projectorLens.xy/(floorFace?5.:8.);
                float weight=(1.-smoothstep(.30,.49,length(xy-.5)))*
                  (1.-smoothstep(1.5,3.5,abs(d.z)));
                vec4 splat=texture2D(stain,xy);
                diffuseColor.rgb*=mix(vec3(1.),splat.rgb*stainTint,weight*splat.a);
              }
            }`)
      }
      materials.set(base,material)
    }
    mesh.material=materials.get(base)
  }
  return ()=>map.dispose()
}

export function introduction(world,rigs,camera){
  const p=new T.Vector3()
  const actor=world.data.cast.Yandere
  const bones=rigs.find(([key])=>key==='Yandere')[1].bones
  const spine=bones[actor.bones.findIndex(b=>b[1].endsWith('/Spine1'))]
  const head=bones[actor.bones.findIndex(b=>b[1].endsWith('/Neck/Head'))]
  function frameMeeting(s){
    // Keep the seated shot above the waist during the pan and handoff.
    const seated=s.cast?.Yandere&&s.timer>93&&s.timer<118
    const weight=seated?T.MathUtils.smoothstep(s.timer,93,94.5)*(1-T.MathUtils.smoothstep(s.timer,113,118)):0
    camera.zoom=1+weight*.36*(1-T.MathUtils.smoothstep(s.timer,101,105))
    camera.updateProjectionMatrix()
    camera.userData.storyFocus=s.cast?.Reflection?Math.abs(camera.position.z):null
    if(!weight)return
    camera.worldToLocal(spine.getWorldPosition(p))
    const half=-p.z*Math.tan(camera.fov*rad*.5)/camera.zoom
    camera.translateY(Math.max(0,p.y+half)*weight)
    camera.translateX(p.x*(1-1/camera.zoom))
    // The corrected camera is closer to her eyes than the original path.
    camera.worldToLocal(head.getWorldPosition(p))
    const focus=s.optics?.lens?.[0]
    if(focus&&p.z<-.05)camera.userData.storyFocus=T.MathUtils.lerp(focus,-p.z,weight)
  }
  return frameMeeting
}
