import * as T from './vendor/three.module.min.js'
import {model,local} from './school-props.js'
import {release} from './packet.js'
import {particleSystems} from './arcade-particles.js'

const rad=Math.PI/180

function held(object,parent,{hold,turn}){
  if(object.parent!==parent)parent.add(object)
  object.position.fromArray(hold)
  object.rotation.set(turn[0]*rad,turn[1]*rad,turn[2]*rad,'YXZ')
}

export function vendingArt({settings,root,actor,source}){
  const data=source.data.vending
  if(!data)return
  const grip=settings.hands[0],hand=new T.Group()
  hand.matrixAutoUpdate=false
  hand.matrix.set(...grip.offset)
  actor.joint(grip.joint).add(hand)
  const floor=new Map(),eating=new Map(),streams=new Map()
  const water=new T.Group()
  root.add(water)
  const draw=particleSystems({root:water,source,data})
  const origin=new T.Group(),nozzle=local(origin,data.stream)
  const point=new T.Vector3(),angle=new T.Quaternion(),scale=new T.Vector3()
  const inverse=new T.Matrix4()
  const discard=object=>{
    object.removeFromParent()
    release(object)
  }

  function sync(items){
    for(const [id,entry] of floor){
      if(items.some(item=>item.id===id&&item.stock===entry.stock))continue
      discard(entry.object)
      floor.delete(id)
    }
    for(const item of items){
      const {id,stock,at,yaw,carried}=item
      const part=data.stock[stock]
      let entry=floor.get(id)
      const fresh=!entry
      if(fresh){
        const object=model(source,root,part)
        object.name=part.id+' '+item.name
        entry={stock,object}
        floor.set(id,entry)
      }
      const {object}=entry
      if(carried){
        entry.drop=null
        held(object,hand,item)
        continue
      }
      const falling=object.parent===hand
      if(!fresh&&!falling)continue
      if(falling){
        object.updateWorldMatrix(true,false)
        root.updateWorldMatrix(true,false)
        inverse.copy(root.matrixWorld).invert().multiply(object.matrixWorld)
        root.add(object)
        inverse.decompose(object.position,object.quaternion,object.scale)
      }else{
        object.position.fromArray(item.spout??at)
        object.rotation.set(0,yaw,Math.PI/2,'YXZ')
      }
      const rest=new T.Matrix4().makeRotationY(yaw).setPosition(...at)
      rest.multiply(new T.Matrix4().set(...part.rest)).decompose(point,angle,scale)
      const delta=Math.max(0,object.position.y-point.y)
      entry.drop={age:0,time:Math.max(.08,Math.sqrt(2*delta/9.81)),from:object.position.clone(),
        to:point.clone(),begin:object.quaternion.clone(),end:angle.clone()}
    }
  }

  function tick(dt){
    for(const entry of floor.values()){
      const d=entry.drop
      if(!d)continue
      const t=Math.min(1,(d.age+=dt)/d.time)
      entry.object.position.lerpVectors(d.from,d.to,t)
      entry.object.position.y=T.MathUtils.lerp(d.from.y,d.to.y,t*t)
      entry.object.quaternion.slerpQuaternions(d.begin,d.end,t)
      if(t===1)entry.drop=null
    }
    if(!streams.size)return
    const particles=[]
    for(const [key,frame] of streams){
      frame.age+=dt
      const spec=data.particles[frame.id]
      if(frame.age>spec.duration+spec.life)streams.delete(key)
      else particles.push(frame)
    }
    draw({particles})
  }

  function students(crowd){
    for(const [p,arm] of eating){
      if(p.staging?.snack?.hold&&!p.finished&&p.rig===arm.rig)continue
      discard(arm.mount)
      eating.delete(p)
    }
    for(const p of crowd.people){
      const snack=p.staging?.snack
      if(!snack||p.finished)continue
      if(snack.water&&!streams.has(snack.water)&&data.particles[data.particle]){
        origin.position.fromArray(snack.at)
        origin.rotation.y=snack.yaw
        nozzle.updateWorldMatrix(true,false)
        nozzle.matrixWorld.decompose(point,angle,scale)
        streams.set(snack.water,{id:data.particle,serial:snack.water,age:Math.max(0,snack.age),
          p:[...point.toArray(),...angle.toArray(),...scale.toArray()]})
      }
      if(!snack.hold||!p.rig||eating.has(p))continue
      const {joint,pose}=data.hands[Number(p.info.male)]
      const node=p.rig.bones[p.proto.bones.findIndex(b=>b[1].endsWith('/'+joint))]
      if(!node)continue
      const mount=local(node,pose)
      const object=model(source,mount,data.stock.opened)
      object.name='OpenChipBag'
      held(object,mount,snack)
      eating.set(p,{mount,rig:p.rig})
    }
  }

  function dispose(){
    for(const entry of floor.values())discard(entry.object)
    for(const arm of eating.values())discard(arm.mount)
    discard(water)
    hand.removeFromParent()
  }
  return {sync,tick,students,dispose}
}
