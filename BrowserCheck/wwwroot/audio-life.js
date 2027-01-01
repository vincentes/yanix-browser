// Approximate diffuse conversation with a maximum of two small groups. Put
// the audio on real people, so a centroid can't land in a wall or a staircase.
export function socialGroups(people,listener){
  const candidates=[]
  for(const p of people??[]){
    if(p.finished||p.fallen||p.alarmed||p.chat||p.response||Math.abs(p.y-listener.y)>1.65)continue
    const social=p.pose===12||p.pose===13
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
    clusters.push({x:a.p.x,y:a.p.y+1.46,z:a.p.z,id:a.p.info.id,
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
  return (people,listener,volume)=>{
    const groups=socialGroups(people,listener)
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
      if(point||old)loop(key,'Walla',point?point.level*volume:0,{
        point,near:3.3,far:15.5,spread:.84,send:.72,lowpass:5900,rate:i?.979:1.017
      })
      last[i]=point
    }
    return groups.length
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
