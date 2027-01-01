import {clamp,distance,speedOfSound} from './audio-space.js'

// One graph per AudioContext. The output gain follows the limiter so mute
// and the volume slider apply to every dry source and every reflection.
export const defaults={dialogue:100,footsteps:85,effects:85,ambience:80,headphones:true}
const seconds=.033
function target(param,value,t,smoothing=seconds){
  if(smoothing===0)param.setValueAtTime(value,t)
  else param.setTargetAtTime(value,t,smoothing)
}
export function falloff(d,near,far){
  if(d>=far)return 0
  const r=Math.max(.35,near)
  if(d<=r)return 1
  const t=clamp((d-r)/Math.max(.01,far-r))
  // Free-field loss with a smooth end to the controller's hearing radius.
  return r/d*(1-t*t*t*(t*(t*6-15)+10))
}
export function relative(ear,source,yaw,pitch=0){
  const x=source.x-ear.x,y=source.y-ear.y,z=source.z-ear.z
  const right=x*Math.cos(yaw)-z*Math.sin(yaw)
  const ahead=x*Math.sin(yaw)+z*Math.cos(yaw)
  return [right,y*Math.cos(pitch)-ahead*Math.sin(pitch),-ahead*Math.cos(pitch)-y*Math.sin(pitch)]
}

function impulse(ctx,rt){
  // Diffuse tail, starting after the first wall reflections. The envelope
  // drops 60 dB over RT60. Higher frequencies decay faster in air.
  const n=Math.ceil((rt+.019)*ctx.sampleRate)
  const data=ctx.createBuffer(2,n,ctx.sampleRate)
  let seed=773
  for(let side=0;side<2;side++){
    const values=data.getChannelData(side)
    let low=0,dc=0,power=0
    for(let i=0;i<n;i++){
      const t=i/ctx.sampleRate-.019
      if(t<0)continue
      seed=(Math.imul(seed,1664525)+1013904223)>>>0
      const noise=seed/2147483648-1
      const env=Math.min(t*110,1)*Math.exp(-6.90776*t/rt)
      low+=.15*(noise-low)
      dc+=.012*(low-dc)
      const v=env*((low-dc)+.44*(noise-low)*Math.exp(-7*t/rt))
      values[i]=v
      power+=v*v
    }
    const scale=1/Math.sqrt(power||1)
    for(let i=0;i<n;i++)values[i]*=scale
  }
  return data
}

function roomBus(ctx,output){
  const send=ctx.createGain(),late=ctx.createGain(),returns=ctx.createGain()
  returns.connect(output)
  send.connect(late)
  const taps=Array.from({length:4},()=>{
    const delay=ctx.createDelay(.2),strength=ctx.createGain(),pan=ctx.createStereoPanner()
    const filter=ctx.createBiquadFilter()
    filter.frequency.value=5900
    filter.Q.value=-3
    strength.gain.value=0
    send.connect(delay).connect(filter).connect(strength).connect(pan).connect(returns)
    return {delay,strength,pan}
  })
  const ir=new Map()
  let active=null,first=true
  function reverb(rt){
    const id=rt<.42?.28:rt<.69?.55:rt<1.02?.87:rt<1.43?1.26:1.78
    if(active?.id===id)return
    const now=ctx.currentTime
    if(active){
      const old=active
      target(old.gain.gain,0,now,.12)
      setTimeout(()=>{
        late.disconnect(old.node)
        old.node.disconnect()
        old.gain.disconnect()
      },960)
    }
    const node=ctx.createConvolver(),gain=ctx.createGain()
    if(!ir.has(id))ir.set(id,impulse(ctx,id))
    node.normalize=false
    node.buffer=ir.get(id)
    gain.gain.value=first?1:0
    target(gain.gain,1,now,.14)
    late.connect(node).connect(gain).connect(returns)
    active={node,gain,id}
  }
  return {
    send,late,
    set(room,yaw){
      const t=ctx.currentTime
      reverb(room.decay)
      target(late.gain,room.wet,t,first?0:.15)
      const c=Math.cos(yaw),s=Math.sin(yaw)
      room.walls.forEach((wall,k)=>{
        const {delay,strength,pan}=taps[k]
        const reflection=wall.reflect/(1+wall.length*.45)
        target(strength.gain,.29*reflection,t,first?0:.085)
        target(delay.delayTime,clamp(2*wall.length/speedOfSound,.003,.15),t,first?0:.3)
        target(pan.pan,.81*(c*wall.dx-s*wall.dz),t,first?0:.06)
      })
      target(returns.gain,1,t,.09)
      first=false
    },
    leave(){target(returns.gain,0,ctx.currentTime,.029);first=true}
  }
}

// The most audible voices get discrete first-order returns. Each path
// starts at the speaker, reflects at an actual surface, then arrives from
// the direction of that spot. The diffuse field stays shared by the room.
function firstReturns(ctx,input,out){
  const taps=new Map()
  let rays=[],traced=-1,previous
  function add(index){
    const delay=ctx.createDelay(.12),gain=ctx.createGain()
    const pan=ctx.createStereoPanner(),filter=ctx.createBiquadFilter()
    gain.gain.value=0
    filter.Q.value=-3
    input.connect(delay).connect(filter).connect(gain).connect(pan).connect(out)
    const tap={delay,gain,pan,filter}
    taps.set(index,tap)
    return tap
  }
  function update(space,room,ear,source,route,yaw,volume,force){
    const t=ctx.currentTime
    const clear=volume>.0001&&route.loss<5&&route.distance<16
    if(!clear)rays=[]
    else if(force||room!==previous||t-traced>.055||!rays.length){
      rays=space.reflections(room,ear,source)
      previous=room
      traced=t
    }
    for(const tap of taps.values())tap.live=false
    const c=Math.cos(yaw),s=Math.sin(yaw)
    for(const {index,hit,length,reflect,cut} of rays){
      const dt=(length-route.distance)/speedOfSound
      if(dt<.00035||dt>=.115)continue
      const tap=taps.get(index)??add(index)
      const x=hit.x-ear.x,z=hit.z-ear.z
      const side=(c*x-s*z)/Math.max(.25,Math.hypot(x,z))
      const smooth=tap.on?.035:0
      const level=volume*reflect*.32*(.7+route.distance)/(.7+length)
      target(tap.pan.pan,clamp(side,-1,1)*.93,t,smooth)
      target(tap.filter.frequency,cut/(1+length*.041),t,smooth)
      target(tap.delay.delayTime,dt,t,tap.on?.16:0)
      target(tap.gain.gain,level,t,smooth)
      tap.on=tap.live=true
    }
    for(const tap of taps.values())if(tap.on&&!tap.live){
      target(tap.gain.gain,0,t,.019)
      tap.on=false
    }
  }
  function dispose(){
    for(const {gain,delay,pan,filter} of taps.values()){
      gain.disconnect()
      delay.disconnect()
      pan.disconnect()
      filter.disconnect()
    }
    taps.clear()
  }
  return {update,dispose,get count(){return rays.length}}
}

export function createMixer(ctx,master,initial={}){
  const limiter=ctx.createDynamicsCompressor()
  limiter.threshold.value=-5
  limiter.knee.value=6
  limiter.ratio.value=12
  limiter.attack.value=.0025
  limiter.release.value=.21
  limiter.connect(master)
  const rooms=roomBus(ctx,limiter)
  const controls={...defaults,...initial}
  const paths=new Set(),voices=new Set()
  let imageSources=0
  const dialogue=ctx.createGain(),effects=ctx.createGain(),ambience=ctx.createGain()
  const duck=ctx.createGain(),effectsDuck=ctx.createGain(),footDuck=ctx.createGain()
  const speechMeter=ctx.createAnalyser(),wave=new Float32Array(1024)
  speechMeter.fftSize=wave.length
  let speechPeak=-1,lowered=false,deviceVoice
  dialogue.connect(speechMeter).connect(limiter)
  footDuck.connect(limiter)
  effects.connect(effectsDuck).connect(limiter)
  ambience.connect(duck).connect(limiter)
  let active,ear,yaw=0,pitch=0,room,roomAt,readAt=-1,nextRoom=-1,currentHrtf=0
  const values=kind=>controls[kind]/100
  function level(group){
    return group==='footsteps'?values(group):1
  }
  function adjust(settings={}){
    Object.assign(controls,settings)
    const t=ctx.currentTime
    target(dialogue.gain,values('dialogue'),t,.018)
    target(effects.gain,values('effects'),t,.018)
    target(ambience.gain,values('ambience'),t,.018)
    for(const path of paths)path.refresh(true)
    balance()
  }
  function balance(){
    // Duck only during a line, letting the space breathe between sentences
    // in a long recording. Use a short hold to avoid pumping on syllables.
    const now=ctx.currentTime
    // The browser exposes start and end events for a device voice, but
    // its signal bypasses this analyser. Duck for the active turn.
    if(deviceVoice)speechPeak=now
    else if(voices.size&&values('dialogue')>0){
      speechMeter.getFloatTimeDomainData(wave)
      let power=0
      for(let i=0;i<wave.length;i+=4)power+=wave[i]*wave[i]
      if(power>.000009*wave.length*.25)speechPeak=now
    }
    const live=values('dialogue')>0&&voices.size>0&&now-speechPeak<.39
    if(live===lowered)return
    lowered=live
    target(duck.gain,live?.45:1,now,live?.04:.46)
    target(effectsDuck.gain,live?.79:1,now,live?.032:.32)
    target(footDuck.gain,live?.45:1,now,live?.025:.33)
  }
  function speaking(id,on,device=false){
    if(voices.has(id)===on)return
    if(on&&device)deviceVoice=id
    else if(deviceVoice===id)deviceVoice=null
    if(on){voices.add(id);speechPeak=ctx.currentTime}
    else voices.delete(id)
    balance()
  }

  function emitter(kind,point,options={}){
    const input=ctx.createGain(),filter=ctx.createBiquadFilter()
    const direct=ctx.createGain(),wet=ctx.createGain(),pan=ctx.createPanner()
    const near=options.near??1.8,far=options.far??18
    const spread=options.spread??.04
    const destination=kind==='dialogue'?dialogue:kind==='ambience'?ambience:kind==='footsteps'?footDuck:effects
    const important=kind==='dialogue'||options.priority
    let useHrtf=false,released=false,last=-1,traced=-1,moved=true,gain=1
    let route=null,arrival=0
    filter.type='lowpass'
    filter.Q.value=-3
    pan.distanceModel='inverse'
    pan.rolloffFactor=0
    pan.channelCount=1
    input.connect(filter).connect(direct).connect(pan).connect(destination)
    const early=kind==='dialogue'&&active?.space?.reflections&&imageSources<4?
      firstReturns(ctx,input,destination):null
    if(early)imageSources++
    filter.connect(wet).connect(early?rooms.late:rooms.send)
    const next={
      input,
      move(at){point=at;moved=true},
      scale(value){gain=value;moved=true},
      get audible(){return arrival>.0002},
      get travel(){return Math.min(.12,(route?.distance||0)/speedOfSound)},
      get trace(){return route},
      get reflections(){return early?.count??0},
      refresh(force=false){
        if(released||!ear||!active||!point)return
        const t=ctx.currentTime
        const d=distance(ear,point)
        if(!force&&!moved&&t-last<(important?.022:d<6?.045:.095))return
        const smooth=last<0?0:seconds
        // A nearby loop can refresh faster than the ray budget. Track
        // traces separately so a newly opened door always affects it.
        if(force||moved||t-traced>=.06||!route||important||d>=far){
          traced=t
          route=d>=far?{distance:d,point,volume:0,cut:20000,loss:0}:
            active.space.path(ear,point,!important&&d>9,options.portal)
        }
        last=t
        moved=false
        const range=falloff(route.distance,near,far)
        const [x,y,z]=relative(ear,route.point,yaw,pitch)
        const len=Math.max(.1,Math.hypot(x,y,z))
        const rear=Math.max(0,z/len)
        const hrtf=controls.headphones&&(useHrtf||currentHrtf<(important?14:8))&&
          (important||d<(useHrtf?9:7))
        if(useHrtf!==hrtf){
          useHrtf=hrtf
          currentHrtf+=hrtf?1:-1
          pan.panningModel=hrtf?'HRTF':'equalpower'
        }
        // Keep a source at the listener centred. Avoid the singularity
        // when stepping over a dropped object or passing through a doorway.
        target(pan.positionX,x,t,smooth)
        target(pan.positionY,y,t,smooth)
        target(pan.positionZ,len<.16?-.16:z-spread,t,smooth)
        const air=19500/(1+d*.019)
        const behind=useHrtf?1:1-.32*rear
        // A voice projects forward, especially its consonants. Preserve the
        // lower frequencies and the room return when someone turns away.
        let offAxis=0
        if(kind==='dialogue'&&Number.isFinite(point.facing)){
          const dx=ear.x-point.x,dz=ear.z-point.z
          const front=(dx*Math.sin(point.facing)+dz*Math.cos(point.facing))/Math.max(.3,Math.hypot(dx,dz))
          // Dot products can overshoot by one ulp at exact alignment.
          // A negative fraction raised to 1.6 would freeze Web Audio.
          offAxis=clamp(.5*(1-front))
        }
        const cone=19500-13500*offAxis**1.6
        const limit=clamp(Math.min(air*behind,route.cut,cone,options.lowpass??24000),170,ctx.sampleRate*.475)
        target(filter.frequency,limit,t,smooth)
        arrival=range*route.volume*(1-.22*offAxis)
        target(direct.gain,gain*level(kind)*arrival,t,smooth)
        const wetGain=(options.send??1)*Math.sqrt(range)*Math.pow(route.volume,.68)
        early?.update(active.space,room,ear,point,route,yaw,clamp(gain*wetGain,0,1.75),force)
        const mix=values(kind)
        target(wet.gain,clamp(mix*wetGain*gain,0,1.75),t,smooth)
      },
      dispose(){
        if(released)return
        released=true
        paths.delete(next)
        if(useHrtf)currentHrtf--
        if(early){early.dispose();imageSources--}
        for(const node of [input,filter,wet,direct,pan])node.disconnect()
      }
    }
    paths.add(next)
    next.refresh()
    return next
  }
  function update(world,head,angle,tilt,feet){
    const t=ctx.currentTime
    if(!world||!head)return
    active=world
    ear=head
    yaw=angle
    pitch=tilt
    if(!roomAt||t>=nextRoom||distance(head,roomAt)>1.15||Math.abs(angle-roomAt.angle)>.3){
      room=world.space.room(ear,world.surface(feet),feet.y)
      rooms.set(room,angle)
      roomAt={...head,angle}
      nextRoom=t+.19
    }
    if(t-readAt<.014)return
    readAt=t
    if(voices.size)balance()
    for(const path of paths)path.refresh()
  }
  function leave(){
    for(const path of paths)path.dispose()
    rooms.leave()
    active=ear=roomAt=room=null
  }
  adjust()
  return {emitter,adjust,update,leave,speaking,dialogue,effects,ambience,controls,
    get ready(){return !!ear},get room(){return room},get ear(){return ear},
    get stats(){return {nodes:paths.size,hrtf:currentHrtf,images:imageSources,speaking:voices.size,ducking:lowered}}}
}
