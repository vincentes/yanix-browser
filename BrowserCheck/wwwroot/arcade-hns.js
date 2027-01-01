// Material adapters for the installed shader graphs used by the combat arena.
import * as T from './vendor/three.module.min.js'

const srgb=rgba=>new T.Color().setRGB(rgba[0],rgba[1],rgba[2],T.SRGBColorSpace)
const uniforms=props=>Object.fromEntries(Object.entries(props).map(([key,value])=>[key,{value}]))

export function arenaFloor({root,data:{arena}}){
  const props=arena.materials.Ground
  for(const part of root.children){
    if(!part.isMesh)continue
    part.material.dispose()
    part.material=new T.ShaderMaterial({
      side:T.DoubleSide,
      uniforms:uniforms({
        toneA:srgb(props._Color_A),toneB:srgb(props._Color_B),
        frequency:new T.Vector2().fromArray(props._Frequency),
        sky:srgb(arena.background),power:props._MaskPower,intensity:props._MaskIntensity
      }),
      vertexShader:`
        varying vec2 surface;
        void main(){
          vec4 pos=modelMatrix*vec4(position,1.0);
          surface=pos.xz;
          gl_Position=projectionMatrix*viewMatrix*pos;
        }
      `,
      fragmentShader:`
        varying vec2 surface;
        uniform vec3 toneA,toneB,sky;
        uniform vec2 frequency;
        uniform float power,intensity;
        void main(){
          vec2 grid=surface*frequency;
          vec2 edge=abs(fract(grid)-0.5)-0.25;
          vec2 width=max(fwidth(grid)*0.5,vec2(0.00001));
          vec2 square=smoothstep(-width,width,edge);
          float check=mix(square.x,1.0-square.x,square.y);
          vec3 paint=mix(toneA,toneB,check);
          float mask=clamp(intensity*pow(length(surface)*0.02,power),0.0,1.0);
          gl_FragColor=vec4(mix(paint,sky,mask),1.0);
          #include <colorspace_fragment>
        }
      `
    })
  }
}

function opponent(source,props){
  const map=source.texture(props.pattern,props.uv)
  const material=new T.ShaderMaterial({
    uniforms:uniforms({
      pattern:map,tile:new T.Vector4().fromArray(props.uv),
      tint:new T.Color(0xffffff),clock:0,power:props._Power,
      hit:0,phase:0,dissolve:0,threshold:props._Dissolve_Edge_Width,
      scale:props._Dissolve_Scale,rate:props._Speed,
      impact:srgb(props._HitColor),direction:new T.Vector3().fromArray(props._PhaseDirection),
      phaseRate:props._PhaseSpeed
    }),
    vertexShader:`
      #include <common>
      #include <skinning_pars_vertex>
      varying vec2 coords;
      varying vec3 pos;
      varying float facing;
      uniform float clock,phase,phaseRate;
      uniform vec3 direction;
      void main(){
        #include <beginnormal_vertex>
        #include <skinbase_vertex>
        #include <skinnormal_vertex>
        #include <begin_vertex>
        #include <skinning_vertex>
        pos=transformed;
        coords=uv;
        transformed+=direction*phase*sin((pos.y+phaseRate*clock)*120.0);
        vec4 eye=modelViewMatrix*vec4(transformed,1.0);
        facing=abs(dot(normalize(normalMatrix*objectNormal),normalize(eye.xyz)));
        gl_Position=projectionMatrix*eye;
      }
    `,
    fragmentShader:`
      varying vec2 coords;
      varying vec3 pos;
      varying float facing;
      uniform sampler2D pattern;
      uniform vec4 tile;
      uniform float power,clock,scale,rate,hit,phase,dissolve,threshold;
      uniform vec3 tint,impact;
      void main(){
        float stripe=texture2D(pattern,coords*tile.xy+tile.zw+vec2(0.0,clock*rate*0.17)).r;
        vec3 cell=floor(pos*scale);
        float noise=fract(sin(dot(cell,vec3(16.337,29.189,7.937)))*23451.45);
        if(noise<dissolve) discard;
        float rim=pow(max(0.0,1.0-facing),power);
        vec3 bright=tint*(0.0013+0.04*stripe+0.031*rim);
        if(dissolve>0.0&&noise<dissolve+threshold)bright+=tint*0.15;
        bright=mix(bright,impact,hit);
        bright+=phase*vec3(0.16,0.16,0.22);
        gl_FragColor=vec4(bright,1.0);
        #include <colorspace_fragment>
      }
    `
  })
  material.map=map
  return material
}

function indicator(geometry,props){
  if(!geometry.boundingBox)geometry.computeBoundingBox()
  const {min,max}=geometry.boundingBox
  return new T.ShaderMaterial({
    uniforms:uniforms({
      bounds:new T.Vector2(min.y,max.y),tint:srgb(props._Color),opacity:0,health:1
    }),
    transparent:true,
    depthWrite:false,
    vertexShader:`
      varying float height;
      uniform vec2 bounds;
      void main(){
        height=(position.y-bounds.x)/max(0.00001,bounds.y-bounds.x);
        gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);
      }
    `,
    fragmentShader:`
      varying float height;
      uniform float opacity,health;
      uniform vec3 tint;
      void main(){
        gl_FragColor=vec4(height<health?tint:tint*0.16,opacity);
        #include <colorspace_fragment>
      }
    `
  })
}

// Renderer.SetMaterials can reuse a material across an entire character. Keep
// the uniforms isolated for each active opponent when the scene reuses a mesh.
export function arenaRig({source,data:{arena}},descriptor,pieces){
  const mapped=new Map()
  for(const part of descriptor.renderers){
    const mesh=pieces.get(part.id)
    mesh.material=mesh.material.map((fallback,i)=>{
      const key=part.shaders[Math.min(i,part.shaders.length-1)]
      const props=arena.materials[key]
      if(!props)return fallback
      if(mapped.has(key))return mapped.get(key)
      let mat
      if(key==='Enemy')mat=opponent(source,props)
      else if(key==='Indicator')mat=indicator(mesh.geometry,props)
      else mat=new T.MeshStandardMaterial({
        color:srgb(props._Color),metalness:props._Metallic??0,
        roughness:Math.max(.12,1-props._Glossiness),
        emissive:key==='PlayerAccent'||key==='PlayerWhip'?srgb(props._EmissionColor):
          srgb(props._Color).multiplyScalar((props._Metallic??0)*.65),
        side:T.FrontSide
      })
      mat.name=key
      mapped.set(key,mat)
      return mat
    })
  }
  return (values,time)=>{
    for(const [id,index,tint,dissolve,hit,phase,health] of values){
      const material=pieces.get(id)?.material[index]
      if(!material)continue
      const u=material.uniforms
      if(material.name==='Enemy'){
        u.clock.value=time
        u.tint.value.fromArray(tint)
        u.dissolve.value=dissolve
        u.hit.value=hit
        u.phase.value=phase
      }else if(material.name==='Indicator'){
        u.tint.value.fromArray(tint)
        u.opacity.value=tint[3]
        u.health.value=health
      }else if(material.name==='PlayerWhip'){
        material.color.fromArray(tint)
        material.emissive.copy(material.color)
      }
    }
  }
}

// Camera-facing ribbons follow the world-space endpoints set by LineRenderer.
export function arenaBeams({data,source,root}){
  const pool=[]
  const a=new T.Vector3(),b=new T.Vector3(),cameraPos=new T.Vector3(),side=new T.Vector3()
  return (state,camera)=>{
    cameraPos.copy(camera.position)
    cameraPos.z*=-1
    let used=0
    for(const line of state.beams||[]){
      const entry=data.arena.beams?.[line[0]]
      if(!entry)continue
      const [width,index,tint,uv]=entry
      if(!pool[used]){
        const mat=new T.MeshBasicMaterial({side:T.DoubleSide,transparent:true,depthWrite:false,
          blending:T.AdditiveBlending,forceSinglePass:true})
        const ribbon=new T.Mesh(new T.PlaneGeometry(1,1),mat)
        ribbon.frustumCulled=false
        root.add(ribbon)
        pool.push(ribbon)
      }
      const beam=pool[used++]
      beam.visible=true
      beam.material.color.fromArray(tint)
      beam.material.map=source.texture(index,uv)
      a.fromArray(line,1)
      b.fromArray(line,4)
      side.subVectors(b,a).cross(cameraPos.clone().sub(a)).normalize().multiplyScalar(width*.5)
      const pos=beam.geometry.attributes.position
      for(let i=0;i<4;i++){
        const endpoint=i%2?b:a,sign=i<2?1:-1
        pos.setXYZ(i,endpoint.x+sign*side.x,endpoint.y+sign*side.y,endpoint.z+sign*side.z)
      }
      pos.needsUpdate=true
    }
    for(let i=used;i<pool.length;i++)pool[i].visible=false
  }
}

// The equipment layer overrides the upper body while locomotion continues on
// the base layer. Restore the prior unmasked pose before advancing the mixer.
export function upperBody(source,descriptor,rig){
  const cache=new Map()
  let active=[]
  function prepare(name){
    const curves=[]
    for(const [index,kind,times,samples] of descriptor.clips[name]?.[1]||[]){
      const bone=rig.bones[index],path=descriptor.bones[index][1]
      if(!bone||!(path===descriptor.upper||path.startsWith(descriptor.upper+'/')))continue
      const track=kind==='quaternion'?T.QuaternionKeyframeTrack:T.VectorKeyframeTrack
      const curve=new track(path+'.'+kind,source.read(times,Float32Array),source.read(samples,Float32Array))
      const target=bone[kind]
      curves.push({target,before:target.clone(),pose:target.clone(),sample:curve.createInterpolant()})
    }
    cache.set(name,curves)
    return curves
  }
  return {
    reset(){
      for(const {target,before} of active)target.copy(before)
      active=[]
    },
    apply([name,time,weight]){
      active=cache.get(name)||prepare(name)
      for(const {target,before,pose,sample} of active){
        before.copy(target)
        pose.fromArray(sample.evaluate(time))
        if(target.isQuaternion)target.slerp(pose,weight)
        else target.lerp(pose,weight)
      }
    }
  }
}
