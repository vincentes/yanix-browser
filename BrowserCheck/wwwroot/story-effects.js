import * as T from './vendor/three.module.min.js'
import {stove} from './story-stove.js'

// Particle age comes from the active scene clock. A seek, held skip, resize,
// or dropped browser frame does not move the emitter out of sync.
function particles(scene,source,emitter){
  const e=emitter
  let seed=1937
  for(const c of e.name)seed=(31*seed+c.charCodeAt(0))>>>0
  const random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
  const range=([lo,hi])=>lo+(hi-lo)*random()
  const life=Math.max(...e.lifetime),rate=(e.rate[0]+e.rate[1])*.5
  const count=Math.min(e.max,Math.ceil(life*rate))
  const spawn=new Float32Array(count*4),velocity=new Float32Array(count*4),motion=new Float32Array(count*3)
  const position=new T.Vector3(),center=new T.Vector3(...e.center)
  const axes=e.axes.map(row=>new T.Vector3(...row))
  for(let i=0;i<count;i++){
    position.copy(center)
    if(e.type===10||e.cone){
      const r=Math.sqrt(random())*e.radius,angle=random()*Math.PI*2
      position.addScaledVector(axes[0],r*Math.cos(angle)).addScaledVector(axes[1],r*Math.sin(angle))
    }else{
      for(let j=0;j<3;j++)position.addScaledVector(axes[j],e.box[j]*(random()-.5))
    }
    position.toArray(spawn,i*4)
    spawn[i*4+3]=(i+random())/rate
    for(let j=0;j<3;j++)velocity[i*4+j]=range(e.velocity[j])
    if(e.cone){
      // Unity's cone emits along local +Z. Keep the measured spread,
      // size and speed of the two cups and the kitchen kettle.
      const [angle,lo,hi]=e.cone
      const pitch=Math.sqrt(random())*angle*Math.PI/180,azimuth=random()*2*Math.PI
      const direction=axes[2].clone().multiplyScalar(Math.cos(pitch))
        .addScaledVector(axes[0],Math.sin(pitch)*Math.cos(azimuth))
        .addScaledVector(axes[1],Math.sin(pitch)*Math.sin(azimuth))
        .multiplyScalar(range([lo,hi]))
      for(let j=0;j<3;j++)velocity[i*4+j]+=direction.getComponent(j)
    }
    velocity[i*4+3]=range(e.lifetime)
    motion[i*3]=range(e.size)*e.scale
    motion[i*3+1]=range(e.start)
    motion[i*3+2]=range(e.spin)
  }
  const geometry=new T.InstancedBufferGeometry()
  geometry.setAttribute('position',new T.Float32BufferAttribute([-.5,-.5,0,.5,-.5,0,.5,.5,0,-.5,.5,0],3))
  geometry.setIndex([0,1,2,0,2,3])
  geometry.setAttribute('spawn',new T.InstancedBufferAttribute(spawn,4))
  geometry.setAttribute('velocity',new T.InstancedBufferAttribute(velocity,4))
  geometry.setAttribute('motion',new T.InstancedBufferAttribute(motion,3))
  geometry.instanceCount=count
  const map=source.texture(e.texture,[1,1,0,0])
  const material=new T.ShaderMaterial({
    transparent:true,depthWrite:false,
    uniforms:{
      stamp:{value:0},tail:{value:0},sprite:{value:map},tiles:{value:new T.Vector2(...(e.tiles??[1,1]))},
      tint:{value:new T.Vector4(...e.color)},gravity:{value:-4.905*e.gravity},
      gradient:{value:e.alpha.map(row=>new T.Vector2(...row))},
      drift:{value:e.drift?.map(row=>new T.Vector3(...row))}
    },
    defines:{ALPHA_KEYS:e.alpha.length,DRIFT_KEYS:e.drift?.length??0},
    vertexShader:`
      attribute vec4 spawn, velocity;
      attribute vec3 motion;
      uniform vec2 tiles, gradient[ALPHA_KEYS];
      uniform float stamp, tail, gravity;
      #if DRIFT_KEYS > 0
        uniform vec3 drift[DRIFT_KEYS];
      #endif
      varying vec2 coord;
      varying float opacity;
      void main(){
        float age=mod(stamp-spawn.w,velocity.w);
        float t=age/velocity.w;
        vec3 point=spawn.xyz+velocity.xyz*age;
        point.y+=gravity*age*age;
        #if DRIFT_KEYS > 0
          float x=t*float(DRIFT_KEYS-1);
          int i=min(int(x),DRIFT_KEYS-2);
          point+=velocity.w*mix(drift[i],drift[i+1],fract(x));
        #endif
        vec4 view=viewMatrix*vec4(point.xy,-point.z,1.);
        float angle=motion.y+motion.z*age;
        float c=cos(angle),s=sin(angle);
        view.xy+=mat2(c,s,-s,c)*position.xy*motion.x;
        gl_Position=projectionMatrix*view;
        opacity=gradient[0].y;
        for(int i=1;i<ALPHA_KEYS;i++){
          vec2 a=gradient[i-1],b=gradient[i];
          opacity=mix(opacity,b.y,clamp((t-a.x)/max(.0001,b.x-a.x),0.,1.));
        }
        opacity*=smoothstep(.09,.35,-view.z);
        if(stamp<spawn.w||age<tail)gl_Position=vec4(2.,2.,2.,1.);
        float frame=floor(t*tiles.x*tiles.y);
        vec2 cell=vec2(mod(frame,tiles.x),tiles.y-1.-floor(frame/tiles.x));
        coord=(cell+position.xy+.5)/tiles;
      }`,
    fragmentShader:`
      uniform sampler2D sprite;
      uniform vec4 tint;
      varying vec2 coord;
      varying float opacity;
      void main(){
        vec4 texel=texture2D(sprite,coord);
        gl_FragColor=texel*tint*vec4(1.,1.,1.,opacity);
        #include <colorspace_fragment>
      }`
  })
  const group=new T.Mesh(geometry,material)
  group.name=e.name
  group.renderOrder=3
  group.frustumCulled=false
  group.visible=false
  scene.add(group)
  return {
    set(s){
      let t,tail=0
      if(e.name==='blossoms')t=s.sets?.[15738]&&s.blossoms
      else if(e.name==='stars'||e.name==='bubbles'){
        if(s.sets?.[11375]&&s.meeting)[t,tail]=s.meeting
      }else if(e.name==='plaza')t=s.sequence?s.motion:null
      else if(e.name==='tree')t=s.confessionTime
      else if(e.name==='kettle')t=s.teaClock?.[0]||null
      else if(e.name==='leftTea'||e.name==='rightTea')t=s.teaClock?.[1]||null
      else t=s.motion
      group.visible=t!=null&&tail<life
      if(!group.visible)return
      material.uniforms.stamp.value=t+(e.warm?life:0)
      material.uniforms.tail.value=tail
    },
    dispose(){scene.remove(group);geometry.dispose();material.dispose();map?.dispose()}
  }
}

export function storyEffects(scene,world){
  const effects=(world.data.emitters??[]).map(entry=>particles(scene,world.source,entry))
  if(world.data.stove)effects.push(stove(world))
  return {
    set(s){for(const effect of effects)effect.set(s)},
    dispose(){for(const effect of effects)effect.dispose()}
  }
}
