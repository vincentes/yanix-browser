import * as T from './vendor/three.module.min.js'
import {model} from './school-props.js'
import {release} from './packet.js'
import {effect} from './sound.js'

export function poolSignArt({settings,source,actor,root,classic}){
  const art=source.data.poolSign
  if(!art)return
  const sign=model(source,root,classic?art.classic:art.modern)
  sign.name='Pool Closure Sign'
  const grip=settings.hands[0],hand=new T.Group()
  hand.matrixAutoUpdate=false
  hand.matrix.set(...grip.offset)
  actor.joint(grip.joint).add(hand)
  // The pivot is at the foot of the sign. A failed attempt leaves the
  // original 90 degree rotation, with the broad side resting on the ground.
  sign.geometry.computeBoundingBox()
  const rest=sign.geometry.boundingBox.max.z*sign.scale.z
  let dropping
  function sync(item){
    sign.visible=item.active||item.held||item.closed
    if(!sign.visible)return
    if(item.held){
      dropping=null
      if(sign.parent!==hand)hand.add(sign)
      sign.position.fromArray(item.hold)
      const [x,y,z]=item.turn,k=Math.PI/180
      sign.rotation.set(x*k,y*k,z*k,'YXZ')
      return
    }
    const target=new T.Vector3(...item.at)
    const rotation=new T.Quaternion()
    if(item.placed&&!item.closed){
      rotation.setFromAxisAngle(new T.Vector3(1,0,0),Math.PI/2)
      target.y+=rest
    }else rotation.setFromAxisAngle(new T.Vector3(0,1,0),item.yaw)
    if(dropping?.target.equals(target))return
    if(sign.parent===hand){
      root.attach(sign)
      if(item.closed){
        effect('drop',{at:item.at,delay:0})
      }else{
        const start=sign.position.clone(),angle=sign.quaternion.clone()
        const delay=Math.sqrt(Math.max(.01,2*(start.y-target.y)/9.81))
        dropping={start,angle,target,rotation,delay,time:0}
        effect('drop',{at:item.at,delay})
        return
      }
    }
    dropping=null
    sign.position.copy(target)
    sign.quaternion.copy(rotation)
  }
  function tick(dt){
    if(!dropping)return
    const {start,angle,target,rotation,delay}=dropping
    const t=Math.min(1,(dropping.time+=dt)/delay)
    sign.position.lerpVectors(start,target,t)
    sign.position.y=T.MathUtils.lerp(start.y,target.y,t*t)
    sign.quaternion.slerpQuaternions(angle,rotation,t)
    if(t===1)dropping=null
  }
  function point(){
    const pos=sign.getWorldPosition(new T.Vector3())
    return [pos.x,pos.y,-pos.z]
  }
  function dispose(){
    sign.removeFromParent()
    hand.removeFromParent()
    release(sign)
  }
  return {sync,tick,point,dispose}
}
