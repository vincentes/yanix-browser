import * as T from './vendor/three.module.min.js'
import {fieldSampling} from './school-weather.js'

// Only the 3D camera passes through the lens. HUD labels, photograph borders,
// and the controls remain in the original NGUI canvases at display resolution.
const vertexShader=`
  varying vec2 v;
  void main(){v=uv;gl_Position=vec4(position.xy,0.,1.);}
`

const filter=`
  varying vec2 v;
  uniform sampler2D image;
  uniform vec2 stepUV;
  uniform vec3 limit;
  void main(){
    vec3 c=texture2D(image,v).rgb*.227027;
    c+=.316216*(texture2D(image,v+stepUV*1.384615).rgb+texture2D(image,v-stepUV*1.384615).rgb);
    c+=.070270*(texture2D(image,v+stepUV*3.230769).rgb+texture2D(image,v-stepUV*3.230769).rgb);
    if(limit.x>0.){
      float l=max(c.r,max(c.g,c.b));
      float s=clamp(l-limit.x+limit.y,0.,limit.y*2.);
      float contribution=max(s*s/(4.*limit.y),l-limit.x);
      c*=max(0.,contribution)/max(.0001,l);
    }
    gl_FragColor=vec4(c,1.);
  }
`

// Reconstruct using the shifted principal point too. Conversation shots
// move the optical axis sideways to leave room for the dialogue wheel.
const depthShader=`
  varying vec2 v;
  uniform sampler2D depthMap;
  uniform vec2 pixel,cameraClip,fovScale,principal,ao;
  float depthAt(vec2 uv){
    float raw=texture2D(depthMap,uv).x;
    return cameraClip.x*cameraClip.y/(cameraClip.y-raw*(cameraClip.y-cameraClip.x));
  }
  vec3 positionAt(vec2 uv,float z){
    return vec3((uv*2.-1.+principal)*fovScale*z,-z);
  }
  float depthKey(float z){return z/(1.+z);}
`

// AmbientOcclusionComponent downsamples the depth-normal estimate and
// smooths it in two passes. A raw per-fragment estimate exposes the face
// mesh's individual triangles under hair and around the mouth.
const obscurance=depthShader+`
  uniform int samples;
  vec3 slope(vec3 p,vec2 uv,vec2 s){
    vec3 a=positionAt(uv+s,depthAt(uv+s))-p;
    vec3 b=p-positionAt(uv-s,depthAt(uv-s));
    float discontinuity=abs(a.z-b.z);
    vec3 nearest=abs(a.z)<abs(b.z)?a:b;
    return mix(.5*(a+b),nearest,smoothstep(.004,.022,discontinuity));
  }
  void main(){
    vec2 uv=(floor(v/pixel)+.5)*pixel;
    float depth=depthAt(uv);
    if(depth>=26.){gl_FragColor=vec4(1.,depthKey(depth),0.,1.);return;}
    vec3 p=positionAt(uv,depth);
    float stride=clamp(floor(.004/(pixel.y*fovScale.y*depth)),1.,6.);
    vec3 x=slope(p,uv,vec2(pixel.x*stride,0.));
    vec3 y=slope(p,uv,vec2(0.,pixel.y*stride));
    vec3 n=normalize(cross(x,y));
    float radius=clamp(ao.y/(depth*fovScale.y*pixel.y*2.),3.,72.);
    float amount=0.;
    vec2 point=vec2(.923880,.382683);
    mat2 rotate=mat2(-.737369,.675490,-.675490,-.737369);
    for(int i=0;i<16;i++){
      if(i>=samples)break;
      float t=(float(i)+.5)/float(samples);
      vec2 offset=floor(point*(1.5+radius*t*t)+.5);
      vec2 at=clamp(uv+offset*pixel,.5*pixel,1.-.5*pixel);
      vec3 to=positionAt(at,depthAt(at))-p;
      float dist=max(.00001,length(to));
      float bias=.00042+.00008*depth;
      amount+=max(0.,(dot(n,to)-bias)/dist-.042)*(1.-smoothstep(.0,ao.y,dist));
      point=rotate*point;
    }
    float shade=clamp(amount*ao.x*3.06/float(samples),0.,.64)*(1.-smoothstep(11.,26.,depth));
    gl_FragColor=vec4(1.-shade,depthKey(depth),0.,1.);
  }
`

// Carry a compact depth key alongside obscurance. Never blur the far
// background into a close actor, especially at the edges of the hair.
const smoothOcclusion=`
  varying vec2 v;
  uniform sampler2D image;
  uniform vec2 stepUV;
  void main(){
    vec2 centre=texture2D(image,v).rg;
    float value=centre.x,weight=1.;
    for(int i=-2;i<=2;i++){
      if(i==0)continue;
      vec2 neighbour=texture2D(image,v+stepUV*float(i)).rg;
      float w=(abs(i)==1?.8:.38)*(1.-smoothstep(.006,.032,abs(neighbour.y-centre.y)));
      value+=neighbour.x*w;
      weight+=w;
    }
    gl_FragColor=vec4(value/weight,centre.y,0.,1.);
  }
`

// Trace a short, rough reflection only on indoor floor planes. The
// existing colour and depth buffers include the current character poses.
// No mirrored camera, extra scene draw or history texture is required.
const reflections=`
  uniform mat4 eyeToWorld;
  uniform float reflectionWeight;
  ${fieldSampling}
  vec2 projected(vec3 p){
    return .5+.5*(p.xy/(-p.z*fovScale)-principal);
  }
  vec3 reflectedFloor(vec3 color,float z){
    vec3 p=positionAt(v,z);
    vec3 world=(eyeToWorld*vec4(p,1.)).xyz;
    float height=abs(mod(world.y+2.,4.)-2.);
    float slope=fwidth(world.y);
    if(z>12.||height>.042||slope>.018)return color;
    vec3 ray=normalize(mat3(eyeToWorld)*p);
    if(ray.y>-.08||ray.y<-.96)return color;
    float cover=roomAt(world*vec3(1.,1.,-1.)).r;
    if(cover<.1)return color;
    float grazing=1.+ray.y;
    ray.y=-ray.y;
    ray=ray*mat3(eyeToWorld);
    float start=.04;
    for(int i=0;i<10;i++){
      float k=float(i);
      float end=.13+k*(.1+.036*k);
      vec3 samplePos=p+end*ray;
      if(samplePos.z>-.1)break;
      vec2 q=projected(samplePos);
      if(max(abs(q.x-.5),abs(q.y-.5))>.495)break;
      float gap=-samplePos.z-depthAt(q);
      if(gap>=0.){
        // Occluders between the eye and the floor must never get
        // stretched across the floor at a depth discontinuity.
        if(gap>.21+end-start)break;
        for(int j=0;j<3;j++){
          float mid=.5*(start+end);
          vec3 test=p+mid*ray;
          if(-test.z>depthAt(projected(test)))end=mid;
          else start=mid;
        }
        samplePos=p+end*ray;
        q=projected(samplePos);
        float agreement=1.-smoothstep(.09,.28,abs(samplePos.z+depthAt(q)));
        vec2 radius=pixel*(1.45+end*1.36);
        vec3 bounce=texture2D(image,q).rgb*.4+
          .15*(texture2D(image,q+radius).rgb+texture2D(image,q-radius).rgb+
          texture2D(image,q+vec2(radius.x,-radius.y)).rgb+texture2D(image,q+vec2(-radius.x,radius.y)).rgb);
        float strength=(.054+.14*grazing*grazing)*cover*agreement*reflectionWeight;
        strength*=1.-smoothstep(.44,.5,max(abs(q.x-.5),abs(q.y-.5)));
        strength*=(1.-smoothstep(1.8,3.9,end))*(1.-smoothstep(7.,12.,z));
        return mix(color,bounce,strength);
      }
      start=end;
    }
    return color;
  }
`

const composite=depthShader+`
  uniform sampler2D image,glow,wide,visionMask,visionBlur,shade;
  #ifdef SCHOOL_REFLECTION
    ${reflections}
  #endif
  uniform vec2 vision;
  uniform bool friday;
  uniform vec4 optics;  // focus, CoC coefficient, vignette, bloom
  uniform vec2 campusLens; // maximum CoC in source pixels, vignette smoothness
  uniform vec4 campusTint; // tint, edge intensity
  uniform vec4 grade;   // exposure, saturation, contrast, school atmosphere
  uniform float videoTint;
  uniform bool lagoon;
  vec3 blueLagoon(vec3 c){
    return vec3(c.r+1.02*c.g-.64,.18*c.r+c.g+.04*c.b,.28*c.r-.26*c.g+c.b+.12);
  }
  uniform vec4 lensOptions; // spectral shift, shutter, sample count, Nashville
  uniform mat4 previousClip;
  void main(){
    float z=depthAt(v);
    vec3 rgb=texture2D(image,v).rgb;
    if(lensOptions.x>0.){
      // The spectral effect is radial and zero at the optical centre.
      vec2 p=v*2.-1.;
      // Sample each band at the centre of its third in the default
      // three-colour ChromaticAberrationComponent spectrum.
      vec2 shift=p*dot(p,p)*lensOptions.x/6.;
      rgb.r=texture2D(image,v+shift).r;
      rgb.b=texture2D(image,v-shift).b;
    }
    if(lensOptions.y>0.){
      // Reproject visible positions into the prior view. Reject background
      // across depth boundaries, and leave the separate NGUI passes sharp.
      vec4 prior=previousClip*vec4(positionAt(v,z),1.);
      vec2 velocity=(prior.xy/max(.001,prior.w)*.5+.5-v)*lensOptions.y;
      float span=length(velocity/pixel);
      if(prior.w>0.&&span>.7){
        velocity*=min(1.,.05/(pixel.y*span));
        float n=lensOptions.z,weight=1.;
        for(int i=0;i<16;i++){
          if(float(i)+1.>n)break;
          vec2 q=v+velocity*((float(i)+.5)/n-.5);
          float diff=abs(depthAt(q)-z);
          float w=1.-smoothstep(.04*z,.12*z,diff);
          rgb+=texture2D(image,q).rgb*w;
          weight+=w;
        }
        rgb/=weight;
      }
    }
    // The school camera builds its bokeh at half resolution. Small disks
    // below the footprint of that filter leave the full-size image intact.
    float disk=abs(1.-optics.x/z)*optics.y;
    float radius=campusLens.x>0.?min(campusLens.x,disk)*.5:min(5.,max(0.,disk-.45));
    float amount=campusLens.x>0.?smoothstep(1.5,3.,radius):1.;
    if(radius>.25&&amount>0.){
      vec3 sharp=rgb;
      vec2 offset=vec2(.96593,.25882);
      mat2 rotate=mat2(-.73737,.67549,-.67549,-.73737);
      float weight=1.;
      for(int i=0;i<8;i++){
        vec2 q=v+offset*pixel*radius*sqrt((float(i)+.5)/8.);
        float d=depthAt(q);
        float w=smoothstep(-.28,0.,d-z);
        rgb+=texture2D(image,q).rgb*w;
        weight+=w;
        offset=rotate*offset;
      }
      rgb=mix(sharp,rgb/weight,amount);
    }
    #ifdef SCHOOL_REFLECTION
      if(reflectionWeight>.001)rgb=reflectedFloor(rgb,z);
    #endif
    if(ao.x>0.&&z<26.){
      vec2 sampleAO=texture2D(shade,v).rg;
      rgb*=mix(sampleAO.x,1.,smoothstep(.01,.045,abs(sampleAO.y-depthKey(z))));
    }
    if(optics.w>0.){
      vec3 halo=optics.w*(texture2D(glow,v).rgb*.6+texture2D(wide,v).rgb*.65);
      rgb+=friday?halo*max(vec3(0.),1.-rgb):halo;
    }
    float light=dot(rgb,vec3(.2126,.7152,.0722));
    // The school's SelectiveGrayscale keeps saturated reds as atmosphere
    // drops. Preserve recognisable warning colours in the scene.
    float red=smoothstep(.1,.4,rgb.r-max(rgb.g,rgb.b));
    rgb=mix(vec3(light),rgb,grade.y*mix(grade.w,1.,red));
    rgb*=exp2(grade.x);
    rgb=max(vec3(0.),(rgb-.18)*grade.z+.18);
    vec2 d=abs(v-.5)*2.;
    float edge=dot(d,d)*.5;
    if(friday&&optics.z>0.){
      // The confession camera has the legacy soft-edged Vignetting pass.
      vec2 shift=(v-.5)*pixel*2.*edge;
      rgb.r+=texture2D(image,v+shift).r-texture2D(image,v).r;
      rgb.b+=texture2D(image,v-shift).b-texture2D(image,v).b;
      if(optics.w>0.)rgb=mix(rgb,texture2D(glow,v).rgb,edge*edge*.55);
    }
    if(lensOptions.w>0.){
      // CameraFilterPack_Colors_Adjust_PreFilters.NashVille, as selected
      // by the third camera component in QualityManagerScript.
      vec3 c=sRGBTransferOETF(vec4(max(rgb,vec3(0.)),1.)).rgb;
      vec3 tuned=vec3(dot(c,vec3(1.30,.08,.07)),dot(c,vec3(.19,.89,.03)),
        dot(c,vec3(-.01,.11,.57)))+vec3(.10,.19,.47);
      rgb=sRGBTransferEOTF(vec4(clamp(mix(c,tuned,lensOptions.w),0.,1.),1.)).rgb;
    }
    if(vision.x>0.){
      // CameraFilterPack_Colors_Adjust_PreFilters.BlueLagoon uses a
      // 3-by-3 colour matrix with an offset in display space.
      vec3 c=sRGBTransferOETF(vec4(max(rgb,vec3(0.)),1.)).rgb;
      vec3 adjusted=blueLagoon(c);
      rgb=sRGBTransferEOTF(vec4(clamp(mix(c,adjusted,vision.x),0.,1.),1.)).rgb;
    }
    if(campusTint.w>0.){
      vec2 offset=(v-.5)*campusTint.w;
      float lightness=pow(max(0.,1.-dot(offset,offset)),campusLens.y);
      float cover=1.-lightness;
      rgb*=mix(vec3(1.),campusTint.rgb,cover*cover);
    }else if(optics.z>0.)rgb*=1.-mix(optics.z,max(optics.z,.5),vision.x)*edge*edge;
    if(vision.y>0.){
      vec4 color=texture2D(visionBlur,v);
      float outside=1.-texture2D(visionMask,v).a;
      rgb=mix(rgb,color.rgb/max(.001,color.a),outside*min(1.,color.a*1.4));
    }
    gl_FragColor=vec4(max(vec3(0.),rgb),1.);
    if(videoTint>=0.){
      // On campus BlueParadise comes first. The street uses BlueLagoon.
      // Hand its 8-bit target display colours, retaining the controller's
      // matrix offsets and FadeFX amount.
      vec3 c=sRGBTransferOETF(gl_FragColor).rgb;
      vec3 tuned=lagoon?blueLagoon(c):vec3(dot(c,vec3(.66,2.,-2.)),dot(c,vec3(.25,.38,.36)),
        dot(c,vec3(.30,1.50,1.14)))+vec3(.17,0.,.65);
      gl_FragColor=vec4(mix(c,tuned,videoTint),1.);
      return;
    }
    #include <colorspace_fragment>
  }
`

function material(fragmentShader,uniforms){
  return new T.ShaderMaterial({vertexShader,fragmentShader,uniforms,depthTest:false,depthWrite:false})
}
export function worldOptics(renderer,world,camera,prefs,profile,{school,home,town,night,handheld}){
  const sampleCount=()=>handheld||prefs.reducedEffects||prefs.DisablePostAliasing?0:Math.min(4,renderer.capabilities.maxSamples)
  const size=new T.Vector2()
  const hdr=renderer.extensions.has('EXT_color_buffer_float')
  const type=hdr?T.HalfFloatType:T.UnsignedByteType
  const picture=new T.WebGLRenderTarget(1,1,{
    type,depthTexture:new T.DepthTexture(1,1,T.UnsignedIntType),
    samples:sampleCount(),
  })
  const blur=Array.from({length:4},()=>new T.WebGLRenderTarget(1,1,{type,depthBuffer:false}))
  const filterPass=material(filter,{image:{value:null},stepUV:{value:new T.Vector2()},limit:{value:new T.Vector3()}})
  const masks=Array.from({length:2},()=>new T.WebGLRenderTarget(1,1,{depthBuffer:false}))
  const uniforms={
    principal:{value:new T.Vector2()},shade:{value:masks[0].texture},
    friday:{value:false},image:{value:picture.texture},depthMap:{value:picture.depthTexture},
    glow:{value:blur[1].texture},wide:{value:blur[3].texture},
    videoTint:{value:-1},lagoon:{value:false},lensOptions:{value:new T.Vector4()},previousClip:{value:new T.Matrix4()},
    vision:{value:new T.Vector2()},visionMask:{value:null},visionBlur:{value:null},
    pixel:{value:new T.Vector2()},cameraClip:{value:new T.Vector2()},fovScale:{value:new T.Vector2()},
    campusLens:{value:new T.Vector2()},campusTint:{value:new T.Vector4()},
    optics:{value:new T.Vector4()},grade:{value:new T.Vector4()},ao:{value:new T.Vector2()}
  }
  const combine=material(composite,uniforms)
  // Hybrid laptops may expose a fine default pointer and a touch screen.
  if(school&&!handheld&&!(globalThis.navigator?.maxTouchPoints>0)){
    combine.defines.SCHOOL_REFLECTION=1
    uniforms.eyeToWorld={value:camera.matrixWorld}
    uniforms.reflectionWeight={value:0}
    uniforms.roomField={value:null}
  }
  const estimate=material(obscurance,{...uniforms,samples:{value:10}})
  const soften=material(smoothOcclusion,{image:{value:null},stepUV:{value:new T.Vector2()}})
  const screen=new T.OrthographicCamera(-1,1,1,-1,0,1)
  const mesh=new T.Mesh(new T.PlaneGeometry(2,2),combine)
  mesh.frustumCulled=false
  const layer=new T.Scene()
  layer.add(mesh)
  let unsupported=false
  const value=key=>profile?.[key]?.enabled?profile[key].settings:null
  const campusBloom=value('bloom')?.bloom
  const confessionBloom={threshold:0,intensity:.5,radius:10,softKnee:0}
  const vignette=value('vignette')
  const occlusion=value('ambientOcclusion')
  const grading=value('colorGrading')?.basic
  const lens=value('depthOfField')
  const motion=profile?.motionBlur?.settings
  const spectral=value('chromaticAberration')
  const lastClip=new T.Matrix4(),lastEye=new T.Vector3(),lastTurn=new T.Quaternion()
  let history=false
  function drawOcclusion(width,height){
    const scale=occlusion.downsampling===0?1:.5
    const w=Math.max(1,Math.floor(width*scale)),h=Math.max(1,Math.floor(height*scale))
    for(const target of masks)target.setSize(w,h)
    estimate.uniforms.samples.value=T.MathUtils.clamp(occlusion.sampleCount??10,1,prefs.reducedEffects?5:16)
    mesh.material=estimate
    renderer.setRenderTarget(masks[0])
    renderer.render(layer,screen)
    mesh.material=soften
    for(let i=0;i<2;i++){
      soften.uniforms.image.value=masks[i].texture
      soften.uniforms.stepUV.value.set(i?0:1/w,i?1/h:0)
      renderer.setRenderTarget(masks[1-i])
      renderer.render(layer,screen)
    }
  }
  function draw(focus,mood){
    const friday=!!camera.userData.friday
    const vision=school&&!friday?camera.userData.vision:null
    if(!friday)camera.userData.schoolDisplay?.render(renderer,world,camera)
    vision?.before()
    if(friday&&renderer.shadowMap.enabled)renderer.shadowMap.needsUpdate=true
    if(unsupported||!profile)return renderer.render(world,camera)
    const bloom=friday?confessionBloom:campusBloom
    renderer.getDrawingBufferSize(size)
    if(!size.x||!size.y)return
    const width=size.x,height=size.y
    const samples=sampleCount()
    if(picture.samples!==samples){picture.dispose();picture.samples=samples}
    picture.setSize(width,height)
    const saved=renderer.getRenderTarget()
    const auto=renderer.info.autoReset
    try{
      renderer.setRenderTarget(picture)
      const gl=renderer.getContext()
      if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE){
        unsupported=true
        renderer.setRenderTarget(saved)
        renderer.render(world,camera)
        return
      }
      renderer.render(world,camera)
      renderer.info.autoReset=false
      const intensity=prefs.DisableBloom||!bloom?0:bloom.intensity
      if(intensity){
        // ClockScript reduces the knee below 50% atmosphere.
        const knee=school&&!friday&&mood<.5?.5:bloom.softKnee
        mesh.material=filterPass
        const u=filterPass.uniforms
        // Two downsampled Gaussian levels give both the tight highlight
        // and the wider halo without sampling a full-resolution kernel.
        for(let k=0;k<4;k++){
          const divisor=k<2?4:12
          const out=blur[k]
          out.setSize(Math.max(1,Math.floor(width/divisor)),Math.max(1,Math.floor(height/divisor)))
          u.image.value=k?blur[k-1].texture:picture.texture
          const radius=bloom.radius*.24
          u.stepUV.value.set(k%2?0:radius/out.width,k%2?radius/out.height:0)
          u.limit.value.set(k?0:bloom.threshold,Math.max(.001,bloom.threshold*knee),0)
          renderer.setRenderTarget(out)
          renderer.render(layer,screen)
        }
      }
      const u=uniforms
      const mask=vision?.render(renderer,width,height)
      u.vision.value.set(vision?.fade??0,mask?1:0)
      u.visionMask.value=mask?.shape??null
      u.visionBlur.value=mask?.blur??null
      u.pixel.value.set(1/width,1/height)
      u.cameraClip.value.set(camera.near,camera.far)
      u.fovScale.value.set(1/camera.projectionMatrix.elements[0],1/camera.projectionMatrix.elements[5])
      u.principal.value.set(camera.projectionMatrix.elements[8],camera.projectionMatrix.elements[9])
      u.friday.value=friday
      const live=school&&!friday
      if(u.reflectionWeight){
        const weather=world.userData.weather
        const eye=camera.position
        u.roomField.value=weather?.uniforms.roomField.value??null
        u.reflectionWeight.value=live&&weather&&!prefs.reducedEffects?
          weather.cover(eye.x,eye.y,-eye.z):0
      }
      const moving=live&&!prefs.reducedEffects&&prefs.MotionBlur&&motion?.shutterAngle>0
      // Never smear across a teleport, a cut, or a newly enabled effect.
      const continuous=moving&&history&&camera.position.distanceToSquared(lastEye)<.8&&
        Math.abs(camera.quaternion.dot(lastTurn))>.965
      u.lensOptions.value.set(
        live&&!prefs.DisableAbberation?(spectral?.intensity??0)*.03:0,
        continuous?motion.shutterAngle/360:0,Math.min(16,motion?.sampleCount??0),
        live&&prefs.ColorGrading?camera.userData.schoolDisplay?.nashville??0:0)
      if(moving){
        u.previousClip.value.multiplyMatrices(lastClip,camera.matrixWorld)
        lastClip.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse)
        lastEye.copy(camera.position)
        lastTurn.copy(camera.quaternion)
      }
      history=!!moving
      const grade=!friday&&(!school||prefs.ColorGrading)?grading:null
      u.grade.value.set(grade?.postExposure??0,grade?.saturation??1,grade?.contrast??1,school&&!friday?mood:1)
      u.ao.value.set(friday||prefs.DisableObscurance?0:occlusion?.intensity??0,occlusion?.radius??.3)
      if(u.ao.value.x>0)drawOcclusion(width,height)
      const field=!friday&&lens&&(home||prefs.DepthOfField)
      let coc=0
      if(field){
        // StreetManagerScript and CameraEffectsScript both scale aperture
        // by the render width. ZoomScript supplies the school's focus.
        if(town)focus=lens.focusDistance
        const f=lens.useCameraFov ? .012/Math.tan(camera.fov*Math.PI/360) : lens.focalLength*.001
        const aperture=town||school?lens.aperture*width/1280:lens.aperture
        const m=Math.max(.1,focus-f)
        coc=height*(f*f)/(2*.024*aperture*m)
        if(home)coc*=.43
      }
      const edge=prefs.DisableVignette?0:friday?1:(vignette?.intensity??0)*(home&&night?.95:.48)
      u.optics.value.set(focus,coc,edge,intensity)
      // DepthOfFieldComponent derives the maximum disk from kernel size.
      u.campusLens.value.set(live&&field?Math.min(.05*height,6+4*lens.kernelSize):0,
        (vignette?.smoothness??.2)*5)
      if(live&&edge&&vignette.color){
        // CameraEffectsScript.UpdateVignette scales the pink colour with
        // sanity. Vision fades that colour to black without tinting the HUD.
        const clarity=T.MathUtils.clamp((camera.userData.sanity??100)*.01,0,1)
        const color=vignette.color,tint=Math.min(clarity,1-(vision?.fade??0))
        const strength=vignette.intensity-.25*(1-clarity)
        u.campusTint.value.set(color.r*tint,color.g*tint,color.b*tint,strength*3)
      }else u.campusTint.value.set(0,0,0,0)
      const video=friday?null:camera.userData.video?.frame(width,height)
      u.videoTint.value=video?.tint??-1
      u.lagoon.value=video?.lagoon??false
      mesh.material=combine
      renderer.setRenderTarget(video?.target??saved)
      renderer.render(layer,screen)
      if(video){
        mesh.material=video.filter
        renderer.setRenderTarget(saved)
        renderer.render(layer,screen)
      }
    }finally{
      renderer.info.autoReset=auto
      if(renderer.getRenderTarget()!==saved)renderer.setRenderTarget(saved)
    }
  }
  function dispose(){
    picture.dispose()
    blur.forEach(target=>target.dispose())
    mesh.geometry.dispose()
    masks.forEach(target=>target.dispose())
    estimate.dispose()
    soften.dispose()
    combine.dispose()
    filterPass.dispose()
  }
  return {draw,dispose}
}

