// Keep a spatial index of the same oriented colliders used by walking.
// Door panels retain their live enabled/disabled state in the index.
const cell=8
const key=(x,z)=>x*4096+z
export function visibility(boxes){
  const cells=new Map()
  for(const box of boxes){
    const l=Math.floor((box.x-box.r)/cell),r=Math.floor((box.x+box.r)/cell)
    const b=Math.floor((box.z-box.r)/cell),t=Math.floor((box.z+box.r)/cell)
    for(let u=l;u<=r;u++)for(let v=b;v<=t;v++){
      const id=key(u,v)
      if(!cells.has(id))cells.set(id,[])
      cells.get(id).push(box)
    }
  }
  // Segment intersection in each box's local axes. No camera radius is
  // added here. A half-open door can reveal just the head through the gap.
  function hit(box,p,dx,dy,dz){
    if(box.disabled)return false
    const px=p.x-box.x,pz=p.z-box.z
    if(Math.abs(px)>box.r+Math.abs(dx)||Math.abs(pz)>box.r+Math.abs(dz))return false
    const {a,b}=box
    let lo=.001,hi=.999
    for(let i=0;i<3;i++){
      const r=i===0?box.w:i===1?box.d:box.dy
      const from=i===0?px*a+pz*b:i===1?pz*a-px*b:p.y-box.y
      const dir=i===0?dx*a+dz*b:i===1?dz*a-dx*b:dy
      if(Math.abs(dir)<1e-6){
        if(Math.abs(from)>r)return false
      }else{
        const end=(r-from)/dir,start=(-r-from)/dir
        lo=Math.max(lo,Math.min(start,end))
        hi=Math.min(hi,Math.max(start,end))
        if(hi<lo)return false
      }
    }
    return true
  }
  function obscured(p,x,y,z){
    const dx=x-p.x,dy=y-p.y,dz=z-p.z
    const l=Math.floor(Math.min(p.x,x)/cell),r=Math.floor(Math.max(p.x,x)/cell)
    const b=Math.floor(Math.min(p.z,z)/cell),t=Math.floor(Math.max(p.z,z)/cell)
    for(let i=l;i<=r;i++)for(let j=b;j<=t;j++){
      const list=cells.get(key(i,j))
      if(list)for(const box of list)if(hit(box,p,dx,dy,dz))return true
    }
    return false
  }
  function blindSpots(origin,stance,people,frame,items=[]){
    const point={x:origin.x,y:origin.y+(stance===0?1.52:stance===1?1.02:.43),z:origin.z}
    const blocked=[]
    for(const p of people){
      if(p.finished||!Number.isFinite(p.x))continue
      const x=p.x-point.x,z=p.z-point.z
      let height=p.info.male?1.59:1.5
      // The scene group reflects Z when converting school to render space.
      // Column two gives the live forward direction, even during a head turn.
      const m=p.rig?.root.visible&&p.head?.matrixWorld.elements
      if(m&&Math.hypot(m[12]-p.x,m[14]+p.z)<1.2&&Math.abs(m[13]-p.y)<2.2){
        height=Math.max(.18,m[13]+.1-p.y)
        frame?.push(p.info.id,m[8],m[9],-m[10],height)
      }
      p.eyeHeight=height
      if(x*x+z*z>38*38)continue
      if(obscured(point,p.x,p.y+height,p.z))blocked.push(p.info.id)
    }
    for(const body of people){
      if(!body.finished||!body.fallen)continue
      const ground={x:body.x,y:body.y+.3,z:body.z}
      for(const p of people){
        if(p.finished||!Number.isFinite(p.x))continue
        const x=p.x-body.x,z=p.z-body.z
        if(x*x+z*z>38*38)continue
        if(obscured(ground,p.x,p.y+p.eyeHeight,p.z))blocked.push(body.info.id*256+p.info.id)
      }
    }
    for(const item of items){
      const [x,y,z]=item.at
      const point={x,y,z}
      for(const p of people){
        if(p.finished||!Number.isFinite(p.x)||(x-p.x)**2+(z-p.z)**2>38*38)continue
        if(obscured(point,p.x,p.y+p.eyeHeight,p.z))blocked.push(item.id*256+p.info.id)
      }
    }
    return blocked
  }
  return {blindSpots,obscured}
}
