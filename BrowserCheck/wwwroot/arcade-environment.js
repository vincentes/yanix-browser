import * as T from './vendor/three.module.min.js'

// FX/Water in the installed scene uses two animated samples of the normal
// texture. The view angle into the perturbed surface selects its palette.
function water(source,palette,settings){
  const normals=source.texture(settings.normal,[1,1,0,0]).clone()
  normals.colorSpace=T.NoColorSpace
  normals.needsUpdate=true
  return new T.ShaderMaterial({
    side:T.DoubleSide,
    uniforms:{
      palette:{value:palette},normals:{value:normals},
      speed:{value:new T.Vector4().fromArray(settings.speed)},
      scale:{value:settings.scale},clock:{value:0}
    },
    vertexShader:`
      varying vec3 pos;
      void main(){
        pos=(modelMatrix*vec4(position,1.)).xyz;
        gl_Position=projectionMatrix*viewMatrix*vec4(pos,1.);
      }
    `,
    fragmentShader:`
      uniform sampler2D palette, normals;
      uniform vec4 speed;
      uniform float scale, clock;
      varying vec3 pos;
      void main(){
        vec4 uv=scale*(pos.xzxz*vec4(1.,1.,.4,.45)+speed*clock*.05);
        vec2 slope=texture2D(normals,uv.xy).ag+texture2D(normals,uv.zw).ag-1.;
        vec3 n=normalize(vec3(slope.x,1.,slope.y));
        vec3 eye=normalize(cameraPosition-pos);
        float angle=clamp(dot(eye,n),.02,.98);
        gl_FragColor=vec4(texture2D(palette,vec2(angle,.5)).rgb,1.);
        #include <colorspace_fragment>
      }
    `
  })
}

export function skyMaterials(world){
  const {source,data,root}=world
  const types=new Map(),replacements=new Map()
  for(const [id,kind] of Object.entries(data.skyMaterials||{})){
    const [index,,uv]=data.materials[id]
    const tex=source.texture(index,uv)
    if(tex)types.set(tex,kind)
  }
  let sea,clouds
  for(const mesh of root.children){
    const m=mesh.material
    if(!m)continue
    if(replacements.has(m)){mesh.material=replacements.get(m);continue}
    const kind=types.get(m.map)
    if(!kind)continue
    if(kind==='water'){
      sea=mesh.material=water(source,m.map,data.water)
    }else if(kind==='clouds'||kind==='dome'){
      const surface=mesh.material=new T.MeshBasicMaterial({side:T.DoubleSide,map:m.map})
      if(kind==='clouds'){
        surface.transparent=true
        surface.depthWrite=false
        surface.blending=T.AdditiveBlending
        surface.opacity=.5
        mesh.renderOrder=-1
        clouds=surface.map
      }
    }else if(kind==='opaque'){
      m.alphaTest=0
    }else if(kind==='transparent'){
      m.alphaTest=.005
      m.transparent=true
      m.depthWrite=false
    }
    if(mesh.material!==m){replacements.set(m,mesh.material);m.dispose()}
  }
  return state=>{
    if(clouds)clouds.offset.set(state.clouds%1,state.clouds%1)
    if(sea)sea.uniforms.clock.value=state.clock
  }
}
