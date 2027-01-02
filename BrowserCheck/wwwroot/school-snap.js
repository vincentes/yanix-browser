import * as T from './vendor/three.module.min.js'
import {padAxes} from './controller.js'

// The sheet owns the keyboard until the loss controller changes scene.
// Continue using its down events, but release held directions on keyup
// even when the canvas has lost focus or a touch has been cancelled.
const directions={KeyW:'Up',ArrowUp:'Up',KeyS:'Down',ArrowDown:'Down',
  KeyD:'Right',ArrowRight:'Right',KeyA:'Left',ArrowLeft:'Left'}
export function snapInput(view){
  const scope=new AbortController(),opts={signal:scope.signal}
  const held=new Set(),pointers=new Map()
  let dx=0,dz=0,look=0,press='',prompt=false
  const old=view.style.touchAction
  view.style.touchAction='none'
  function key(button,event){
    if(event?.repeat)return
    if(button==='X'||button==='LB'||button==='ShiftRight')press=button==='X'?'X':'LB'
    else if(directions[event?.code])held.add(event.code)
  }
  function clear(){
    held.clear()
    pointers.clear()
    dx=dz=look=0
    press=''
  }
  window.addEventListener('blur',clear,opts)
  window.addEventListener('keyup',e=>held.delete(e.code),opts)
  document.addEventListener('visibilitychange',clear,opts)
  view.addEventListener('pointerdown',e=>{
    if(e.button!==0)return
    view.setPointerCapture(e.pointerId)
    const touch=e.pointerType!=='mouse',box=view.getBoundingClientRect()
    const move=touch&&e.clientX<box.left+box.width/2&&!Array.from(pointers.values()).some(p=>p.move)
    pointers.set(e.pointerId,{x:e.clientX,y:e.clientY,last:e.clientX,move,touch,travel:0})
  },opts)
  view.addEventListener('pointermove',e=>{
    const p=pointers.get(e.pointerId)
    if(!p){
      if(e.pointerType==='mouse')look+=e.movementX*.024
      return
    }
    const x=e.clientX-p.x,z=p.y-e.clientY
    p.travel=Math.max(p.travel,Math.hypot(x,z))
    if(p.move){
      const r=Math.max(36,view.clientHeight*.12,Math.hypot(x,z))
      dx=x/r
      dz=z/r
    }else look+=(e.clientX-p.last)*(p.touch?30/Math.max(view.clientWidth,1):.024)
    p.last=e.clientX
  },opts)
  function release(e){
    const p=pointers.get(e.pointerId)
    if(!p)return
    pointers.delete(e.pointerId)
    if(p.move)dx=dz=0
    if(e.type==='pointerup'&&p.travel<10)press=prompt?'X':'LB'
  }
  for(const type of ['pointerup','pointercancel','lostpointercapture'])view.addEventListener(type,release,opts)
  function sample(frames){
    const [px,pz,turn]=padAxes()
    const down=dir=>Number([...held].some(code=>directions[code]===dir))
    const x=down('Right')-down('Left')+dx+px,z=down('Up')-down('Down')+dz+pz
    const length=Math.max(1,Math.hypot(x,z))
    const input=[press,frames,x/length,z/length,look+turn*frames*.62]
    press=''
    look=0
    return input
  }
  return {sample,key,setPrompt(v){prompt=v},dispose(){
    scope.abort()
    view.style.touchAction=old
    clear()
  }}
}

// Reuse the existing campus, rigs, and streamed props. Only the native
// loss sequence advances. Calling crowd.update would advance the timetable.
export function snapScene({actor,crowd,renderer,level,canvas,camera,stream,bag,call},view){
  const hero=actor(),cast=crowd(),eye=new T.PerspectiveCamera(60,1,.035,camera.far)
  const people=new Map(cast.people.map(person=>[person.info.id,person]))
  const original=new Map(),filter=canvas.style.filter
  let held=0,control
  const remember=(root,visible=root.visible)=>{
    if(!original.has(root))original.set(root,[visible,root.position.clone(),root.quaternion.clone()])
  }
  remember(hero.root)
  for(const p of cast.people)if(p.rig&&!p.fallen){
    remember(p.rig.root)
    p.rig.root.visible=false
  }
  function place(rig,row){
    rig.root.visible=true
    rig.root.position.fromArray(row.at)
    rig.root.rotation.y=row.yaw
    rig.seek(row.clip,row.time,true)
  }
  function draw(s){
    if(s.live){
      control??=snapInput(view)
      control.setPrompt(s.prompt)
    }
    const black=s.phase==='end'&&s.eye[1]>100
    view.style.background=black?'black':'transparent'
    if(black)return
    place(hero,s)
    stream()?.tick(hero.root.position)
    const tool=s.armed?s.tool:0
    if(tool!==held){
      bag()?.snapTool(tool,held)
      held=tool
    }
    for(const row of s.actors){
      const p=people.get(row.id)
      if(!p||p.fallen)continue
      const distance=(row.at[0]-s.at[0])**2+(row.at[1]-s.at[1])**2+(row.at[2]-s.at[2])**2
      if(!row.visible||distance>36*36){
        if(p.rig)p.rig.root.visible=false
        continue
      }
      const existing=p.rig?.root
      const rig=cast.show(p,distance<100,distance)
      if(!original.has(rig.root)){
        remember(rig.root,existing?.visible??false)
        rig.setProps([])
      }
      place(rig,row)
    }
    if(camera.aspect!==eye.aspect){
      eye.aspect=camera.aspect
      eye.updateProjectionMatrix()
    }
    eye.position.set(s.eye[0],s.eye[1],-s.eye[2])
    eye.lookAt(s.focus[0],s.focus[1],-s.focus[2])
    // Keep the authored overlay sharp while the world loses saturation.
    const fade=Math.min(1,Math.max(0,(s.timer-2)/7))
    canvas.style.filter='grayscale('+fade+') contrast('+(1+.32*fade+.35*s.glitch)+')'
    renderer.render(level,eye)
  }
  return {draw,key:(button,event)=>control?.key(button,event),
    step:frames=>call('SchoolSnap',...control.sample(frames)),
    dispose(){
      control?.dispose()
      if(held)bag()?.snapTool(0,held)
      canvas.style.filter=filter
      for(const [root,[visible,p,q]] of original){
        root.visible=visible
        root.position.copy(p)
        root.quaternion.copy(q)
      }
      original.clear()
    }}
}
