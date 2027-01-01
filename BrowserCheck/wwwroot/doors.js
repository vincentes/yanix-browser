import {placeCollider} from './collision.js'
import {effect} from './sound.js'
import * as T from './vendor/three.module.min.js'

// The serialized BoxCollider on DoorOpening is resized by DoorOpenerScript.
// Its local X spans the opening. StudentController has radius .1 and its
// vertical axis runs from .2 to 1.55 above the foot.
function doorway(m){
  if(!m)return null
  const x=Math.hypot(m[0],m[8]),z=Math.hypot(m[2],m[10])
  if(!x||!z)return null
  const a=m[0]/x,b=m[8]/x,w=x*.5,d=z*.5,h=Math.abs(m[5])*.5
  const u=p=>(p.x-m[3])*a+(p.z-m[11])*b
  const v=p=>(p.z-m[11])*a-(p.x-m[3])*b
  return {
    occupied(p){
      const dy=Math.max(0,m[7]-h-p.y-1.55,p.y+.2-m[7]-h)
      if(dy>.1)return false
      const dx=Math.max(0,Math.abs(u(p))-w)
      const dz=Math.max(0,Math.abs(v(p))-d)
      return dx*dx+dy*dy+dz*dz<=.01
    },
    crosses(p,step,reach=1){
      const y=m[7]-p.y
      if(y>1.75+h||y<-h)return false
      const z=v(p),dz=step.z*a-step.x*b
      if(Math.abs(dz)<1e-5||Math.abs(z)>reach||z*dz>0)return false
      const t=-z/dz
      return t*Math.hypot(step.x,step.z)<=reach+.1&& Math.abs(u(p)+t*(step.x*a+step.z*b))<=w+.05
    }
  }
}

function panel(source,swing) {
  const nodes=new Map(),colliders=new Map()
  const moved=new T.Matrix4()
  const pivot=new T.Matrix4().set(...source.pivot)
  const inverse=pivot.clone().invert()
  const matrix=new T.Matrix4(),turn=new T.Matrix4()
  const axis=new T.Vector3()
  function apply(o,base){
    o.matrix.multiplyMatrices(matrix,base)
    o.matrixWorldNeedsUpdate=true
  }
  function place(rest,box){
    // Always transform the closed pose. Reversing a door or loading a
    // partially open one cannot accumulate errors in the hit volume.
    placeCollider(null,box,moved.multiplyMatrices(matrix,rest).elements)
  }
  return {
    bind(box){
      colliders.set(box,new T.Matrix4().set(...box.m))
      box.layer=26
    },
    attach(o){
      nodes.set(o,o.matrix.clone())
      apply(o,nodes.get(o))
      o.userData.unregister=()=>nodes.delete(o)
    },
    move(x,z,degrees){
      const dx=x-(source.bakedX??source.position[0]),dz=z-source.position[2],m=source.parent
      axis.set(m[0]*dx+m[2]*dz,m[4]*dx+m[6]*dz,m[8]*dx+m[10]*dz)
      turn.makeRotationY(T.MathUtils.degToRad(degrees))
      matrix.makeTranslation(axis.x,axis.y,axis.z).multiply(pivot).multiply(turn).multiply(inverse)
      nodes.forEach((base,o)=>apply(o,base))
      colliders.forEach(place)
      const travel=swing?Math.abs(T.MathUtils.euclideanModulo(degrees+180,360)-180):Math.abs(x-source.position[0])
      return Math.min(1,travel/(source.travel||(swing?90:1)))
    }
  }
}
// The gate at the edge of the grounds opens on approach. It is not a
// prompted door and has no state in the saved list of classroom doors.
function emergencyGate(exit,boxes,joints,portals){
  const {id,pivot,at:[x,y,z]}=exit
  const leaf=boxes.find(b=>b.id===id)
  if(!leaf)return
  const joint=panel({pivot,parent:pivot,position:[0,0,0]},true)
  joint.bind(leaf)
  joints.set(id,joint)
  const portal=leaf.acousticDoor={center:{x,y:leaf.y,z},aperture:0}
  portals.push(portal)
  let linger=0,angle=0
  const inTrigger=p=>!p.finished&&Math.abs(p.x-x)<1.5&&Math.abs(p.z-z)<1.5&&Math.abs(p.y-y)<1.5
  return (dt,people,player)=>{
    linger=people.some(inTrigger)?1:Math.max(0,linger-dt)
    const nearby=player&&Math.hypot(player.x-x,player.y-y,player.z-z)<2
    const target=nearby||linger>0?90:0
    if(angle===target)return
    angle+=(target-angle)*Math.min(1,dt*10)
    if(Math.abs(angle-target)<.01)angle=target
    portal.aperture=joint.move(0,0,angle)
    return leaf
  }
}

export function doors(definitions,boxes,call,canvas,classic=false,exit){
  const byKey=new Map(),joints=new Map(),animated=new Set(),portals=[]
  for(const data of definitions){
    const alt=data.alternative
    const input=alt?.era===(classic?2:1)?{...data,...alt}:data
    const door={...input,parts:[],colliders:[],trigger:doorway(input.opener),reach:1}
    const [x,y,z]=input.at
    door.portal={aperture:Number(!!input.opened),center:{x,y:y+1.2,z}}
    portals.push(door.portal)
    byKey.set(input.key,door)
    for(const part of input.panels){
      const joint=panel(part,input.swing)
      door.parts.push(joint)
      for(const id of part.ids){
        joints.set(id,joint)
        for(const b of boxes)if(b.id===id){
          joint.bind(b)
          b.disabled=input.opened
          b.acousticDoor=door.portal
          door.colliders.push(b)
          if(door.swing)door.reach=Math.max(door.reach,2*Math.max(b.w,b.d)+.25)
        }
      }
      if(part.bakedX!=null)joint.move(part.position[0],part.position[2],0)
    }
  }
  function pose(door,frames,finished){
    if(frames.length!==door.parts.length*3)return
    let aperture=0
    door.parts.forEach((joint,i)=>{
      const part=door.panels[i]
      // A checkpoint saved before the fix may still have a closed slider
      // at its baked position. Never override an in-flight animation.
      const x=finished&&!door.opened&&part.bakedX!=null?part.position[0]:frames[i*3]
      aperture+=joint.move(x,frames[i*3+1],frames[i*3+2])
    })
    door.portal.aperture=finished?Number(door.opened):aperture/door.parts.length
  }
  function use(door,pos,npc=0){
    if(door.inactive||door.locked||!npc&&door.trapped)return
    const [opened,locked]=call('Door',door.key,npc,pos.x,pos.y,pos.z)
    if(!locked&&!!opened===!!door.opened)return
    if(!locked)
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
    let best,dist=1
    for(const d of byKey.values()){
      const [x,y,z]=d.at
      if(d.inactive||Math.abs(pos.y-y)>1.45)continue
      const n=Math.hypot(pos.x-x,pos.z-z)
      if(n>=dist)continue
      best=d;dist=n
    }
    if(!best||best.trapped)return
    const verb=best.locked?'Locked':best.opened?'Close':'Open'
    const name=best.name.trim()
    return {room:name,caption:verb,at:[best.at[0],best.at[1]+1,best.at[2]],label:verb+(name?'  '+name:' door'),distance:dist,locked:best.locked,action:()=>use(best,pos)}
  }
  const gate=exit&&emergencyGate(exit,boxes,joints,portals)
  let timer=0
  function update(dt,people,player){
    timer-=dt
    if(timer<=0){
      timer=.05
      for(const d of byKey.values()){
        if(d.inactive||d.opened||d.locked||!d.trigger)continue
        const [x,y,z]=d.at
        for(const p of people){
          if(p.finished||Math.abs(p.x-x)>3||Math.abs(p.z-z)>3||Math.abs(p.y-y)>2)continue
          if(!d.trigger.occupied(p))continue
          use(d,p,p.info.id)
          break
        }
      }
    }
    const moved=gate?.(dt,people,player)
    if(!animated.size&&!moved)return false
    const changed=moved?[moved]:[]
    if(!animated.size)return changed
    for(const [key,finished,open,frames] of call('Panels',dt)){
      const d=byKey.get(key)
      if(!d)continue
      d.opened=!!open
      pose(d,frames,finished)
      // A moving leaf can contact a stationary player before it settles.
      changed.push(...d.colliders)
      if(finished){
        d.colliders.forEach(b=>b.disabled=!!open)
        animated.delete(d)
      }
    }
    canvas.dataset.opened=[...byKey.values()].filter(d=>d.opened).length
    return changed.length?changed:false
  }
  function sync(key){
    const door=byKey.get(key)
    if(!door)return
    animated.add(door)
    door.colliders.forEach(box=>box.disabled=true)
  }
  // In guided movement leave room for a swing toward the player, including
  // the distance covered by one delayed frame. Manual prompt range and NPC
  // triggers still use their original distances.
  function range(d,advance){
    return d.swing&&!d.locked&&!d.trapped?Math.min(2,d.reach+advance):1
  }
  function ahead(pos,step,advance=0){
    for(const d of byKey.values()){
      if(d.opened||!d.trigger?.crosses(pos,step,range(d,advance)))continue
      if(d.inactive||d.locked||d.trapped)return false
      use(d,pos)
      return !!d.opened
    }
    return true
  }
  function opening(pos,step,advance=0){
    for(const door of animated){
      const clear=door.swing ? .88 : .4
      if(door.opened&&door.colliders.length&&door.portal.aperture<clear&&
          door.trigger?.crosses(pos,step,range(door,advance)))return true
    }
    return false
  }
  function restore(states){
    animated.clear()
    for(const [id,opened,locked,frames,moving] of states){
      const door=byKey.get(id)
      if(!door||door.inactive)continue
      door.opened=!!opened
      door.portal.aperture=Number(!!opened)
      door.locked=!!locked
      if(moving)animated.add(door)
      door.colliders.forEach(b=>b.disabled=door.opened||moving)
      pose(door,frames,!moving)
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
  return {joints,portals,nearest,update,sync,ahead,opening,restore,lock,traps}
}
