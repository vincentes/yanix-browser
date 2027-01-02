import {capsuleCast} from './visibility.js'

// World coordinates, before the Three.js z reflection. Prompt rays are
// lines. MatchScript uses a sphere collider against layers 0 and 8.
const step=.02
function candidates(scene,x,z,reach,throwable){
  const result=[]
  for(const boxes of [scene.boxes,scene.slabs]){
    if(!boxes)continue
    for(const b of boxes){
      if(b.disabled||b.tilted||throwable&&b.layer!==0&&b.layer!==8)continue
      if(Math.abs(b.x-x)>b.r+reach||Math.abs(b.z-z)>b.r+reach)continue
      result.push(b)
    }
  }
  return result
}

// Normalized time of the first contact with the oriented box. Clipping
// against the expanded faces is exact except at the rounded edges. There,
// split at face crossings and solve the squared distance on each interval.
function contact(b,x,y,z,dx,dy,dz,r){
  x-=b.x;y-=b.y;z-=b.z
  if(Math.abs(x)>b.r+Math.abs(dx)||Math.abs(z)>b.r+Math.abs(dz)||Math.abs(y)>b.dy+r+Math.abs(dy))return Infinity
  if(b.round)return capsuleCast(b.round,x,y,z,dx,dy,dz,r)
  const p=[x*b.a+z*b.b,y,z*b.a-x*b.b]
  const v=[dx*b.a+dz*b.b,dy,dz*b.a-dx*b.b]
  const h=[b.w,b.dy,b.d]
  let enter=0,exit=1
  for(let i=0;i<3;i++){
    const extent=h[i]+r
    if(!v[i]){
      if(Math.abs(p[i])>extent)return Infinity
      continue
    }
    const a=(-extent-p[i])/v[i],c=(extent-p[i])/v[i]
    enter=Math.max(enter,Math.min(a,c))
    exit=Math.min(exit,Math.max(a,c))
    if(enter>exit)return Infinity
  }
  if(!r)return enter
  const times=[enter,exit]
  for(let i=0;i<3;i++)if(v[i]){
    for(const s of [-h[i],h[i]]){
      const t=(s-p[i])/v[i]
      if(t>enter&&t<exit)times.push(t)
    }
  }
  times.sort((a,b)=>a-b)
  for(let k=1;k<times.length;k++){
    const t=times[k-1],end=times[k],mid=(t+end)*.5
    let a=0,b=0,c=-r*r
    for(let i=0;i<3;i++){
      const u=p[i]+mid*v[i]
      if(Math.abs(u)<=h[i])continue
      const d=p[i]+t*v[i]-Math.sign(u)*h[i]
      a+=v[i]*v[i];b+=v[i]*d;c+=d*d
    }
    if(c<=1e-12)return t
    const disc=b*b-a*c
    if(b<0&&disc>=0){
      const hit=t+(-b-Math.sqrt(disc))/a
      if(hit<=end)return hit
    }
  }
  return Infinity
}

// The open lab and Home Ec cabinets each have a single solid box enclosing
// their shelves. Only the pickup inside can target that box. Other colliders
// still occlude it, including the wall directly behind each cabinet.
const shelfByItem=new Map([[275504,104053],[282270,103869],[279416,104398]])

// PromptScript tests the horizontal distance to the object, then casts
// from the eyes. The item's own compound collider is a successful hit.
export function pickupReach(scene,pos,item,ids,legacyLid){
  if(scene?.stance)return false
  const [x,y,z]=item.at,dx=x-pos.x,dz=z-pos.z
  // The books sit on tables flanked by chairs. The player capsule can be
  // more than a metre away even when pressed against the edge.
  const tableBook=item.type==='CollectibleScript'&&item.name?.startsWith('Manga ')
  const radius=tableBook?Math.max(1.45,item.distance||0):item.distance||1
  if(dx*dx+dz*dz>=radius*radius||y-pos.y>2.14||pos.y-y>.85)return false
  if(!scene)return true
  const eye=pos.y+1.52
  const shelf=item.type==='CraftableItemScript'?shelfByItem.get(item.id):undefined
  for(const box of candidates(scene,x,z,radius,false)){
    if(box===legacyLid||ids?.includes(box.id)||shelf!==undefined&&box.id===shelf)continue
    if(contact(box,pos.x,eye,pos.z,dx,y+.04-eye,dz,0)<1)return false
  }
  return true
}

// CheckForWall casts forward from the hips. The instrument case is set
// down behind the player and a book bag is placed to the left. Use live
// panel positions since the navigation scan can only describe a doorway.
export function dropRanges(scene,actor){
  const {x,y,z}=actor.position,s=Math.sin(actor.rotation.y),c=Math.cos(actor.rotation.y)
  const boxes=candidates(scene,x,z,1,true)
  function clearance(dx,dz){
    let range=1
    for(const b of boxes){
      if(b.layer!==0)continue
      range=Math.min(range,contact(b,x,y+.9,z,dx,0,dz,.04))
    }
    return range
  }
  return [clearance(s,c),clearance(-s,-c),clearance(-c,s)]
}

// The throwing animation can extend through a thin door. Clip the hand
// socket on the player's side so the first simulation step sees that door.
export function releasePoint(scene,hand,radius){
  const {x,z}=scene.pos,[u,y,v]=hand
  const dx=u-x,dz=v-z,d=Math.hypot(dx,dz)
  let stop=1
  for(const b of candidates(scene,x,z,d,true)){
    stop=Math.min(stop,contact(b,x,y,z,dx,0,dz,radius))
  }
  return stop===1?hand:[x+dx*stop,y,z+dz*stop]
}

// The trail and the contact report must advance exactly like FixedUpdate.
// Report the fractional physics step, or -1 for a tested, clear interval.
// No camera padding or ray extrapolated from the previous frame's velocity.
export function traceThrow(scene,origin,velocity,gravity,radius,steps,vertex){
  let [x,y,z]=origin,[vx,vy,vz]=velocity
  const dx=vx*step,dz=vz*step,travel=Math.hypot(dx,dz)
  const boxes=candidates(scene,x,z,travel*steps,true)
  const floor=scene.height?.below??scene.height
  vertex?.(0,x,y,z)
  for(let i=0;i<steps;i++){
    vy-=9.81*gravity*step
    const dy=vy*step
    let hit=Infinity
    for(const b of boxes)hit=Math.min(hit,contact(b,x,y,z,dx,dy,dz,radius))
    // Include the rise over this interval on a ramp, while remaining below
    // any storey over the thrower's head. A void has no support surface.
    const base=floor?.(x,z,y)
    const next=floor?.(x+dx,z+dz,y+travel)
    if(next!==undefined&&y+dy-radius<=next){
      const above=Math.max(0,y-radius-(base??next))
      const below=next-(y+dy-radius)
      hit=Math.min(hit,above/(above+below||1))
    }
    const t=Math.min(1,hit)
    x+=dx*t;y+=dy*t;z+=dz*t
    vertex?.(i+1,x,y,z)
    if(hit<=1)return i+hit
  }
  return -1
}
