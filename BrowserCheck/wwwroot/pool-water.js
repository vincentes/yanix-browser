import * as T from './vendor/three.module.min.js'

// A transparent pass for the serialized ToonWater material. The campus uses
// a single forward pass, so use surface angle in place of a second depth pass.
export function poolWater(water,noise,distortion,params){
  const color=v=>new T.Color().setRGB(v[0],v[1],v[2],T.SRGBColorSpace)
  if(!noise||!distortion)return new T.MeshBasicMaterial({
    color:color(water),transparent:true,depthWrite:false,side:T.DoubleSide,opacity:water[3]
  })
  noise.colorSpace=distortion.colorSpace=T.NoColorSpace
  const settings={
    ripple:noise,distort:distortion,tint:color(water),contrast:color(params.deep),light:color(params.shallow),
    foam:color(params.foam),speed:new T.Vector2(...params.speed),strength:params.amount,
    cutoff:params.cutoff,opacity:water[3],elapsed:0
  }
  const uniforms=Object.fromEntries(Object.entries(settings).map(([k,value])=>[k,{value}]))
  const material=new T.ShaderMaterial({
    uniforms,transparent:true,depthWrite:false,side:T.DoubleSide,
    vertexShader:`
      varying vec2 coord;
      varying float elevation;
      void main() {
        vec4 world=modelMatrix*vec4(position,1.);
        coord=world.xz*.095;
        elevation=abs(normalize(cameraPosition-world.xyz).y);
        gl_Position=projectionMatrix*viewMatrix*world;
      }
    `,
    fragmentShader:`
      uniform vec3 tint,contrast,light,foam;
      uniform float opacity,elapsed,strength,cutoff;
      uniform vec2 speed;
      uniform sampler2D ripple,distort;
      varying vec2 coord;
      varying float elevation;
      void main() {
        vec2 drift=speed*elapsed;
        vec2 shift=texture2D(distort,coord-drift*.6).rg-.5;
        float surface=texture2D(ripple,coord+drift+shift*strength).r;
        float shine=smoothstep(cutoff-.02,cutoff+.02,surface);
        vec3 blue=mix(contrast,light,clamp(elevation,0.,1.));
        vec3 base=mix(tint,blue,.36)*(.85+surface*.45);
        gl_FragColor=vec4(mix(base,foam,shine*.5),opacity);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }
    `
  })
  material.forceSinglePass=true
  material.onBeforeRender=()=>{uniforms.elapsed.value=performance.now()*.001}
  material.addEventListener('dispose',()=>{noise.dispose();distortion.dispose()})
  return material
}
