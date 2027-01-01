// Game coordinates are metres with positive Z forward. These queries use
// the same live oriented boxes as movement, plus the horizontal floor slabs.
export const speedOfSound=343
export const distance=(a,b)=>Math.hypot(b.x-a.x,b.y-a.y,b.z-a.z)
export const clamp=(x,min=0,max=1)=>Math.max(min,Math.min(max,x))
const cell=8,key=(x,z)=>x*4096+z
const hard=/wall|ceiling|floor|roof|building|concrete|plaster|brick/i
const glass=/glass|window/i
const light=/shrub|hedge|bush|plant|foliage|fern|tree/i
const ignore=/fencebars|railing|bench|trigger|invisible|bounds|carpet|ladder|curtain|stairsramp/i

export function floorMap(areas=[],scene='SchoolScene',classic=false){
  // The original floor-sound components are oriented trigger volumes. Some
  // overlap (a rug on a stage, or a path across a lawn). Use the uppermost
  // surface and then the smallest matching area when the heights are tied.
  const rows=[]
  for(const [name,label,x,y,z,ax,ay,az,bx,by,bz] of areas){
    if(scene==='HomeScene'&&(classic?/modern/i:/eighties/i).test(label))continue
    const det=ax*bz-bx*az
    if(Math.abs(det)<1e-6)continue
    rows.push({name,label,x,y,z,ay,by,u:bz/det,v:-bx/det,w:-az/det,t:ax/det,
      area:Math.abs(det),rx:Math.abs(ax)+Math.abs(bx),rz:Math.abs(az)+Math.abs(bz)})
  }
  rows.sort((a,b)=>a.area-b.area)
  return p=>{
    let found,top=-Infinity
    for(const r of rows){
      const x=p.x-r.x,z=p.z-r.z
      if(Math.abs(x)>r.rx||Math.abs(z)>r.rz)continue
      const u=x*r.u+z*r.v,v=x*r.w+z*r.t
      if(Math.abs(u)>1||Math.abs(v)>1)continue
      const y=r.y+u*r.ay+v*r.by
      if(y<top+.012||Math.abs(p.y-y)>.55)continue
      found=r.name
      top=y
    }
    return found??(scene==='HomeScene'?'Wood':scene==='SchoolScene'&&p.y<.22?'Grass':'Concrete')
  }
}

function obstacle(b){
  if(b.acousticDoor)return {loss:12,cut:1600,reflect:.52}
  if(ignore.test(b.name))return null
  if(light.test(b.name))return {loss:2.5,cut:5600,reflect:.09,soft:true}
  if(b.layer===8)return {loss:27,cut:430,reflect:.58,slab:true}
  if(b.dy<.62||Math.max(b.w,b.d)<.3)return null
  if(glass.test(b.name))return {loss:13,cut:1900,reflect:.72}
  if(hard.test(b.name)||Math.max(b.w,b.d)>1.35&&b.dy>1)
    return {loss:21,cut:690,reflect:.73}
  return {loss:5,cut:3600,reflect:.31,soft:true}
}

// Interval of intersection in a collider's own basis. Ignore near-endpoint
// contacts with the emitting prop and the listener's supporting floor.
function entry(b,p,dx,dy,dz){
  if(b.disabled&&!b.acousticDoor)return -1
  const x=p.x-b.x,z=p.z-b.z
  if(Math.abs(x)>b.r+Math.abs(dx)||Math.abs(z)>b.r+Math.abs(dz))return -1
  let lo=0,hi=1
  for(let i=0;i<3;i++){
    const r=i===0?b.w:i===1?b.d:b.dy
    const q=i===0?x*b.a+z*b.b:i===1?z*b.a-x*b.b:p.y-b.y
    const d=i===0?dx*b.a+dz*b.b:i===1?dz*b.a-dx*b.b:dy
    if(Math.abs(d)<.00001){
      if(Math.abs(q)>r)return -1
    }else{
      const from=(-r-q)/d,to=(r-q)/d
      lo=Math.max(lo,Math.min(from,to))
      hi=Math.min(hi,Math.max(from,to))
      if(hi-lo<.0001)return -1
    }
  }
  return hi<.008||lo>.992?-1:lo
}

export function acousticSpace(boxes=[],scene='SchoolScene',doors=[]){
  const cells=new Map()
  let stamp=0
  for(const box of boxes){
    const b=obstacle(box)
    if(!b)continue
    // A panel can swing or slide beyond its initial cell after indexing.
    const reach=box.acousticDoor?box.r*3:box.r
    const x0=Math.floor((box.x-reach)/cell),x1=Math.floor((box.x+reach)/cell)
    const z0=Math.floor((box.z-reach)/cell),z1=Math.floor((box.z+reach)/cell)
    const record={box,b,stamp:0}
    for(let x=x0;x<=x1;x++)for(let z=z0;z<=z1;z++){
      const k=key(x,z)
      if(!cells.has(k))cells.set(k,[])
      cells.get(k).push(record)
    }
  }

  function trace(p,q,visit,skip){
    const dx=q.x-p.x,dy=q.y-p.y,dz=q.z-p.z
    const x0=Math.floor(Math.min(p.x,q.x)/cell),x1=Math.floor(Math.max(p.x,q.x)/cell)
    const z0=Math.floor(Math.min(p.z,q.z)/cell),z1=Math.floor(Math.max(p.z,q.z)/cell)
    const id=++stamp
    for(let x=x0;x<=x1;x++)for(let z=z0;z<=z1;z++){
      const list=cells.get(key(x,z))
      if(!list)continue
      for(const s of list){
        if(s.stamp===id)continue
        s.stamp=id
        const door=s.box.acousticDoor
        if(door&&(door===skip||door.aperture>.98))continue
        const t=entry(s.box,p,dx,dy,dz)
        if(t>=0&&visit(s,t))return true
      }
    }
    return false
  }

  // Geometric attenuation, high-frequency transmission loss and diffraction
  // are kept separate. If there is a clear two-leg path via an open doorway,
  // the strongest arrival comes from that doorway, not from behind the wall.
  function path(ear,point,fast=false,skip=null){
    const d=distance(ear,point)
    let loss=0,cut=20000,previous=-2,door
    if(d>.3)trace(ear,point,({box,b},t)=>{
      const panel=box.acousticDoor
      if((door&&panel===door)||Math.abs(previous-t*d)<.26)return false
      previous=t*d
      door=panel
      const closed=panel?Math.pow(1-panel.aperture,.65):1
      loss+=b.loss*closed
      cut=Math.min(cut,20000*Math.pow(b.cut/20000,closed))
      return loss>=43
    },skip)
    const route={distance:d,point,volume:Math.pow(10,-loss/20),cut,loss}
    if(fast||loss<10||d>25||Math.abs(ear.y-point.y)>3.4)return route
    let limit=d+7
    const intercept=(e,t)=>t>.002&&!e.b.soft
    for(const portal of doors){
      if(portal===skip||portal.aperture<.08)continue
      const opening=portal.center
      if(Math.abs(opening.y-ear.y)>2.2)continue
      const length=distance(ear,opening)+distance(point,opening)
      if(length>=limit||trace(ear,opening,intercept,portal)||trace(opening,point,intercept,portal))continue
      const fraction=Math.sqrt(portal.aperture)*.72/(1+.32*(length-d))
      if(fraction<=route.volume)continue
      limit=length
      route.point=opening
      route.distance=length
      route.volume=fraction
      route.loss=-20*Math.log10(fraction)
      route.cut=2800+6100*fraction
    }
    return route
  }

  // Use the face actually hit by a room probe. Its tangent can be
  // oblique to the grid, particularly at the stairs and classroom doors.
  function face(box,p,dx,dy,dz,length,b){
    const x=p.x+dx*length-box.x,z=p.z+dz*length-box.z
    const u=x*box.a+z*box.b,v=z*box.a-x*box.b
    let nx=0,ny=0,nz=0
    if(dy)ny=-dy
    else if(Math.abs(Math.abs(u)-box.w)<Math.abs(Math.abs(v)-box.d)){
      nx=Math.sign(u)*box.a
      nz=Math.sign(u)*box.b
    }else{
      nx=-Math.sign(v)*box.b
      nz=Math.sign(v)*box.a
    }
    const offset=nx*(p.x+dx*length)+ny*(p.y+dy*length)+nz*(p.z+dz*length)
    return {nx,ny,nz,offset,box,reflect:b.reflect,cut:box.acousticDoor?3900:glass.test(box.name)?9500:6100}
  }
  // Reflect the source across each plane and intersect the straight line
  // from that virtual image to the ear. Both real legs must stay clear,
  // and the bounce must fall on the finite surface that was measured.
  function reflections(room,ear,source){
    const paths=[]
    for(const [index,plane] of room.planes.entries()){
      if(!plane)continue
      const {nx,ny,nz,offset,box,cut}=plane
      const reflect=plane.reflect*(1-(box?.acousticDoor?.aperture??0))
      if(reflect<.03||box?.disabled&&!box.acousticDoor)continue
      const a=ear.x*nx+ear.y*ny+ear.z*nz-offset
      const b=source.x*nx+source.y*ny+source.z*nz-offset
      if(a<.04||b<.04||a+b>30)continue
      const t=a/(a+b)
      const x=ear.x+(source.x-2*b*nx-ear.x)*t
      const y=ear.y+(source.y-2*b*ny-ear.y)*t
      const z=ear.z+(source.z-2*b*nz-ear.z)*t
      if(box){
        const u=x-box.x,v=z-box.z
        if(Math.abs(u*box.a+v*box.b)>box.w+.005||Math.abs(v*box.a-u*box.b)>box.d+.005||
          Math.abs(y-box.y)>box.dy+.005)continue
      }
      const hit={x,y,z}
      const blocked=(s,k)=>k>.002&&s.box!==box&&!s.b.soft
      if(trace(ear,hit,blocked)||trace(source,hit,blocked))continue
      const length=distance(ear,hit)+distance(source,hit)
      paths.push({index,hit,length,reflect,cut})
    }
    return paths
  }
  function ray(p,dx,dy,dz){
    const range=dy?12:21
    let length=range,reflect=0,plane=null
    trace(p,{x:p.x+dx*range,y:p.y+dy*range,z:p.z+dz*range},({b,box},t)=>{
      if(b.soft||t<.005||t*range>=length)return
      length=t*range
      plane=face(box,p,dx,dy,dz,length,b)
      reflect=b.reflect*(1-(box.acousticDoor?.aperture??0))
    })
    return {length,reflect,dx,dz,plane}
  }
  function room(p,surface,floorY=p.y-1.5){
    const walls=[ray(p,-1,0,0),ray(p,1,0,0),ray(p,0,0,-1),ray(p,0,0,1)]
    const roof=ray(p,0,1,0)
    const w=walls[0].length+walls[1].length,d=walls[2].length+walls[3].length
    const height=scene==='HomeScene'?2.95:roof.reflect?roof.length+1.5:3.6
    const covered=scene==='HomeScene'||roof.reflect>0
    const enclosed=walls.filter(r=>r.reflect>.3&&r.length<15).length
    const corridor=Math.max(w,d)/Math.max(.9,Math.min(w,d))>2.6
    const soft=surface==='Carpet'||surface==='Grass'
    const volume=w*d*height
    // Sabine estimate using the measured dimensions and absorption of
    // painted walls, a suspended ceiling, and the actual floor material.
    const absorption=w*d*(.19+(soft?.46:surface==='Wood'?.13:.07))+
      2*height*(w+d)*(scene==='HomeScene'?.31:corridor?.12:.17)+volume*.038
    const decay=covered?clamp(.161*volume/Math.max(1,absorption),.22,1.95):.15+.045*enclosed
    const wet=covered?(soft?.125:corridor?.26:.19):.022+.012*enclosed
    const seen=new Set()
    const planes=walls.map(({plane})=>{
      if(!plane||seen.has(plane.box))return null
      seen.add(plane.box)
      return plane
    })
    const wood=surface==='Wood'
    planes.push({nx:0,ny:1,nz:0,offset:floorY,reflect:soft?.13:wood?.49:.66,cut:soft?1800:wood?4600:7500})
    planes.push(roof.plane??(scene==='HomeScene'?
      {nx:0,ny:-1,nz:0,offset:-floorY-height,reflect:.54,cut:4200}:null))
    return {surface,covered,corridor,enclosed,width:w,depth:d,height,walls,planes,decay,wet}
  }
  return {path,room,reflections}
}
