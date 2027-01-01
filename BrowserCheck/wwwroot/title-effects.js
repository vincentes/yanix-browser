import {mobile} from './device.js'
import * as T from './vendor/three.module.min.js'
import {theme} from './skin.js'

import {titleProps} from './title-props.js'
import {titleLighting} from './title-light.js'
import {meadow} from './grass.js'

export function skybox(sides,source){
  const mats=sides.map((id,i)=>new T.MeshBasicMaterial({
    side:T.BackSide,map:source.texture(id,i===2||i===3?[1,-1,0,1]:[-1,1,1,0]),
    depthWrite:false,fog:false
  }))
  const sky=new T.Mesh(new T.BoxGeometry(320,320,320),mats)
  sky.renderOrder=-1000
  return sky
}
// Billboard positions derive from the source emission volume, rates, size
// range and clip lifetime. Evaluate drift on the GPU to avoid per-frame uploads.
export function blossom(source,emitter=source.data.title.petals,breeze){
  const {size,duration,rate,box,origin,velocity}=emitter
  const count=Math.round(rate*(duration[0]+duration[1])/2)
  const vertices=new Float32Array(count*3)
  const params=new Float32Array(count*4)
  const speed=velocity?new Float32Array(count*3):null
  let rng=emitter.seed??11407
  const random=()=>((rng=Math.imul(1664525,rng)+1013904223>>>0)/4294967296)
  for(let i=0;i<count;i++){
    for(let k=0;k<3;k++)vertices[i*3+k]=origin[k]+(random()-.5)*box[k]
    params[i*4]=random()*duration[1]
    params[i*4+1]=T.MathUtils.lerp(...duration,random())
    params[i*4+2]=T.MathUtils.lerp(...size,random())
    params[i*4+3]=random()-.5
    if(speed)for(let k=0;k<3;k++)speed[i*3+k]=T.MathUtils.lerp(...velocity[k],random())
  }
  const geometry=new T.BufferGeometry()
  geometry.setAttribute('position',new T.BufferAttribute(vertices,3))
  geometry.setAttribute('motion',new T.BufferAttribute(params,4))
  if(speed)geometry.setAttribute('velocity',new T.BufferAttribute(speed,3))
  const mat=new T.ShaderMaterial({
    defines:{...(breeze?{CAMPUS_BREEZE:1}:{}),...(speed?{VELOCITY:1}:{}),...(emitter.travel?{TRAVEL:1}:{})},
    uniforms:{...(breeze?{breeze:{value:breeze}}:{}),...(emitter.travel?{travel:{value:new Float32Array(emitter.travel)}}:{}),clock:{value:0},height:{value:720},map:{value:source.texture(source.data.blossom,[1,1,0,0])}},
    vertexShader:`
      attribute vec4 motion;
      #ifdef TRAVEL
        uniform vec3 travel[33];
      #endif
      #ifdef VELOCITY
        attribute vec3 velocity;
      #endif
      uniform float clock,height;
      #ifdef CAMPUS_BREEZE
        uniform vec4 breeze;
      #endif
      varying float spin,fade;
      void main(){
        float t=mod(clock+motion.x,motion.y);
        #ifdef VELOCITY
          vec3 p=position+t*velocity;
        #else
          vec3 p=position+vec3(motion.w*t+sin(2.*t+position.y)*.22,-t*.94,.28*cos(t+position.x));
        #endif
        #ifdef TRAVEL
          float q=t/motion.y*32.;
          int j=min(31,int(q));
          p+=motion.y*mix(travel[j],travel[j+1],fract(q));
        #endif
        #ifdef CAMPUS_BREEZE
          p.xz+=breeze.xy*(.27*t+.13*sin(t*2.+position.x));
        #endif
        vec4 mv=modelViewMatrix*vec4(p,1.);
        gl_Position=projectionMatrix*mv;
        gl_PointSize=clamp(height*motion.z*.68/max(.01,-mv.z),1.,height*.052);
        spin=t*2.3+position.y;
        fade=.82*smoothstep(0.,.5,t)*smoothstep(0.,.6,motion.y-t)*smoothstep(.15,1.25,-mv.z);
      }`,
    fragmentShader:`
      varying float spin,fade;
      uniform sampler2D map;
      void main(){
        float c=cos(spin),s=sin(spin);
        vec2 uv=mat2(c,s,-s,c)*(gl_PointCoord-.5)+.5;
        if(any(lessThan(uv,vec2(0.)))||any(greaterThan(uv,vec2(1.))))discard;
        vec4 tex=texture2D(map,uv);
        gl_FragColor=vec4(vec3(1.5,.74,1.19)*max(tex.r,.72),tex.a*fade);
      }`,
    depthWrite:false,transparent:true
  })
  const result=new T.Points(geometry,mat)
  result.renderOrder=12
  result.frustumCulled=false
  return result
}
const vertexShader=`
  varying vec2 screenUV;
  void main(){screenUV=uv;gl_Position=vec4(position.xy,0.,1.);}
`
const fragmentShader=`
  varying vec2 screenUV;
  uniform sampler2D frame,depthMap,staticNoise;
  uniform vec2 pixel,clipping,tint;
  uniform vec4 lens,waves,video,grain;
  uniform mat4 previousClip;
  uniform float focus,retro,bloom,amount,clock,zoom,shutter;
  float distanceAt(vec2 p){
    float d=texture2D(depthMap,p).r;
    return clipping.x*clipping.y/(clipping.y-d*(clipping.y-clipping.x));
  }
  vec3 flare(vec3 c){
    // The profile uses a soft knee of one and threshold 1.1 in gamma space.
    return c*(max(c.r,max(c.g,c.b))*.202);
  }
  void main() {
    vec2 uv=screenUV;
    vec2 d=abs(uv-.5)*2.;
    float edge=dot(d,d);
    float tracking=0.;
    if(retro>.0){
      uv=.5+(uv-.5)*(1.+waves.w*(.02*pow(edge,grain.w*.5)-.035));
      uv.x+=sin(waves.y*uv.y+clock*waves.z)*waves.x;
      tracking=(1.-smoothstep(0.,grain.y,uv.y))*grain.z;
      if(tracking>0.)uv.x+=tracking*(texture2D(staticNoise,vec2(clock,uv.y*3.)).r-.5)*.07;
    }
    float z=distanceAt(uv);
    float coc=clamp((z-focus)/z*amount,0.,10.);
    float lod=max(0.,log2(max(coc*.48,.01)));
    vec3 base=texture2D(frame,uv).rgb;
    vec3 result=base;
    float denom=1.,occ=0.;
    vec2 dir=vec2(1.,0.);
    const mat2 turn=mat2(-.73737,.67549,-.67549,-.73737);
    // Do not import a sharp foreground silhouette into a blurred background.
    // A low mip level behind the disc suppresses individual tap outlines.
    if(coc>.32){
      result=textureLod(frame,uv,lod).rgb;
      for(int j=0;j<12;j++){
        float r=sqrt((float(j)+.5)/12.);
        vec2 pos=uv+dir*r*pixel*coc;
        float other=distanceAt(pos);
        float k=smoothstep(focus*.96,focus*1.3,other);
        result+=textureLod(frame,pos,lod).rgb*k;
        denom+=k;
        dir=turn*dir;
      }
      result/=denom;
    }
    if(shutter>0.){
      vec4 prior=previousClip*vec4(uv*2.-1.,texture2D(depthMap,uv).r*2.-1.,1.);
      vec2 speed=(prior.xy/max(prior.w,.001)*.5+.5-uv)*shutter;
      float span=length(speed/pixel);
      if(prior.w>0.&&span>.65){
        speed*=min(1.,.05/(pixel.y*span));
        float n=1.;
        for(int i=0;i<10;i++){
          vec2 q=uv+speed*((float(i)+.5)*.1-.5);
          float weight=1.-smoothstep(.035,.22,abs(distanceAt(q)-z)/z);
          result+=weight*textureLod(frame,q,lod).rgb;
          n+=weight;
        }
        result/=n;
      }
    }
    if(lens.z>0.){
      vec2 shift=(uv-.5)*edge*lens.z;
      // The profile supplies a three-stop RGB spectrum. Integrate the
      // overlapping bands before combining them with the blurred lens.
      vec2 fringe=vec2(textureLod(frame,uv+shift,lod).r,textureLod(frame,uv-shift,lod).b);
      result.rb+=(fringe-textureLod(frame,uv,lod).rb)*(.64/(1.+.5*coc));
    }
    if(lens.x>0.)for(int i=0;i<6;i++){
      float a=1.04719755*float(i);
      float delta=z-distanceAt(uv+vec2(cos(a),sin(a))*pixel*zoom*6.);
      occ+=smoothstep(.006,.035,delta)*(1.-smoothstep(.05,.3,delta));
    }
    result*=1.-occ*.042;
    if(bloom>0.){
      vec3 shine=flare(textureLod(frame,uv,1.).rgb)*.50+
               flare(textureLod(frame,uv,2.).rgb)*.55+
               flare(textureLod(frame,uv,3.).rgb)*.65+
               flare(textureLod(frame,uv,4.).rgb)*.70;
      result+=shine*bloom;
    }
    if(retro>.0){
      float scan=sin(uv.y*video.w*6.283185);
      vec2 fringe=vec2(video.y*pixel.x,0.);
      result.rb+=.11*(vec2(textureLod(frame,uv-fringe,lod).r,textureLod(frame,uv+fringe,lod).b)-result.rb);
      result*=1.+scan*video.z;
      if(grain.x+tracking>0.){
        float noise=texture2D(staticNoise,uv+fract(clock*vec2(.731,.191))).r;
        result+=(noise-.5)*(.018*grain.x+.24*tracking);
      }
      vec2 spread=pixel*18.;
      vec3 halo=(textureLod(frame,uv-spread,5.).rgb+textureLod(frame,uv+spread,5.).rgb+
                 textureLod(frame,uv-spread*vec2(-1.,1.),5.).rgb+
                 textureLod(frame,uv+spread*vec2(-1.,1.),5.).rgb)*.25;
      result+=max(vec3(0.),halo-result)*vec3(.135,.18,.24);
      result*=1.-video.x*smoothstep(.7,2.,edge);
    }else if(focus>1.6){
      result*=vec3(1.,.97,1.)*(1.-lens.y*.22*smoothstep(.68,1.9,edge));
    }else{
      // The camera filter and the profile both darken the framing at this distance.
      float strength=focus<.5?.25:.87;
      result*=1.-lens.y*strength*smoothstep(.28,1.8,edge);
      if(focus>.5){
        result=mix(result,vec3(dot(result,vec3(.299,.587,.114))),.26+.14*tint.y);
      }else{
        result+=vec3(.007,.005,.009);
      }
    }
    if(lens.w+tint.x>0.){
      // CameraFilterPack's NashVille preset is on the main camera.
      // The 1989 overlay uses BlueLagoon on its second camera.
      vec3 c=sRGBTransferOETF(vec4(max(result,vec3(0.)),1.)).rgb;
      vec3 n=vec3(dot(c,vec3(1.30,.08,.07)),dot(c,vec3(.19,.89,.03)),
        dot(c,vec3(-.01,.11,.57)))+vec3(.10,.19,.47);
      c=mix(c,n,lens.w);
      vec3 b=vec3(dot(c,vec3(1.,1.02,0.)),dot(c,vec3(.18,1.,.04)),
        dot(c,vec3(.28,-.26,1.)))+vec3(-.64,0.,.12);
      result=sRGBTransferEOTF(vec4(clamp(mix(c,b,tint.x),0.,1.),1.)).rgb;
    }
    gl_FragColor=vec4(result,1.);
    #include <colorspace_fragment>
  }
`
export function titleEffects(scene,world,camera,renderer,rigs,extra){
  const {data,source}=world
  const era={value:0}
  const style=data.title,video=style.retro
  const staticNoise=source.texture(style.noise,[1,1,0,0])
  if(staticNoise)staticNoise.colorSpace=T.NoColorSpace
  const grassOptions={},grass=meadow(source,grassOptions),local=new T.Vector3()
  const flow=new Map()
  world.root.traverse(o=>{
    const m=o.material
    if(m?.userData?.flow&&m.map)flow.set(m.map,m.userData.flow)
    if(m?.userData?.grass)grass.add(o)
    // Bright backlight on the falling water in the title camera.
    if(m?.uniforms?.flowTint)m.uniforms.flowTint.value.multiplyScalar(1.64)
  })
  const light=titleLighting(scene,world,era,renderer)
  const props=titleProps(scene,world,rigs,extra)
  const skies=(data.skies??[]).map(faces=>skybox(faces,source))
  const petals=data.blossom!=null?blossom(source):null
  if(petals)scene.add(petals)
  for(const sky of skies)scene.add(sky)
  const frame=new T.WebGLRenderTarget(1,1,{
    type:T.UnsignedByteType,minFilter:T.LinearMipmapLinearFilter,generateMipmaps:true,
    depthTexture:new T.DepthTexture(1,1,T.UnsignedIntType),
    samples:mobile?0:2
  })
  const u={frame:{value:frame.texture},depthMap:{value:frame.depthTexture},
    staticNoise:{value:staticNoise},
    lens:{value:new T.Vector4()},waves:{value:new T.Vector4()},grain:{value:new T.Vector4()},
    video:{value:new T.Vector4()},tint:{value:new T.Vector2()},
    shutter:{value:0},previousClip:{value:new T.Matrix4()},
    pixel:{value:new T.Vector2()},clipping:{value:new T.Vector2(camera.near,camera.far)},
    focus:{value:2},retro:era,bloom:{value:0},amount:{value:0},clock:{value:0},zoom:{value:1}}
  const quad=new T.Mesh(new T.PlaneGeometry(2,2),new T.ShaderMaterial({uniforms:u,vertexShader,fragmentShader,depthTest:false,depthWrite:false}))
  const pass=new T.Scene(),screen=new T.OrthographicCamera(-1,1,1,-1,0,1)
  pass.add(quad)
  const size=new T.Vector2()
  const lastClip=new T.Matrix4()
  let history=false,lastTime=0
  function draw(s,age){
    const mode=Number(!!s.era),opt=s.titleDisplay
    if(camera.far!==opt.DrawDistance){
      camera.far=opt.DrawDistance
      camera.updateProjectionMatrix()
      u.clipping.value.y=camera.far
      for(const sky of skies)sky.scale.setScalar(Math.min(1,camera.far/280))
      history=false
    }
    light.update(mode,s.phase,opt)
    props.update(s,age)
    grassOptions.ToggleGrass=!mode&&opt.ToggleGrass
    local.copy(camera.position)
    local.z*=-1
    grass.update(local,age)
    for(const [i,m] of skies.entries()){
      m.visible=i===mode
      m.position.copy(camera.position)
    }
    for(const [map,speed] of flow)map.offset.y=(speed*age)%1
    renderer.getDrawingBufferSize(size)
    const samples=!mobile&&opt.antialiasing?Math.min(2,renderer.capabilities.maxSamples):0
    if(frame.samples!==samples){frame.dispose();frame.samples=samples}
    if(size.x!==frame.width||size.y!==frame.height)frame.setSize(size.x,size.y)
    if(petals){
      petals.visible=!mode&&opt.ParticleCount>1
      // NewSettingsScript uses 500 petals/s on high and 100 on low.
      const count=petals.geometry.attributes.position.count
      petals.geometry.setDrawRange(0,opt.ParticleCount===2?Math.round(count*.2):count)
      petals.material.uniforms.height.value=size.y
      petals.material.uniforms.clock.value=age
    }
    u.pixel.value.set(1/size.x,1/size.y)
    u.zoom.value=size.y/720
    era.value=mode
    u.clock.value=age
    const focus=u.focus.value=Math.max(.1,opt.focus)
    u.lens.value.set(opt.ambientOcclusion,opt.vignette,opt.chromaticAberration&&!mode?.0015:0,
      opt.ColorGrading?style.nashville:0)
    u.tint.value.set(mode&&!opt.DisableTint?style.blueLagoon:0,opt.desaturation)
    if(mode){
      u.waves.value.set(opt.DisableDisplacement?0:video.displacementAmplitude*.001,
        video.displacementFrequency,video.displacementSpeed,opt.DisableDistortion?0:video.radialIntensity*.01)
      u.video.value.set(opt.DisableVignette?0:video.vignette,opt.DisableAbberation?0:video.chromaticAberration,
        opt.DisableScanlines?0:(1-video.scanlineIntensity)*.0134,video.scanlineSize)
      u.grain.value.set(opt.DisableStatic?0:video.staticIntensity,video.bottomHeight,
        opt.DisableNoise?0:video.bottomIntensity,video.radialCurvature)
    }
    u.shutter.value=opt.motionBlur&&history&&age-lastTime<.125?.75:0
    if(opt.motionBlur){
      u.previousClip.value.multiplyMatrices(lastClip,camera.matrixWorld).multiply(camera.projectionMatrixInverse)
      lastClip.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse)
    }
    history=!!opt.motionBlur
    lastTime=age
    const aperture=5.6*size.x/1280
    const lens=.05*.05/(aperture*(focus-.05)*.024*2)
    u.amount.value=opt.depthOfField?lens*size.y*(s.phase<=1?(mode?1.70:.38):1):0
    u.bloom.value=!opt.bloom?0:mode?.47:s.phase<=1?Math.min(1,theme.bloom):.65
    renderer.setRenderTarget(frame)
    renderer.render(scene,camera)
    const triangles=renderer.info.render.triangles
    renderer.setRenderTarget(null)
    renderer.render(pass,screen)
    return triangles
  }
  function dispose(){
    grass.dispose()
    props.dispose()
    light.dispose()
    staticNoise?.dispose()
    frame.dispose()
    quad.geometry.dispose()
    quad.material.dispose()
    if(petals){petals.geometry.dispose();petals.material.dispose();petals.material.uniforms.map.value.dispose()}
    for(const m of skies){
      m.geometry.dispose()
      for(const material of m.material){material.map.dispose();material.dispose()}
    }
  }
  return {draw,dispose}
}
