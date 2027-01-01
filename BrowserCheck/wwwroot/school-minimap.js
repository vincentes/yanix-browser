import {schoolWaypoint} from './school-waypoint.js'
import {installMapKey} from './school-key.js'
import {campusPlaces,drawPlace,levelPlaces} from './school-places.js'
import {hudFrame} from './school-hud.js'

// School navigation is read-only. Running MapScript here would pause the day,
// consume controls and change the player's last full-screen map position.
const width=216,height=134,originX=width/2,originY=height*.61
const ink='#191928',paper='#fffaf7',accent='#ff80ba',pinColor='#ffda75'
const TAU=Math.PI*2

export function floorAt(floors,y,previous=-1){
  // The scene uses the height of each slab as its map plane. Use both
  // directions of travel on a staircase to avoid flicker at the landing.
  let best=0
  for(let i=1;i<floors.length;i++){
    const middle=(floors[i-1].center[1]+floors[i].center[1])/2
    if(y<middle+(previous<0?0:previous<i?.18:-.18))break
    best=i
  }
  return best
}

// World space has +z north. Map space looks along the orbit camera, so
// rotating the camera right moves north to the left of the player.
export function mapOffset(x,z,angle,scale){
  const c=Math.cos(angle),s=Math.sin(angle)
  return [(x*c-z*s)*scale,-(x*s+z*c)*scale]
}

export function edge(dx,dy,pad=12){
  const t=Math.min(1,(originX-pad)/Math.abs(dx),
    (dy<0?originY-pad:height-originY-pad)/Math.abs(dy))
  return [originX+dx*t,originY+dy*t]
}

// The original plans use closely related pink shades for buildings, walls,
// paths and lawns. Separate them for thumbnail scale. Full map art is shared
// as a compressed blob and never painted into or recolored by this view.
async function plan(blob,floor){
  const w=1280,h=Math.round(w*floor.height/floor.width)
  const image=await createImageBitmap(blob,{resizeWidth:w,resizeHeight:h,resizeQuality:'medium'})
  const layer=document.createElement('canvas')
  layer.width=w;layer.height=h
  const ctx=layer.getContext('2d',{willReadFrequently:true})
  ctx.drawImage(image,0,0,w,h)
  image.close()
  const pixels=ctx.getImageData(0,0,w,h)
  const d=pixels.data
  for(let i=0;i<d.length;i+=4){
    const r=d[i],g=d[i+1],b=d[i+2]
    let rgb
    if(r<g-10)rgb=0x69aabf
    else if(g>245)rgb=0x43565a
    else if(g<145)rgb=0x272839
    else if(g<183)rgb=g>164?0x9895a5:0x898796
    else if(g<211&&b>234)rgb=0xd6d3cf
    else rgb=0x505e66
    d[i]=rgb>>>16;d[i+1]=rgb>>8&255;d[i+2]=rgb&255
  }
  ctx.putImageData(pixels,0,0)
  return createImageBitmap(layer)
}

function path(ctx,points){
  ctx.beginPath()
  ctx.moveTo(points[0],points[1])
  for(let i=2;i<points.length;i+=2)ctx.lineTo(points[i],points[i+1])
}
function outline(ctx,fill=paper,border=ink,weight=2){
  ctx.closePath()
  ctx.lineWidth=weight
  ctx.strokeStyle=border
  ctx.stroke()
  ctx.fillStyle=fill
  ctx.fill()
}
function lettering(ctx,value,x,y,size=11){
  ctx.font='800 '+size+'px system-ui, sans-serif'
  ctx.textAlign='center';ctx.textBaseline='middle'
  ctx.lineWidth=3
  ctx.strokeStyle=ink;ctx.fillStyle=paper
  ctx.strokeText(value,x,y);ctx.fillText(value,x,y)
}

function arrow(ctx,heading){
  ctx.save()
  ctx.translate(originX,originY)
  ctx.rotate(heading)
  ctx.shadowColor='#14131dd9';ctx.shadowBlur=3;ctx.shadowOffsetY=1
  path(ctx,[0,-10,7,7,0,4,-7,7])
  outline(ctx,paper,ink,3.2)
  ctx.restore()
}
function destination(ctx,x,y,type,floorDelta,place){
  ctx.save()
  ctx.translate(x,y)
  ctx.beginPath()
  ctx.arc(0,0,place?13:9,0,TAU)
  outline(ctx,place?pinColor:accent,ink,3.5)
  ctx.fillStyle=ink
  if(place){
    ctx.beginPath()
    ctx.arc(0,0,10.6,0,TAU)
    ctx.fill()
    drawPlace(ctx,place,0,0,place.kind==='Classroom'?.9:1.1)
  }else if(type==='gate'){
    path(ctx,[-6,0,0,-5,6,0,4,0,4,5,1,5,1,1,-1,1,-1,5,-4,5,-4,0])
    ctx.fill()
  }else if(type==='desk'){
    path(ctx,[-7,-1,0,-4.5,7,-1,0,2.5])
    ctx.fill()
    path(ctx,[-4,1,-4,3,0,5,4,3,4,1,0,3.5])
    ctx.fill()
    ctx.fillRect(5,-1,1.2,4)
  }else{
    path(ctx,[0,-5,5,0,0,5,-5,0])
    ctx.fill()
  }
  if(floorDelta){
    const side=x>width-29?-1:1,up=floorDelta>0?1:-1
    ctx.translate(side*(place?18:13),0)
    path(ctx,[-3,up*2,0,-up*3,3,up*2])
    outline(ctx,paper,ink,3)
  }
  ctx.restore()
}
function stairs(ctx,x,y){
  if(x<9||x>width-9||y<9||y>height-9||Math.hypot(x-originX,y-originY)<16)return
  path(ctx,[x-5,y+4,x-2,y+4,x-2,y+1,x+1,y+1,x+1,y-2,x+4,y-2,x+4,y-5])
  ctx.strokeStyle=ink;ctx.lineWidth=4.2;ctx.stroke()
  ctx.strokeStyle=paper;ctx.lineWidth=1.6;ctx.stroke()
  return true
}

function north(ctx,x,y){
  ctx.beginPath();ctx.arc(x,y,7.2,0,TAU)
  ctx.fillStyle=ink;ctx.fill()
  lettering(ctx,'N',x,y+.5,9.5)
}
const navigation=[
  {name:'You',paint(ctx){ctx.translate(-originX,-originY);arrow(ctx,0)}},
  {name:'North',paint(ctx){north(ctx,0,0)}},
  {name:'Stairs',paint(ctx){ctx.translate(-16,-16);stairs(ctx,16,16)}},
  {name:'Your class',paint(ctx){destination(ctx,0,0,'desk',0)}},
  {name:'Exit',paint(ctx){destination(ctx,0,0,'gate',0)}},
  {name:'Destination',paint(ctx){destination(ctx,0,0,'other',0)}}
]

function trace(ctx,points,index,position,floor,scale,follow,lines,color){
  ctx.beginPath()
  if(follow)ctx.moveTo(0,0)
  let join=follow
  for(let i=index;i<points.length;i++){
    const p=points[i]
    const visible=Math.abs(p.y-floor.center[1])<=2.25
    const x=p.x-position.x,y=position.z-p.z
    if(join&&visible){
      ctx.lineTo(x,y)
      lines.push([i===index?position:points[i-1],p])
    }
    else if(visible)ctx.moveTo(x,y)
    join=visible
  }
  ctx.strokeStyle='#342037';ctx.lineWidth=6.1/scale;ctx.stroke()
  ctx.strokeStyle=color;ctx.lineWidth=3.6/scale;ctx.stroke()
}

// Never cover a navigation cue or draw half a glyph on the frame edge.
// The route is in world coordinates, so its clearance scales with the map.
function blocksPath(place,lines,r){
  for(const [a,b] of lines){
    const dx=b.x-a.x,dz=b.z-a.z
    const px=place.x-a.x,pz=place.z-a.z
    const t=Math.max(0,Math.min(1,(dx*px+dz*pz)/(dx*dx+dz*dz||1)))
    if((px-t*dx)**2+(pz-t*dz)**2<r*r)return true
  }
  return false
}

export function visiblePlaces(places,offset,zoom,iconScale,blocked,lines){
  const candidates=[]
  for(const place of places){
    const [dx,dy]=offset(place)
    const x=originX+dx,y=originY+dy
    const r=(place.kind==='Classroom'?12:9)*iconScale
    if(x<r+3||x>width-r-3||y<r+3||y>height-r-3)continue
    candidates.push({place,x,y,r,d:dx*dx+dy*dy})
  }
  // When several symbols compete for space (e.g. the gym and Sports Club),
  // show the one nearest the player, irrespective of map label order.
  const chosen=[]
  candidates.sort((a,b)=>a.d-b.d)
  for(const {place,x,y,r} of candidates){
    if(blocked.some(([a,b,u])=>(x-a)**2+(y-b)**2<(r+u+1)**2))continue
    if(blocksPath(place,lines,(r+3)/zoom))continue
    blocked.push([x,y,r])
    chosen.push({place,x,y})
  }
  return chosen
}

function paint(ctx,texture,floors,n,landings,position,look,facing,route,trail,goal,gate,places,iconScale){
  const floor=floors[n]
  // Widen smoothly along the long entrance avenue and zoom in indoors.
  const outdoor=Math.min(1,Math.max(0,(Math.max(Math.abs(position.z),Math.abs(position.x))-31)/30))
  const scale=width/(67+85*outdoor)
  const [mx,,mz]=floor.center
  ctx.lineJoin='round';ctx.lineCap='round'
  ctx.fillStyle='#39474e'
  ctx.fillRect(0,0,width,height)
  ctx.save()
  ctx.translate(originX,originY)
  ctx.rotate(-look)
  ctx.scale(scale,scale)
  ctx.drawImage(texture,mx-position.x-floor.width/2,position.z-mz-floor.height/2,floor.width,floor.height)
  const points=route?.points??trail
  const selected=route?.place
  const lines=[]
  if(points?.length)trace(ctx,points,route?.i??0,position,floor,scale,!!route,lines,selected?pinColor:accent)
  ctx.restore()

  // A short sight cone shows the view direction even when walking backwards.
  const cone=ctx.createRadialGradient(originX,originY,4,originX,originY,43)
  cone.addColorStop(0,'#ffffff85');cone.addColorStop(1,'#ffffff00')
  path(ctx,[originX,originY,originX-27,originY-42,originX+27,originY-42])
  ctx.fillStyle=cone;ctx.fill()
  const offset=p=>mapOffset(p.x-position.x,p.z-position.z,look,scale)
  const target=route?.end??points?.at(-1)??goal
  let pin
  if(target){
    const [x,y]=offset(target)
    if(Math.hypot(x,y)>(selected?26:17))pin=edge(x,y,selected?16:13)
    else if(selected&&floorAt(floors,target.y)!==n)pin=[originX+33,originY]
  }
  const floorDelta=pin?floorAt(floors,target.y)-n:0
  // Compass is on the bezel. Slide past an objective on the same bearing.
  let [nx,ny]=edge(-Math.sin(look)*width,-Math.cos(look)*width,10)
  if(pin&&Math.hypot(pin[0]-nx,pin[1]-ny)<31){
    if(nx<=11||nx>=width-11)ny=pin[1]+(pin[1]<originY?25:-25)
    else nx=pin[0]+(pin[0]<originX?32:-32)
  }
  const right=nx<36&&ny>height-26||pin&&pin[0]<39&&pin[1]>height-28
  const floorX=right?width-15:15
  const blocked=[[originX,originY,11],[nx,ny,7.2],[floorX,height-10,12]]
  if(pin){
    blocked.push([...pin,selected?15:11])
    const shift=selected?18:13
    if(floorDelta)blocked.push([pin[0]+(pin[0]>width-29?-shift:shift),pin[1],5])
  }
  for(const landing of landings){
    if(landing.pool&&n>1)continue
    const [dx,dy]=offset(landing)
    const x=originX+dx,y=originY+dy
    if(pin&&Math.hypot(pin[0]-x,pin[1]-y)<(selected?24:20))continue
    if(stairs(ctx,x,y))blocked.push([x,y,7])
  }
  const visible=visiblePlaces(selected&&pin?places.filter(p=>p!==selected):places,offset,scale,iconScale,blocked,lines)
  for(const {place,x,y} of visible)drawPlace(ctx,place,x,y,iconScale)
  if(pin){
    const type=!points?.length||goal&&target.distanceTo?.(goal)<2?(goal===gate?'gate':'desk'):'other'
    destination(ctx,...pin,type,floorDelta,selected)
  }
  north(ctx,nx,ny)
  lettering(ctx,n===floors.length-1?'RF':(n+1)+'F',floorX,height-10,11)
  arrow(ctx,facing-look)
  if(selected&&pin)visible.push({place:selected,x:pin[0],y:pin[1]})
  return visible
}

export function schoolMinimap({host,signal,metadata,floorData,areas,gate,locker,classic,doors,landmarks,findPath,onSelect,openMap}){
  const canvas=document.createElement('canvas')
  canvas.className='schoolMinimap'
  canvas.setAttribute('aria-label','School minimap')
  canvas.hidden=true
  host.append(canvas)
  const ctx=canvas.getContext('2d')
  const landings=[]
  for(const name of ['NWStairs','NEStairs','SWStairs','SEStairs','PoolStairs']){
    const a=areas?.[name]
    if(a)landings.push({x:(a[0]+a[3])/2,z:(a[2]+a[5])/2,pool:name==='PoolStairs'})
  }
  let frame
  function resize(){
    frame=hudFrame(innerWidth,innerHeight)
    canvas.style.left=frame.marginX+'px'
    canvas.style.bottom=frame.mapBottom+'px'
    canvas.style.width=frame.mapWidth+'px'
  }
  resize()
  window.addEventListener('resize',resize,{signal})
  const toggle=document.querySelector('#minimap')
  const cache=new Map()
  let floors,places,description,shown=[],pending=false,retry=0,previous=-1,prior=-Infinity,lastKey
  const waypoint=schoolWaypoint(findPath,doors,p=>floors[floorAt(floors,p.y)].center[1])
  let markers=[],position
  function select(place){
    waypoint.select(place)
    lastKey=null
    onSelect?.(place)
  }
  function locations(view,n){
    if(!floors){
      floors=view.floors
      const levels=floors.map(()=>[])
      for(const place of campusPlaces(view,{classic,areas,gate,locker,doors,landmarks})){
        levels[floorAt(floors,place.y)].push(place)
      }
      places=levels.map((_,i)=>levelPlaces(levels,i))
      if(toggle)installMapKey(toggle,signal,levels,canvas,()=>shown,navigation,{
        select,get place(){return waypoint.place}
      })
    }
    return places[n]
  }
  function markerAt(e){
    const rect=canvas.getBoundingClientRect()
    let found,range=e.pointerType==='touch'?16:11
    for(const {place,x,y} of markers){
      const d=Math.hypot(e.clientX-rect.left-rect.width*x/width,e.clientY-rect.top-rect.height*y/height)
      if(d<range){found=place;range=d}
    }
    return found
  }
  canvas.addEventListener('pointermove',e=>{
    const target=markerAt(e)
    canvas.title=target?(target===waypoint.place?'Clear trail to ':'Show trail to ')+target.name:'Open school map'
  },{signal})
  // A touch tray can close before the browser synthesizes its click. Accept
  // only gestures that started on the minimap itself.
  let press
  canvas.addEventListener('pointerdown',e=>{
    press=!press&&e.isPrimary&&e.button===0?e:null
    if(press)canvas.setPointerCapture(e.pointerId)
  },{signal})
  canvas.addEventListener('pointerup',e=>{
    const start=press
    press=null
    if(!start||e.pointerId!==start.pointerId||canvas.hidden||!position||
       Math.hypot(start.clientX-e.clientX,start.clientY-e.clientY)>8)return
    const target=markerAt(e)
    if(target)select(target===waypoint.place?null:target)
    else openMap?.(position)
  },{signal})
  canvas.addEventListener('lostpointercapture',()=>{press=null},{signal})
  function hide(){if(!canvas.hidden)canvas.hidden=true}
  async function prepare(y){
    pending=true
    try{
      if(!floors){
        const view=await metadata()
        if(signal.aborted)return
        locations(view,0)
      }
      if(signal.aborted)return
      const n=floorAt(floors,y,previous)
      if(cache.has(n))return
      const data=await floorData(n)
      if(signal.aborted)return
      const image=await plan(data,floors[n])
      if(signal.aborted){image.close();return}
      cache.set(n,image)
      // Keep the previous floor for quick reversals on stairs.
      if(cache.size>2){
        const drop=[...cache.keys()].find(i=>i!==n&&i!==previous)
        cache.get(drop).close();cache.delete(drop)
      }
    }catch(e){
      if(!signal.aborted){
        console.warn('School minimap unavailable',e)
        retry=performance.now()+10000
      }
    }finally{pending=false}
  }
  function update(time,pos,look,facing,route,trail,goal){
    position=pos
    if(!pos||signal.aborted||toggle?.getAttribute('aria-pressed')==='false'){hide();return}
    if(!canvas.hidden&&time-prior<1000/35)return
    prior=time
    const n=floors?floorAt(floors,pos.y,previous):-1
    const texture=cache.get(n)
    if(!texture){
      hide()
      if(!pending&&time>=retry)prepare(pos.y)
      return
    }
    // Start decoding the next slab while approaching the stairs. If we
    // have just come down, keep the level we left until the descent resumes.
    if(!pending&&time>=retry){
      const dy=pos.y-floors[n].center[1]
      const next=dy<-.08?n-1:dy>.08?n+1:n===0?1:n===floors.length-1?n-1:null
      if(next!=null&&floors[next]&&!cache.has(next)&&landings.some(p=>Math.hypot(pos.x-p.x,pos.z-p.z)<9))
        prepare(floors[next].center[1])
    }
    const iconScale=document.documentElement.classList.contains('touchEnabled')?1.18:1
    const ratio=Math.min(3,Math.max(1.5,frame.mapWidth*devicePixelRatio/width))
    const w=Math.round(width*ratio),h=Math.round(height*ratio)
    // Explicit walking and trail commands take precedence until they end.
    if(!route&&!trail?.length)route=waypoint.update(time,pos)
    const points=route?.points??trail
    if(!canvas.hidden&&lastKey&&lastKey.points===points&&lastKey.goal===goal&&lastKey.i===route?.i&&
       lastKey.w===w&&lastKey.iconScale===iconScale&&previous===n&&Math.abs(lastKey.x-pos.x)<.01&&Math.abs(lastKey.z-pos.z)<.01&&
       Math.abs(lastKey.look-look)<.001&&Math.abs(lastKey.facing-facing)<.001)return
    lastKey={points,goal,iconScale,i:route?.i,w,x:pos.x,z:pos.z,look,facing}
    previous=n
    if(canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h}
    ctx.setTransform(w/width,0,0,h/height,0,0)
    const visible=paint(ctx,texture,floors,n,landings,pos,look,facing,route,trail,goal,gate,places[n],iconScale)
    markers=visible
    shown=visible.map(item=>item.place)
    const names=(route?.place?'Pinned '+route.place.name+'. ':'')+shown.map(place=>place.name).join(', ')
    if(names!==description){
      canvas.setAttribute('aria-description',names)
      description=names
    }
    canvas.dataset.floor=String(n+1)
    if(route?.place){
      canvas.dataset.pin=route.place.name
      canvas.dataset.pinFloor=String(floorAt(floors,route.end.y)+1)
    }else if(canvas.dataset.pin){
      delete canvas.dataset.pin
      delete canvas.dataset.pinFloor
    }
    if(points?.length)canvas.dataset.route=route?.place?'pin':route?'walk':'trail'
    else delete canvas.dataset.route
    canvas.hidden=false
  }
  signal.addEventListener('abort',()=>{
    for(const image of cache.values())image.close()
    cache.clear();canvas.remove()
  },{once:true})
  return {update,hide,locations,select,get pinned(){return waypoint.place},route:waypoint.update}
}
