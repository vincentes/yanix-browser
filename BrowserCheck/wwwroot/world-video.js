import * as T from './vendor/three.module.min.js'

// RetroCameraEffect runs after the game camera. The separate browser HUD is
// kept at native resolution. Sample the display-space image and the original
// static_noise01 map, preserving the game's UV order and the bottom tracking.
const fragmentShader=`
  varying vec2 v;
  uniform sampler2D image,staticNoise;
  uniform vec4 lens;
  uniform vec3 wave,grain;
  uniform vec2 pixel,noiseOffset;
  uniform float scanSize,scanIntensity,gammaScale,homeTint;

  vec3 scan(vec3 rgb,float y){
    vec3 k=2.*pow(rgb,vec3(scanIntensity))+2.;
    float phase=fract(y*scanSize-.5);
    vec3 scale=2.*inversesqrt(k*.5);
    vec3 a=exp(-pow(scale*phase,k)),b=exp(-pow(scale*(1.-phase),k));
    return clamp(rgb*(a+b)/(.2*k+.3),0.,1.);
  }
  void main(){
    vec2 uv=v;
    uv.x=fract(uv.x+cos((uv.y+wave.z)*wave.y)*wave.x);
    vec2 d=2.*uv-1.;
    float r2=dot(d,d);
    float bend=r2*lens.x;
    uv+=d*(1.+bend)*pow(bend,lens.y);

    vec2 p=vec2(uv.x,max(grain.y-.01,uv.y));
    vec3 rgb=texture2D(image,p).rgb;
    if(lens.z>0.){
      vec2 edge=p*2.-1.;
      rgb.g=texture2D(image,p-edge*dot(edge,edge)*pixel*lens.z).g;
      rgb.b=texture2D(image,p-vec2(.0003*lens.z)).b;
    }
    if(scanSize>0.)rgb=scan(rgb,p.y);
    rgb*=1.-lens.w*r2;

    vec2 noiseUV=v+noiseOffset;
    if(grain.x>0.){
      vec3 n=texture2D(staticNoise,noiseUV).rgb;
      rgb=mix(rgb,n,.1*grain.x*(n.r-.9*grain.x));
    }
    if(grain.z>0.&&uv.y<grain.y){
      vec3 n=texture2D(staticNoise,noiseUV-.5).rgb*grain.z;
      rgb=mix(rgb,n,n*(1.-uv.y/grain.y));
    }
    if(any(lessThan(uv,vec2(0.)))||any(greaterThan(uv,vec2(1.))))rgb*=.15;
    rgb=max(vec3(0.),rgb);
    if(gammaScale!=1.)rgb=pow(rgb,vec3(1./gammaScale));
    // The bedroom camera applies BlueLagoon after the tape simulation.
    if(homeTint>0.){
      vec3 adjusted=vec3(rgb.r+1.02*rgb.g-.64,.18*rgb.r+rgb.g+.04*rgb.b,.28*rgb.r-.26*rgb.g+rgb.b+.12);
      rgb=clamp(mix(rgb,adjusted,homeTint),0.,1.);
    }
    gl_FragColor=sRGBTransferEOTF(vec4(rgb,1.));
    #include <colorspace_fragment>
  }
`

export function worldVideo(model,prefs){
  const video=model.data.retro
  // Home has a dedicated 1989 packet. Campus streams a shared packet.
  if(!video||model.era===1)return
  const target=new T.WebGLRenderTarget(1,1,{depthBuffer:false})
  const u={
    image:{value:target.texture},staticNoise:{value:null},
    wave:{value:new T.Vector3()},lens:{value:new T.Vector4()},grain:{value:new T.Vector3()},
    pixel:{value:new T.Vector2()},noiseOffset:{value:new T.Vector2()},
    scanSize:{value:0},scanIntensity:{value:1.34*(1-video.scanlineIntensity)},
    gammaScale:{value:video.gammaScale},homeTint:{value:0}
  }
  const filter=new T.ShaderMaterial({
    uniforms:u,depthTest:false,depthWrite:false,fragmentShader,
    vertexShader:'varying vec2 v; void main(){v=uv;gl_Position=vec4(position.xy,0.,1.);}'
  })
  const pass={target,filter,tint:0,lagoon:video.filter===1&&!!video.tintFirst}
  function frame(width,height){
    if(prefs.DisableStatic&&prefs.DisableDisplacement&&prefs.DisableAbberation&&
       prefs.DisableVignette&&prefs.DisableDistortion&&prefs.DisableScanlines&&
       prefs.DisableNoise&&prefs.DisableTint)return
    const noise=u.staticNoise
    if(!noise.value){
      noise.value=model.source.texture(video.noise,[1,1,0,0])
      if(noise.value)noise.value.colorSpace=T.NoColorSpace
    }
    target.setSize(width,height)
    const tint=prefs.DisableTint?0:video.tint
    pass.tint=video.filter===18||pass.lagoon?tint:0
    u.homeTint.value=video.filter===1&&!pass.lagoon?tint:0
    u.pixel.value.set(1/width,1/height)
    u.wave.value.set(prefs.DisableDisplacement?0:video.displacementAmplitude*.0005,
      video.displacementFrequency*.5,.5*video.displacementSpeed*Math.cos(performance.now()*.00025))
    u.lens.value.set(prefs.DisableDistortion?0:video.radialIntensity*.01,video.radialCurvature,
      prefs.DisableAbberation?0:video.chromaticAberration,prefs.DisableVignette?0:video.vignette)
    u.grain.value.set(prefs.DisableStatic||!noise.value?0:video.staticIntensity,
      prefs.DisableNoise?0:video.bottomHeight,prefs.DisableNoise||!noise.value?0:video.bottomIntensity)
    u.noiseOffset.value.set(Math.random()-.2,u.noiseOffset.value.y+Math.random()*.1-.05)
    u.scanSize.value=prefs.DisableScanlines?0:video.scanlineSize
    return pass
  }
  function dispose(){
    u.staticNoise.value?.dispose()
    filter.dispose()
    target.dispose()
  }
  return {frame,dispose}
}
