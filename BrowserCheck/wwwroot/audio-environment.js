import {acousticSpace,clamp,distance,floorMap} from './audio-space.js'
import {crowdVoices,heartMonitor,classroomSounds} from './audio-life.js'
import {footName,takeSelector} from './audio-library.js'

const vary=(low,high)=>low+Math.random()*(high-low)
const place=([x,y,z])=>({x,y,z})
const stepLevel={Carpet:.41,Wood:.72,Concrete:.75,Grass:.54,Dirt:.63,Bare:.38}

export function createEnvironment(scene,night,layout,shape,graph,bank){
  const {ctx,mixer}=graph
  const {boxes,doors,classic,canvas}=shape
  const world={space:acousticSpace(boxes,scene,doors),surface:floorMap(layout?.floors,scene,classic)}
  const home=scene==='HomeScene',school=scene==='SchoolScene',street=scene==='StreetScene'
  const shots=new Set(),loops=new Map(),choose=takeSelector()
  const spots=(layout?.emitters??[]).map(([name,x,y,z,gain,near,far],id)=>({
    id,name,point:{x,y:y+(name==='FountainDrops'?.74:.45),z},gain,near:Math.max(1.2,near),far
  }))
  // The bedroom has a wall-mounted air conditioner above the desk.
  if(home)spots.push({id:'fan',name:'AirVentDrone',point:{x:1.81,y:2.37,z:-2.54},gain:.053,near:1.5,far:7.3})
  let closed=false,paused=false,lastCheck=-10,feet,head,lastBell,falling=0,walking=0
  let footBudget=0,quietFootsteps=0,groups=0,beats=0,beating=false
  const crowd=crowdVoices(loop),pulse=heartMonitor(one)
  const classroom=classroomSounds(loop,one)
  const records=Object.create(null)

  // Fade the environment separately from dialogue and menu prompts. Never
  // let footsteps that loaded late play after a pause, exit or teleport.
  function stop(record,duration=.04){
    if(!record?.source||record.stopped)return
    record.stopped=true
    const t=ctx.currentTime
    record.level.gain.cancelScheduledValues(t)
    record.level.gain.setTargetAtTime(0,t,duration*.23)
    record.source.stop(t+duration+.008)
  }
  function play(name,sample,options){
    if(!sample||closed||document.hidden||ctx.state!=='running')return
    const {point,gain=1,loop=false,bus='effects',rate=1,delay=0,attack=.003}=options
    const source=ctx.createBufferSource(),level=ctx.createGain()
    source.buffer=sample.buffer
    source.loop=loop
    source.playbackRate.value=rate
    const path=point&&mixer.ready?mixer.emitter(bus,point,options):null
    if(path&&!loop&&!path.audible){path.dispose();return}
    const at=ctx.currentTime+delay+(path?.travel??0)
    level.gain.value=0
    level.gain.setValueAtTime(0,at)
    level.gain.linearRampToValueAtTime(gain*sample.trim,at+attack)
    source.connect(level).connect(path?.input??mixer[bus]??mixer.effects)
    const record={name,source,level,path,trim:sample.trim,bus}
    if(bus==='footsteps')footBudget++
    source.onended=()=>{
      if(bus==='footsteps')footBudget--
      source.disconnect()
      level.disconnect()
      path?.dispose()
      shots.delete(record)
      for(const [key,line] of loops)if(line===record)loops.delete(key)
    }
    shots.add(record)
    if(options.excerpt&&!loop){
      const length=Math.min(sample.buffer.duration,options.excerpt*rate)
      const from=vary(0,sample.buffer.duration-length)
      const end=at+length/rate
      level.gain.setValueAtTime(gain*sample.trim,Math.max(at+attack,end-Math.min(.19,(end-at)*.36)))
      level.gain.linearRampToValueAtTime(0,end)
      source.start(at,from,length)
    }else source.start(at,loop?vary(0,sample.buffer.duration):sample.start)
    return record
  }
  function one(name,options={}){
    if(closed||!bank.has(name)||!mixer.ready)return false
    const sample=bank.resident(name)
    if(sample)play(name,sample,options)
    else{
      const time=ctx.currentTime
      bank.seek(ctx,name).then(value=>{
        if(!closed&&!paused&&ctx.currentTime-time<(options.bus==='footsteps'?.14:.6))play(name,value,options)
      })
    }
    return true
  }

  function loop(key,name,level,options={}){
    const current=loops.get(key)
    if(level<=.0001){
      if(current){loops.delete(key);stop(current,options.fade??.5)}
      return
    }
    if(current){
      if(current.source){
        if(level!==current.volume){
          current.level.gain.setTargetAtTime(level*current.trim,ctx.currentTime,options.smooth??.32)
          current.volume=level
        }
        if(options.point)current.path?.move(options.point)
      }else{
        current.level=level
        current.options=options
      }
      return
    }
    if(!bank.has(name))return
    const pending={level,options}
    loops.set(key,pending)
    bank.seek(ctx,name,true).then(sample=>{
      if(closed||loops.get(key)!==pending)return
      const record=play(name,sample,{bus:'ambience',attack:.48,...pending.options,gain:pending.level,loop:true})
      if(record){record.volume=pending.level;loops.set(key,record)}
      else loops.delete(key)
    })
  }

  const bed=ctx.createGain(),air=ctx.createBiquadFilter()
  const exterior=ctx.createBufferSource()
  // Independent channels of very quiet diffuse air fill the gaps between
  // recorded sources. Filtering and level track the listener's enclosure.
  const noise=ctx.createBuffer(2,ctx.sampleRate*4,ctx.sampleRate)
  for(let k=0;k<2;k++){
    const samples=noise.getChannelData(k)
    for(let i=0;i<samples.length;i++)samples[i]=Math.random()*2-1
  }
  exterior.buffer=noise;exterior.loop=true
  air.frequency.value=300;air.Q.value=-3
  bed.gain.value=0
  exterior.connect(air).connect(bed).connect(mixer.ambience)
  exterior.onended=()=>{exterior.disconnect();air.disconnect();bed.disconnect()}
  exterior.start()
  function ambience(hour,mood,people){
    const room=mixer.room
    if(!room)return
    const airLevel=home?.031:room.covered?.028:.045
    const outside=home?.071:room.covered?.115:1
    const calm=night?0:clamp(1-(hour-15.5)*.29)*clamp(mood)
    const quiet=paused?.22:1
    const t=ctx.currentTime
    air.frequency.setTargetAtTime(home?360:room.covered?495:street?900:780,t,.45)
    bed.gain.setTargetAtTime(airLevel*quiet,t,.3)
    if(school){
      groups=crowd(people,feet,quiet,hour,mood)
      classroom(people,feet,hour,t,paused)
    }
    loop('wind','Wind',quiet*outside*(street?.107:.066),{rate:.87})
    loop('birds','Birdsong Nature',calm*quiet*outside*(school?.063:.048))
    for(const spot of spots){
      const d=distance(head,spot.point)
      if(d<spot.far+1.6){
        const volume=spot.name==='PoolAmbience'?.142:spot.name==='FountainDrops'?.245:spot.gain
        loop(spot.id,spot.name,volume*quiet,{point:spot.point,near:spot.near,far:spot.far,
          spread:.32,send:.52,rate:spot.name==='FountainDrops'?.91+(spot.id%4)*.035:1})
      }else if(loops.has(spot.id))loop(spot.id,spot.name,0)
    }
    // Retain just enough room information for local render diagnostics.
    if(canvas){
      canvas.dataset.surface=room.surface
      canvas.dataset.acoustics=home?'bedroom':!room.covered?'outdoors':room.corridor?'hallway':'indoors'
    }
  }
  function frame(pos,yaw,pitch,stance,hold,hour,mood,people,heartLevel=0,bpm=60){
    if(closed||!pos)return
    feet=pos
    head={x:pos.x,y:pos.y+(stance===2?.43:stance===1?1.02:1.52),z:pos.z}
    mixer.update(world,head,yaw,pitch,feet)
    const t=ctx.currentTime
    if(hold!==paused){
      paused=hold
      if(hold)loop('sweepMop','SweepMop',0,{fade:.065})
      if(hold)for(const line of shots)if(line.bus==='footsteps')stop(line)
      lastCheck=-10
    }
    if(school){
      const level=paused||document.hidden?0:heartLevel
      if(beating&&level<=.005){
        for(const line of shots)if(line.name.startsWith('heartbeat-'))stop(line,.09)
      }
      beating=level>.005
      beats=pulse(t,level,bpm)
    }
    if(t-lastCheck>.18){
      lastCheck=t
      ambience(hour,mood,people)
    }
  }
  function step(foot,wet=false){
    if(!feet||paused||closed||ctx.state!=='running')return
    const {person,running}=foot
    const d=distance(foot,feet)
    const point={x:foot.x,y:foot.y+.085,z:foot.z}
    const floor=world.surface(foot)
    const surface=foot.barefoot||person?.barefoot?'Bare':floor
    const far=running?18:13
    if(person&&(d>far||footBudget>=(d>7?9:d>3?15:24))){quietFootsteps++;return}
    if(person&&d>6&&world.space.path(head,point,true).volume<.125){quietFootsteps++;return}
    const category=surface+(running?'Run':'Walk')
    const name=footName(surface,running,choose(category))
    // Avoid the gain build-up from a burst of synchronized steps when
    // an entire class spawns. Keep the player's footsteps consistent.
    const crowd=person?1/Math.sqrt(1+.22*Math.max(0,footBudget-3)):1
    const gain=stepLevel[surface]*(person?.48:.74)*(running?1.23:1)*foot.strength*crowd*vary(.91,1.035)
    const rate=(person? .92+(person.info.id*17%11)*.014 : 1)*(foot.left?.993:1.009)*vary(.97,1.03)
    const options={point,bus:'footsteps',gain,rate,near:person?1.65:2.1,far,priority:!person,
      send:surface==='Carpet'?.41:.91,lowpass:surface==='Carpet'?6700:17600}
    if(one(name,options)){
      records[surface]=(records[surface]??0)+1
      if(person)falling++
      else walking++
    }
    if(wet)one('Water Plop '+choose('wet',11),{...options,gain:gain*.37,delay:.025,rate:vary(1.08,1.36)})
    if(!person&&running&&Math.random()<.24){
      one(foot.left?'RustlingClothIn':'RustlingClothOut',{point:{...point,y:point.y+1.08},
        bus:'footsteps',delay:.023,near:1,far:4,rate:vary(1,1.18),gain:.048,send:.26})
    }
  }

  function bell(serial){
    if(!Number.isInteger(serial))return
    if(lastBell!==undefined&&serial!==lastBell&&serial>0)
      one('Schoolbell',{gain:.28})
    lastBell=serial
  }
  const objects=Object.create(null)
  function controller({name,gain,pitch,point}){
    const at=point?place(point):null
    if(name==='StudentWhisper'){
      if(!at||!head||paused||distance(head,at)>8)return
      one('Walla',{bus:'ambience',point:at,gain:.093,excerpt:vary(.72,1.18),
        attack:.11,rate:vary(.91,1.07),near:2,far:8,lowpass:3400,send:.35})
      return
    }
    const level=name.startsWith('UI_')?.195:at?.44:.33
    if(one(name,{point:at,gain:level*clamp(gain,0,1.5),rate:clamp(pitch,.4,2),near:2.3,far:14,
      priority:true,send:.65})){
      objects[name]=(objects[name]??0)+1
    }
  }
  function effect(key,detail={}){
    const point=detail.at?place(detail.at):feet?{x:feet.x,y:feet.y+1.25,z:feet.z}:null
    if(!point||closed)return false
    if(key==='vision'){
      const on=!!detail.active
      loop('vision','YandereVisionDrone',on?.235:0)
      if(detail?.quiet)return true
      return one(on?'YandereVisionActivate':'YandereVisionDeactivate',{gain:.24,priority:true})
    }
    if(key==='dipMop')return one('DipMop',{point,gain:.48,near:1.3,far:12,priority:true})
    if(key==='sweepMop'){
      loop(key,'SweepMop',detail.active?.25:0,{point,near:1,far:10,bus:'effects',
        attack:.03,fade:.065,send:.68,priority:true})
      return true
    }
    if(key==='BigWaterSplash'){
      return one(key,{point,gain:.2,near:2,far:28,send:.98,priority:true})
    }
    if(key==='spill'||key==='drench'){
      const wet=key==='drench'
      if(wet)point.y+=1.25
      return one(wet?'WaterSplash':'WaterThrow',{point,gain:wet?.6:.36,near:2.4,far:wet?18:11,
        rate:vary(.945,1.05),send:.94,priority:true})
    }
    if(key==='door'){
      const {swing,opened,portal}=detail
      point.y+=1
      if(head&&distance(head,point)>21)return true
      const name=swing?(opened?'SwingingDoorOpen':'SwingingDoorShut'):(opened?'SlidingDoorOpen':'SlidingDoorShut')
      return one(name,{point,gain:.5,rate:vary(.96,1.036),near:2,far:20,portal,priority:!detail.npc})
    }
    if(key==='pickup'){
      const tool=(detail.name??'').replace(/[^a-z]/gi,'').replace(/^Kitchen/,'')
      const name='Equip'+tool
      return one(bank.has(name)?name:'PickUp',{point,gain:.45,rate:vary(.97,1.035),near:1.5,far:7})
    }
    if(key==='drop'){
      if(detail.delay==null)point.y-=1.16
      const surface=world.surface(point)
      const soft=surface==='Carpet'||surface==='Grass'
      one('ClothSound',{point,gain:.082,rate:1.3,near:2,far:5})
      return one(soft?'RustlingClothDown':'Impact',{point,delay:detail.delay??.18,gain:soft?.235:.38,near:2.6,far:13,
        lowpass:soft?1800:10500,rate:vary(1.19,1.42)})
    }
    const file={open:'DoorOpen',close:'SwingingDoorShut',impact:'Impact',shutter:'CameraShutter',splash:'Splash'}[key]
    return file&&one(file,{point,gain:key==='impact'?.69:.45,near:2,far:15,rate:vary(.98,1.02),priority:true})
  }
  function preview(){
    return {steps:{...records},objects:{...objects},player:walking,people:falling,culled:quietFootsteps,active:shots.size,loops:loops.size,groups,beats,beating}
  }
  function dispose(){
    closed=true
    for(const line of shots)stop(line)
    loops.clear()
    bed.gain.setTargetAtTime(0,ctx.currentTime,.018)
    exterior.stop(ctx.currentTime+.15)
    mixer.leave()
  }

  const surfaces=school?['Concrete','Grass','Wood','Carpet','Dirt']:home?['Carpet','Wood']:['Concrete']
  if(school)for(const name of ['heartbeat-1','heartbeat-2'])bank.seek(ctx,name,true)
  for(const floor of surfaces)for(const running of [false,true]){
    for(let i=1;i<=2;i++)bank.seek(ctx,footName(floor,running,i),true)
  }
  return {frame,step,effect,controller,bell,dispose,preview,world}
}
