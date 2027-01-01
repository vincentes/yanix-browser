import * as T from './vendor/three.module.min.js'
import {localShadow} from './surfaces.js'
import {fieldSampling} from './school-weather.js'
import {expressions} from './story-faces.js'

// Retain the renderer's skinning, shadow maps, local lights and color-space
// conversion. Off-campus rigs retain the continuous light/shade falloff.
const direct=T.ShaderChunk.lights_lambert_pars_fragment.replace(
  'vec3 irradiance = dotNL * directLight.color;',
  `float cosine = dot(geometryNormal, directLight.direction);
   float shade = smoothstep(-.28, .18, cosine);
   float level = mix(.24, .61, shade) + .39 * dotNL;
   vec3 irradiance = directLight.color * level;
   float edge = pow(1. - saturate(abs(dot(geometryNormal, geometryViewDir))), 5.);
   float rim = smoothstep(.25, .75, edge) * .5;
   reflectedLight.directDiffuse += irradiance * rim * actorRim * RECIPROCAL_PI;`
)

// Desaturate the atlas before multiplying by the chosen hair or iris tint.
const atlas=T.ShaderChunk.map_fragment.replace('diffuseColor *= sampledDiffuseColor;',`
  vec3 gray=vec3(dot(sampledDiffuseColor.rgb,vec3(.299,.587,.114)));
  sampledDiffuseColor.rgb=mix(gray,sampledDiffuseColor.rgb,actorSaturation);
  diffuseColor *= sampledDiffuseColor;
`)

// This build uses gamma-space lighting. The school actor shaders have an
// unassigned _Ramp with the built-in gray texture, so the sampled diffuse
// factor is 1/2 whichever way the triangle faces. Shadow attenuation is
// already included in directLight.color. Keep the animated sun and its
// shadow map, but undo the linear tint before combining it with the sky.
const schoolDirect=T.ShaderChunk.lights_lambert_pars_fragment
  .replace('vec3 irradiance = dotNL * directLight.color;', 'vec3 irradiance = actorSun * directLight.color;')
  .replace('reflectedLight.indirectDiffuse += irradiance * BRDF_Lambert( material.diffuseColor );',
           'reflectedLight.indirectDiffuse += actorSky * material.diffuseColor;')

// QualityManagerScript sets intensity 5, crispness .5 and additive .5.
// The rim is view-relative and enters the albedo before lighting. Along
// an edge the original shader fades clothing overlays towards the base.
const schoolDiffuse=`#include <lights_lambert_fragment>
  if(actorRim>0.){
    float edge=1. - saturate(dot(normalize(vViewPosition),normal) + .5);
    float side=.3 + saturate(dot(normal.xy,normalize(vec2(1.,2.))));
    float strength=min(1.,saturate(5. * edge) * side) * saturate(normal.y + .7);
    material.diffuseColor=mix(material.diffuseColor,actorBase + vec3(.5),strength);
  }`

// Evaluate the same spatial light as the furniture on the animated
// surface. Shared uniforms work even when two students share a material
// and stand on opposite sides of a doorway.
const schoolFill=`
  vec3 schoolPoint=(cameraPosition-vViewPosition*mat3(viewMatrix))*vec3(1.,1.,-1.);
  vec4 area=roomAt(schoolPoint);
  if(area.r>.005){
    vec3 n=normal*mat3(viewMatrix)*vec3(1.,1.,-1.);
    vec2 toward=area.ba*2.-1.;
    float reach=area.g*min(1.,length(toward));
    float facing=max(0.,dot(n.xz,toward));
    vec3 bounce=mix(vec3(.76,.9,1.),vec3(1.,.73,.5),campusSky.y);
    vec3 fill=vec3(.956,.965,.988)+bounce*(.11+.11*facing)*reach*(1.-.25*campusSky.x);
    outgoingLight-=.63*reflectedLight.directDiffuse*area.r;
    outgoingLight*=mix(vec3(1.),fill,area.r);
  }
  outgoingLight=sRGBTransferEOTF(vec4(outgoingLight,1.)).rgb;
  #include <opaque_fragment>
`

const schoolAtlas=atlas
  .replace('vec3 gray=',`sampledDiffuseColor.rgb=sRGBTransferOETF(sampledDiffuseColor).rgb;
  vec3 gray=`)
  .replace('.299,.587,.114','.2126729,.7151522,.072175') + '\nvec3 actorBase=diffuseColor.rgb;\n'

export function actorMaterial(material,surface,source){
  if(!surface)return
  if(surface.hidden){
    material.visible=false
    return
  }
  // Some original opaque maps store unrelated data in their alpha plane.
  if(surface.opaque&&!material.transparent)material.alphaTest=0
  const rim={value:0}
  const overlay=surface.overlay>=0&&material.map?source.texture(surface.overlay,[1,1,0,0]):null
  if(overlay)material.addEventListener('dispose',()=>overlay.dispose())
  const campus=!!(source.data.students||source.school)
  const sky={value:new T.Vector3(.75,.75,.75)},sun={value:new T.Vector3(.5,.5,.5)}
  const room={value:null},weather={value:new T.Vector4()}
  if(campus)material.onBeforeRender=(_,scene)=>{
    const light=scene.userData.actorLight
    if(light){sky.value=light.sky;sun.value=light.sun}
    const air=scene.userData.weather
    room.value=air?.uniforms.roomField.value??null
    if(air)weather.value=air.sky
  }
  material.userData.actor={surface,rim}
  material.onBeforeCompile=shader=>{
    shader.uniforms.actorRim=rim
    if(campus){
      shader.uniforms.actorSky=sky
      shader.uniforms.actorSun=sun
      shader.uniforms.roomField=room
      shader.uniforms.campusSky=weather
      shader.fragmentShader='uniform vec3 actorSky, actorSun; uniform vec4 campusSky;\n'+fieldSampling+shader.fragmentShader
        .replace('#include <map_fragment>',`diffuseColor.rgb=sRGBTransferOETF(diffuseColor).rgb;
        #include <map_fragment>`)
        .replace('#include <lights_lambert_fragment>',schoolDiffuse)
        .replace('#include <opaque_fragment>',schoolFill)
    }
    if(overlay){
      shader.uniforms.actorOverlay={value:overlay}
      shader.fragmentShader='uniform sampler2D actorOverlay;\n'+shader.fragmentShader.replace(
        '#include <map_fragment>',
        `#include <map_fragment>
        vec4 clothing=texture2D(actorOverlay,vMapUv);
        ${campus?'clothing.rgb=sRGBTransferOETF(clothing).rgb;':''}
        diffuseColor.rgb=mix(diffuseColor.rgb,clothing.rgb,clothing.a);`
      )
    }
    shader.uniforms.actorSaturation={value:surface.saturation}
    shader.fragmentShader=`uniform float actorSaturation;
      uniform float actorRim;
      `+shader.fragmentShader
        .replace('#include <lights_lambert_pars_fragment>',campus?schoolDirect:direct)
        .replace('#include <map_fragment>',campus?schoolAtlas:atlas)
        .replace('#include <shadowmap_pars_fragment>',localShadow)
  }
  material.customProgramCacheKey=()=>(campus?'school-':'actor-')+(overlay?'overlay':'lighted')
}

// Three's Material.clone deliberately excludes onBeforeCompile. A locker
// changes the atlas only, so retain the source's shader and quality setting.
export function actorAtlas(material,map){
  const copy=material.clone()
  copy.map=map
  if(material.userData.actor){
    copy.onBeforeCompile=material.onBeforeCompile
    copy.onBeforeRender=material.onBeforeRender
    copy.customProgramCacheKey=material.customProgramCacheKey
    copy.userData.actor=material.userData.actor
  }
  return copy
}

function outlineMaterial(source,surface){
  const {edge,width}=surface
  const key=[width,...edge].join('/')
  source.outlines??=new Map()
  if(!source.outlines.has(key)){
    const material=new T.MeshBasicMaterial({
      color:new T.Color().setRGB(edge[0],edge[1],edge[2],T.SRGBColorSpace),
      side:T.BackSide,opacity:edge[3],transparent:edge[3]<1
    })
    if(source.data.students||source.school)material.defines={...material.defines,CAMPUS_OUTLINE:1}
    material.onBeforeCompile=s=>{
      s.uniforms.actorWidth={value:width}
      s.vertexShader='uniform float actorWidth;\n'+s.vertexShader.replace(
        '#include <project_vertex>',
        `
        #include <project_vertex>
        // The imported meshes use different local scales (some at 100:1).
        // Extrude in camera space so the authored width is in world units.
        #if defined(USE_SKINNING) || defined(USE_ENVMAP)
          vec3 facing = normalMatrix * objectNormal;
        #else
          vec3 facing = normalMatrix * normal;
        #endif
        #ifdef CAMPUS_OUTLINE
        // Toon/Basic Outline uses the projected normal and clip depth.
        // WebGL's [-w,w] corresponds to [0,w] in the supplied shader.
        float depth = max(0., .5 * (gl_Position.z + gl_Position.w));
        gl_Position.xy += (mat2(projectionMatrix) * facing.xy)
                        * (actorWidth * depth / max(length(facing), .000001));
        #else
        // Close views need a bounded projected stroke. Recess the shell
        // behind the surface so interior seams around the lips stay clean.
        float extent = max(-mvPosition.z,.15) / max(projectionMatrix[1][1],.001);
        // The ink material stores normalized width. Preserve a legible
        // silhouette over normal conversation and following distances,
        // then taper to a world-space stroke on distant students.
        float line = min(actorWidth * min(max(extent * 1.32, 1.), 2.2),.0048 * extent);
        mvPosition.xy += facing.xy * (line / max(length(facing), .000001));
        mvPosition.z -= .4 * line;
        gl_Position = projectionMatrix * mvPosition;
        #endif
        `
      )
    }
    material.customProgramCacheKey=()=>'actor-outline'
    source.outlines.set(key,material)
  }
  return source.outlines.get(key)
}

function outline(source,mesh,surface){
  // A child shares its parent's attachment, visibility and exact pose. A
  // single material is sufficient for uniform, skin and hair submeshes with
  // the same stroke. Never duplicate the skeleton or its bone textures.
  const material=outlineMaterial(source,surface)
  const edge=mesh.isSkinnedMesh?new T.SkinnedMesh(mesh.geometry,material):new T.Mesh(mesh.geometry,material)
  if(mesh.isSkinnedMesh)edge.bind(mesh.skeleton,mesh.bindMatrix)
  if(mesh.morphTargetInfluences)edge.morphTargetInfluences=mesh.morphTargetInfluences
  edge.frustumCulled=mesh.frustumCulled
  edge.renderOrder=-1
  edge.userData.actorEdge=true
  mesh.userData.edge=edge
  mesh.add(edge)
}

export function characterStyle(identity){
  const models=[],targets=[],motion={disabled:false,squared:0}
  let edges=true,rim=false,close=true,changes
  function bind(source,part,mesh){
    if(part.faceChannels){
      const apply=expressions(source,{expressions:part.faceChannels},mesh)
      targets.push(apply)
      apply(changes??identity?.shapes)
    }
    const surfaces=mesh.material.flatMap(m=>m.userData.actor??[])
    if(!surfaces.length)return
    mesh.receiveShadow=true
    const surface=surfaces[0].surface
    if(surface.width>0&&surface.edge[3]>0)outline(source,mesh,surface)
    models.push(mesh)
    if(mesh.userData.edge)mesh.userData.edge.visible=edges&&close
    for(const value of surfaces)value.rim.value=Number(rim)
  }
  function quality(settings){
    edges=!settings.DisableOutlines
    rim=!!settings.RimLight
    motion.disabled=!!settings.HairPhysics
    for(const mesh of models){
      if(mesh.userData.edge)mesh.userData.edge.visible=edges&&close
      for(const m of mesh.material)if(m.userData.actor)m.userData.actor.rim.value=Number(rim)
    }
  }
  function detail(enabled,squared=0){
    motion.squared=squared
    if(enabled===close)return
    close=enabled
    for(const mesh of models)if(mesh.userData.edge)mesh.userData.edge.visible=edges&&close
  }
  function face(weights){
    changes=weights?{...identity?.shapes,...weights}:undefined
    for(const apply of targets)apply(changes??identity?.shapes)
  }
  return {bind,quality,detail,face,motion,get styled(){return models.length>0}}
}
