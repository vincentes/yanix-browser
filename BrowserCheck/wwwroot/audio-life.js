// Approximate diffuse conversation with a maximum of two small groups. Put
// the audio on real people, so a centroid can't land in a wall or a staircase.
export function socialGroups(people,listener,hour=7){
  const lunch=hour>=13&&hour<13.5
  const candidates=[]
  for(const p of people??[]){
    if(p.finished||p.fallen||p.alarmed||p.chat||p.response||Math.abs(p.y-listener.y)>1.65)continue
    const social=p.pose===12||p.pose===13||lunch&&p.pose===4&&p.role==='Eat'
    if(!social&&p.pose!==1&&p.pose!==3)continue
    const d2=(p.x-listener.x)**2+(p.z-listener.z)**2
    if(d2<14.5**2)candidates.push({p,social,d2})
  }
  if(candidates.length<2)return []
  const clusters=[]
  for(const a of candidates){
    let voices=0,walking=0
    for(const b of candidates){
      const d=(a.p.x-b.p.x)**2+(a.p.z-b.p.z)**2
      if(d>4.8**2||Math.abs(a.p.y-b.p.y)>.93)continue
      if(b.social&&d<3.6**2)voices++
      else walking++
    }
    if(voices<2&&walking<5)continue
    const density=Math.min(1,(voices*1.7+walking*.45)/8)
    clusters.push({x:a.p.x,y:a.p.y+(a.p.role==='Eat'?1.13:1.46),z:a.p.z,id:a.p.info.id,
      level:.015+.039*density,score:(a.social?1.4:1)*density/(1+a.d2*.04)})
  }
  const [first,...others]=clusters.sort((a,b)=>b.score-a.score||a.id-b.id)
  if(!first)return []
  const second=others.find(a=>(a.x-first.x)**2+(a.z-first.z)**2>8.5**2)
  return second?[first,second]:[first]
}

// Give moving clusters a stable emitter. Keep the same loop phase as the
// listener walks from one group to another or turns around.
export function crowdVoices(loop){
  const last=[null,null]
  return (people,listener,volume,hour=7,mood=1)=>{
    const groups=socialGroups(people,listener,hour)
    const activity=lessons(hour)?.28:hour>=13&&hour<13.5?1.24:
      hour>=17.5?.38:hour>=15.5&&hour<16?.63:hour>=8&&hour<8.5?1.08:1
    const level=volume*activity*(.5+.5*Math.min(1,Math.max(0,mood)))
    const pending=[null,null]
    for(const p of groups){
      const dist=i=>pending[i]?Infinity:!last[i]?160:last[i].id===p.id?0:
        (p.x-last[i].x)**2+(p.z-last[i].z)**2
      const slot=dist(0)<=dist(1)?0:1
      pending[slot]=p
    }
    for(let i=0;i<2;i++){
      const point=pending[i],old=last[i]
      const key='crowd'+i
      if(old&&point&&Math.hypot(point.x-old.x,point.z-old.z)>6)loop(key,'Walla',0)
      if(point||old)loop(key,'Walla',point?point.level*level:0,{
        point,near:3.3,far:15.5,spread:.84,send:.72,lowpass:5900,rate:i?.979:1.017
      })
      last[i]=point
    }
    return groups.length
  }
}

function lessons(hour){return hour>=8.5&&hour<13||hour>=13.5&&hour<15.5}

// Only occupied rooms with an instructor at the podium can be heard.
// Anchor the low murmur and each page turn to a person so walls, doors
// and footsteps use the same acoustic paths as regular dialogue.
export function nearbyLesson(people,listener,hour){
  if(!lessons(hour))return null
  const classes=new Map()
  for(const p of people??[]){
    if(p.pose!==4||p.finished||p.fallen||p.alarmed||p.chat||p.response||
        Math.abs(p.y-listener.y)>1.3||!p.info.class)continue
    const job=p.info.plan?.[p.phase]
    const teacher=job?.[1]==='Podium'&&job[2]==='Teach'
    if(!teacher&&!(job?.[1]==='Seat'&&job[2]==='Sit'))continue
    const d=(p.x-listener.x)**2+(p.z-listener.z)**2
    if(d>19**2)continue
    let group=classes.get(p.info.class)
    if(!group)classes.set(p.info.class,group={desks:[],range:Infinity})
    if(teacher)group.teacher=p
    else{
      group.desks.push(p)
      group.range=Math.min(group.range,d)
    }
  }
  let room=null
  for(const group of classes.values()){
    if(group.teacher&&group.desks.length>=3&&group.range<12**2&&
       (!room||group.range<room.range))room=group
  }
  return room
}

export function classroomSounds(loop,one,random=Math.random){
  let active,next=0
  return (people,listener,hour,time,paused)=>{
    const room=paused?null:nearbyLesson(people,listener,hour)
    const teacher=room?.teacher
    if(teacher!==active){
      if(active)loop('lesson','Walla',0,{fade:.35})
      active=teacher
      next=time+1.6+random()*3.5
    }
    if(!room)return
    const point={x:teacher.x,y:teacher.y+1.48,z:teacher.z}
    loop('lesson','Walla',.014+.012*Math.min(1,room.desks.length/12),{
      point,near:4,far:18,spread:.48,send:.82,lowpass:2300,rate:.93,
    })
    if(time<next)return
    const student=room.desks[Math.floor(random()*room.desks.length)]
    const page=random()<.55
    one(page?'UI_Paper':'DramaticWriting',{
      bus:'ambience',point:{x:student.x,y:student.y+.8,z:student.z},
      gain:page?.091:.055,near:2.2,far:11,send:.59,rate:.83+random()*.21,
      attack:.014,lowpass:4700,excerpt:page?.28:.8+random()*.6,
    })
    next=time+3.5+random()*5.5
  }
}

// Both sides of one pulse use the audio clock. Vary the interval slightly
// over a relaxed breath, and shorten the second sound at higher heart rates.
export function heartMonitor(one){
  let next=0,count=0
  return (time,level,bpm)=>{
    if(!(level>.005)){next=0;return count}
    if(time+.045<next)return count
    const period=60/Math.max(60,Math.min(240,bpm||60))
    const delay=Math.max(0,next-time)
    const breath=Math.sin(time*1.26)
    const gain=level*(.166+.013*breath)
    const rate=1+.21*(1-period)
    const a=one('heartbeat-1',{gain,delay,rate})
    const b=one('heartbeat-2',{gain:gain*.81,delay:delay+Math.min(.281,period*.39),rate:rate*1.024})
    if(a&&b)count++
    next=time+delay+period*(1+.024*breath)
    return count
  }
}
