import * as T from './vendor/three.module.min.js'
import {model,local} from './school-props.js'
import {release} from './packet.js'

const rad=Math.PI/180
function rotate(x,y,z){
  return new T.Matrix4().makeRotationFromEuler(new T.Euler(x*rad,y*rad,z*rad,'YXZ'))
}
function pose(position,angles,scale){
  return rotate(...angles).scale(new T.Vector3(...scale)).setPosition(...position)
}

// The bag, lid and its contents keep one hierarchy while the owner moves
// between school cells. Static renderers are suppressed at cell load.
export function storageArt({settings,items,root,actor,source}){
  const art=source.data.storage
  const mounts=new Map()
  const link=({joint,pose})=>local(actor.joint(joint),pose)
  const shoulder=link(art.shoulder),back=link(art.back)
  const hand=new T.Group()
  const grip=settings.hands[0]
  hand.matrixAutoUpdate=false
  hand.matrix.set(...grip.offset)
  actor.joint(grip.joint).add(hand)

  function mount(item){
    const {id,kind}=item
    const data=item.classic?art.classic:art[kind]
    const scale=data.local[3]
    const group=new T.Group()
    const body=model(source,group,data,data===art.classic?{texture:art.texture}:{})
    body.position.set(0,0,0)
    body.quaternion.identity()
    body.scale.setScalar(1)
    group.matrixAutoUpdate=false
    group.name='Storage '+id
    const start=new T.Matrix4().set(...settings.props[id].pivot)
    let parent=back,held=new T.Matrix4(),lid,spot,rest
    if(kind==='case'){
      model(source,body,art.shell)
      lid=model(source,body,art.lid)
      spot=local(lid,art.weaponSpot.local)
      const bounds=new T.Box3().setFromObject(body,true)
      rest=new T.Matrix4().makeTranslation(0,.001-bounds.min.y,0)
    }else{
      rest=new T.Matrix4().set(...data.rest).scale(new T.Vector3(...scale))
      if(kind==='foil'){
        parent=hand
        held=pose(item.hold,item.turn,scale)
      }else if(kind==='book')parent=shoulder
      else{
        held=pose([0,0,0],[90,-154,0],scale)
        spot=local(body,(kind==='abc'?art.abcSpot:art.spot).local)
      }
    }
    mounts.set(id,{group,start,lid,spot,held,rest,parent})
  }
  for(const item of items)mount(item)
  function move(obj,parent,matrix){
    if(obj.parent!==parent)parent.add(obj)
    obj.matrix.copy(matrix)
    obj.matrixWorldNeedsUpdate=true
  }
  function sync(storage){
    const tools=new Map()
    for(const item of storage){
      const {id,at,yaw,worn,carrying,active,placed,tool}=item
      const info=mounts.get(id)
      const {group,start,parent,held,rest}=info
      group.visible=active
      info.open=item.open
      if(tool)tools.set(tool,item)
      if(worn||carrying){
        info.fall=null
        move(group,parent,held)
      }else if(!placed){
        info.fall=null
        move(group,root,start)
      }else{
        const point=new T.Vector3(...at)
        if(info.fall?.point.equals(point))continue
        const target=new T.Matrix4().makeRotationY(yaw).setPosition(point).multiply(rest)
        if(group.parent===parent&&group.visible){
          group.updateWorldMatrix(true,false)
          root.updateWorldMatrix(true,false)
          const begin=root.matrixWorld.clone().invert().multiply(group.matrixWorld)
          const from=new T.Vector3(),to=new T.Vector3(),a=new T.Quaternion(),b=new T.Quaternion()
          begin.decompose(from,a,group.scale)
          target.decompose(to,b,group.scale)
          const time=Math.sqrt(2*Math.max(.01,from.y-to.y)/9.81)
          info.fall={a,b,from,to,time,age:0,point,target}
          move(group,root,begin)
        }else move(group,root,target)
      }
    }
    return tools
  }
  function conceal(item,object){
    if(!object||!item)return
    const {spot}=mounts.get(item.id)
    let position=[0,.29,0],angles=[90,0,0],scale=[.33333,.5,.5]
    if(item.kind==='case'){
      position=[0,0,0];angles=[0,0,0];scale=[1,.425,1]
      if(item.weapon===31){position=[0,-.185,1];angles=[0,-7.5,0]}
      else if(item.weapon===46){angles=[0,0,90];scale=[1,1,1]}
      else if(item.type===9){position=[0,-.09,.3];angles=[5,0,0]}
    }else if(item.weapon===23){
      position=[-.05,.25,.0066666];angles=[-90,0,0];scale=[.5,.5,1]
    }else if(item.weapon===25)scale=[.23,.23,.23]
    else if(item.type!==2&&item.type!==3)return
    move(object,spot,pose(position,angles,scale))
    object.visible=true
  }
  function tick(dt){
    for(const m of mounts.values()){
      if(m.lid)m.lid.rotation.z+=((m.open?Math.PI/2:0)-m.lid.rotation.z)*Math.min(1,dt*10)
      const f=m.fall
      if(!f)continue
      const t=Math.min(1,(f.age+=dt)/f.time),g=m.group
      g.position.lerpVectors(f.from,f.to,t)
      g.position.y=T.MathUtils.lerp(f.from.y,f.to.y,t*t)
      g.quaternion.slerpQuaternions(f.a,f.b,t)
      g.updateMatrix()
      if(t===1){move(g,root,f.target);m.fall=null}
    }
  }
  function dispose(){
    for(const {group} of mounts.values()){
      group.removeFromParent()
      release(group)
    }
    for(const node of [shoulder,back,hand])node.removeFromParent()
  }
  return {sync,tick,conceal,dispose}
}
