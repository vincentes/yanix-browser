import {effect} from './sound.js'
import * as T from './vendor/three.module.min.js'

function panel(source) {
  const nodes=new Map()
  const pivot=new T.Matrix4().set(...source.pivot)
  const inverse=pivot.clone().invert()
  const matrix=new T.Matrix4(),turn=new T.Matrix4()
  const axis=new T.Vector3()
  function apply(o,base){
    o.matrix.multiplyMatrices(matrix,base)
    o.matrixWorldNeedsUpdate=true
  }
  return {
    attach(o){
      nodes.set(o,o.matrix.clone())
      apply(o,nodes.get(o))
      o.userData.unregister=()=>nodes.delete(o)
    },
    move(x,z,degrees){
      const dx=x-source.position[0],dz=z-source.position[2],m=source.parent
      axis.set(m[0]*dx+m[2]*dz,m[4]*dx+m[6]*dz,m[8]*dx+m[10]*dz)
      turn.makeRotationY(T.MathUtils.degToRad(degrees))
      matrix.makeTranslation(axis.x,axis.y,axis.z).multiply(pivot).multiply(turn).multiply(inverse)
      nodes.forEach((base,o)=>apply(o,base))
    }
  }
}
export function doors(definitions,boxes,call,canvas){
  const byKey=new Map(),joints=new Map(),animated=new Set(),portals=[]
  for(const input of definitions){
    const door={...input,parts:[],colliders:[]}
    const [x,y,z]=input.at
    door.portal={aperture:Number(!!input.opened),center:{x,y:y+1.2,z}}
    portals.push(door.portal)
    byKey.set(input.key,door)
    for(const part of input.panels){
      const joint=panel(part)
      door.parts.push(joint)
      for(const id of part.ids){
        joints.set(id,joint)
        for(const b of boxes)if(b.id===id){
          b.disabled=input.opened
          b.acousticDoor=door.portal
          door.colliders.push(b)
        }
      }
    }
  }
  function use(door,pos,npc=0){
    if(door.locked||!npc&&door.trapped)return
    const [opened,locked]=call('Door',door.key,npc,pos.x,pos.y,pos.z)
    if(!locked&&!!opened!==!!door.opened)
      effect('door',{at:door.at,portal:door.portal,opened,swing:door.swing,npc})
    door.opened=!!opened
    door.locked=!!locked
    if(!locked){
      animated.add(door)
      door.colliders.forEach(b=>b.disabled=true)
    }
    if(!npc)canvas.dataset.door=locked?'locked':opened?'open':'closed'
  }
  function nearest(pos){
    let best,dist=1.85
    for(const d of byKey.values()){
      const [x,y,z]=d.at
      const n=Math.hypot(pos.x-x,pos.y-y,pos.z-z)
      if(n>=dist)continue
      best=d;dist=n
    }
    if(!best||best.trapped)return
    const verb=best.locked?'Locked':best.opened?'Close':'Open'
    const name=best.name.trim()
    return {room:name,caption:verb,at:[best.at[0],best.at[1]+1,best.at[2]],label:verb+(name?'  '+name:' door'),distance:dist,locked:best.locked,action:()=>use(best,pos)}
  }
  let timer=0
  function update(dt,people){
    timer-=dt
    if(timer<=0){
      timer=.16
      for(const d of byKey.values()){
        if(d.opened||d.locked||animated.has(d))continue
        const [x,y,z]=d.at
        for(const p of people){
          if(p.finished || Math.abs(p.x-x)>1.2 || Math.abs(p.z-z)>1.2 || Math.abs(p.y-y)>1.25)continue
          if(p.role!=='walk'&&p.role!=='run'&&p.role!=='PlateWalkAnim')continue
          use(d,p,p.info.id)
          break
        }
      }
    }
    if(!animated.size)return
    for(const [key,finished,open,frames] of call('Panels',dt)){
      const d=byKey.get(key)
      if(!d)continue
      d.opened=!!open
      d.portal.aperture=finished?Number(!!open):T.MathUtils.damp(d.portal.aperture,Number(!!open),5.2,dt)
      d.parts.forEach((joint,i)=>joint.move(frames[i*3],frames[i*3+1],frames[i*3+2]))
      if(finished){
        d.colliders.forEach(b=>b.disabled=!!open)
        animated.delete(d)
      }
    }
    canvas.dataset.opened=[...byKey.values()].filter(d=>d.opened).length
  }
  function sync(key){const door=byKey.get(key);if(door)animated.add(door)}
  function ahead(pos,step){
    for(const d of byKey.values()){
      if(d.opened||d.locked||animated.has(d))continue
      const [x,y,z]=d.at
      if(Math.abs(pos.y-y)>1.4 || Math.hypot(x-pos.x,z-pos.z)>1.55)continue
      if((x-pos.x)*step.x+(z-pos.z)*step.z>0)use(d,pos)
    }
  }
  function restore(states){
    animated.clear()
    for(const [id,opened,locked,frames,moving] of states){
      const door=byKey.get(id)
      if(!door)continue
      door.opened=!!opened
      door.portal.aperture=Number(!!opened)
      door.locked=!!locked
      if(moving)animated.add(door)
      door.colliders.forEach(b=>b.disabled=door.opened||moving)
      if(frames.length===3*door.parts.length){
        door.parts.forEach((joint,i)=>joint.move(frames[i*3],frames[i*3+1],frames[i*3+2]))
      }
    }
    canvas.dataset.opened=[...byKey.values()].filter(d=>d.opened).length
  }
  function lock(id,value){
    const door=byKey.get(id)
    if(door)door.locked=value
  }
  function traps(ids){
    for(const door of byKey.values())door.trapped=ids.includes(door.key)
  }
  return {joints,portals,nearest,update,sync,ahead,restore,lock,traps}
}
