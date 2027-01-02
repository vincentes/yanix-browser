import * as T from './vendor/three.module.min.js'

const fromSource = ([r,g,b])=>new T.Color().setRGB(r,g,b,T.SRGBColorSpace)

// A local orthographic map follows the player. Ease directional shadow
// coverage to zero before the moving rectangle ends on the ground.
export const localShadow=T.ShaderChunk.shadowmap_pars_fragment.replace(
  'return mix( 1.0, shadow, shadowIntensity );',
  `vec2 offset = 2. * shadowCoord.xy - 1.;
   float coverage = 1. - smoothstep(.57, 1., dot(offset,offset));
   return mix(1., shadow, shadowIntensity * coverage);`)

const rawMaps=new WeakMap()
function normalTexture(input,ag){
  if(rawMaps.has(input))return rawMaps.get(input)
  const normal=input.clone()
  normal.colorSpace=T.NoColorSpace
  normal.userData.ag=ag
  normal.needsUpdate=true
  rawMaps.set(input,normal)
  return normal
}

// Unity stores DXT5nm x in the alpha channel. Derive z after unpacking, so
// a normal map doesn't turn into a coloured or inverted diffuse texture.
function unpackNormal(shader){
  const body=T.ShaderChunk.normal_fragment_maps.replace(
    /vec3 mapN\s*=\s*texture2D\(\s*normalMap,\s*vNormalMapUv\s*\).+?;/,
    'vec2 packedXY = texture2D(normalMap, vNormalMapUv).ag * 2.0 - 1.0; vec3 mapN = vec3(packedXY, sqrt(max(0., 1.-dot(packedXY,packedXY))));')
  shader.fragmentShader=shader.fragmentShader.replace('#include <normal_fragment_maps>',body)
}

// The tree atlases are shared between bark and leaf cards. Retain the
// original UVs and the normal, shininess, transmission and local shade data
// in their packed channels. The same shadowed directional light drives both.
function treeLighting(material,texture,uv,details){
  const {tree,maps}=details
  const packed=texture(maps.translucency,uv)
  if(!packed||!material.normalMap)return
  const mask=normalTexture(packed,false)
  const source=tree.leaves&&maps.leafShadow>=0?texture(maps.leafShadow,uv):null
  const shade=source?normalTexture(source,false):null
  material.addEventListener('dispose',()=>{mask.dispose();shade?.dispose()})
  material.normalScale.setScalar(tree.leaves?.72:.92)
  material.customProgramCacheKey=()=>shade?'tree-crown':'tree-bark'
  material.onBeforeCompile=shader=>{
    // Tree Creator stores ambient occlusion in vertex alpha. Preserve the
    // direct sun, specular and translucent light on backlit leaf cards.
    shader.vertexShader='attribute float treeOcclusion; varying float vTreeOcclusion;\n'+
      shader.vertexShader.replace('#include <begin_vertex>','#include <begin_vertex>\nvTreeOcclusion=treeOcclusion;')
    shader.fragmentShader='varying float vTreeOcclusion;\n'+
      shader.fragmentShader.replace('#include <lights_fragment_end>',
        '#include <lights_fragment_end>\nreflectedLight.indirectDiffuse*=1.-vTreeOcclusion;')
    shader.uniforms.treeMask={value:mask}
    shader.uniforms.treeGloss={value:fromSource(tree.specular)}
    if(shade){
      shader.uniforms.treeShade={value:shade}
      shader.uniforms.treeTint={value:fromSource(tree.tint)}
      shader.uniforms.treeParams={value:new T.Vector2(tree.dependency,tree.shadow)}
    }
    const normals=T.ShaderChunk.normal_fragment_maps.replace(
      /vec3 mapN\s*=\s*texture2D\(\s*normalMap,\s*vNormalMapUv\s*\).+?;/,
      `vec4 packedNormal=texture2D(normalMap,vNormalMapUv);
       vec2 xy=packedNormal.ag*2.-1.;
       vec3 mapN=vec3(xy,sqrt(max(0.,1.-dot(xy,xy))));
       treeChannels=vec3(packedNormal.r,texture2D(treeMask,vNormalMapUv).ba);
       ${shade?'diffuseColor.rgb*=1.-treeParams.y*(1.-texture2D(treeShade,vNormalMapUv).r);':''}`)
    const light=T.ShaderChunk.lights_lambert_pars_fragment.replace(
      'vec3 irradiance = dotNL * directLight.color;',
      `float direct=dot(geometryNormal,directLight.direction);
       vec3 irradiance=directLight.color*dotNL;
       ${shade?`
       float facing=saturate(dot(-directLight.direction,geometryViewDir));
       float through=mix(saturate(-direct),facing*facing*facing,treeParams.x);
       float wrap=saturate((direct+.35)/1.35);
       irradiance=directLight.color*(vec3(wrap)+treeTint*treeChannels.y*(.21+1.32*through));`:''}
       vec3 halfAngle=normalize(directLight.direction+geometryViewDir);
       float gloss=pow(saturate(dot(halfAngle,geometryNormal)),exp2(2.+treeChannels.x*6.));
       reflectedLight.directDiffuse+=irradiance*treeGloss*gloss*treeChannels.z*RECIPROCAL_PI;`)
    shader.fragmentShader=`uniform sampler2D treeMask;
      uniform vec3 treeGloss;
      vec3 treeChannels;
      ${shade?'uniform sampler2D treeShade; uniform vec3 treeTint; uniform vec2 treeParams;':''}
      `+shader.fragmentShader
        .replace('#include <normal_fragment_maps>',normals)
        .replace('#include <lights_lambert_pars_fragment>',light)
  }
}

export function surface(params,texture,uv,glass,alpha,details){
  const {shader='',name='',cutoff,normal,width,ink}=details
  if(name==='Clouds'&&params.map){
    const clouds=new T.MeshBasicMaterial({...params,transparent:true,depthWrite:false,fog:false})
    clouds.name=name
    clouds.forceSinglePass=true
    clouds.userData.sky=true
    return clouds
  }
  if(shader==='Abcight/PlanarGrassBlades'){
    const emitter=new T.MeshBasicMaterial({visible:false})
    emitter.userData.grass=details
    emitter.name=name
    return emitter
  }
  const layers=details.maps
  if(details.schoolMirror)params.map=texture(layers.blocker,uv)
  if(details.pane!==undefined){
    params.map=texture(layers.pane,uv)
    alpha=details.pane
  }
  const specMap=layers?.spec??layers?.metal
  // The science club holograms are unlit additive cards. Their exported
  // vertices have zero normals, which otherwise corrupt the HDR bloom pass.
  const additive=shader==='Legacy Shaders/Particles/Additive'
  if(additive)params.blending=T.AdditiveBlending
  const transparent=additive||details.pane!==undefined||/Transparent/.test(shader)&&!shader.includes('Cutout')
  const foliage=/leaves|bush|foliage|tree|branch|hedge|flowers|bamboo|sakura|grass|fern/i.test(name)
  const decal=/petal|puddle|graf+iti|window.*light|poster/i.test(name)
  // Unity's mobile unlit meshes (including the bedroom clock face) can
  // have zero normals. Lighting those pixels introduces NaNs into bloom.
  const unlit=additive||shader.startsWith('Unlit/')||shader.startsWith('Mobile/Unlit')||shader.startsWith('Toon/Basic')
  const translucent=alpha<.98||glass||transparent
  if(params.map){
    if(details.sampling){
      const [mips,filter,aniso]=details.sampling
      params.map.generateMipmaps=mips
      params.map.anisotropy=Math.max(1,aniso)
      params.map.magFilter=filter===0?T.NearestFilter:T.LinearFilter
      params.map.minFilter=!mips?params.map.magFilter:
        filter===0?T.NearestMipmapNearestFilter:
        filter===1?T.LinearMipmapNearestFilter:T.LinearMipmapLinearFilter
    }else params.map.anisotropy=4
  }
  if(translucent&&!foliage&&cutoff===undefined){
    params.transparent=true
    params.opacity=glass?Math.min(.36,alpha):alpha
    params.depthWrite=false
    if(params.map)params.alphaTest=.012
  }else if(params.map){
    params.alphaTest=cutoff??(foliage?.41:.3)
  }
  if(details.illumin!==undefined)params.alphaTest=0
  // Tree Creator leaf cards use a hard cutout. Soft coverage here
  // washes out small twigs against the bright sky.
  if(params.alphaTest>0&&foliage&&!details.tree)params.alphaToCoverage=true
  if(normal>=0){
    const input=texture(normal,uv)
    if(input){
      params.normalMap=normalTexture(input,details.ag)
      const strength=details.strength??1
      params.normalScale=new T.Vector2(strength,strength)
    }
  }
  const gloss=details.gloss
  // No image-based reflections are baked into standard diffuse maps.
  // Preserve the original specular lobe independently of the base colour.
  let material
  if(unlit){
    material=new T.MeshBasicMaterial(params)
  }else if(gloss!==undefined&&(!foliage||specMap>=0)&&!decal&&!params.transparent){
    const tint=details.specular?fromSource(details.specular):new T.Color(.038,.038,.038)
    tint.lerp(params.color,details.metal??0)
    material=new T.MeshPhongMaterial({...params,specular:tint,shininess:Math.pow(2,2+gloss*8)})
    if(details.emission)material.emissive.copy(fromSource(details.emission))
    if(layers?.emission>=0){
      material.emissiveMap=texture(layers.emission,uv)
      material.addEventListener('dispose',()=>material.emissiveMap?.dispose())
    }
  }else{
    material=new T.MeshLambertMaterial(params)
  }
  material.name=name
  material.forceSinglePass=true
  material.userData.cast=!decal&&!material.transparent&&!unlit
  material.userData.shader=shader
  if(details.schoolWindow)material.userData.schoolWindow=true
  if(details.schoolMirror){
    material.userData.schoolMirror=true
    material.userData.cast=false
    material.alphaTest=0
  }
  material.userData.foliage=foliage
  if(params.normalMap&&details.ag){
    material.onBeforeCompile=unpackNormal
    material.customProgramCacheKey=()=> 'UnityDXT5nm'
  }
  if(specMap>=0&&material.isMeshPhongMaterial){
    const raw=texture(specMap,uv)
    if(raw){
      // Standard uses metalness in red or a full RGB specular tint. Both
      // variants store smoothness in alpha, independently of the albedo.
      const metal=layers.metal!==undefined
      material.specularMap=metal?normalTexture(raw,false):raw
      material.addEventListener('dispose',()=>material.specularMap.dispose())
      const compile=material.onBeforeCompile
      material.onBeforeCompile=s=>{
        compile.call(material,s)
        s.uniforms.smoothnessScale={value:details.smoothness}
        s.fragmentShader='uniform float smoothnessScale;\n'+s.fragmentShader.replace(
          '#include <lights_phong_fragment>',
          `#include <lights_phong_fragment>
           material.specularStrength=1.;
           material.specularColor=${metal?'mix(vec3(.04),diffuseColor.rgb,texelSpecular.r)':'texelSpecular.rgb'};
           material.specularShininess=exp2(2.+8.*texelSpecular.a*smoothnessScale);`)
      }
      material.customProgramCacheKey=()=>'packed-gloss-'+Number(details.ag)+'-'+Number(metal)
    }
  }
  if(details.tree)treeLighting(material,texture,uv,details)
  if(details.illumin!==undefined&&params.map){
    const illum=texture(details.maps.illum,uv)
    if(illum){
      material.onBeforeCompile=s=>{
        s.uniforms.windowLight={value:illum}
        s.uniforms.windowPower={value:details.illumin}
        s.fragmentShader='uniform sampler2D windowLight; uniform float windowPower;\n'+
          s.fragmentShader.replace('#include <emissivemap_fragment>',
           'totalEmissiveRadiance+=diffuseColor.rgb*(texture2D(windowLight,vMapUv).a*windowPower);')
      }
      material.customProgramCacheKey=()=>'window-emission'
    }
  }
  if(details.pane!==undefined&&params.map&&params.normalMap){
    // The serialized pane has its stained diffuse map in _Diffuse.
    // Perturb its UVs with the original refraction normal.
    material.onBeforeCompile=s=>{
      unpackNormal(s)
      s.fragmentShader=s.fragmentShader.replace('#include <map_fragment>',
        T.ShaderChunk.map_fragment.replace('texture2D( map, vMapUv )',
          'texture2D(map,vMapUv+.013*normalScale*(texture2D(normalMap,vNormalMapUv).ag*2.-1.))'))
    }
    material.customProgramCacheKey=()=>'pane-distortion'
  }
  if(!unlit){
    const compile=material.onBeforeCompile,key=material.customProgramCacheKey()
    material.onBeforeCompile=(shader,renderer)=>{
      compile.call(material,shader,renderer)
      shader.fragmentShader=shader.fragmentShader.replace('#include <shadowmap_pars_fragment>',localShadow)
    }
    material.customProgramCacheKey=()=>key+'-local-shadow'
  }
  if(width>0&&!params.transparent){
    material.userData.stroke={width,ink:fromSource(ink||[0,0,0])}
  }
  return material
}

function inkMaterial({width,ink}){
  const m=new T.MeshBasicMaterial({side:T.BackSide,color:ink,depthWrite:false})
  // Clip-space expansion keeps the line from getting fat close to the
  // camera. The source shader specifies line width in normalized units.
  m.onBeforeCompile=shader=>{
    shader.uniforms.inkWidth={value:width}
    shader.vertexShader='uniform float inkWidth;\n'+shader.vertexShader.replace('#include <project_vertex>',`
      #include <project_vertex>
      vec3 inkN=normal;
      #ifdef USE_INSTANCING
        mat3 im=mat3(instanceMatrix);
        inkN=im*(normal/vec3(dot(im[0],im[0]),dot(im[1],im[1]),dot(im[2],im[2])));
      #endif
      inkN=normalize(normalMatrix*inkN);
      float visibleWidth=inkWidth*(1.-smoothstep(7.,14.,-mvPosition.z));
      gl_Position.xy+=inkN.xy*visibleWidth*gl_Position.w*vec2(projectionMatrix[0][0]/projectionMatrix[1][1],1.);
    `)
  }
  return m
}

export function finishSurface(obj){
  const mat=obj.material
  obj.receiveShadow=!mat.isMeshBasicMaterial
  obj.castShadow=!!mat.userData.cast
  const stroke=mat.userData.stroke
  if(!stroke||obj.isInstancedMesh)return
  const ink=stroke.material??=inkMaterial(stroke)
  const edge=new T.Mesh(obj.geometry,ink)
  edge.renderOrder=-1
  obj.userData.outline=edge
  obj.add(edge)
}

