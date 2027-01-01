import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {model} from './school-props.js'
import {release} from './packet.js'

const rad=Math.PI/180
const scratchPosition=new T.Vector3()
const scratchScale=new T.Vector3(1,1,1)
const upright=new T.Euler(0,0,0,'YXZ')
const angle=new T.Quaternion()
const origin=new T.Matrix4()

export function wearArt({settings,root,actor,source,classic,canvas}){
  const art=source.data.wear
  if(!art)return
  const mounts=new Map(),clothes=new Map()
  const head=actor.joint('Head'),hips=actor.joint('Hips')
  const grip=settings.hands[0],hand=new T.Group()
  hand.matrixAutoUpdate=false
  hand.matrix.set(...grip.offset)
  actor.joint(grip.joint).add(hand)
  let hood,covered=false

  function draw(part,parent){
    const node=model(source,parent,part,{texture:part.texture})
    for(const child of part.children??[])draw(child,node)
    return node
  }
  function mount(item){
    const part=art.parts[item.id]
    const rig=part.rig?makeRig(source,part.rig):null
    const body=rig?.root??draw(part,root)
    body.name='Gear '+item.id
    body.position.set(0,0,0)
    body.quaternion.identity()
    const rest=new T.Matrix4()
    if(part.rest)rest.set(...part.rest).scale(body.scale)
    else if(!rig){
      const bounds=new T.Box3().setFromObject(body,true)
      rest.makeTranslation(0,.001-bounds.min.y,0)
    }
    const entry={body,rig,rest,home:new T.Matrix4().set(...settings.props[item.id].pivot)}
    mounts.set(item.id,entry)
    return entry
  }
  function outfit(key){
    if(!clothes.has(key)){
      const n=actor.meshes.length
      actor.accessory(source,art[key])
      clothes.set(key,actor.meshes.slice(n))
    }
    for(const mesh of clothes.get(key))mesh.visible=true
  }
  function dress(bag,gloves){
    for(const parts of clothes.values())for(const mesh of parts)mesh.visible=false
    const coat=!!gloves&&gloves.name!=='SilkGloves'
    if(coat!==covered){
      actor.meshes[0].visible=actor.meshes[1].visible=!coat
      covered=coat
    }
    if(coat){
      outfit(gloves.name==='Raincoat'?'coat':'robe')
      outfit('exposed')
      if(!hood){
        hood=makeRig(source,art.hair[Number(!!classic)])
        head.add(hood.root)
      }
    }else if(gloves)outfit(bag.sleeves?'sleeves':'gloves')
    if(hood)hood.root.visible=coat
  }

  function sync(bag){
    let gloves
    for(const item of bag.wear){
      const entry=mounts.get(item.id)??mount(item)
      const {body,home,rest,rig}=entry
      if(item.worn&&item.kind==='GloveScript')gloves=item
      body.visible=item.active
      if(!item.active){
        entry.drop=null
        continue
      }
      if(item.worn||item.held){
        const parent=item.held?hand:rig?hips:head
        if(body.parent!==parent)parent.add(body)
        body.position.fromArray(item.held?item.hold:item.point)
        if(item.held){
          const [x,y,z]=item.turn
          body.rotation.set(x*rad,y*rad,z*rad,'YXZ')
        }else body.quaternion.identity()
        entry.drop=null
      }else if(!item.placed){
        if(body.parent!==root)root.add(body)
        home.decompose(body.position,body.quaternion,body.scale)
        entry.drop=null
      }else{
        // Settle onto the nav surface from the actual hand, head or hips.
        const point=new T.Vector3(...item.at)
        if(entry.drop?.point.equals(point))continue
        const target=new T.Matrix4().makeRotationY(item.yaw).setPosition(point).multiply(rest)
        const falling=body.parent&&body.parent!==root
        if(falling){
          root.attach(body)
          const from=body.position.clone(),start=body.quaternion.clone()
          const to=new T.Vector3(),end=new T.Quaternion()
          target.decompose(to,end,body.scale)
          entry.drop={point,from,to,start,end,time:Math.sqrt(Math.max(.01,2*(from.y-to.y)/9.81)),age:0}
        }else{
          if(body.parent!==root)root.add(body)
          target.decompose(body.position,body.quaternion,body.scale)
        }
      }
    }
    dress(bag,gloves)
  }

  function tick(dt){
    if(covered)hood.update(dt)
    for(const {body,rig,drop} of mounts.values()){
      if(!body.visible)continue
      if(drop&&drop.age<drop.time){
        const t=Math.min(1,(drop.age+=dt)/drop.time)
        body.position.lerpVectors(drop.from,drop.to,t)
        body.position.y=T.MathUtils.lerp(drop.from.y,drop.to.y,t*t)
        body.quaternion.slerpQuaternions(drop.start,drop.end,t)
      }
      if(!rig)continue
      if(body.parent===hips){
        // CardboardBoxScript.Update cancels world pitch while upright.
        body.quaternion.identity()
        if(canvas.dataset.stance!=='2'){
          hips.updateWorldMatrix(true,false)
          root.updateWorldMatrix(true,false)
          origin.copy(root.matrixWorld).invert().multiply(hips.matrixWorld)
          origin.decompose(scratchPosition,angle,scratchScale)
          upright.setFromQuaternion(angle,'YXZ')
          upright.x=0
          body.quaternion.setFromEuler(upright).premultiply(angle.invert())
        }
      }
      rig.update(dt)
    }
  }
  function dispose(){
    for(const {body,rig} of mounts.values()){
      body.removeFromParent()
      if(rig)rig.dispose()
      else release(body)
    }
    hand.removeFromParent()
    hood?.root.removeFromParent()
    hood?.dispose()
  }
  return {sync,tick,dispose,duration:source.data.poses[0].clips.f02_removeGloves_00[0]}
}
