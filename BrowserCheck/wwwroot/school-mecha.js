import * as T from './vendor/three.module.min.js'
import {pickupReach} from './school-item-physics.js'

export const vehicleShape={radius:.8,bottom:.05,top:1.95,step:.08}
const commands={KeyF:'X',ControlLeft:'RB',ControlRight:'RB',KeyT:'LS',KeyC:'RS',KeyQ:'RS',KeyE:'RS'}
const directions=/^(Key[WASD]|ShiftLeft|ShiftRight|TouchRun|Arrow(Up|Right|Down|Left))$/

// Retain the scene's oriented colliders. Don't use a flat walkability mask
// for airborne objects, as it would absorb shots over low furniture.
export function mechaWalls(boxes){
  return boxes.filter(o=>!o.disabled&&!o.acousticDoor&&o.id!==46483&&![2,8,9,13,17].includes(o.layer))
    .flatMap(({x,y,z,a,b,w,d,dy})=>[x,y,z,a,b,w,d,dy])
}

export function schoolMecha({canvas,call,level,notify,apply,geometry,mount,dismount,handling,joint}){
  const cover=handling.fixtures[handling.mecha.tarp.tid].ids
  const body=handling.fixtures[handling.mecha.vehicle.tid].ids
  function reach(pos,option){
    // Raycast to the handle, omitting only the object's own collision
    // surfaces. Its scene origin sits behind the cover and at floor level.
    const [x,y,z]=option.at
    return pickupReach(geometry(),pos,{at:[x,y+1,z],distance:option.range},[...cover,...body])
  }
  const exterior=[handling.mecha.vehicle,...handling.mecha.wheels].flatMap(v=>handling.fixtures[v.tid].ids)
  let inside=false
  // The normal on-foot camera can fit inside the rear turret. At a wall
  // use the pilot's view until the camera clears the vehicle again.
  function cockpit(distance){
    const close=!!state?.riding&&distance<(inside?2.5:2.25)
    if(close!==inside){
      inside=close
      for(const id of exterior)joint(id)?.occlude(inside)
    }
    return inside
  }
  let state,barriers=false,group,mesh,paints
  const pool=[]
  function shots(rows){
    if(rows.length&&!group){
      group=new T.Group()
      group.scale.z=-1
      level.add(group)
      mesh=new T.SphereGeometry(.085,10,7)
      paints=[0xaeeaff,0xff9767].map(color=>new T.MeshBasicMaterial({color}))
    }
    for(let i=0;i<rows.length;i++){
      if(!pool[i]){
        pool[i]=new T.Mesh(mesh,paints[0])
        group.add(pool[i])
      }
      const shot=pool[i]
      shot.position.fromArray(rows[i])
      shot.material=paints[rows[i][3]?1:0]
      shot.visible=true
    }
    for(let i=rows.length;i<pool.length;i++)pool[i].visible=false
  }
  function update(next){
    const was=state?.riding
    state=next
    if(!state)barriers=false
    if(state?.riding){
      if(!was){
        if(!barriers)barriers=call('MechaWalls',mechaWalls(geometry().boxes))
        mount(state)
      }
      canvas.dataset.vehicle=state.destructive?'alternate':'standard'
    }else if(was){
      cockpit(0)
      delete canvas.dataset.vehicle
      dismount()
    }
    if(pool.length||state?.shots?.length)shots(state?.shots??[])
  }
  function input(e){
    let button
    if(state?.riding){
      if(directions.test(e.code)||['Escape','Enter','KeyP'].includes(e.code))return false
      button=commands[e.code]
      if(!button||e.repeat)return true
    }else{
      if(state||e.repeat||e.fromTouch||e.fromPad||e.ctrlKey||!/^Key[DEBUG]$/.test(e.code))return false
      button=e.code.slice(3).toLowerCase()
    }
    const result=call('MechaInput',button)
    if(!result)return false
    apply(result.frame)
    if(result.message)notify(result.message)
    else if(button==='X'&&state?.riding)notify(state.destructive?'Alternate shells':'Standard shells',1100)
    return true
  }
  return {get riding(){return !!state?.riding},update,input,reach,cockpit,dispose(){
    group?.removeFromParent()
    mesh?.dispose()
    paints?.forEach(material=>material.dispose())
    pool.length=0
  }}
}
