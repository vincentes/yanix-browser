import * as T from './vendor/three.module.min.js'

// Rebind the two custom shaders on the original upward facing water surface
// and the surrounding heat volume. The boiling atlases and noise maps are
// referenced by the installed material, including their own playback rates.
export function stove(world){
  const {water,heat,maps,color,waterSettings,strength,speed}=world.data.stove
  const surface=world.root.children.find(mesh=>mesh.userData.era===water)
  const volume=world.root.children.find(mesh=>mesh.userData.era===heat)
  const stamp={value:0},materials=[]
  const textures=Object.fromEntries(Object.entries(maps).map(([k,id])=>[k,{value:world.source.texture(id,[1,1,0,0])}]))
  let frame
  if(surface){
    const uniforms={stamp,...textures,tint:{value:new T.Vector4(...color)}}
    for(const [k,v] of Object.entries(waterSettings))uniforms[k]={value:v}
    const mat=new T.ShaderMaterial({
      uniforms,side:T.DoubleSide,transparent:true,depthWrite:false,
      vertexShader:`
        varying vec2 coord;
        uniform sampler2D _DispTex;
        uniform float stamp, _DispScale, _DispSpeed, _DispAmount;
        void main(){
          coord=uv;
          float wave=texture2D(_DispTex,coord*_DispScale+stamp*_DispSpeed*.08).r;
          vec4 pos=modelMatrix*vec4(position,1.);
          pos.y+=(wave-.5)*_DispAmount;
          gl_Position=projectionMatrix*viewMatrix*pos;
        }`,
      fragmentShader:`
        varying vec2 coord;
        uniform sampler2D _BubblesAtlas, _FramesAtlas, _DispTex, _FoamNoiseTex;
        uniform float _BubblesFrameCountX,_BubblesFrameCountY,_BubblesFrameRate,_BubblesAlpha;
        uniform float _FrameCountX,_FrameCountY,_FrameRate,_Brightness,_BoilingScale,_BoilingSpeed;
        uniform float _DistortScale,_DistortSpeed,_DistortStrength;
        uniform float _FoamNoiseScale,_FoamNoiseSpeed,_FoamAlpha,_FoamWidth,stamp;
        uniform vec4 tint;
        vec4 cell(sampler2D atlas,vec2 tiles,float fps,vec2 uv){
          float i=mod(floor(stamp*fps),tiles.x*tiles.y);
          vec2 off=vec2(mod(i,tiles.x),tiles.y-1.-floor(i/tiles.x));
          return texture2D(atlas,(off+fract(uv))/tiles);
        }
        void main(){
          float noise=texture2D(_DispTex,coord*_DistortScale+stamp*_DistortSpeed*.15).r;
          vec2 uv=coord+(noise-.5)*_DistortStrength;
          float mask=texture2D(_FoamNoiseTex,uv*_FoamNoiseScale-stamp*_FoamNoiseSpeed*.04).r;
          float foam=smoothstep(1.-_FoamWidth,1.,length(coord-.5)*2.+mask*.06)*_FoamAlpha;
          vec4 bubbles=cell(_BubblesAtlas,vec2(_BubblesFrameCountX,_BubblesFrameCountY),_BubblesFrameRate,uv);
          vec4 surface=cell(_FramesAtlas,vec2(_FrameCountX,_FrameCountY),_FrameRate*_BoilingSpeed,uv*_BoilingScale*.1);
          vec3 rgb=tint.rgb*(.4+.18*noise)+_Brightness*(surface.rgb*surface.a+bubbles.rgb*bubbles.a*_BubblesAlpha);
          gl_FragColor=vec4(mix(rgb,vec3(1.),foam),clamp(.52+bubbles.a*_BubblesAlpha+surface.a*.2+foam,0.,1.));
          #include <colorspace_fragment>
        }`
    })
    surface.material=mat
    surface.renderOrder=1
    materials.push(mat)
  }
  if(volume){
    const size=new T.Vector2()
    const mat=new T.ShaderMaterial({
      transparent:true,depthWrite:false,
      uniforms:{stamp,screen:{value:null},size:{value:size},noise:textures._NoiseTex,
                strength:{value:strength},speed:{value:speed}},
      vertexShader:`
        varying vec3 local;
        void main(){
          local=position;
          gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);
        }`,
      fragmentShader:`
        uniform sampler2D screen, noise;
        uniform float stamp,speed,strength;
        uniform vec2 size;
        varying vec3 local;
        void main(){
          vec2 p=gl_FragCoord.xy/size;
          float n=texture2D(noise,p*2.-vec2(0.,stamp*speed*.3)).r;
          vec2 delta=vec2(n-.5,.25-n*n)*strength;
          gl_FragColor=vec4(texture2D(screen,p+delta).rgb,smoothstep(-1.,-.7,local.y)*(1.-smoothstep(.1,1.,local.y)));
        }`
    })
    volume.material=mat
    volume.renderOrder=2
    volume.onBeforeRender=renderer=>{
      renderer.getDrawingBufferSize(size)
      if(!frame||frame.image.width!==size.x||frame.image.height!==size.y){
        frame?.dispose()
        frame=new T.FramebufferTexture(size.x,size.y)
        // Default browser framebuffers copy into RGBA8. Preserve the
        // screen's encoded color on both sides of this refraction pass.
        mat.uniforms.screen.value=frame
      }
      renderer.copyFramebufferToTexture(frame)
    }
    materials.push(mat)
  }
  return {
    set(s){stamp.value=s.motion??0},
    dispose(){
      frame?.dispose()
      for(const material of materials)material.dispose()
      for(const texture of Object.values(textures))texture.value?.dispose()
    }
  }
}
