import * as T from './vendor/three.module.min.js'

// Sample additional legacy Animation layers at the engine's exact time,
// including when the scene is paused, skipped or advanced by several frames.
export function storyLayers(source,entry,rig){
  const clips=new Map()
  const channels=new Map()
  const changed=[]
  function sampler(name){
    if(clips.has(name))return clips.get(name)
    const clip=entry.clips[name]
    if(!clip)return
    const [duration,tracks]=clip
    const loop=entry.loops?.includes(name)
    const samples=new Map()
    for(const [index,property,times,values] of tracks){
      const current=rig.bones[index][property]
      let channel=channels.get(current)
      const rotation=property==='quaternion'
      if(!channel){
        const rest=entry.bones[index][rotation?3:property==='position'?2:4]
        channel={current,rotation,rest:current.clone().fromArray(rest),saved:current.clone(),temp:current.clone(),dirty:false}
        channels.set(current,channel)
      }
      const Interpolate=rotation?T.QuaternionLinearInterpolant:T.LinearInterpolant
      samples.set(channel,new Interpolate(source.read(times,Float32Array),source.read(values,Float32Array),rotation?4:3))
    }
    const result={duration,loop,samples}
    clips.set(name,result)
    return result
  }
  function blend(channel,target,weight){
    const {current}=channel
    if(!channel.dirty){
      channel.saved.copy(current)
      channel.dirty=true
      changed.push(channel)
    }
    if(weight>=1)current.copy(target)
    else if(channel.rotation)current.slerp(target,weight)
    else current.lerp(target,weight)
  }
  function sample([name,time,weight],other){
    const clip=sampler(name)
    if(!clip||weight<=0)return
    const t=clip.loop?time%clip.duration:Math.min(time,clip.duration)
    for(const [channel,keys] of clip.samples){
      blend(channel,channel.temp.fromArray(keys.evaluate(t)),weight)
    }
    // When blending between body clips some properties may only be keyed
    // in the new one. Their source value is the skeleton's bind transform.
    if(other){
      for(const channel of other.samples.keys()){
        if(!clip.samples.has(channel))blend(channel,channel.rest,weight)
      }
    }
  }
  return {
    restore(){
      for(const channel of changed){
        channel.current.copy(channel.saved)
        channel.dirty=false
      }
      changed.length=0
    },
    apply(current,from,layers){
      if(from)sample(from,sampler(current))
      if(layers)for(const layer of layers)sample(layer)
    }
  }
}
