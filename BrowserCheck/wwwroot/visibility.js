// The student's linecast uses the authored layer mask, which includes Ground
// and BlockVisionNotCamera. The movement boxes alone omit ramps and ceilings.
const cell=8
const key=(x,z)=>x*4096+z

// Inverse of the linear part of a row-major, unit-box-to-world matrix.
// A tilted stair flight must not cast a solid rectangular shadow above it.
function stationary(m){
  const [a,b,c,x,d,e,f,y,g,h,i,z]=m
  const det=a*(e*i-f*h)-b*(d*i-f*g)+c*(d*h-e*g)
  if(Math.abs(det)<1e-10)return
  const inv=[e*i-f*h,c*h-b*i,b*f-c*e,f*g-d*i,a*i-c*g,c*d-a*f,d*h-e*g,b*g-a*h,a*e-b*d].map(k=>k/det)
  const rx=(Math.abs(a)+Math.abs(b)+Math.abs(c))*.5
  const rz=(Math.abs(g)+Math.abs(h)+Math.abs(i))*.5
  return {x,y,z,inv,r:Math.max(rx,rz),dy:(Math.abs(d)+Math.abs(e)+Math.abs(f))*.5}
}

// Cast a point or a swept sphere against the finite axis and its two
// rounded ends. Return a fraction of the entire displacement, or Infinity.
export function capsuleCast([r,hx,hy,hz],x,y,z,dx,dy,dz,padding=0){
  const radius=r+padding
  const hh=hx*hx+hy*hy+hz*hz,dd=dx*dx+dy*dy+dz*dz
  const ph=x*hx+y*hy+z*hz,dh=dx*hx+dy*hy+dz*hz
  const pd=x*dx+y*dy+z*dz,c=x*x+y*y+z*z-radius*radius
  const t=hh?Math.max(-1,Math.min(1,ph/hh)):0
  if(c+t*(t*hh-2*ph)<=0)return 0
  if(!dd)return Infinity
  if(hh){
    const a=dd-dh*dh/hh,b=pd-ph*dh/hh
    const disc=b*b-a*(c-ph*ph/hh)
    if(a>1e-12&&disc>=0){
      const hit=(-b-Math.sqrt(disc))/a
      if(hit>=0&&hit<=1&&Math.abs(ph+hit*dh)<=hh)return hit
    }
  }
  const cap=sign=>{
    const b=pd-sign*dh
    const disc=b*b-dd*(c+hh-2*sign*ph)
    if(b>=0||disc<0)return Infinity
    const hit=(-b-Math.sqrt(disc))/dd
    return hit<=1?hit:Infinity
  }
  return hh?Math.min(cap(-1),cap(1)):cap(0)
}

// Cast from the eye toward the target. As with Physics.Linecast, a volume
// enclosing the eye is not a hit, nor is the floor touching the endpoint.
function entryTime(box,eye,dx,dy,dz){
  const px=eye.x-box.x,py=eye.y-box.y,pz=eye.z-box.z
  if(Math.abs(py)>box.dy+Math.abs(dy)||Math.abs(px)>box.r+Math.abs(dx)||Math.abs(pz)>box.r+Math.abs(dz))return Infinity
  if(box.round)return capsuleCast(box.round,px,py,pz,dx,dy,dz)||Infinity
  const m=box.inv
  let lo=-Infinity,hi=1
  for(let i=0;i<3;i++){
    const j=i*3
    const r=m ? .5 : i===0?box.w:i===1?box.d:box.dy
    const from=m?px*m[j]+py*m[j+1]+pz*m[j+2]:i===0?px*box.a+pz*box.b:i===1?pz*box.a-px*box.b:py
    const dir=m?dx*m[j]+dy*m[j+1]+dz*m[j+2]:i===0?dx*box.a+dz*box.b:i===1?dz*box.a-dx*box.b:dy
    if(Math.abs(dir)<1e-8){
      if(Math.abs(from)>r)return Infinity
    }else{
      const end=(r-from)/dir,start=(-r-from)/dir
      lo=Math.max(lo,Math.min(start,end))
      hi=Math.min(hi,Math.max(start,end))
      if(hi<lo)return Infinity
    }
  }
  return lo>0?lo:Infinity
}

export function visibility(boxes,geometry,mask,props={}){
  const cells=new Map(),moving=[]
  let minX=Infinity,minY=Infinity,minZ=Infinity,maxX=-Infinity,maxY=-Infinity,maxZ=-Infinity
  function index(entry){
    const {x,y,z,r,dy}=entry.box
    minY=Math.min(minY,y-dy);maxY=Math.max(maxY,y+dy)
    const l=Math.floor((x-r)/cell),right=Math.floor((x+r)/cell)
    const b=Math.floor((z-r)/cell),top=Math.floor((z+r)/cell)
    if(entry.l===l&&entry.r===right&&entry.b===b&&entry.t===top)return
    for(const bucket of entry.buckets)bucket.delete(entry)
    entry.buckets.length=0
    entry.l=l;entry.r=right;entry.b=b;entry.t=top
    minX=Math.min(minX,l);minZ=Math.min(minZ,b)
    maxX=Math.max(maxX,right);maxZ=Math.max(maxZ,top)
    for(let u=l;u<=right;u++)for(let v=b;v<=top;v++){
      const id=key(u,v)
      if(!cells.has(id))cells.set(id,new Set())
      const bucket=cells.get(id)
      bucket.add(entry)
      entry.buckets.push(bucket)
    }
  }
  // RPG_Camera uses mask 257. Student vision has a separate authored
  // mask including privacy panels and thin sight blockers.
  const cameraMask=257
  function add(box,layer,prop=false){
    const flags=1<<layer
    const entry={box,buckets:[],last:0,vision:!prop&&!!(mask&flags),flags}
    if(!entry.vision&&!(flags&cameraMask))return
    if(box.acousticDoor||prop)moving.push(entry)
    index(entry)
  }
  // Movable props leave their serialized coordinates when picked up.
  const live=new Set(Object.values(props).flatMap(p=>p.ids))
  // DoorScript.Start puts panels on layer 26, even when their serialized
  // layer differs. The panel is still visible when opened as a trigger.
  for(const box of boxes){
    if(box.acousticDoor||box.sale||box.detector){
      live.add(box.id)
      add(box,box.acousticDoor?26:box.layer)
    }else if(live.has(box.id))add(box,box.layer,true)
  }
  for(const [,matrix,trigger,layer,id,,round] of geometry){
    if(live.has(id)||!((mask|cameraMask)&(1<<layer))||trigger&&layer!==26)continue
    // A zero-thickness wall has no inverse but still has two valid
    // projected axes. Use the movement plane for that exact component.
    const box=stationary(matrix)??boxes.find(b=>b.m===matrix&&!b.tilted)
    if(!box||(layer===15||layer===22)&&box.dy<.2&&box.r<.4)continue
    if(round)box.round=round
    add(box,layer)
  }
  function refresh(){for(const entry of moving)index(entry)}
  let serial=0
  function cast(eye,x,y,z,rayMask=0){
    let nearest=Infinity
    const dx=x-eye.x,dy=y-eye.y,dz=z-eye.z
    // Off-campus and temporarily hidden actors can be far outside the grid.
    const l=Math.max(minX,Math.floor(Math.min(eye.x,x)/cell))
    const r=Math.min(maxX,Math.floor(Math.max(eye.x,x)/cell))
    const b=Math.max(minZ,Math.floor(Math.min(eye.z,z)/cell))
    const t=Math.min(maxZ,Math.floor(Math.max(eye.z,z)/cell))
    serial++
    for(let i=l;i<=r;i++)for(let j=b;j<=t;j++){
      const list=cells.get(key(i,j))
      if(!list)continue
      for(const entry of list){
        if(entry.last===serial)continue
        entry.last=serial
        const box=entry.box
        if(box.disabled&&!box.acousticDoor)continue
        if(rayMask){
          if(entry.flags&rayMask)nearest=Math.min(nearest,entryTime(box,eye,dx,dy,dz))
        }else if(entry.vision&&entryTime(box,eye,dx,dy,dz)<.99999)return true
      }
    }
    return rayMask?nearest:false
  }

  // Five parallel casts protect the center and all four corners of the
  // camera near plane. Keep the unobstructed zoom setting in world units.
  function clipCamera(p,yaw,pitch,length,{near,fov,aspect}){
    refresh()
    const s=Math.sin(yaw),c=Math.cos(yaw),up=Math.cos(pitch),tilt=Math.sin(pitch)
    const dx=-s*up,dy=-tilt,dz=-c*up
    const h=near*Math.tan(fov*Math.PI/360),w=h*aspect
    const arm=Math.max(0,length-near)
    function trace(start,d){
      return d>0?cast(start,start.x+dx*d,start.y+dy*d,start.z+dz*d,cameraMask)*d:Infinity
    }
    let hit=trace(p,length)-2*near
    for(const x of [-w,w])for(const y of [-h,h]){
      const corner={x:p.x+c*x-s*tilt*y,y:p.y+up*y,z:p.z-s*x-c*tilt*y}
      hit=Math.min(hit,trace(corner,arm)-near)
    }
    return Math.min(length,Math.max(.05,hit))
  }
  // ShutterScript's mask is 65537. Live student colliders on layer 16
  // are ranked at the shutter. Only layer 0 can occlude them here.
  function photoRange(origin,dir,length=Infinity){
    if(!(length>0))return Infinity
    refresh()
    const {x,y,z}=origin
    const d=Number.isFinite(length)?length:Math.hypot(
      Math.max(Math.abs(minX*cell-x),Math.abs((maxX+1)*cell-x)),
      Math.max(Math.abs(minZ*cell-z),Math.abs((maxZ+1)*cell-z)),
      Math.max(Math.abs(minY-y),Math.abs(maxY-y)))
    if(!Number.isFinite(d))return Infinity
    return cast(origin,x+dir.x*d,y+dir.y*d,z+dir.z*d,1)*d
  }
  function obscured(eye,x,y,z){refresh();return cast(eye,x,y,z)}
  function blindSpots(origin,stance,people,frame,items=[]){
    refresh()
    const y=origin.y+(stance===0?1.52:stance===1?1.02:.43)
    const blocked=[]
    // Dragging, carrying and a fall can move the hips away from the
    // character root. Use the same target as the evidence controller.
    const fallen=[]
    for(const p of people)if(p.finished&&p.fallen&&p.hip!==null)
      fallen.push({id:p.info.id,at:p.hip??[p.x,p.y+.3,p.z]})
    const targets=fallen.length?fallen.concat(items):items
    for(const p of people){
      if(p.finished||!Number.isFinite(p.x))continue
      let height=p.info.male?1.59:1.5
      // The scene group reflects Z when converting school to render space.
      // Column two gives the live forward direction, even during a head turn.
      const m=p.rig?.root.visible&&p.head?.matrixWorld.elements
      if(m&&Math.hypot(m[12]-p.x,m[14]+p.z)<1.2&&Math.abs(m[13]-p.y)<2.2){
        height=Math.max(.18,Math.min(2.35,m[13]+.1-p.y))
        frame?.push(p.info.id,m[8],m[9],-m[10],height)
      }
      const eye={x:p.x,y:p.y+height,z:p.z}
      if(cast(eye,origin.x,y,origin.z))blocked.push(p.info.id)
      for(const item of targets){
        const [x,y,z]=item.at
        if((p.x-x)**2+(p.z-z)**2>38*38)continue
        if(cast(eye,x,y,z))blocked.push(item.id*256+p.info.id)
      }
    }
    return blocked
  }
  return {blindSpots,obscured,clipCamera,photoRange}
}
