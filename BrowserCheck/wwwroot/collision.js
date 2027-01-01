// World-space controller and collider geometry. Axes here use the same
// handedness as the level data. Three.js negates z at the scene root.
const clamp=(x,l,h)=>Math.min(h,Math.max(l,x))
const epsilon=1e-6

export function collisionBoxes(boxes,slabs=false){
  const result=[]
  for(const [name,m,trigger,layer,id,variant] of boxes){
    if(trigger||(layer===8)!==slabs)continue
    const dy=(Math.abs(m[4])+Math.abs(m[5])+Math.abs(m[6]))*.5
    const tilted=Math.abs(m[5])<dy
    if(tilted&&!slabs)continue
    const w=Math.hypot(m[0],m[8]),d=Math.hypot(m[2],m[10])
    if(w<epsilon||d<epsilon)continue
    result.push({
      a:m[0]/w,b:m[8]/w,x:m[3],y:m[7],z:m[11],dy,w:w*.5,d:d*.5,
      name,layer,id,sale:variant===3,r:(w+d)*.5+.3,m,tilted,
    })
  }
  return result
}

// A carried prop can settle in a different spatial cell. Its visual pose
// is column-major. Project all three half axes onto a horizontal frame so
// an upright object laid on its side no longer blocks its original height.
export function placeCollider(boxes,box,m){
  const x=m[12],y=m[13],z=m[14]
  let ax=m[0],az=m[2]
  if(Math.hypot(ax,az)<epsilon){ax=m[4];az=m[6]}
  const scale=Math.hypot(ax,az)
  if(scale<epsilon)return
  const a=ax/scale,b=az/scale
  const w=(Math.abs(a*m[0]+b*m[2])+Math.abs(a*m[4]+b*m[6])+Math.abs(a*m[8]+b*m[10]))*.5
  const d=(Math.abs(a*m[2]-b*m[0])+Math.abs(a*m[6]-b*m[4])+Math.abs(a*m[10]-b*m[8]))*.5
  const dy=(Math.abs(m[1])+Math.abs(m[5])+Math.abs(m[9]))*.5
  if(boxes&&(Math.abs(x-box.x)+Math.abs(z-box.z)+Math.abs(w-box.w)+Math.abs(d-box.d)+
            Math.abs(a-box.a)+Math.abs(b-box.b)>epsilon))cells.delete(boxes)
  Object.assign(box,{x,y,z,a,b,w,d,dy,r:w+d+.3})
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

function headroom(p,shape,height){
  const ceiling=height?.above?.(p.x,p.z,p.y+shape.bottom+shape.step+.001)
  return ceiling===undefined||ceiling>=p.y+shape.top-epsilon
}

export function canOccupy(p,boxes,shape,height){
  if(!headroom(p,shape,height))return false
  for(const b of contacts(boxes,p,shape.radius)){
    if(b.disabled)continue
    const r=contactRadius(b,p.y,shape)
    if(!r)continue
    const x=p.x-b.x,z=p.z-b.z
    const u=Math.max(0,Math.abs(x*b.a+z*b.b)-b.w)
    const v=Math.max(0,Math.abs(z*b.a-x*b.b)-b.d)
    if(u*u+v*v<r*r-epsilon)return false
  }
  return true
}

// Resolve the shortest horizontal separation in the collider's local frame.
// A zero-length vector means the capsule axis is inside the box, which can
// happen on a door closure or when resuming an older checkpoint.
function separate(p,near,shape){
  for(let pass=0;pass<5;pass++){
    let changed=false
    for(const b of near){
      if(b.disabled)continue
      const x=p.x-b.x,z=p.z-b.z
      if(Math.abs(x)>b.r+shape.radius||Math.abs(z)>b.r+shape.radius)continue
      const r=contactRadius(b,p.y,shape)
      if(!r)continue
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

export function slide(p,boxes,dx,dz,height,shape=standing){
  const distance=Math.hypot(dx,dz)
  if(!Number.isFinite(distance))return
  const count=Math.max(1,Math.ceil(distance/Math.min(.06,shape.radius*.5)))
  const near=contacts(boxes,p,distance+shape.radius)
  const next={x:p.x,y:p.y,z:p.z}
  function tryStep(x,z){
    next.x=x;next.z=z
    next.y=height?height(x,z,p.y):p.y
    if(next.y===undefined)return false
    if(!separate(next,near,shape)&&!canOccupy(next,near,shape))return false
    if(height){
      // A separation can move us off the ramp we just sampled.
      const y=height(next.x,next.z,p.y)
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
    if(doors?.ahead(p,{x:dx,z:dz})===false)return false
    const start={x:p.x,y:p.y,z:p.z}
    const step=Math.min(d,budget)
    slide(p,boxes,step*dx/d,step*dz/d,height,shape)
    const walked=Math.hypot(p.x-start.x,p.z-start.z,p.y-start.y)
    if(walked>budget+.0001){
      Object.assign(p,start)
      const factor=budget*step/(walked*d)
      slide(p,boxes,dx*factor,dz*factor,height,shape)
    }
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
    budget-=Math.max(step,walked)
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
