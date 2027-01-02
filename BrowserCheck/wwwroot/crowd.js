import * as T from './vendor/three.module.min.js'
import {kitchenAttire,carryRivalProps} from './school-rival.js'
import {saleCounter} from './school-sale.js'
import {makeRig} from './actors.js'
import {appearance} from './custom-preview.js'
import {packet,release} from './packet.js'
import {placeLunch} from './school-meals.js'
import {lockerModels} from './school-shoes.js'
import {placedBag,bagModelKey} from './schoolbag.js'
import {uniformVariant} from './student-wardrobe.js'
import {actorDetails} from './actor-detail.js'
import {audibleMotion} from './foot-contact.js'
import {particleSystems} from './arcade-particles.js'
import {effect} from './sound.js'
import {poolTrip} from './school-pool.js'
import {paperModels} from './school-notes.js'
import {deskWriting} from './school-desk.js'

const concertProps={
  f02_guitarPlayA_00:[{key:'Instruments2',spine:true,offset:[.275,-.16,.095],angles:[-22.5,30,60]}],
  f02_guitarPlayB_00:[{key:'Instruments3',spine:true,offset:[.275,-.16,.095],angles:[-22.5,30,60]}],
  f02_drumsPlay_00:[{key:'Drumsticks0'},{key:'Drumsticks1'}]
}
const motions=['stretch_00','stretch_01','stretch_02','poolDive_00','poolSwim_00','poolExit_00','Water']
function staged(p,pose){
  return (pose===20||p.staging?.sleuth&&(pose===1||pose===2)||(p.staging?.group||p.staging?.desk||p.staging?.routine)&&(pose===1||pose===4))&&p.staging?.clip&&p.proto.clips[p.staging.clip]
}

export function studentMotion(p,pose,role,clock){
  const rig=p.rig,n=p.proto.names
  // Undo last frame’s additive turn before Three.js samples the pose.
  if(p.seatedTurns){
    for(const [i,angle] of p.seatedTurns.entries())rig.bones[p.proto.seatedBones[i]].rotateY(-angle*Math.PI/180)
    p.seatedTurns=null
  }
  const watering=p.info.water&&p.info.id>=72&&p.info.id<=75&&(pose===11||role==='Club')
  const handset=p.response?.phone??p.staging?.phone
  const music=!p.response&&staged(p,pose)&&concertProps[p.staging.clip]
  if(p.episode)carryRivalProps(p)
  else if(music){
    if(p.holding!==p.staging.clip)rig.setProps(music)
    p.holding=p.staging.clip
  }else if(p.staging?.erasers){
    if(p.holding!=='Erasers')rig.setProps([{key:'Eraser'},{key:'Scrubber'}])
    p.holding='Erasers'
  }else if(p.staging?.writing){
    if(p.holding!=='Notes')rig.setProps([{key:'Notebook'},{key:'Pencil0'}])
    p.holding='Notes'
  }else if(p.staging?.eventBook){
    if(p.holding!=='Book')rig.setProps([{key:'EventBook'}])
    p.holding='Book'
  }else if(handset&&p.proto.props[handset.retro?'RetroCamera':'CallPhone']){
    const personal=p.proto.props['Phone'+p.info.id]
    const key=handset.retro?'RetroCamera':personal?'Phone'+p.info.id:'CallPhone'
    if(p.holding!==key){
      const parts=handset.retro?[key]:[key,'CallScreen']
      if(personal)parts.push('PhoneCharm'+p.info.id)
      else if(!handset.retro&&p.staging?.phone&&!p.staging.sleuth)parts.push('CallCharm')
      rig.setProps(parts.map(key=>({key})))
    }
    const phone=rig.bones[p.proto.props[key].node]
    if(!handset.original){
      phone.position.fromArray(handset.at)
      const [x,y,z]=handset.angles,r=Math.PI/180
      phone.rotation.set(x*r,y*r,z*r,'YXZ')
    }
    p.holding=key
  }else if(p.tray)placeLunch(p)
  else if(p.holding||p.meal!==undefined||p.watering!==watering||p.carryBag!==p.hasBag){
    p.holding=false
    p.meal=undefined
    rig.setProps(watering?[{key:'WateringCan0',offset:[.14,-.15,-.05],angles:[10,15,45]}]:
      p.carryBag?[{key:bagModelKey(p.proto,p.info.id)}]:[])
    p.watering=watering
    p.hasBag=p.carryBag
  }
  const pool=p.staging?.pool
  const outfit=pool?.swim?'swim'+(pool.pattern||''):pool?.gym||p.info.club===9&&(clock!==undefined||pose>=5&&pose<=10||role==='Club')?'gym':
    p.info.club===6&&role==='Club'?'martial':''
  if((p.outfit??'')!==outfit){
    rig.costume(outfit)
    p.outfit=outfit
  }
  if(p.response&&p.proto.clips[p.response.clip]){
    if(p.response.time>=0)rig.seek(p.response.clip,p.response.time,true)
    else rig.play(p.response.clip,.09)
    return
  }
  if(pose>=5&&pose<=10){
    const name=n[motions[pose-5]]
    if(clock!==undefined&&pose!==9)rig.seek(name,clock)
    else rig.play(name,pose===9?0:.08,pose===9?p.info.id*.217:0)
    return
  }
  if(staged(p,pose)){
    const {clip,time,seated}=p.staging
    rig.seek(seated||p.staging.clubSeat?rig.seated(n.SocialSit,clip):clip,time,!p.staging.pool||/Loop|Sleep/.test(clip))
    if(seated&&p.proto.seatedBones){
      for(const [i,angle] of seated.entries())rig.bones[p.proto.seatedBones[i]].rotateY(angle*Math.PI/180)
      p.seatedTurns=seated
    }
    return
  }
  let name=p.tray&&pose===4?n.Eat:role==='idle'&&p.idle?p.idle:n[role]
  if(p.info.club===14&&['walk','idle'].includes(role)&&p.proto.clips[p.info[role]])name=p.info[role]
  if(p.episode&&['walk','idle'].includes(role)&&p.proto.clips[p.episode[role]])name=p.episode[role]
  if(role==='Club'){
    if(pose===11&&watering)name=n.Water
    else if(p.proto.clips[p.info.clubAnim])name=p.info.clubAnim
  }
  rig.play(name??n.idle,.16,p.info.id*.217)
}

// SpeechLines is a local-space emitter attached to the original head bone.
// Transform back into the mirrored campus group's space before drawing.
function speechLines(source,root){
  const draw=particleSystems({root,source,data:source.data})
  const inverse=new T.Matrix4(),local=new T.Matrix4(),offset=new T.Matrix4()
  const center=new T.Vector3(),rotation=new T.Quaternion(),scale=new T.Vector3()
  let active=false
  return people=>{
    const particles=[]
    for(const person of people){
      const dust=person.staging?.dust
      const age=dust||person.staging?.speechAge
      if(!age||!person.rig?.root.visible||person.chat||person.finished||person.response)continue
      const spec=person.proto.speech?.[dust?'BullyDust':person.info.club===14?'DelinquentSpeechLines':'SpeechLines']
      const bone=spec&&(spec.local?person.rig.root:person.rig.bones[spec.node])
      if(!bone)continue
      bone.updateWorldMatrix(true,false)
      if(!particles.length)inverse.copy(root.matrixWorld).invert()
      local.multiplyMatrices(inverse,bone.matrixWorld)
      if(spec.local)local.multiply(offset.set(...spec.local))
      local.decompose(center,rotation,scale)
      particles.push({id:spec.id,serial:person.info.id,age,p:[...center,...rotation,...scale]})
    }
    if(active||particles.length)draw({particles})
    active=particles.length>0
  }
}

// CameraFlash is activated once per snapshot. Its original particle has
// world simulation space and its own play-on-awake shutter sound.
function witnessFlashes(source,root){
  const flash=source.data.flash
  if(!flash)return
  const draw=particleSystems({root,source,data:source.data})
  const spec=source.data.particles[flash.id]
  const bursts=[],point=new T.Vector3()
  let serial=0
  return (people,dt)=>{
    for(const p of people){
      const active=!!p.response?.phone?.flash&&!p.finished
      if(active&&!p.tookPhoto){
        const bone=p.rig?.bones[p.proto.props[p.response.phone.retro?'RetroCamera':'CallPhone']?.node]
        if(bone&&p.rig.root.visible){
          bone.localToWorld(point.fromArray(flash.at))
          point.z*=-1
        }else point.set(p.x,p.y+1.45,p.z)
        const at=point.toArray()
        effect('shutter',{at})
        bursts.push({id:flash.id,serial:++serial,age:0,p:[...at,0,0,0,1,1,1,1]})
      }
      p.tookPhoto=active
    }
    if(!bursts.length)return
    for(const shot of bursts)shot.age+=dt
    while(bursts.length&&bursts[0].age>spec.duration+spec.life)bursts.shift()
    draw({particles:bursts})
  }
}

export async function cast(bytes,roster,call,uniforms,models,get,signal){
  const source=await packet(bytes)
  const details=actorDetails(source,get,signal)
  const group=new T.Group()
  group.scale.z=-1
  group.userData.images=models?[...source.images,...models.flatMap(m=>m.images)]:source.images
  const flash=witnessFlashes(source,group)
  const speech=speechLines(source,group)
  const pool=poolTrip(source,group)
  const paper=paperModels(source,group)
  const desk=deskWriting(source,group)
  const shoes=lockerModels(source)
  const displayBag=placedBag(source,group)
  let book,weekday,sale
  const bindings=[]
  async function attachWeekday(bytes){
    const motion=bytes?await packet(bytes):undefined
    const counter=await saleCounter(motion,group,people)
    sale?.dispose()
    sale=counter
    weekday=motion
  }
  function displayBook(state){
    if(!state){if(book)book.root.visible=false;return}
    if(!book){
      if(!source.data.eventBook)return
      book=makeRig(source,source.data.eventBook)
      group.add(book.root)
    }
    book.root.visible=true
    book.root.position.fromArray(state.at)
    book.root.rotation.y=state.yaw
    book.seek(state.clip,state.time,state.clip==='Tuesday_2_SitReadBook')
  }
  function person(info){
    const proto=source.data.students[info.male]
    const custom=info.look&&models?appearance(models[info.male],info.look):null
    let variant=custom?{body:'school',atlas:proto.variants[info.id]?.atlas??-1}:proto.variants[info.id]
    if(!variant)throw new Error('Missing student renderer for '+info.id)
    const style='school'+uniforms?.[info.male]
    if(variant.body==='school'&&proto.bodies[style])variant={...variant,body:style}
    if(!custom)variant={...uniformVariant(proto,variant,info.dress,info.male),extras:info.extras}
    const [x,y,z,angle]=info.plan[0][3]
    return {info,proto,variant,custom,x,y,z,angle,role:'idle',elapsed:info.id%4/30}
  }
  const people=roster.map(person)
  function reset(roster){
    paper?.reset()
    const existing=new Map(people.map(p=>[p.info.id,p]))
    people.length=0
    for(const info of roster){
      const p=existing.get(info.id)??person(info)
      p.finished=p.fallen=false
      p.response=p.staging=undefined
      p.info=info
      existing.delete(info.id)
      people.push(p)
    }
    for(const p of existing.values()){
      if(!p.rig)continue
      group.remove(p.rig.root)
      p.rig.dispose()
    }
    elapsed=0
    first=true
  }
  let currentQuality={}
  function quality(settings){
    currentQuality=settings
    for(const p of people)p.rig?.style.quality(settings)
  }
  function show(p,close,squared=0){
    if(close===undefined)details?.pin(p)
    if(!p.rig){
      p.rig=makeRig(source,p.proto,p.variant,p.custom,p.info.face,p.info.id)
      p.rig.style.quality(currentQuality)
      p.head=p.rig.bones[p.proto.bones.findIndex(b=>b[1].endsWith("/Neck/Head"))]
      if(p.custom){
        const look=p.custom.source.data.preview
        const idle=p.custom.initial
        if(look.clips[idle]){
          p.rig.extend(p.custom.source,{paths:look.bones.map(b=>b[1]),clips:{[idle]:look.clips[idle]}})
          p.idle=idle
        }
      }
      group.add(p.rig.root)
    }
    const gender=p.info.male
    if(weekday&&bindings[gender]!==weekday){
      p.rig.extend(weekday,weekday.data.tracks[gender])
      bindings[gender]=weekday
    }
    kitchenAttire(p,source)
    p.rig.expression(p.passingFace??p.expression)
    p.rig.style.detail(close??true,squared)
    p.rig.root.visible=true
    return p.rig
  }
  let elapsed=0,first=true
  function update(dt,pos,look,observe){
    elapsed+=dt
    if(first||elapsed>=1/40){
      const reaction=observe?.(elapsed)
      const state=reaction?.state??call('Advance',elapsed)
      const motions=new Map(reaction?.motions?.map(m=>[m.id,m]))
      const faces=new Map(reaction?.faces?.map(f=>[f.id,f]))
      elapsed=0
      first=false
      for(let j=0;j<people.length;j++){
        const p=people[j],i=j*6
        p.x=state[i];p.y=state[i+1];p.z=state[i+2];p.angle=state[i+3]
        p.response=motions.get(p.info.id)
        p.expression=faces.get(p.info.id)
        p.alarmed=reaction?.alarmed?.includes(p.info.id)??false
        const pose=state[i+4]
        p.pose=pose
        p.phase=state[i+5]
        const job=p.info.plan[p.phase]
        p.finished=pose<0
        p.role=pose===33?'PrepareFoodAnim':pose===34?'PlateWalkAnim':pose===20?'idle':pose===32?'MiyukiVictory':pose===12?'Socialize':pose===13?'Gossip':pose>=5?'Club':pose===1?'walk':pose===2?'run':pose===3?'Locker':pose===4?
          job[2]==='Clean'?'Clean'+p.info.clean:job[2]==='Grade'?'Notes':job[2]: 'idle'
      }
    }
    let shown=0
    const vx=Math.sin(look),vz=Math.cos(look)
    for(const p of people){
      const x=p.x-pos.x,y=p.y-pos.y,z=p.z-pos.z
      const squared=x*x+y*y+z*z
      const visible=(!p.finished||p.fallen) && squared<43**2 && x*vx+z*vz> -5 && Math.abs(y)<6
      if(p.chat)continue
      if(p.rig)p.rig.root.visible=visible
      if(p.fallen||!visible&&!audibleMotion(p,squared))continue
      if(visible)shown++
      show(p,visible&&squared<16*16,squared)
      p.rig.root.visible=visible
      p.rig.root.position.set(p.x,p.y,p.z)
      p.rig.root.rotation.y=p.angle
      studentMotion(p,p.pose,p.role)
      shoes.update(p)
      p.elapsed+=dt
      if(p.elapsed>=(squared<64?0:squared<256?1/28:1/14)){
        if(!(p.response?.time>=0&&p.proto.clips[p.response.clip])&&!staged(p,p.pose))p.rig.update(p.elapsed)
        p.elapsed=0
      }
    }
    paper?.update(dt)
    flash?.(people,dt)
    speech(people)
    details?.update(dt,people,pos,look)
    return shown
  }
  function displayLocker(state){paper?.sync(state,people)}
  function displayPool(state){pool?.update(state,{people,show},currentQuality)}
  return {people,group,update,quality,attachWeekday,displayBook,displayPool,displayLocker,displayDesk:desk.update,displayBag,show,reset,get sale(){return sale},dispose(){
    sale?.dispose()
    paper?.reset()
    desk.dispose()
    pool?.dispose()
    if(book){group.remove(book.root);book.dispose()}
    details?.dispose()
    shoes.dispose()
    for(const p of people)p.rig?.dispose()
    release(group)
  }}
}
