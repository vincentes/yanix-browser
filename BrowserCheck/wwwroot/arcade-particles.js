import * as T from './vendor/three.module.min.js'

export function sample(keys,t,column=1){
  if(!keys.length)return 1
  let a=keys[0]
  if(t<=a[0])return a[column]
  for(let k=1;k<keys.length;k++){
    const b=keys[k]
    if(b[0]>=t)return a[column]+(b[column]-a[column])*(t-a[0])/Math.max(.00001,b[0]-a[0])
    a=b
  }
  return a[column]
}
function scalar(v,t,r){
  if(typeof v==='number')return v
  if(Array.isArray(v[0]))return sample(v,t)
  return v[0]+r*(v[1]-v[0])
}
export function color(c,t,channel){
  return channel===3?sample(c[1],t):sample(c[0],t,channel+1)
}
function maximum(v){
  if(typeof v==='number')return v
  if(Array.isArray(v[0]))return Math.max(0,...v.map(p=>p[1]))
  return Math.max(...v)
}

// A batch shares geometry and a material. The transforms, sizes and ages
// remain independent, including multiple copies of a projectile.
function batch(world,spec){
  const max=2048
  const geo=new T.InstancedBufferGeometry()
  const quad=new T.PlaneGeometry()
  geo.setIndex(quad.index)
  geo.setAttribute('position',quad.attributes.position)
  geo.setAttribute('uv',quad.attributes.uv)
  const buffer=new T.InstancedInterleavedBuffer(new Float32Array(max*16),16)
  buffer.setUsage(T.DynamicDrawUsage)
  for(const [i,name] of ['origin','tint','atlas','spin'].entries())
    geo.setAttribute(name,new T.InterleavedBufferAttribute(buffer,4,i*4))
  const tex=world.source.texture(spec.map,[1,1,0,0])
  const mat=new T.ShaderMaterial({
    uniforms:{image:{value:tex}},
    side:T.DoubleSide,transparent:true,depthWrite:false,
    blending:spec.add?T.AdditiveBlending:T.NormalBlending,
    vertexShader:`
      attribute vec4 origin;
      attribute vec4 tint;
      attribute vec4 atlas;
      attribute vec4 spin;
      varying vec2 coords;
      varying vec4 shade;
      void main(){
        vec2 local=position.xy*origin.w;
        local.y*=spin.z;
        vec2 delta=mat2(spin.x,spin.y,-spin.y,spin.x)*local;
        vec4 view;
        if(spin.w>.5){
          view=modelViewMatrix*vec4(origin.xyz+vec3(delta.x,0.,delta.y),1.);
        }else{
          view=modelViewMatrix*vec4(origin.xyz,1.);
          view.xy+=delta;
        }
        gl_Position=projectionMatrix*view;
        coords=atlas.xy+uv*atlas.zw;
        shade=tint;
      }
    `,
    fragmentShader:`
      uniform sampler2D image;
      varying vec2 coords;
      varying vec4 shade;
      void main(){
        gl_FragColor=texture2D(image,coords)*shade;
        #include <colorspace_fragment>
      }
    `
  })
  const node=new T.Mesh(geo,mat)
  node.frustumCulled=false
  node.renderOrder=spec.add?3:2
  world.root.add(node)
  let count=0
  return {
    put(x,y,z,size,r,g,b,a,u,v,w,h,angle,stretch,flat){
      if(count>=max||a<=.001||size<=.001)return
      const i=count++*16
      buffer.array.set([x,y,z,size,r,g,b,a,u,v,w,h,Math.cos(angle),Math.sin(angle),stretch,flat],i)
    },
    finish(){
      node.visible=count>0
      if(node.visible){buffer.needsUpdate=true;geo.instanceCount=count}
      count=0
    }
  }
}

function spray(out,spec,instance,trail){
  const {p,serial}=instance
  let state=serial*191+instance.id*37
  // Keep the same random sample as a particle ages across render frames.
  const random=()=>{
    state=Math.imul(state,1664525)+1013904223|0
    return (state>>>0)/4294967296
  }
  const age=instance.age*spec.speed-scalar(spec.delay,0,random())
  if(age<0)return
  const scale=Math.max(Math.abs(p[7]),Math.abs(p[8]),Math.abs(p[9]))
  if(scale<=.00001)return
  const duration=Math.max(.01,spec.duration)
  const lifetime=maximum(spec.life)
  const first=spec.loop?Math.max(0,Math.floor((age-lifetime)/duration)):0
  const last=spec.loop?Math.floor(age/duration):0
  const rotation=new T.Quaternion().fromArray(p,3)
  const velocity=new T.Vector3()
  let count=0
  function emit(at,id){
    if(at>age||age-at>lifetime||count>=spec.limit)return
    const elapsed=age-at,start=(at%duration)/duration
    state=Math.imul(serial*53+instance.id,104729)+Math.imul(id,7919)
    const life=scalar(spec.life,start,random())
    if(elapsed>=life)return
    count++
    const t=elapsed/life
    const size=scale*scalar(spec.size,start,random())*scalar(spec.grow??1,t,random())
    const theta=scalar(spec.spin,start,random())+elapsed*scalar(spec.rotate??0,t,random())
    const speed=scalar(spec.velocity,start,random())
    const phi=random()*Math.PI*2
    const z=spec.shape===4?1-random()*(1-Math.cos(spec.angle*Math.PI/180)):
      spec.shape===2||spec.shape===3?random():spec.shape===undefined?1:random()*2-1
    const radius=Math.sqrt(Math.max(0,1-z*z))
    velocity.set(radius*Math.cos(phi),radius*Math.sin(phi),z).applyQuaternion(rotation)
    const range=(spec.radius||0)*scale*Math.cbrt(random())+speed*elapsed
    let center=p
    if(!spec.local){
      for(let i=trail.length-1;i>=0;i--){
        if(trail[i][0]>at)continue
        center=trail[i][1]
        break
      }
    }
    const x=center[0]+velocity.x*range
    const y=center[1]+velocity.y*range-4.905*elapsed*elapsed*scalar(spec.gravity,t,random())
    const depth=center[2]+velocity.z*range
    let u=0,v=0,w=1,h=1
    if(spec.tiles){
      const [cx,cy,cycles]=spec.tiles
      const tile=Math.floor(t*cycles*cx*cy)%(cx*cy)
      w=1/cx;h=1/cy
      u=(tile%cx)*w;v=1-(Math.floor(tile/cx)+1)*h
    }
    const tint=i=>spec.tint[i]*(instance.color?.[i]??color(spec.base,start,i))*(spec.colors?color(spec.colors,t,i):1)
    const stretch=spec.mode===1?Math.max(.01,spec.stretch):1
    const angle=spec.mode===1?Math.atan2(-velocity.x,velocity.y):theta
    out.put(x,y,depth,size,tint(0),tint(1),tint(2),tint(3),u,v,w,h,angle,stretch,spec.mode===2?1:0)
  }
  for(let cycle=last;cycle>=first&&count<spec.limit;cycle--){
    const base=cycle*duration
    const rate=scalar(spec.rate,0,.5)
    if(rate>0){
      const top=Math.floor(Math.min(duration,age-base)*rate)
      const bottom=Math.max(1,Math.ceil((age-base-lifetime)*rate))
      for(let k=top;k>=bottom&&count<spec.limit;k--)emit(base+k/rate,cycle*65537+k)
    }
    for(const [i,[at,total]] of spec.bursts.entries()){
      state=serial*7919+i+cycle*331
      const n=Math.round(scalar(total,0,random()))
      for(let k=0;k<n&&count<spec.limit;k++)emit(base+at,cycle*65537-i*173-k)
    }
  }
  if(!spec.local){
    trail.push([age,p])
    while(trail.length>1&&trail[0][0]<age-lifetime)trail.shift()
  }
}

export function particleSystems(world){
  const pools=new Map(),paths=new Map()
  return state=>{
    const active=new Set()
    for(const item of state.particles||[]){
      const spec=world.data.particles?.[item.id]
      if(!spec)continue
      const key=spec.map*2+Number(spec.add)
      if(!pools.has(key))pools.set(key,batch(world,spec))
      active.add(item.serial)
      if(!paths.has(item.serial))paths.set(item.serial,[])
      spray(pools.get(key),spec,item,paths.get(item.serial))
    }
    for(const key of paths.keys())if(!active.has(key))paths.delete(key)
    for(const pool of pools.values())pool.finish()
  }
}
