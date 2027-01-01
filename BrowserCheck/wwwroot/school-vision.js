import * as T from './vendor/three.module.min.js'
import {effect} from './sound.js'
import {model} from './school-props.js'
import {release} from './packet.js'
import {visionMask} from './vision-mask.js'

// RedStringOfFate is two quads. The electric material narrows them into
// a moving filament by sampling the noise texture at three adjacent UVs.
function redString(tracks,level){
  const {line,electric}=tracks.data.vision
  const group=new T.Group()
  const image=tracks.texture(electric.noise,[1,1,0,0]).clone()
  image.colorSpace=T.NoColorSpace
  const tick={value:0}
  const v=electric.values
  const tint=tracks.data.materials[line[0].materials[0]][1]
  const shader=new T.ShaderMaterial({
    transparent:true,depthWrite:false,
    uniforms:{
      noiseTex:{value:image},tick,tint:{value:new T.Vector4(...tint)},
      wave:{value:new T.Vector4(v._Distance,v._Speed,v._Noise,v._Height)},
      glow:{value:new T.Vector4(v._Glow,v._GlowHeight,v._GlowFallOff,v._GlowPower)},
      frequency:{value:v._UvXScale}
    },
    vertexShader:`
      uniform float frequency;
      uniform vec4 wave;
      varying vec3 taps;
      varying float y;
      void main(){
        taps=(uv.x-.5+vec3(-wave.x,0.,wave.x))*frequency;
        y=uv.y-.5;
        gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);
      }`,
    fragmentShader:`
      uniform sampler2D noiseTex;
      uniform vec4 wave,glow,tint;
      uniform float tick;
      varying vec3 taps;
      varying float y;
      void main(){
        float t=wave.y*tick-abs(y)*wave.z;
        vec3 noise=vec3(texture2D(noiseTex,vec2(taps.x,t)).r,
                        texture2D(noiseTex,vec2(taps.y,t)).r,
                        texture2D(noiseTex,vec2(taps.z,t)).r);
        vec3 d=abs(y-(2.*noise-1.)*wave.w*(1.-taps*taps));
        float core=1.-pow(d.x+d.y+d.z,glow.z);
        float halo=glow.x*(1.-y*y)*(1.-abs(y*glow.y));
        gl_FragColor=tint*(glow.w*core*core+halo);
      }`
  })
  for(const part of line){
    const mesh=model(tracks,group,part,{unlit:true})
    for(const m of mesh.material)m.dispose()
    mesh.material=shader
  }
  group.visible=false
  level.add(group)
  return {group,tick,image}
}

// YandereScript.UpdateYandereEffects. Interpolation runs on the real frame
// clock, even when the school clock and animations are slowed or sped up.
export function schoolVision({actor,crowd,bag,attackTarget,call,level,camera,canvas,host,schoolView,settings,classic,signal,tracks}){
  const art=tracks.data.vision
  const mask=visionMask(level,camera,settings)
  const owned=[]
  let state=null,fade=0,alpha=0,focus=0,speed=1,poll=0,hint=''
  function mount(def){
    let parent=actor.joint(def.joint)
    if(!parent&&def.joint==='RightHanditem_Null'){
      const pose=settings.hands[0]
      parent=new T.Group()
      parent.matrixAutoUpdate=false
      parent.matrix.set(...pose.offset)
      actor.joint(pose.joint).add(parent)
      owned.push(parent)
    }
    if(!parent)return
    const obj=model(tracks,parent,def.part,{unlit:true})
    obj.visible=false
    for(const part of def.children)model(tracks,obj,part,{unlit:true})
    owned.push(obj)
    return obj
  }
  const eyes=art.eyes.map(mount).filter(Boolean)
  for(const eye of eyes)for(const m of eye.material){
    m.transparent=true
    m.depthWrite=false
  }
  const phone=mount(classic?art.photo:art.phone)
  if(phone){
    const r=Math.PI/180
    phone.position.fromArray(classic?[.025,.0033333,.025]:[.0175,.005,.025])
    phone.rotation.set(...(classic?[-80,-85,-70]:[0,-160,170]).map(a=>a*r),'YXZ')
  }
  const {group:string,tick,image}=redString(tracks,level)
  owned.push(string)
  const end=new T.Vector3(),point=new T.Vector3()
  const ring=schoolView?.visionTag
  let tag
  if(ring){
    tag=document.createElement('canvas')
    tag.width=ring.w
    tag.height=ring.h
    tag.style.cssText='position:absolute;pointer-events:none;transform:translate(-50%,-50%);z-index:2'
    tag.hidden=true
    schoolView.drawSprite(tag.getContext('2d'),{...ring,c:[1,0,0,1]})
    host.append(tag)
  }

  function person(id){
    const p=crowd.people.find(p=>p.info.id===id)
    if(!p||p.finished&&!p.fallen)return
    if(!p.rig){
      const rig=crowd.show(p,false,2000)
      rig.root.visible=false
      rig.play(p.idle,0)
      rig.update(.001)
    }
    if(!p.rig.root.visible&&!p.fallen){
      p.rig.root.position.set(p.x,p.y,p.z)
      p.rig.root.rotation.y=p.angle
    }
    return p
  }
  function pinky(p){
    if(!p)return
    const i=p.proto.bones.findIndex(b=>b[1].endsWith('/LeftHandPinky2'))
    return p.rig.bones[i]??p.rig.bones[p.proto.bones.findIndex(b=>b[1].endsWith('/LeftHand'))]
  }
  function before(){
    if(!state)return
    // The red string joins two fingers after animation, not their root
    // positions. The school and the web camera have opposite Z directions.
    const a=state.rival&&pinky(person(state.rival))
    const b=a&&pinky(person(1))
    string.visible=!!b
    if(b){
      a.getWorldPosition(string.position)
      b.getWorldPosition(end)
      string.lookAt(end)
      string.scale.z=string.position.distanceTo(end)
    }
    if(tag){
      const head=state.tag&&person(state.tag)?.head
      if(head)head.getWorldPosition(point).project(camera)
      tag.hidden=!head||Math.abs(point.z)>1||Math.abs(point.x)>1||Math.abs(point.y)>1
      if(!tag.hidden){
        tag.style.opacity=fade
        tag.style.left=(point.x+1)*50+'%'
        tag.style.top=(1-point.y)*50+'%'
        tag.style.width=ring.w*canvas.clientHeight/1000+'px'
      }
    }
  }
  function snapshot(on,gaze){
    const was=!!state
    state=call('SchoolVision',on,gaze)
    poll=.1
    if(was!==!!state){
      effect('vision',{active:!!state})
      if(!state){
        string.visible=false
        if(tag)tag.hidden=true
      }
    }
    if(state)for(const id of Object.keys(state.colors))person(+id)
    canvas.dataset.vision=!state?'':state.gaze?'fast':'slow'
  }
  function key(code){
    if(!state)return false
    if(code==='KeyE'){
      if(alpha===1)snapshot(true,!state.gaze)
      return true
    }
    if(alpha!==1)return false
    const item=code==='KeyF'&&state.stashItem
    const weapon=code==='KeyR'&&state.stashWeapon
    if(!item&&!weapon||item&&attackTarget?.())return false
    bag.stow(item?2:3)
    snapshot(true,false)
    return true
  }
  function update(dt,requested,stance){
    tick.value+=dt*speed
    poll-=dt
    if(!requested){
      if(state)snapshot(false,false)
      poll=0
    }else if(poll<=0||stance&&state?.gaze)snapshot(true,!stance&&!!state?.gaze)
    if(!state&&!fade&&speed===1&&!alpha&&!focus)return 1
    function approach(from,to){
      const v=from+(to-from)*Math.min(1,dt*10)
      return Math.abs(to-v)<.001?to:v
    }
    speed=approach(speed,!state?1:state.gaze?2:.5)
    fade=approach(fade,state?1:0)
    focus=approach(focus,state?.gaze?1:0)
    alpha=state?T.MathUtils.clamp(alpha+(stance?-10:10)*dt,0,1):approach(alpha,0)
    actor.visionPose(focus)
    if(phone)phone.visible=!!state?.gaze
    for(const eye of eyes){
      eye.visible=fade>0
      for(const m of eye.material)m.opacity=fade
    }
    if(state)hint=!state.free?'Speed Up Time (Empty Hands First)':state.gaze?'Slow Down Time':'Speed Up Time'
    schoolView?.vision(alpha,hint,state)
    return speed
  }
  const pass={before,get fade(){return fade},render(renderer,width,height){
    if(state)return mask.draw(renderer,width,height,actor,crowd.people,state)
  }}
  camera.userData.vision=pass
  signal.addEventListener('abort',()=>{
    if(state)effect('vision',{active:false})
    if(camera.userData.vision===pass)delete camera.userData.vision
    image.dispose()
    mask.dispose()
    tag?.remove()
    for(const node of owned.reverse()){
      node.removeFromParent()
      release(node)
    }
  },{once:true})
  // Simple touch hides the four face buttons. Offer the same E toggle
  // while standing with free hands, once the vision controls are active.
  function timePrompt(){
    if(state?.free&&alpha===1)return {label:state.gaze?'Slow down':'Speed up',action:()=>key('KeyE')}
  }
  return {key,update,timePrompt,get active(){return !!state}}
}
