// World-space controller and collider geometry. Axes here use the same
// handedness as the level data. Three.js negates z at the scene root.
const clamp=(x,l,h)=>Math.min(h,Math.max(l,x))
const epsilon=1e-6

export function collisionBoxes(boxes,slabs=false){
  const result=[]
  for(const [name,m,trigger,layer,id,variant,round] of boxes){
    if(trigger||(layer===8)!==slabs)continue
    // Z-up imports often use local Y for depth. A quarter turn is still
    // upright. Only a genuinely inclined face can be a stair or slope.
    const x=Math.abs(m[4]),y=Math.abs(m[5]),z=Math.abs(m[6]),dy=(x+y+z)*.5
    const tilted=2*dy-Math.max(x,y,z)>1e-5
    if(tilted&&!slabs&&y<dy&&/ramp|stair/i.test(name))continue
    const box={name,layer,id,sale:variant===3,detector:variant===4,m,tilted,round}
    if(projectBox(null,box,m[3],m[7],m[11],dy,m[0],m[8],m[1],m[9],m[2],m[10]))result.push(box)
  }
  return result
}

// Level matrices are row-major and carried props and doors are column-major.
// Both must produce the same footprint, including a wall with zero thickness.
export function placeCollider(boxes,box,m){
  const dy=(Math.abs(m[1])+Math.abs(m[5])+Math.abs(m[9]))*.5
  projectBox(boxes,box,m[12],m[13],m[14],dy,m[0],m[2],m[4],m[6],m[8],m[10])
}
function projectBox(boxes,box,x,y,z,dy,ux,uz,vx,vz,wx,wz){
  // The longest projected edge also avoids normalizing rotation noise on
  // a nearly vertical axis. A plane needs just one horizontal edge.
  const u=ux*ux+uz*uz,v=vx*vx+vz*vz,w2=wx*wx+wz*wz
  const scale=Math.sqrt(Math.max(u,v,w2))
  if(scale<epsilon)return false
  const a=(u>=v&&u>=w2?ux:v>=w2?vx:wx)/scale
  const b=(u>=v&&u>=w2?uz:v>=w2?vz:wz)/scale
  const w=(Math.abs(a*ux+b*uz)+Math.abs(a*vx+b*vz)+Math.abs(a*wx+b*wz))*.5
  const d=(Math.abs(a*uz-b*ux)+Math.abs(a*vz-b*vx)+Math.abs(a*wz-b*wx))*.5
  if(boxes&&(Math.abs(x-box.x)+Math.abs(z-box.z)+Math.abs(w-box.w)+Math.abs(d-box.d)+
            Math.abs(a-box.a)+Math.abs(b-box.b)>epsilon))cells.delete(boxes)
  Object.assign(box,{x,y,z,a,b,w,d,dy,r:w+d+.3})
  return true
}

// Broad phase for many short moves on a large campus. Each cell stores
// references in source order. Enlarge the range around animated hinges so
// a door moving across the cell boundary does not require a rebuild.
const cells=new WeakMap(),cellSize=4
const cellKey=(x,z)=>x*65536+z
const empty=[]
function contacts(boxes,p,range){
  if(boxes.length<100||range>1)return boxes
  let grid=cells.get(boxes)
  if(!grid){
    grid=new Map()
    for(const box of boxes){
      const padding=box.acousticDoor?1+2*box.r:1
      const x=padding+Math.abs(box.a)*box.w+Math.abs(box.b)*box.d
      const z=padding+Math.abs(box.b)*box.w+Math.abs(box.a)*box.d
      const left=Math.floor((box.x-x)/cellSize),right=Math.floor((box.x+x)/cellSize)
      const back=Math.floor((box.z-z)/cellSize),front=Math.floor((box.z+z)/cellSize)
      for(let i=left;i<=right;i++)for(let j=back;j<=front;j++){
        const key=cellKey(i,j)
        if(!grid.has(key))grid.set(key,[])
        grid.get(key).push(box)
      }
    }
    cells.set(boxes,grid)
  }
  return grid.get(cellKey(Math.floor(p.x/cellSize),Math.floor(p.z/cellSize)))??empty
}

// School capsule limits come from CharacterController and YandereScript's
// Crouch, Crawl and Uncrouch. All heights are relative to the foot position.
export const standing={radius:.2,bottom:.1,top:1.65,step:.08}
export const crouching={radius:.2,bottom:.1,top:1,step:.08}
export const crawling={radius:.2,bottom:.08333,top:.58333,step:.08}
export const schoolShapes=[standing,crouching,crawling]

function contactRadius(b,y,shape){
  const low=b.y-b.dy-y,high=b.y+b.dy-y
  if(high<=shape.bottom+shape.step+epsilon||low>=shape.top-epsilon)return 0
  // A capsule has spherical ends. The upper curve can pass beneath the
  // corner of a table even before the full diameter clears it.
  const radius=shape.radius
  const gap=Math.max(0,shape.bottom+radius-high,low-(shape.top-radius))
  return gap?Math.sqrt(Math.max(0,radius*radius-gap*gap)):radius
}

// Closest points of the player's vertical axis and an obstacle's axis.
// The latter can be tilted, horizontal, or zero length for a sphere.
function roundContact(p,b,shape,resolve){
  const [radius,hx,hy,hz]=b.round
  const low=p.y+shape.bottom+shape.radius,high=p.y+shape.top-shape.radius
  const px=p.x-b.x,pz=p.z-b.z
  const plan=hx*hx+hz*hz,dot=px*hx+pz*hz
  let t=plan>epsilon?clamp(dot/plan,-1,1):0
  const y=b.y+t*hy,foot=clamp(y,low,high)
  if(foot!==y&&hy)t=clamp((dot+hy*(foot-b.y))/(plan+hy*hy),-1,1)
  const x=px-hx*t,z=pz-hz*t,height=b.y+hy*t
  const gap=height-clamp(height,low,high)
  const sum=radius+shape.radius,r2=sum*sum-gap*gap,d2=x*x+z*z
  if(d2>=r2-epsilon)return false
  if(resolve){
    const r=Math.sqrt(r2)+epsilon
    if(d2>epsilon*epsilon){
      const k=r/Math.sqrt(d2)-1
      p.x+=x*k;p.z+=z*k
    }else if(plan>epsilon){
      p.x+=hz*r/Math.sqrt(plan);p.z-=hx*r/Math.sqrt(plan)
    }else p.x+=r
  }
  return true
}

function headroom(p,shape,height){
  const ceiling=height?.above?.(p.x,p.z,p.y+shape.bottom+shape.step+.001)
  return ceiling===undefined||ceiling>=p.y+shape.top-epsilon
}

// DoorScript releases the closed-door blocker as soon as an opening
// starts. The panel itself still has a live, transformed collision volume.
function intersects(p,b,shape){
  if(b.disabled&&!b.acousticDoor)return false
  const r=contactRadius(b,p.y,shape)
  if(!r)return false
  if(b.round)return roundContact(p,b,shape,false)
  const x=p.x-b.x,z=p.z-b.z
  const u=Math.max(0,Math.abs(x*b.a+z*b.b)-b.w)
  const v=Math.max(0,Math.abs(z*b.a-x*b.b)-b.d)
  return u*u+v*v<r*r-epsilon
}

export function canOccupy(p,boxes,shape,height){
  if(!headroom(p,shape,height))return false
  for(const b of contacts(boxes,p,shape.radius))if(intersects(p,b,shape))return false
  return true
}

// Resolve the shortest horizontal separation in the collider's local frame.
// A zero-length vector means the capsule axis is inside the box, which can
// happen on a door closure or when resuming an older checkpoint.
function separate(p,near,shape){
  for(let pass=0;pass<5;pass++){
    let changed=false
    for(const b of near){
      if(b.disabled&&!b.acousticDoor)continue
      const x=p.x-b.x,z=p.z-b.z
      if(Math.abs(x)>b.r+shape.radius||Math.abs(z)>b.r+shape.radius)continue
      const r=contactRadius(b,p.y,shape)
      if(!r)continue
      if(b.round){
        if(roundContact(p,b,shape,true))changed=true
        continue
      }
      const u=x*b.a+z*b.b,v=z*b.a-x*b.b
      let sx=u-clamp(u,-b.w,b.w),sz=v-clamp(v,-b.d,b.d)
      const d2=sx*sx+sz*sz
      if(d2>=r*r-epsilon*epsilon)continue
      if(d2>epsilon*epsilon){
        const factor=(r+epsilon)/Math.sqrt(d2)-1
        sx*=factor;sz*=factor
      }else if(b.w-Math.abs(u)<b.d-Math.abs(v)){
        sx=(u<0?-1:1)*(b.w+r+epsilon)-u;sz=0
      }else{
        sx=0;sz=(v<0?-1:1)*(b.d+r+epsilon)-v
      }
      p.x+=sx*b.a-sz*b.b
      p.z+=sx*b.b+sz*b.a
      changed=true
    }
    if(!changed)return true
  }
  return false
}

// A panel can close while the player is standing against its jamb. The
// nearest push can point straight into the wall. Try each face of just the
// overlapping panels, keeping the entire escape on the same clear floor.
function clearPanel(p,near,height,shape){
  const panels=near.filter(b=>b.acousticDoor&&intersects(p,b,shape))
  if(!panels.length)return
  const fixed=near.filter(b=>!panels.includes(b))
  let closest=.3+shape.radius*2,safe
  function test(dx,dz){
    const distance=Math.hypot(dx,dz)
    if(distance>=closest)return
    const next={...p},steps=Math.ceil(distance/.025)
    for(let i=1;i<=steps;i++){
      const x=p.x+dx*i/steps,z=p.z+dz*i/steps
      const y=footing(next,x,z,height,shape)
      if(y===undefined)return
      next.x=x;next.y=y;next.z=z
      if(!canOccupy(next,i===steps?near:fixed,shape,height))return
    }
    closest=distance
    safe=next
  }
  for(const b of panels){
    const x=p.x-b.x,z=p.z-b.z,r=contactRadius(b,p.y,shape)+epsilon
    for(const sign of [1,-1]){
      const u=sign*(b.w+r)-(x*b.a+z*b.b)
      const v=sign*(b.d+r)-(z*b.a-x*b.b)
      test(b.a*u,b.b*u)
      test(-b.b*v,b.a*v)
    }
  }
  if(!safe)return false
  p.x=safe.x;p.y=safe.y;p.z=safe.z
  return true
}

function footing(p,x,z,height,shape){
  if(!height)return p.y
  const y=height(x,z,p.y)
  if(!Number.isFinite(y))return
  const limit=shape.step+.002
  if(Math.abs(y-p.y)<=limit)return y
  // A scripted placement or older save may start slightly above the
  // actual floor. Compare the two supports before declaring a ledge.
  const here=height(p.x,p.z,p.y)
  if(Number.isFinite(here)&&Math.abs(y-here)<=limit)return y
}

export function slide(p,boxes,dx,dz,height,shape=standing){
  const distance=Math.hypot(dx,dz)
  if(!Number.isFinite(distance))return
  // Limit the angular change around a rounded corner on a delayed frame.
  const count=Math.max(1,Math.ceil(distance/Math.min(.025,shape.radius*.25)))
  const near=contacts(boxes,p,distance+shape.radius)
  const next={x:p.x,y:p.y,z:p.z}
  function tryStep(x,z){
    next.x=x;next.z=z
    next.y=footing(p,x,z,height,shape)
    if(next.y===undefined)return false
    if(!separate(next,near,shape)&&!canOccupy(next,near,shape))return false
    if(height){
      // A separation can move us off the ramp we just sampled.
      const y=x===next.x&&z===next.z?next.y:footing(p,next.x,next.z,height,shape)
      if(y===undefined)return false
      if(Math.abs(y-next.y)>.001){
        next.y=y
        if(!canOccupy(next,near,shape))return false
      }
      next.y=y
      if(!headroom(next,shape,height))return false
    }
    p.x=next.x;p.y=next.y;p.z=next.z
    return true
  }
  const x=dx/count,z=dz/count
  for(let i=0;i<count;i++){
    if(tryStep(p.x+x,p.z+z))continue
    if(i===0&&clearPanel(p,near,height,shape))break
    // Along a hole in the floor or an outer edge, retain the tangential
    // component instead of freezing all diagonal movement.
    if(!x||!z)break
    if(Math.abs(x)>Math.abs(z)){
      if(!tryStep(p.x+x,p.z)&&!tryStep(p.x,p.z+z))break
    }else if(!tryStep(p.x,p.z+z)&&!tryStep(p.x+x,p.z))break
  }
}


// The path graph is sized for a student. A player can meet a low prop
// or furniture corner between two graph nodes. Find a short, walkable
// bypass without snapping to the other side or changing floor.
function bypass(p,target,boxes,height,shape){
  const pitch=.3,margin=.12
  const dx=target.x-p.x,dz=target.z-p.z,d=Math.hypot(dx,dz)
  const lateral=dz/d,forward=dx/d
  const start={...p,cost:0,i:0,j:0}
  const visited=new Set([0]),front=[start]
  // Search a few metres around the obstruction, never the whole campus.
  for(let turn=0;front.length&&turn<320;turn++){
    let best=0
    for(let k=1;k<front.length;k++)if(front[k].cost<front[best].cost)best=k
    const from=front.splice(best,1)[0]
    const distance=Math.hypot(target.x-from.x,target.z-from.z)
    if(distance<margin||d-distance>1.25){
      const result=[]
      for(let a=from;a!==start;a=a.parent)result.push({x:a.x,y:a.y,z:a.z})
      return result.reverse()
    }
    for(const [di,dj] of offsets){
      const i=di+from.i,j=dj+from.j
      if(i< -5||i>9||Math.abs(j)>10)continue
      const key=i*100+j
      if(visited.has(key))continue
      const x=p.x+pitch*(i*forward+j*lateral),z=p.z+pitch*(i*lateral-j*forward)
      const next={x:from.x,y:from.y,z:from.z}
      slide(next,boxes,x-from.x,z-from.z,height,shape)
      if(Math.hypot(x-next.x,z-next.z)>.008||Math.abs(next.y-from.y)>.35)continue
      visited.add(key)
      const walked=(from.walked??0)+Math.hypot(di,dj)*pitch
      front.push({...next,i,j,parent:from,walked,cost:walked+Math.hypot(target.x-x,target.z-z)})
    }
  }
}
const offsets=[[1,0],[1,1],[1,-1],[0,1],[0,-1],[-1,1],[-1,-1],[-1,0]]

// Spend the complete movement budget, even when a frame rounds a corner.
// The same capsule and stair samples are used for manual and guided input.
export function followPath(p,route,budget,boxes,height,shape,doors){
  while(budget>.00001&&route.i<route.points.length){
    const target=route.points[route.i]
    const dx=target.x-p.x,dz=target.z-p.z,d=Math.hypot(dx,dz)
    if(d<=.012){
      if(Math.abs(target.y-p.y)>.48)return false
      route.i++
      continue
    }
    let step=Math.min(d,budget)
    if(doors){
      const direction={x:dx,z:dz}
      if(doors.ahead(p,direction,step)===false)return false
      if(doors.opening?.(p,direction,step))return true
    }
    const start={x:p.x,y:p.y,z:p.z}
    // A shortened step may finish on a steeper part of the ramp. Measure
    // its actual 3D distance again instead of charging the discarded trial.
    let walked
    for(let n=0;n<4;n++){
      slide(p,boxes,step*dx/d,step*dz/d,height,shape)
      walked=Math.hypot(p.x-start.x,p.z-start.z,p.y-start.y)
      if(walked<=budget+.0001||n===3)break
      Object.assign(p,start)
      step*=budget/walked
    }
    budget-=Math.max(step,walked)
    const remaining=Math.hypot(target.x-p.x,target.z-p.z)
    if(d-remaining<step*.1){
      if(remaining<=.32&&Math.abs(target.y-p.y)<.4){
        route.i++
        continue
      }
      if((route.bypasses??0)>=4)return false
      const path=bypass({x:p.x,y:p.y,z:p.z},target,boxes,height,shape)
      if(!path?.length)return false
      route.bypasses=(route.bypasses??0)+1
      route.points.splice(route.i,0,...path)
      break
    }
  }
  return true
}

// Sweep the orbit arm against walls and furniture in each collider's own axes.
export function distanceToWall(p, boxes, yaw, pitch, length) {
  const x=-Math.sin(yaw)*Math.cos(pitch), z=-Math.cos(yaw)*Math.cos(pitch)
  const y=-Math.sin(pitch)
  for(const box of boxes) {
    if(box.disabled||box.acousticDoor)continue
    const {a,b,w,d,dy}=box
    const u=p.x-box.x, v=p.z-box.z
    if(Math.abs(u)>box.r+length || Math.abs(v)>box.r+length)continue
    let lo=0, hi=length
    for (const [start,dir,r] of [
      [u*a+v*b,x*a+z*b,w+0.115],
      [v*a-u*b,z*a-x*b,d+0.115],
      [p.y-box.y,y,dy+0.07],
    ]){
      if(Math.abs(dir)<1e-6) {
        if(Math.abs(start)>r)hi=-1
      } else {
        const near=(-r-start)/dir,far=(r-start)/dir
        lo=Math.max(lo,Math.min(near,far))
        hi=Math.min(hi,Math.max(near,far))
      }
      if(hi<lo)break
    }
    if(lo<=hi)length=lo
  }
  return length
}
