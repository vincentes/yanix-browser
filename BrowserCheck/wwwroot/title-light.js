import * as T from './vendor/three.module.min.js'

// NormalBufferView.ApplyNormalView selects Custom/DepthNormals by RenderType.
// The source shader only includes an Opaque pass. Preserve the same excluded
// leaves, transparent water and glass when the player switches eras.
export function titleLighting(scene,world,era,renderer){
  const {sun,fog,lightIntensity}=world.data.title
  const mist=new T.Fog(new T.Color().setRGB(...fog,T.SRGBColorSpace),0,350)
  scene.fog=mist
  let key
  const mapSize=Math.min(renderer.capabilities.maxTextureSize,1536)
  renderer.shadowMap.type=T.PCFSoftShadowMap
  renderer.shadowMap.autoUpdate=false
  for(const child of scene.children){
    if(child.isDirectionalLight){
      const [x,y,z]=sun.direction
      key=child
      child.position.set(-x,-y,z).multiplyScalar(30)
      child.color.set(0xffffff)
      const shadow=child.shadow
      shadow.mapSize.set(mapSize,mapSize)
      Object.assign(shadow.camera,{left:-16,right:16,top:16,bottom:-16,near:.2,far:65})
      shadow.camera.updateProjectionMatrix()
      shadow.bias=-.00017
      shadow.normalBias=32/mapSize
      shadow.intensity=.5
    }
    if(child.isHemisphereLight){
      child.color.set(0xffffff)
      child.groundColor.set(0xffffff)
      child.intensity=.52*Math.PI
    }
  }
  const surfaces=[],materials=new Set(),terrain=new Map(),portrait={value:1},foliage={value:1}
  const windows=new Set(),rims=[],edges=[]
  world.root.traverse(mesh=>{
    if(!mesh.isMesh)return
    const mat=mesh.material
    const style=mesh.userData.appearance
    if(!style||mat.userData.grass)return
    if(style.window){
      mat.emissive.setRGB(.20,.33,.41)
      windows.add(mat)
    }
    if(style.tag!=='Transparent'&&mat.isMeshLambertMaterial){
      mesh.castShadow=true
      mesh.receiveShadow=true
    }
    terrain.set(mat,style)
    if(style.tag==='TransparentCutout'||style.tag==='TreeLeaf')mat.alphaTest=style.cutoff
    if(mat.map)mat.map.anisotropy=4
    surfaces.push([mesh,style.tag==='Opaque',mesh.userData.era])
  })
  scene.traverse(mesh=>{
    if(!mesh.isMesh)return
    if(mesh.userData.actorEdge)edges.push(mesh)
    for(const mat of [mesh.material].flat()){
      if(mat.isMeshLambertMaterial||mat.isMeshPhongMaterial)materials.add(mat)
    }
  })
  for(const mat of materials){
    if(mat.userData.actor)rims.push(mat.userData.actor.rim)
    const compile=mat.onBeforeCompile
    const shaderKey=mat.customProgramCacheKey()
    mat.onBeforeCompile=(shader,renderer)=>{
      // Tree Creator maps have their own normal and transmission pass.
      compile.call(mat,shader,renderer)
      shader.uniforms.retro=era
      const style=terrain.get(mat)
      shader.uniforms.lightScale=!style?portrait:style.tag==='TreeLeaf'?foliage:{value:1}
      shader.fragmentShader='uniform float retro,lightScale;\n'+shader.fragmentShader.replace(
        '#include <opaque_fragment>',
        `if (retro>0.0) {
          vec3 nn=normalize(normal);
          outgoingLight=vec3(.32+.67*nn.z-.06*nn.y+.21*max(nn.y-.6,0.),
                             .43+.18*nn.x-.04*nn.y,
                             .89+.16*nn.z-.07*nn.y);
        }else{
          outgoingLight*=lightScale;
        }
        #include <opaque_fragment>`)
    }
    mat.customProgramCacheKey=()=>'titleNormalView'+shaderKey
  }
  let shadows,paneOpaque
  function update(mode,phase,options){
    // Only static scenery enters this map. The fixed sun and courtyard
    // leave it valid throughout camera moves and character animation.
    const enabled=!mode&&!!options.EnableShadows
    if(shadows!==enabled){
      shadows=enabled
      key.castShadow=enabled
      renderer.shadowMap.enabled=enabled
      renderer.shadowMap.needsUpdate=enabled
      key.intensity=(enabled?lightIntensity:.25)*Math.PI
    }
    if(paneOpaque!==options.OpaqueWindows){
      paneOpaque=options.OpaqueWindows
      for(const mat of windows){
        mat.color.setRGB(1,1,1)
        mat.opacity=paneOpaque?1:.5
        mat.transparent=!paneOpaque
        mat.depthWrite=!!paneOpaque
        mat.needsUpdate=true
      }
    }
    mist.near=options.Fog?0:1000
    mist.far=options.Fog?options.DrawDistance:1350
    for(const rim of rims)rim.value=options.RimLight
    portrait.value=phase===3?1.28:1.13
    foliage.value=phase<=1?.79:phase===2?.62:.71
    for(const edge of edges)edge.visible=!mode&&!options.DisableOutlines
    for(const [mesh,opaque,variant] of surfaces)
      mesh.visible=(!mode||opaque)&&(!variant||variant===mode+1)
  }
  function dispose(){
    key.shadow.dispose()
  }
  return {update,dispose}
}
