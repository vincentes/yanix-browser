import * as T from './vendor/three.module.min.js'

const faces=new WeakMap()
const {clamp,smoothstep,damp}=T.MathUtils

// Read the lip shape at the widest vowel relative to the nearest closed
// mouth. Using just this difference preserves smiles, frowns and identity.
function speechPose(source,actor,joints){
  const tracks=(actor.clips?.f02_talking_00??actor.clips?.talking_00)?.[1]
  const jaw=tracks?.find(([i,ch])=>i===joints.get('jaw')&&ch==='quaternion')
  if(!jaw)return null
  const times=source.read(jaw[2],Float32Array),values=source.read(jaw[3],Float32Array)
  const angle=i=>2*Math.atan2(values[4*i+2],values[4*i+3])
  let open=0,shut=0
  for(let i=1;i<times.length;i++){
    if(angle(i)>angle(open))open=i
    if(angle(i)<angle(shut))shut=i
  }
  const rest=angle(shut),range=angle(open)-rest
  if(range<.05||range>.25)return null
  for(let i=0;i<times.length;i++){
    if(angle(i)<rest+.006&&Math.abs(times[i]-times[open])<Math.abs(times[shut]-times[open]))shut=i
  }
  const changes=[]
  for(const [i,ch,t,v] of tracks){
    const name=actor.bones[i][1].split('/').pop()
    if(ch!=='position'||!(/lip_|rip_btm/.test(name)))continue
    const data=new T.VectorKeyframeTrack(name,source.read(t,Float32Array),source.read(v,Float32Array))
    const sample=data.createInterpolant()
    const delta=new T.Vector3().fromArray(sample.evaluate(times[open]))
    delta.sub(new T.Vector3().fromArray(sample.evaluate(times[shut])))
    changes.push({i,delta})
  }
  return {rest,range,changes}
}

// Each model supplies a different eyelid rig. Sample the closed pose from
// its own idle animation once and use only its eye tracks, even on clips
// where the body, eyebrows and lips are animated by a conversation.
function faceData(source,actor){
  if(faces.has(actor))return faces.get(actor)
  const joints=new Map()
  for(const [i,[,path]] of actor.bones.entries()){
    if(path.endsWith('/Neck/Head')||path.endsWith('/Spine3/Neck')||path.includes('/face/atama_n/')){
      const name=path.slice(path.lastIndexOf('/')+1)
      if(!joints.has(name))joints.set(name,i)
    }
  }
  const lids=[]
  const tracks=(actor.clips?.f02_idleShort_00??actor.clips?.idle_01)?.[1]
  const top=tracks?.find(([index,target])=>index===joints.get('eyerid_Left')&&target==='position')
  if(top){
    const times=source.read(top[2],Float32Array),values=source.read(top[3],Float32Array)
    let low=0
    for(let i=1;i<times.length;i++)if(values[i*3+1]<values[low*3+1])low=i
    if(values[1]-values[low*3+1]>.01){
      for(const [index,target,t,v] of tracks){
        const path=actor.bones[index][1]
        if(!/\/face\/atama_n\/(eyerid\d*|eyelid_und\d*|inner_corner_of_eye|tail_of_eye|eye)_(Left|Right)$/.test(path))continue
        const rotation=target==='quaternion'
        if(!rotation&&target!=='position')continue
        const Track=rotation?T.QuaternionKeyframeTrack:T.VectorKeyframeTrack
        const data=new Track(path,source.read(t,Float32Array),source.read(v,Float32Array))
        const value=rotation?new T.Quaternion():new T.Vector3()
        value.fromArray(data.createInterpolant().evaluate(times[low]))
        lids.push({index,target,value})
      }
    }
  }
  const data={joints,lids,speech:speechPose(source,actor,joints)}
  faces.set(actor,data)
  return data
}

export function expressionDetail(source,actor,bones,id){
  const {joints,lids,speech}=faceData(source,actor)
  const joint=name=>bones[joints.get(name)]
  const left=joint('eyerid_Left'),right=joint('eyerid_Right')
  const head=joint('Head'),neck=joint('Neck'),jaw=joint('jaw')
  const closed=lids.filter(item=>bones[item.index])
  const corners=['lip_Left','lip_Right'].map(joint).filter(Boolean)
  const edges=['lip_u_Left','lip_u_Right'].map(joint).filter(Boolean)
  const lower=['rip_btm_Left','rip_btm_Right'].map(joint).filter(Boolean)
  const backup=new Map(),changed=[]
  function edit(target){
    // An idle track may position the same pupil that leads a glance.
    if(changed.includes(target))return target
    let saved=backup.get(target)
    if(!saved){saved=target.clone();backup.set(target,saved)}
    saved.copy(target)
    changed.push(target)
    return target
  }
  function restore(){
    for(const target of changed)target.copy(backup.get(target))
    changed.length=0
  }

  // Keep natural blinks already present in the authored clips. Only fill
  // prolonged gaps, with independent timing so a class never blinks in sync.
  let seed=Math.imul((Number(id)||0)+1,2654435761)>>>0
  function interval(){
    seed=(Math.imul(seed,1664525)+1013904223)>>>0
    return 3.65+2.55*seed/4294967296
  }
  let next=interval()-2.2,closing=false
  function blink(dt,locked){
    if(!left||!right||!closed.length)return
    if(locked||Math.min(left.position.y,right.position.y)<-.004){
      if(!closing)next=interval()
      closing=true
      return
    }
    closing=false
    next-=dt
    if(next>0)return
    const t=-next
    if(t>=.205){next=interval();return}
    const weight=smoothstep(t,0,.064)*(1-smoothstep(t,.09,.205))
    for(const {index,target,value} of closed){
      const current=edit(bones[index][target])
      if(current.isQuaternion)current.slerp(value,weight)
      else current.lerp(value,weight)
    }
  }

  // A glance turns the eyes first, then the neck and head. Apply in the
  // rig's local axes so turning the shoulders or changing gait still works.
  const turn=new T.Quaternion(),angles=new T.Euler(0,0,0,'YXZ')
  let yaw=0,pitch=0
  function glance(dt,gaze,locked){
    if(!head||!gaze&&Math.abs(yaw)+Math.abs(pitch)<.001)return
    const horizontal=clamp(gaze?.[0]||0,-1.14,1.14)
    const vertical=clamp(gaze?.[1]||0,-.44,.44)
    yaw=damp(yaw,horizontal,gaze?11:7,dt)
    pitch=damp(pitch,vertical,gaze?10:7,dt)
    const lead=clamp(horizontal-yaw,-.65,.65)*.003
    if(lead&&!locked){
      const a=joint('eye_Left'),b=joint('eye_Right')
      if(a)edit(a.position).z+=lead
      if(b)edit(b.position).z+=lead
    }
    if(neck)edit(neck.quaternion).multiply(turn.setFromEuler(angles.set(-pitch*.3,yaw*.32,0)))
    edit(head.quaternion).multiply(turn.setFromEuler(angles.set(-pitch*.7,yaw*.68,0)))
  }

  // Sibilants have high acoustic energy but little jaw opening. Spread
  // the lip corners slightly on these and round them on darker vowels.
  function speak(open,brightness){
    if(!jaw||open<=.01)return
    const high=clamp(brightness,0,1)
    const rest=speech?.rest??.706,range=speech?.range??.163
    const goal=rest+range*clamp(open,0,1)*(1-.73*high)
    const weight=clamp((goal-jaw.rotation.z)/range,0,1)
    if(!weight)return
    edit(jaw.quaternion)
    jaw.rotation.z=goal
    if(speech){
      for(const {i,delta} of speech.changes){
        if(bones[i])edit(bones[i].position).addScaledVector(delta,weight)
      }
    }else{
      // The player's rig omits the talk clip. As the jaw rotates, raise
      // the outer edge of the lower lip to form the same curved aperture.
      const lift=.079*Math.sin(range*weight)
      for(const list of [edges,lower])for(const joint of list){
        const pos=edit(joint.position),portion=list===edges?.6:.16
        pos.x+=Math.sin(goal)*lift*portion
        pos.y+=Math.cos(goal)*lift*portion
        pos.z-=Math.sign(pos.z)*portion*.004*weight
      }
    }
    const width=(.0024*high-(speech?0:.002))*weight
    for(const corner of corners){
      const p=edit(corner.position)
      p.z+=Math.sign(p.z)*width
    }
  }
  return {restore,apply(elapsed,state,open=0,brightness=0){
    const dt=clamp(elapsed,0,.1)
    blink(dt,!!state?.eyes)
    glance(dt,state?.gaze,!!state?.eyes)
    speak(open,brightness)
  }}
}
