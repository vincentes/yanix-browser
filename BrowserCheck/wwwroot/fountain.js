import * as T from './vendor/three.module.min.js'

const vertexShader=`
  varying vec2 coord;
  varying vec3 face;
  varying vec3 point;
  void main(){
    coord=uv;
    vec4 p=vec4(position,1.);
    vec3 n=normal;
    #ifdef USE_INSTANCING
      p=instanceMatrix*p;
      n=mat3(instanceMatrix)*n;
    #endif
    point=(modelMatrix*p).xyz;
    face=normalize(mat3(modelMatrix)*n);
    gl_Position=projectionMatrix*viewMatrix*vec4(point,1.);
  }
`

// Calm surfaces, falling water and edge foam share the same geometry and
// use separate maps. The narrow highlights and rings are their own meshes.
const surface=`
  uniform sampler2D calm,flow,foam,stillNoise,flowNoise,foamNoise;
  uniform vec3 stillTint,flowTint,rimTint;
  uniform float baseAlpha,foamAlpha,fallRate,flowRate,calmRate,foamRate;
  uniform vec2 fallDirection;
  uniform vec3 fadeHeight,distortion;
  uniform float rimPower;
  void main(){
    vec3 n=normalize(face);
    float fall=1.-smoothstep(.3,.86,abs(n.y));
    vec2 flowUV=coord*10.-fallDirection*elapsed*fallRate;
    vec2 noise=texture2D(flowNoise,coord+vec2(0.,elapsed*flowRate)).rg-.5;
    vec4 stream=texture2D(flow,flowUV+noise*distortion.x);
    vec2 ripple=texture2D(stillNoise,coord+elapsed*calmRate).rg-.5;
    vec4 water=texture2D(calm,coord+ripple*distortion.y);
    vec2 offset=texture2D(foamNoise,coord+elapsed*foamRate).rg-.5;
    vec4 crest=texture2D(foam,coord+offset*distortion.z);
    float rim=1.-abs(dot(n,normalize(cameraPosition-point)));
    float streak=stream.r;
    vec3 flatColor=stillTint*vec3(.78,.91,.55)*(.5+.7*water.r);
    vec3 falling=mix(flowTint*vec3(.88,1.74,.62),vec3(.79,.95,1.),.13+.55*streak);
    vec3 color=mix(flatColor,falling,fall);
    color+=rimTint*pow(max(0.,rim),rimPower)*.26;
    // Each lip feeds a curtain over the basin. The source height ramp
    // fades the falling water into the pool without fading the pool itself.
    float height=smoothstep(fadeHeight.x,fadeHeight.y,point.y);
    float fade=mix(1.,height,fadeHeight.z*fall);
    float froth=crest.r*crest.a*foamAlpha;
    color=mix(color,vec3(1.),froth);
    float a=baseAlpha*(.83+streak*.64)+froth;
    gl_FragColor=vec4(color,clamp(a*fade,0.,.92));
    #include <colorspace_fragment>
  }
`
const lines=`
  uniform sampler2D noise;
  uniform vec4 tint;
  uniform float rate,waves,spacing,sharpness,thickness,strength,alpha;
  void main(){
    float offset=texture2D(noise,coord+elapsed*.035).r;
    float dist=length(coord-.5)*2.+strength*offset;
    float wave=abs(fract(dist*waves/spacing-elapsed*rate)-.5);
    float light=1.-smoothstep(thickness*.28,thickness,wave);
    float fade=smoothstep(0.,.25,dist)*(1.-smoothstep(.68,1.,dist));
    gl_FragColor=vec4(tint.rgb,alpha*pow(light,max(1.,sharpness*.33))*fade);
    #include <colorspace_fragment>
  }
`
const highlight=`
  uniform sampler2D map,noise;
  uniform vec2 speed,wash;
  uniform vec4 tint,repeatOffset;
  uniform float strength,alpha;
  void main(){
    vec2 offset=texture2D(noise,coord+elapsed*wash).rg-.5;
    vec2 st=coord*repeatOffset.xy+repeatOffset.zw+speed*elapsed+offset*strength;
    vec4 mask=texture2D(map,st);
    gl_FragColor=vec4(tint.rgb,mask.r*mask.a*alpha);
    #include <colorspace_fragment>
  }
`

export function fountain({fountain:name,maps,values:v},texture,uv){
  const textures=new Set()
  function use(key){
    const map=texture(maps[key],[1,1,0,0])
    if(map)textures.add(map)
    return map
  }
  function color([r,g,b]){return new T.Color().setRGB(r,g,b,T.SRGBColorSpace)}
  let shader,settings
  if(name==='WaterFountainMain'){
    shader=surface
    settings={calm:use('CalmTexture'),flow:use('FlowTexture'),foam:use('FoamTexture'),
      stillNoise:use('CalmDistortion'),flowNoise:use('FlowDistortion'),foamNoise:use('FoamDistortion'),
      stillTint:color(v.StillColor),flowTint:color(v.FlowColor),rimTint:color(v.RimColor),
      baseAlpha:v.BaseOpacity,foamAlpha:v.FoamOpacity,fallRate:v.FallingScrollSpeed,
      flowRate:v.FlowDistortSpeed,calmRate:v.CalmDistortSpeed,foamRate:v.FoamDistortSpeed,
      fallDirection:v.FallingDirection.slice(0,2),rimPower:v.RimPower,
      distortion:[v.DistortStrengthFlow,v.DistortStrengthStill,v.FoamDistortStrength],
      fadeHeight:[v.GradientHeightEnd,v.GradientHeightStart,v.GradientAlphaStrength]}
  }else if(name==='WaterRipples'){
    shader=lines
    settings={noise:use('DistortTex'),tint:v.RippleColor,rate:v.Speed,waves:v.WaveCount,
      spacing:v.WaveSpacing,sharpness:v.Sharpness,thickness:v.Thickness,strength:v.DistortStrength,
      alpha:v.Transparency}
  }else{
    shader=highlight
    const shadow=name==='CalmWaterShadowCast'
    settings={map:use('MainTex'),noise:use(shadow?'NoiseTex':'DistortionTex'),
      speed:shadow?[0,0]:v.UVSpeed.slice(0,2),
      wash:shadow?[v.DistortionSpeed,0]:v.DistortionSpeed.slice(0,2),
      tint:shadow?[.025,.08,.11,1]:v.MainTint,repeatOffset:uv,
      strength:v.DistortionAmount??v.DistortionStrength,alpha:v.Transparency}
  }
  const uniforms={elapsed:{value:0}}
  for(const [key,value] of Object.entries(settings))uniforms[key]={value}
  const material=new T.ShaderMaterial({
    uniforms,side:T.DoubleSide,transparent:true,depthWrite:false,vertexShader,
    fragmentShader:`varying vec2 coord;varying vec3 face;varying vec3 point;uniform float elapsed;\n`+shader
  })
  material.forceSinglePass=true
  material.onBeforeRender=()=>{uniforms.elapsed.value=performance.now()*.001}
  material.addEventListener('dispose',()=>textures.forEach(map=>map.dispose()))
  return material
}
