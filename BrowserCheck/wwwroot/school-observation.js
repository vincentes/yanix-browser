// SpyScript drives the gesture, camera switch and return to movement. Feed
// pointer deltas to the original MouseOrbitAndZoom controller while it owns
// the view. The school clock and actors continue to advance in either phase.
export function observation({call,canvas,camera,signal,keys,clearGuide,actor}){
  let prompt,state,originalFov=0,mx=0,my=0,zoom=0,stop=false
  let microphone=false
  const arrows=new Set()
  const radians=Math.PI/180
  const options={capture:true,signal}
  const axis=(a,b)=>Number(arrows.has(a))-Number(arrows.has(b))
  window.addEventListener('keydown',e=>{
    if(!state||e.altKey||e.metaKey||e.ctrlKey)return
    e.stopImmediatePropagation()
    e.preventDefault()
    if(['KeyE','KeyQ','Escape','Backspace'].includes(e.code)&&!e.repeat)stop=true
    if(e.code.startsWith('Arrow'))arrows.add(e.code)
  },options)
  window.addEventListener('keyup',e=>arrows.delete(e.code),options)
  window.addEventListener('blur',()=>arrows.clear(),options)
  // The shared touch handler measures client coordinates and sends pinch
  // events through the same wheel input as a mouse.
  const isTouch=e=>e.pointerType==='touch'&&document.documentElement.classList.contains('touchEnabled')
  function turn(dx,dy){mx+=dx*.037;my-=dy*.076}
  canvas.addEventListener('pointerdown',e=>{
    if(!state||isTouch(e))return
    e.stopImmediatePropagation()
    canvas.setPointerCapture(e.pointerId)
  },options)
  canvas.addEventListener('pointermove',e=>{
    if(!state||isTouch(e))return
    e.stopImmediatePropagation()
    if(!e.buttons&&document.pointerLockElement!==canvas)return
    turn(e.movementX,e.movementY)
  },options)
  canvas.addEventListener('wheel',e=>{
    if(!state)return
    e.stopImmediatePropagation()
    e.preventDefault()
    zoom-=e.deltaY*.001
  },options)
  function nearest(pos){
    if(!prompt||state)return
    const [x,y,z]=prompt.spot
    if(Math.hypot(x-pos.x,y-pos.y,z-pos.z)>prompt.distance)return
    return {at:prompt.at,label:prompt.caption,action(){
      keys.clear();clearGuide()
      const frame=call('Observe','Start',.001,0,0,0)
      if(frame.phase)state=frame
    }}
  }
  function tick(dt){
    if(!state)return
    const dx=mx+axis('ArrowRight','ArrowLeft')*dt*13
    const dy=my+axis('ArrowUp','ArrowDown')*dt*21
    const frame=call('Observe',stop?'B':'',dt,dx,dy,zoom)
    if(!!frame.recording!==microphone){
      microphone=!!frame.recording
      actor?.()?.setProps(microphone?[{key:'DirectionalMic'}]:[])
    }
    mx=my=zoom=0
    stop=false
    if(!frame.phase){
      arrows.clear()
      state=undefined
      if(originalFov){
        camera.fov=originalFov
        camera.updateProjectionMatrix()
        originalFov=0
      }
      return
    }
    state=frame
    return {...frame,busy:true}
  }
  function render(){
    if(state?.phase!==2)return
    if(!originalFov)originalFov=camera.fov
    camera.position.set(state.eye[0],state.eye[1],-state.eye[2])
    camera.rotation.set(-state.pitch*radians,-state.look*radians,0,'YXZ')
    if(camera.fov!==state.fov){camera.fov=state.fov;camera.updateProjectionMatrix()}
  }
  return {nearest,tick,render,turn,update(value){prompt=value},get active(){return !!state}}
}
