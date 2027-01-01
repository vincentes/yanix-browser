import * as T from './vendor/three.module.min.js'

const {clamp,smoothstep}=T.MathUtils
const span=88,tiles=176,layers=3,scale=tiles/span

// Rasterize the walkable slabs and inward/outward window walls from the
// current era. One 363 KiB atlas covers the three floors. R stores roof
// cover, G daylight reach and BA the direction to the nearest window.
// Coordinates here are game coordinates, before the Z mirror.
export function roomField(boxes=[]){
  const data=new Uint8Array(tiles*tiles*layers*4)
  for(let i=2;i<data.length;i+=4)data[i]=data[i+1]=128
  function fill(level,x,z,w,d,write){
    const u=tiles/2+x*scale,v=tiles/2+z*scale
    const x0=Math.max(0,Math.floor(u-w*scale)),x1=Math.min(tiles,Math.ceil(u+w*scale))
    const z0=Math.max(0,Math.floor(v-d*scale)),z1=Math.min(tiles,Math.ceil(v+d*scale))
    for(let j=z0;j<z1;j++)for(let i=x0;i<x1;i++){
      write(4*(i+tiles*(j+tiles*level)),(i+.5-u)/scale,(j+.5-v)/scale)
    }
  }
  const windows=[]
  for(const [name,m] of boxes){
    if(name!=='FloorCollider'&&name!=='WindowWallCollider')continue
    const x=m[3],z=m[11],w=(Math.abs(m[0])+Math.abs(m[2]))*.5,d=(Math.abs(m[8])+Math.abs(m[10]))*.5
    const floor=Math.floor((m[7]+1)/4)
    if(floor<0||floor>=layers)continue
    if(name==='WindowWallCollider'){
      windows.push([floor,x,z,w<d?Math.sign(x):0,w<d?0:Math.sign(z),Math.max(w,d),8])
      continue
    }
    if(Math.min(w,d)<1)continue
    fill(floor,x,z,w+.5,d+.5,(k,u,v)=>{
      const edge=Math.min(w-Math.abs(u),d-Math.abs(v))
      data[k]=Math.max(data[k],Math.round(255*smoothstep(edge,-.45,.45)))
    })
    // The upper walkways face the open courtyard. Glazing ends at the
    // stair towers. The ground floor has solid walls with display cases.
    if(floor>0&&Math.max(w,d)>15&&Math.min(w,d)<2.5){
      const nx=w<d?-Math.sign(x):0,nz=w<d?0:-Math.sign(z)
      windows.push([floor,nx?x+nx*w:0,nz?z+nz*d:0,nx,nz,18,2*Math.min(w,d)])
    }
  }
  for(const [floor,x,z,nx,nz,half,depth] of windows){
    fill(floor,x-nx*depth/2,z-nz*depth/2,nx?depth/2:half,nz?depth/2:half,(k,u,v)=>{
      if(!data[k])return
      const dist=depth/2-nx*u-nz*v
      const edge=half-Math.abs(nz*u-nx*v)
      const extent=smoothstep(edge,0,.55)
      const reach=clamp(1-dist/8,0,1)
      if(!extent||reach*255<=data[k+1])return
      data[k+1]=Math.round(reach*255)
      data[k+2]=Math.round(127.5*(extent*nx+1))
      data[k+3]=Math.round(127.5*(extent*nz+1))
    })
  }
  const texture=new T.DataTexture(data,tiles,tiles*layers)
  texture.magFilter=texture.minFilter=T.LinearFilter
  texture.needsUpdate=true
  function cover(x,y,z){
    const u=x*scale+tiles/2-.5,v=z*scale+tiles/2-.5,f=Math.floor((y+.3)/4)
    if(u<0||v<0||u>=tiles-1||v>=tiles-1||f<0||f>=layers)return 0
    const i=Math.floor(u),j=Math.floor(v),t=u-i,r=v-j
    const a=4*(i+tiles*(j+tiles*f)),b=a+tiles*4
    return ((data[a]*(1-t)+data[a+4]*t)*(1-r)+(data[b]*(1-t)+data[b+4]*t)*r)/255
  }
  return {texture,cover}
}

// A given day reopens with the same passing cloud fronts. Wind uses
// simulation time so pausing also freezes the gusts and airborne petals.
export function schoolWeather(boxes,prefs={}){
  const {texture,cover}=roomField(boxes)
  const wind=new T.Vector4(),sky=new T.Vector4(),sun=new T.Vector4()
  let date,seed=0,time=0
  function update(hour,day,dir,mood=1){
    if(day!==date){
      date=day
      seed=0
      for(const letter of String(day??''))seed=(seed*31+letter.charCodeAt(0))%997
    }
    const phase=seed*.052
    const front=.5+.5*Math.sin(phase+hour*1.14+.62*Math.sin(hour*.64+phase))
    const cloud=clamp(.05+.69*front*front+(1-mood)*.3,0,.92)
    const late=smoothstep(hour,15.5,18)
    const strength=(.6+.45*cloud)*(.71+.31*Math.sin(time*.89+phase)+.14*Math.sin(time*2.1))
    const angle=.37+.52*Math.sin(time*.17+phase)
    wind.set(Math.cos(angle)*strength,Math.sin(angle)*strength,time,cloud)
    sky.set(cloud,late,prefs.reducedEffects?0:1,mood)
    sun.set(dir.x,dir.y,-dir.z,1-.78*cloud)
  }
  const uniforms={roomField:{value:texture},campusSun:{value:sun},campusSky:{value:sky},campusWind:{value:wind}}
  return {cover,wind,sky,sun,uniforms,update,advance(dt){time+=dt},dispose(){texture.dispose()}}
}

export const fieldSampling=`
  uniform sampler2D roomField;
  vec4 roomAt(vec3 p){
    vec2 uv=p.xz/${span.toFixed(1)}+.5;
    float level=floor((p.y+.3)*.25);
    if(level<0.||level>=3.||max(abs(uv.x-.5),abs(uv.y-.5))>.49)return vec4(0.);
    return texture2D(roomField,vec2(uv.x,(uv.y+level)/3.));
  }
`
