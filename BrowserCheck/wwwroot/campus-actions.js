import {promptCode} from './school-input.js'
import {pickupReach} from './school-item-physics.js'

const portable=new Set(['DropDevice','DropPart','TossBattery','SpillWater','BurnerOn','BurnerOff'])
export const portableOption=o=>portable.has(o.key)
const buttons={KeyE:'',KeyF:'X',KeyR:'Y',KeyQ:'B'}
const identity=o=>o.key+'/'+o.site+'/'+o.target

// Some prompts are inside their own compound collider. Cast to the
// exposed part of that fixture, retaining intervening walls and doors.
export function fixtureReach(scene,pos,o,handling){
  const [x,y,z]=o.at
  if(Math.hypot(x-pos.x,z-pos.z)>o.range||Math.abs(y-pos.y)>=2.25)return false
  const items=handling?.fixtures
  if(o.key==='CutRope'){
    const ids=[...items?.[192117]?.ids??[],...items?.[192093]?.ids??[]]
    return pickupReach(scene,pos,{at:o.at,distance:o.range},ids)
  }
  // The cabinet's pivot is at floor height between two panels. Use the
  // original center of the sliding panel even after it has slid aside.
  const panel=handling?.interactions?.[o.site]?.panels[0]
  const ids=items?.[panel]?.ids
  const m=ids&&scene.boxes.find(b=>ids.includes(b.id))?.m
  if(!m)return false
  const at=[m[3],m[7],m[11]]
  return pickupReach(scene,pos,{at,distance:o.range+Math.hypot(x-at[0],z-at[2])},ids)
}

// Keep all variants at one desk together. A carried object's drop action
// follows the player and must never mask the room or the person in front.
export function selectCampusOptions(options,pos,look,clear){
  const hand=[]
  let best,score=Infinity
  for(const o of options){
    if(portableOption(o)){
      if(o.key==='DropDevice'||o.key==='DropPart')hand.unshift(o)
      else hand.push(o)
      continue
    }
    const [x,y,z]=o.at,dx=x-pos.x,dz=z-pos.z,d=Math.hypot(dx,dz)
    if(d>o.range||Math.abs(y-pos.y)>=2.25)continue
    const aim=(dx*Math.sin(look)+dz*Math.cos(look))/(d||1)
    const value=d+.45*(1-aim)
    if(value>=score||!clear(o))continue
    best=o
    score=value
  }
  const site=best?options.filter(o=>!portable.has(o.key)&&(o.fixture||o.site)===(best.fixture||best.site)&&o.target===best.target&&
    Math.hypot(o.at[0]-pos.x,o.at[2]-pos.z)<=o.range&&o.at.every((v,i)=>Math.abs(best.at[i]-v)<.05)&&
    (o.site===best.site||clear(o))):[]
  // Keep the box's contextual action on Confirm, with pickup alongside it.
  if(site[0]?.key==='TakeDevice'&&site.some(o=>o.key==='CloseBox'||o.key==='InsertCutter'))site.push(site.shift())
  return {site,hand}
}

export function campusActions({call,clear,invoke,refresh,updateProps,updateRobot,updateMecha,updateParts,updateRoofShoes,fallen,notify,pickup,chooseTarget}){
  let options=[],until=0,revision=0,pose,anchor
  const known=new Set()
  function reset(bodies){
    options=[]
    pose=anchor=undefined
    revision=-1
    until=0
    known.clear()
    for(const body of bodies??[])known.add(body.id)
    updateProps({})
    updateRobot?.(null)
    updateMecha?.(null)
    updateParts?.([])
    updateRoofShoes?.([])
  }
  function apply(frame){
    if(!frame)return
    if(frame.revision!==revision){
      revision=frame.revision
      refresh()
      until=0
    }
    if(frame.props)updateProps(frame.props,frame.devices,frame.carried,frame.boxClosed,frame.boxedTool,frame.crops)
    if(frame.roofShoes)updateRoofShoes?.(frame.roofShoes)
    if('robot' in frame)updateRobot?.(frame.robot)
    if('mecha' in frame)updateMecha?.(frame.mecha)
    if(frame.parts)updateParts?.(frame.parts)
    for(const row of frame.fallen??[]){
      if(known.has(row.id))continue
      known.add(row.id)
      fallen(row)
    }
    if(pose&&!frame.pose)until=0
    pose=frame.pose
  }
  function use(o){
    if(pose||!clear(o))return
    invoke()
    // Re-read everything at release. A stale shortcut cannot jump to the
    // next object when the original target moves away during a hold.
    const result=call('CampusActions',o.key,o.site,o.target)
    options=[]
    until=0
    apply(result?.frame)
    if(result?.ok&&result.pickup)pickup?.(result.pickup)
    if(result?.ok&&(o.key==='AssignTarget'||o.key==='AssignRobot'))chooseTarget()
    if(result?.message)notify(result.message)
    else if(!result?.ok)notify('No longer available',1000)
  }
  function nearest(pos,look,normal,reserved){
    if(pose)return
    const now=performance.now()
    if(now>=until||!anchor||Math.hypot(pos.x-anchor.x,pos.y-anchor.y,pos.z-anchor.z)>1){
      options=call('CampusActions','Nearby',0,0)?.options??[]
      anchor={x:pos.x,y:pos.y,z:pos.z}
      until=now+180
    }
    if(!options.length)return normal?.()
    const {site,hand}=selectCampusOptions(options,pos,look,clear)
    const rows=[]
    function add(o,key){
      const [x,y,z]=o.at
      const at=portable.has(o.key)?[pos.x,pos.y+1,pos.z]:[x,Math.max(y,pos.y+1),z]
      rows.push({key,button:buttons[key],hold:o.hold,at,label:o.label,caption:o.label,
        target:identity(o),campus:true,action:()=>use(o)})
    }
    const available=['KeyE','KeyF','KeyR','KeyQ'].filter(key=>!reserved?.includes(key))
    for(const o of site.slice(0,available.length))add(o,available.shift())
    if(!rows.length){
      const original=normal?.()
      if(!hand.length)return original
      if(original){
        rows.push(original,...original.alternates??[])
        for(const row of rows){
          const index=available.indexOf(promptCode(row))
          if(index>=0)available.splice(index,1)
        }
      }
    }
    for(const o of hand){
      if(!available.length)break
      add(o,available.pop())
    }
    if(rows.length){
      const [first,...alternates]=rows
      return {...first,alternates}
    }
  }
  return {apply,nearest,reset,get busy(){return !!pose},get pose(){return pose}}
}
