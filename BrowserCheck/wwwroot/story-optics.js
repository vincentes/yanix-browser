import * as T from './vendor/three.module.min.js'

// Render the scene into a depth texture before drawing any NGUI canvases.
// The profile and its animated parameters come from the level camera.
const vertexShader=`
  varying vec2 vUV;
  void main(){vUV=uv;gl_Position=vec4(position.xy,0.,1.);}
`
const fragmentShader=`
  varying vec2 vUV;
  uniform sampler2D frame,depths;
  uniform vec2 pixel,clip,center,ao;
  uniform vec3 grade,edge,grain;
  uniform vec4 lens,bloom,vignette,haze;
  uniform mat3 mixer;
  uniform float seed;

  float distanceAt(vec2 uv){
    float d=texture2D(depths,uv).r;
    return clip.x*clip.y/(clip.y-d*(clip.y-clip.x));
  }
  vec3 glow(vec3 rgb){
    float light=max(rgb.x,max(rgb.y,rgb.z));
    float knee=max(.001,bloom.y*bloom.z);
    float soft=clamp(light-bloom.y+knee,0.,2.*knee);
    return rgb*max(soft*soft/(4.*knee),light-bloom.y)/max(.001,light);
  }
  void main(){
    vec2 uv=vUV;
    float z=distanceAt(uv);
    float radius=clamp(abs(1.-lens.x/z)*lens.y-.55,0.,lens.z);
    vec3 base=texture2D(frame,uv).rgb;
    vec3 sum=base*2.;
    float norm=2.;
    vec3 halo=vec3(0.);
    float shade=0.;
    vec2 point=vec2(.92388,.38268);
    mat2 turn=mat2(-.73737,.67549,-.67549,-.73737);
    for(int i=0;i<8;i++){
      vec2 stepUV=point*pixel*sqrt((float(i)+.5)*.125);
      float depth=distanceAt(uv+stepUV*max(radius,lens.w*2.));
      // Keep a focused foreground edge from bleeding into the background.
      float k=mix(.12,1.,smoothstep(-.25,0.,depth-z));
      vec3 sampleColor=texture2D(frame,uv+stepUV*radius).rgb;
      sum+=sampleColor*k;
      norm+=k;
      float diff=z-depth;
      shade+=smoothstep(.015,.08,diff)*(1.-smoothstep(.08,max(.1,ao.y),diff));
      if(i<4)halo+=glow(texture2D(frame,uv+stepUV*(bloom.w*3.*lens.w)).rgb);
      point=turn*point;
    }
    vec3 color=sum/norm*(1.-min(.24,shade*ao.x*.035));
    color+=halo*(.25*bloom.x);
    if(haze.w>0.&&z<clip.y*.98)color=mix(color,haze.rgb,1.-exp(-z*haze.w));
    color*=exp2(grade.z);
    float lum=dot(color,vec3(.2126,.7152,.0722));
    color=mixer*max(vec3(0.),mix(vec3(lum),color,grade.x));
    color=max(vec3(0.),(color-.18)*grade.y+.18);
    vec2 d=abs(uv-center);
    d.x*=mix(1.,pixel.y/pixel.x,vignette.w);
    d=pow(d*vignette.x*1.85,vec2(1.+(1.-vignette.z)*4.));
    float falloff=pow(clamp(1.-dot(d,d),0.,1.),max(.01,vignette.y*5.));
    color*=mix(edge,vec3(1.),falloff);
    if(grain.x>0.){
      vec2 texel=floor(gl_FragCoord.xy/max(1.,grain.y*lens.w));
      float noise=fract(52.982*fract(dot(texel,vec2(.06711,.00584))+seed));
      color+=(noise-.5)*grain.x*.085*mix(1.,max(0.,lum),grain.z);
    }
    gl_FragColor=vec4(max(vec3(0.),color),1.);
    #include <colorspace_fragment>
  }
`
export function storyOptics(scene,camera,picture){
  const target=new T.WebGLRenderTarget(1,1,{
    type:T.UnsignedByteType,
    depthTexture:new T.DepthTexture(1,1,T.UnsignedIntType),
    samples:2
  })
  const size=new T.Vector2()
  const uniforms={
    frame:{value:target.texture},depths:{value:target.depthTexture},
    seed:{value:0},mixer:{value:new T.Matrix3()}
  }
  for(const name of ['pixel','clip','center','ao'])uniforms[name]={value:new T.Vector2()}
  for(const name of ['grade','edge','grain'])uniforms[name]={value:new T.Vector3()}
  for(const name of ['lens','bloom','vignette','haze'])uniforms[name]={value:new T.Vector4()}
  const material=new T.ShaderMaterial({vertexShader,fragmentShader,uniforms,depthTest:false,depthWrite:false})
  const surface=new T.Mesh(new T.PlaneGeometry(2,2),material)
  const screen=new T.OrthographicCamera(-1,1,1,-1,0,1)
  const output=new T.Scene()
  output.add(surface)
  let unavailable=false
  return {
    render(renderer,s){
      const o=s.optics
      if(!o||unavailable)return
      renderer.getDrawingBufferSize(size)
      const {x:w,y:h}=size
      const resized=w!==target.width||h!==target.height
      if(resized)target.setSize(w,h)
      const u=uniforms
      u.pixel.value.set(1/w,1/h)
      u.clip.value.set(camera.near,camera.far)
      u.seed.value=(performance.now()*.00007)%1
      // Thin-lens circle of confusion for a 24 mm film gate, in pixels.
      const [focus,fStop,mm,kernel]=o.lens??[1,0,50,0]
      const distance=camera.userData.storyFocus??focus
      const f=mm?mm*.001:.012/Math.tan(camera.fov*Math.PI/360)
      const coc=fStop>0?f*f*h/(.048*fStop*Math.max(.005,distance-f)):0
      u.lens.value.set(distance,coc,(4+2*kernel)*h/720,h/720)
      u.bloom.value.fromArray(o.bloom??[0,1,1,1])
      u.vignette.value.fromArray(o.vignette??[0,1,1,0])
      u.edge.value.fromArray(o.edge??[1,1,1])
      u.center.value.fromArray(o.center??[.5,.5])
      u.grain.value.fromArray(o.grain??[0,0,0])
      u.ao.value.fromArray(o.ao??[0,.1])
      u.grade.value.fromArray(o.basic??[1,1,0])
      if(s.cast?.Reflection)u.grade.value.x=0
      if(o.mixer)u.mixer.value.set(...o.mixer)
      else u.mixer.value.identity()
      if(s.fog&&picture?.haze)u.haze.value.fromArray(picture.haze)
      else u.haze.value.w=0
      renderer.setRenderTarget(target)
      if(resized){
        const gl=renderer.getContext()
        if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE){
          renderer.setRenderTarget(null)
          unavailable=true
          return
        }
      }
      renderer.render(scene,camera)
      const triangles=renderer.info.render.triangles
      renderer.setRenderTarget(null)
      renderer.render(output,screen)
      return triangles
    },
    dispose(){
      material.dispose()
      surface.geometry.dispose()
      target.dispose()
    }
  }
}
