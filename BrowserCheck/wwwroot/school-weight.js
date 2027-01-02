import * as T from './vendor/three.module.min.js'
import {model,place} from './school-props.js'
import {sampleScalar} from './story-curves.js'
import {release} from './packet.js'
import {effect} from './sound.js'

const lift='f02_heavyWeightLift_00'
export function weightArt({settings,source,actor,root,canvas}){
  const part=source.data.weight
  if(!part)return
  const body=model(source,root,part.model)
  body.name='Heavy Weight'
  const hand=new T.Group(),grip=settings.hands[1],anchor=new T.Group()
  hand.matrixAutoUpdate=false
  hand.matrix.set(...grip.offset)
  actor.joint(grip.joint).add(hand)
  root.add(anchor)
  let current,time=0,drop,eventActive=false
  const duration=source.data.poses[0].clips[lift][0]
  function animate(parent,name,t){
    if(body.parent!==parent)parent.add(body)
    const c=part.clips[name]
    body.position.set(sampleScalar(c[0],t),sampleScalar(c[1],t),sampleScalar(c[2],t))
    body.quaternion.set(sampleScalar(c[3],t),sampleScalar(c[4],t),sampleScalar(c[5],t),sampleScalar(c[6],t)).normalize()
  }
  function sync(item){
    const previous=current
    current=item
    if(eventActive)return
    // Stationary movement is cached. Switch poses on pickup/drop as well.
    if(previous?.lifting&&!item.lifting||previous?.held&&!item.held&&canvas.dataset.clip===previous.idle){
      actor.play(item.idle,previous.lifting?0:.2)
      canvas.dataset.clip=item.idle
    }
    body.visible=item.active||item.held||item.lifting
    if(!body.visible)return
    if(item.lifting){
      drop=null
      time=item.time
      animate(actor.root,'Weight_liftUp_00',time)
    }else if(item.held){
      drop=null
      if(body.parent!==hand)hand.add(body)
      body.position.fromArray(item.hold)
      const [x,y,z]=item.turn,k=Math.PI/180
      body.rotation.set(x*k,y*k,z*k,'YXZ')
    }else{
      const to=new T.Vector3(...item.at)
      if(drop?.to.equals(to))return
      const end=new T.Quaternion().setFromAxisAngle(new T.Vector3(0,1,0),item.yaw)
      if(body.parent===hand||body.parent===actor.root){
        root.attach(body)
        const from=body.position.clone(),start=body.quaternion.clone()
        const delay=Math.sqrt(Math.max(.01,2*(from.y-to.y)/9.81))
        drop={from,to,start,end,delay,age:0}
        effect('drop',{at:item.at,delay})
      }else{
        if(body.parent!==root)root.add(body)
        body.position.copy(to)
        body.quaternion.copy(end)
      }
    }
  }
  function tick(dt){
    if(eventActive)return
    if(current?.lifting)animate(actor.root,'Weight_liftUp_00',time+=dt)
    if(drop&&drop.age<drop.delay){
      const t=Math.min(1,(drop.age+=dt)/drop.delay)
      body.position.lerpVectors(drop.from,drop.to,t)
      body.position.y=T.MathUtils.lerp(drop.from.y,drop.to.y,t*t)
      body.quaternion.slerpQuaternions(drop.start,drop.end,t)
    }
  }

  // The pool sequence reuses this same object and takes ownership at 1s.
  function event(state){
    const previous=eventActive
    eventActive=!!state
    if(state){
      drop=null
      place(anchor,state.at)
      animate(anchor,state.clip,state.time)
      body.visible=true
    }else if(previous&&current)sync(current)
    return previous!==eventActive
  }
  function dispose(){
    body.removeFromParent()
    hand.removeFromParent()
    anchor.removeFromParent()
    release(body)
  }
  function flight(frame){
    if(eventActive||current?.held||current?.lifting)return
    if(!frame){if(current)sync(current);return}
    drop=null
    if(body.parent!==root)root.add(body)
    body.visible=!!frame[4]
    body.position.fromArray(frame)
    body.rotation.set(0,frame[3],0)
  }
  return {sync,tick,event,flight,dispose,duration,lift}
}
