import {mapPins,mapProjection,mapZoom,drawMapTrail} from './school-map-pins.js'
import {mobile} from './device.js'
import {touchGesture} from './touch.js'
import {schoolMinimap,floorAt} from './school-minimap.js'
import {connectedPad} from './controller.js'
import {bank,compose,drawPrompts,label,sprite} from './ngui.js'

// The map's orthographic camera sees the floor quads and the top-down
// classroom panel. The compass, border and controls use the normal UI camera.
function projected(view){
  const snapshot=view.nodes.map(n=>({
    ...n,active:n.active||n.go===view.compass,
    s:n.widgets.some(w=>w.id===view.border)?[1,1,1]:n.s,
    widgets:n.widgets.map(w=>w.id===view.elevation?{...w,enabled:1}:w)
  }))
  const items=compose(view,snapshot,{scene:'SchoolScene'})
  return {
    placeFont:items.find(({node,widget})=>node.tag==='Rooms'&&widget.kind==='UILabel')?.widget.font,
    border:items.find(({widget:w})=>w.id===view.border),
    hud:items.filter(({node:n,widget:w})=>n.tag==='Hud'&&w.id!==view.border)
  }
}

function paint(ctx,ui,w,a,b,c,d,x,y,alpha=1){
  ctx.save()
  ctx.transform(a,b,c,d,x,y)
  ctx.translate(-w.w*(w.pivot%3)/2,-w.h*Math.floor(w.pivot/3)/2)
  ctx.globalAlpha=alpha
  if(w.kind==='UILabel')label(ctx,w,ui,false)
  else sprite(ctx,w,ui)
  ctx.restore()
}

function render(canvas,view,ui,layout,state,bitmap,icons,pad,route,pins,places,pose){
  const ratio=Math.min(devicePixelRatio,2),width=innerWidth,height=innerHeight
  const w=Math.round(width*ratio),h=Math.round(height*ratio)
  if(canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h}
  const ctx=canvas.getContext('2d')
  ctx.setTransform(ratio,0,0,ratio,0,0)
  ctx.clearRect(0,0,width,height)
  const sx=width*9/16*Math.sqrt(3)/2,sy=height*Math.sqrt(3)/2
  const hud=({node,widget},scale=[1,1])=>{
    const m=node.m.elements
    if(widget.id===view.elevation)widget={...widget,text:state.elevation}
    paint(ctx,ui,widget,sx*m[0]*scale[0],-sy*m[1],-sx*m[4],sy*m[5]*scale[1],
      width/2+sx*m[12],height/2-sy*m[13],node.alpha)
  }
  hud(layout.border,state.border)
  const projection=mapProjection(state,width,height)
  const {left,top,right,bottom,k,X,Y}=projection
  const cy=state.camera[1]
  const ground=view.floors.findLastIndex(f=>f.center[1]<=cy)
  const floor=view.floors[ground]
  // The higher floors are opaque. Clip room labels and character markers
  // below the active floor and above the camera's near plane.
  const visible=height=>height>=floor.center[1]&&height<=cy
  ctx.save()
  ctx.beginPath()
  ctx.rect(left,top,right-left,bottom-top)
  ctx.clip()
  ctx.fillStyle='white'
  ctx.fillRect(left,top,right-left,bottom-top)
  if(bitmap){
    const [mx,,mz]=floor.center
    ctx.imageSmoothingQuality='high'
    ctx.drawImage(bitmap,X(mx-floor.width/2),Y(mz+floor.height/2),floor.width*k,floor.height*k)
    drawMapTrail(ctx,projection,route,floor,pose)
    if(state.shown&&state.border[0]>1.2)pins.sync(places,projection,route?.place,ui.fonts.get(layout.placeFont))
    else pins.hide()
    for(const {at:[a,b,c],texture,size} of state.icons){
      const icon=icons.get(texture)??icons.get('rival')
      if(!visible(b)||!icon)continue
      const dim=size*k*mapZoom
      ctx.drawImage(icon,X(a)-dim/2,Y(c)-dim/2,dim,dim)
    }
  }
  ctx.restore()
  if(state.compass)for(const item of layout.hud)hud(item)
  if(document.documentElement.classList.contains('touchEnabled'))return []
  const record={s:{scene:'SchoolScene',prompts:state.prompts,controlKeys:pad?['A','B','X','Y']:null},
    bindings:{B:true,X:true,Y:true},hits:[]}
  drawPrompts(record,ctx,ratio)
  return record.hits
}

const controls={Space:'Space',KeyQ:'B',Escape:'B',KeyF:'X',KeyR:'Y'}
const controllerButtons={1:'B',2:'X',3:'Y',8:'Back'}
const dead=v=>Math.abs(v??0)>.18?v:0

export function schoolMap({host,call,get,signal,notify,areas,gate,classic,locker,doors,landmarks,onSelect}){
  const chart=document.createElement('div')
  chart.className='schoolChart'
  chart.hidden=true
  const canvas=document.createElement('canvas')
  canvas.className='schoolMap'
  canvas.setAttribute('aria-label','School map')
  canvas.hidden=true
  chart.append(canvas)
  host.append(chart)
  const pins=mapPins(chart,choose)
  const routeLabel=document.createElement('button')
  routeLabel.className='mapTrailLabel'
  routeLabel.type='button'
  chart.append(routeLabel)
  routeLabel.onclick=e=>{if(!e.detail&&mini.pinned)choose(mini.pinned)}
  let view,ui,layout,state,pose,frame,prior=0,hits=[],buttons=[],pad=false
  let drag=null,scroll=0,settle=0,panX
  const icons=new Map(),floors=new Map(),pressed=new Set(),pending=[]
  let loading,packet,loadedFloor=-1,bitmap
  const active=()=>!canvas.hidden&&!signal.aborted
  const request=(name='')=>get('school-map'+name,signal)
  function draw(){
    if(!active()||!layout)return
    const floor=view.floors.findLastIndex(f=>f.center[1]<=state.camera[1])
    if(loadedFloor!==floor){pins.hide();hits=[];return}
    const route=mini.route(performance.now(),pose)
    const places=mini.locations(view,floor)
    hits=render(canvas,view,ui,layout,state,bitmap,icons,pad,route,pins,places,pose)
    const pinned=route?.place
    if(pinned)canvas.dataset.pin=pinned.name
    else delete canvas.dataset.pin
    const level=pinned?floorAt(view.floors,pinned.y):-1
    const suffix=level===floor?'':' ('+(level+1)+'F)'
    const caption=pinned?(route.points.length?'Trail to ':'No route to ')+pinned.name+suffix+'   ×':
      (document.documentElement.classList.contains('touchEnabled')?'Tap a room':'Select a room')+' to set a trail'
    routeLabel.disabled=!pinned
    routeLabel.hidden=!state.shown||state.border[0]<=1.2
    if(pinned)routeLabel.setAttribute('aria-label','Clear trail to '+pinned.name)
    else routeLabel.removeAttribute('aria-label')
    if(routeLabel.textContent!==caption)routeLabel.textContent=caption
  }
  function choose(place){
    if(!active()||!place||!state.shown||!state.enabled)return
    mini.select(place===mini.pinned?null:place)
    draw()
  }
  function floorData(n){
    if(!floors.has(n))floors.set(n,request('/floor/'+n).then(r=>r.blob()).catch(e=>{floors.delete(n);throw e}))
    return floors.get(n)
  }
  let metadataRequest
  const metadata=()=>metadataRequest??=request().then(r=>r.json()).catch(e=>{metadataRequest=null;throw e})
  const mini=schoolMinimap({host,signal,metadata,floorData,areas,gate,classic,locker,doors,landmarks,
    onSelect,openMap:pos=>open(pos),
    findPath:(from,to)=>call('Route',from.x,from.y,from.z,to.x,to.y,to.z)})
  // Retain compressed floor images for quick switching, but only one 4K
  // decoded image. Release the decoded data when this school session ends.
  let wanted=-1
  async function floorImage(n){
    if(n===wanted)return
    wanted=n
    if(n===loadedFloor){draw();return}
    try{
      const blob=await floorData(n)
      if(n!==wanted||signal.aborted)return
      const image=await createImageBitmap(blob,mobile?{resizeWidth:1792,resizeQuality:'high'}:undefined)
      if(n!==wanted||signal.aborted){image.close();return}
      bitmap?.close()
      bitmap=image
      loadedFloor=n
      draw()
    }catch(e){if(n===wanted){wanted=-1;fail(e)}}
  }
  async function load(){
    const [meta,assets,raw]=await Promise.all([
      metadata(),bank(get,'SchoolScene'),request('/icons').then(r=>r.arrayBuffer())
    ])
    if(signal.aborted)return
    view=meta;ui=assets;layout=projected(view)
    const n=new DataView(raw).getUint32(0,true)
    const refs=JSON.parse(new TextDecoder().decode(new Uint8Array(raw,4,n)))
    packet=name=>{
      const ref=refs[name]
      if(!ref)return
      return new Blob([new Uint8Array(raw,4+n+ref[0],ref[1])],{type:'image/png'})
    }
  }
  async function portraits(){
    await (loading??=load())
    if(!active())return
    const names=state.icons.map(i=>i.texture)
    await Promise.all(names.map(async name=>{
      if(icons.has(name))return
      const blob=packet(name)??packet('rival')
      const image=await createImageBitmap(blob)
      if(signal.aborted){image.close();return}
      if(name==='target'){
        const tint=document.createElement('canvas')
        tint.width=image.width;tint.height=image.height
        const ctx=tint.getContext('2d')
        ctx.drawImage(image,0,0)
        ctx.globalCompositeOperation='source-in'
        ctx.fillStyle='red';ctx.fillRect(0,0,tint.width,tint.height)
        image.close();icons.set(name,tint)
      }else icons.set(name,image)
    }))
    draw()
  }

  function run(button,dt,h=0,v=0,z=0){
    state=call('SchoolMap',button,dt,h,v,z,pad,pose.x,pose.y,pose.z)
    // The original camera locks horizontal movement when fully zoomed out.
    // On portrait screens the sides of the campus still extend offscreen.
    const limit=Math.max(0,101-state.size*mapZoom*innerWidth/innerHeight)
    panX=Math.max(-limit,Math.min(limit,(panX??state.camera[0])+h*dt*(pad?100:50)))
    state.camera[0]=panX
    canvas.dataset.size=String(state.size*mapZoom)
    canvas.dataset.center=state.camera.join(',')
    canvas.dataset.floor=state.elevation
  }
  function finish(){
    cancelAnimationFrame(frame)
    chart.hidden=canvas.hidden=true
    pins.hide()
    if(mobile){
      bitmap?.close();bitmap=null;loadedFloor=wanted=-1
      canvas.width=canvas.height=1
    }
    pending.length=0;pressed.clear();drag=null;resetTouch()
    scroll=0
    hits=[]
  }
  function fail(e){
    if(signal.aborted)return
    console.error(e)
    if(!active())return
    try{if(state?.shown)run('Space',.1)}finally{
      finish()
      notify?.('The school map could not be loaded.')
    }
  }
  function gamepad(){
    return connectedPad()
  }
  function poll(g,dt){
    const now=g?.buttons.map(b=>b.pressed)??[]
    for(const [id,k] of Object.entries(controllerButtons)){
      if(now[id]&&!buttons[id]){pending.push(k);pad=true}
    }
    buttons=now
    const ax=g?.axes
    const x=dead(ax?.[0]),y=-dead(ax?.[1]),z=-dead(ax?.[3])
    if(x||y||z)pad=true
    if(pad){drag=null;return [x,y,z]}
    const key=(a,b)=>Number(pressed.has(a))-Number(pressed.has(b))
    const kh=key('KeyD','KeyA')+key('ArrowRight','ArrowLeft')
    const kv=key('KeyW','KeyS')+key('ArrowUp','ArrowDown')
    const axes=[2*kh,2*kv,scroll]
    if(drag){
      // MapScript multiplies mouse pan by 50 * dt and wheel by 1000 * dt.
      axes[0]+=(drag.x-state.camera[0])/(50*dt)
      axes[1]+=(drag.z-state.camera[2])/(50*dt)
      axes[2]+=(state.size-drag.size)/(1000*dt)
      drag=null
    }
    scroll=0
    return axes
  }
  function tick(time){
    if(!active())return
    try{
      const dt=Math.min(.1,Math.max(.001,(time-prior)/1000))
      prior=time
      const [x,y,z]=poll(gamepad(),dt)
      const next=pending[0]
      const press=state.shown&&(state.border[0]>1.2||next==='Space'||next==='Back')?pending.shift():''
      if(press||x||y||z||!state.shown||settle>0){
        run(press||'',dt,x,y,z)
        if(!state.enabled){finish();return}
        if(x||y||z||press)settle=Math.max(settle,.06)
        else settle-=dt
        if(view)floorImage(view.floors.findLastIndex(f=>f.center[1]<=state.camera[1]))
        draw()
      }
      frame=requestAnimationFrame(tick)
    }catch(e){fail(e)}
  }
  function open(pos,controller=false){
    if(active()||signal.aborted||!pos)return false
    clearTimeout(warm)
    pose=pos;pad=controller
    run(pad?'Back':'Space',1/60)
    if(!state.shown)return false
    mini.hide()
    chart.hidden=canvas.hidden=false
    buttons=gamepad()?.buttons.map(b=>b.pressed)??[]
    prior=performance.now();settle=1
    portraits().catch(e=>{loading=null;fail(e)})
    floorImage(view?view.floors.findLastIndex(f=>f.center[1]<=state.camera[1]):0)
    draw()
    frame=requestAnimationFrame(tick)
    return true
  }
  function on(name,handle,where=chart){
    where.addEventListener(name,e=>{
      if(!active()||e.metaKey||e.altKey)return
      e.preventDefault()
      e.stopImmediatePropagation()
      handle(e)
    },{signal,capture:true,passive:false})
  }
  on('keydown',e=>{
    pad=false
    if(e.repeat)return
    if(e.code==='Tab'){
      const list=Array.from(chart.querySelectorAll('button:not([hidden]):not([disabled])'))
      const index=list.indexOf(document.activeElement)
      list[(index+(e.shiftKey?-1:1)+list.length)%list.length]?.focus({preventScroll:true})
      return
    }
    if(e.code==='Enter'&&chart.contains(document.activeElement)){document.activeElement.click();return}
    if(controls[e.code])pending.push(controls[e.code])
    pressed.add(e.code)
  },window)
  on('keyup',e=>pressed.delete(e.code),window)
  function prompt(e){
    const hit=hits.find(h=>Math.abs(h.x-e.clientX)<=h.rx&&Math.abs(h.y-e.clientY)<=h.ry)
    if(hit){pad=false;pending.push(hit.key)}
    return !!hit
  }
  // Keep the point under the fingertip (or the midpoint of a pinch) fixed.
  // Multiple pointer samples can arrive before the next simulation frame.
  const resetTouch=touchGesture(chart,signal,()=>!active(),(before,after)=>{
    if(!state.shown||state.border[0]<=1.2)return
    pad=false
    const [l,b,w,h]=state.rect
    const cx=(l+w/2)*innerWidth,cy=(1-b-h/2)*innerHeight
    const old=drag??{x:state.camera[0],z:state.camera[2],size:state.size}
    const scale=before.gap==null?1:Math.max(8,before.gap)/Math.max(8,after.gap)
    const size=Math.max(4,Math.min(40.75,old.size*scale))
    const unit=2*mapZoom/(innerHeight*h)
    drag={
      x:old.x+((before.x-cx)*old.size-(after.x-cx)*size)*unit,
      z:old.z-((before.y-cy)*old.size-(after.y-cy)*size)*unit,
      size,
    }
  },prompt,e=>{
    const button=e.target.closest('button')
    if(button===routeLabel)choose(mini.pinned)
    else choose(button?.place)
  })
  on('wheel',e=>{
    pad=false
    scroll-=e.deltaY*(e.deltaMode===1?.033:e.deltaMode===2?1:.001)
  })
  window.addEventListener('resize',()=>{drag=null;draw()},{signal})
  window.addEventListener('blur',()=>{drag=null;pressed.clear();scroll=0},{signal})
  // Warm only the full map overlays. The HUD shares the floor requests.
  const warm=mobile?null:setTimeout(()=>{
    if(signal.aborted||active())return
    loading??=load()
    loading.catch(()=>{loading=null})
  },2500)
  signal.addEventListener('abort',()=>{
    clearTimeout(warm)
    finish();chart.remove();bitmap?.close()
    for(const icon of icons.values())icon.close?.()
    floors.clear();icons.clear()
  },{once:true})
  return {open,mini,get active(){return active()}}
}
