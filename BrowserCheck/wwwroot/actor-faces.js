import {speechMotion,speechBrightness} from './dialogue.js'
import {expressionDetail} from './actor-expression.js'
import * as T from './vendor/three.module.min.js'

// Unity's legacy animation layers blend on top of the active locomotion.
// Restore the underlying values before Three evaluates the next frame. This
// also handles tracks left unchanged by the new clip or its current key.
export function facialMotion(source,actor,bones,identity,speaker){
  const detail=speaker!=null?expressionDetail(source,actor,bones,speaker):null
  // StudentScript.LateUpdate moves the default brows out of the way of
  // the separate Amai and Miyuji meshes after the ordinary animation.
  const temples=identity?.temples?.map(({side,position,angles,scale})=>{
    const joint=bones[actor.bones.findIndex(b=>b[1].endsWith('/temple_'+side))]
    const [x,y,z]=angles.map(T.MathUtils.degToRad)
    const rotation=new T.Quaternion().setFromEuler(new T.Euler(x,y,z,'YXZ'))
    return ()=>{
      if(!joint)return
      joint.position.fromArray(position)
      joint.scale.fromArray(scale)
      joint.quaternion.copy(rotation)
    }
  })
  const poses=new Map(),written=[]
  let state,clock=0,pupils
  function pose(name){
    const clip=actor.clips?.[name]
    if(!clip)return
    const [duration,curves]=clip
    const tracks=[]
    for(const [i,channel,times,values] of curves){
      const path=actor.bones[i][1]
      // The shy gesture includes shoulders, arms, fingers and neck. Eye
      // presets sometimes contain unrelated foot keys from the model file.
      if(!path.includes('/face/')&&!((name==='f02_shy_00'||name==='f02_greet_00')&&path.includes('/Hips/Spine')))continue
      const target=bones[i]?.[channel]
      if(!target)continue
      const before=target.clone(),value=target.clone()
      const data=source.read(values,Float32Array)
      let sample
      if(times[1]>4){
        const Track=channel==='quaternion'?T.QuaternionKeyframeTrack:T.VectorKeyframeTrack
        sample=new Track(name,source.read(times,Float32Array),data).createInterpolant()
      }else value.fromArray(data)
      tracks.push({
        apply(time,weight){
          before.copy(target)
          if(sample)value.fromArray(sample.evaluate(time))
          if(weight>=1)target.copy(value)
          else if(target.isQuaternion)target.slerp(value,weight)
          else target.lerp(value,weight)
        },
        restore(){target.copy(before)}
      })
    }
    const result={duration,tracks}
    poses.set(name,result)
    return result
  }
  function layer(name,weight=1,elapsed=clock){
    if(!name||weight<=0)return
    const clip=poses.get(name)??pose(name)
    if(!clip)return
    const time=elapsed%clip.duration
    for(const track of clip.tracks){
      track.apply(time,weight)
      written.push(track)
    }
  }
  function pupil(side){
    const index=actor.bones.findIndex(b=>b[1].endsWith('/face/atama_n/eye_'+side))
    const eye=bones[index]
    if(!eye)return
    const origin=actor.bones[index][2][2]
    let z,x,y
    return {
      apply(size,offset){
        z=eye.position.z
        x=eye.scale.x
        y=eye.scale.y
        eye.scale.x=eye.scale.y=size
        eye.position.z=origin+offset
      },
      restore(){
        eye.position.z=z
        eye.scale.x=x
        eye.scale.y=y
      }
    }
  }
  function before(){
    detail?.restore()
    for(let i=written.length-1;i>=0;i--)written[i].restore()
    written.length=0
  }
  function after(dt,elapsed=dt){
    clock+=dt
    layer(identity?.clip)
    if(state?.layers)for(const {clip,weight,time} of state.layers)layer(clip,weight,time)
    layer(identity?.upper)
    if(temples)for(const apply of temples)apply()
    if(state?.eyes){
      const [size,left,right]=state.eyes
      pupils??=[pupil('Left'),pupil('Right')]
      for(let i=0;i<2;i++){
        const node=pupils[i]
        if(!node)continue
        node.apply(size,i?right:left)
        written.push(node)
      }
    }
    if(detail){
      const open=speechMotion(speaker)
      detail.apply(elapsed,state,open,open>.01?speechBrightness(speaker):0)
    }
  }
  return {before,after,set(value){state=value}}
}
