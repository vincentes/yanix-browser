import {padAxes} from './controller.js'
import {touchLook} from './touch.js'
import {awaitingStage,updateStage,studioPrints} from './stages.js'
const keys={ArrowUp:'Up',ArrowDown:'Down',ArrowLeft:'Left',ArrowRight:'Right',KeyE:'A',KeyF:'X',KeyQ:'B',KeyR:'Y',ShiftLeft:'LB',ShiftRight:'LB',KeyP:'Start',Escape:'B',Tab:'Back',Space:'space',Enter:'Start',KeyC:'RS',KeyZ:'z',KeyT:'T',KeyG:'g',KeyM:'m',ControlLeft:'RB'}
export function sideInput({s,view,get,call,guard,dialog,files,showOriginal,advance}){
  const {scene}=s,studio=scene==='PortraitScene',era=s.era
  const abort=new AbortController(), opts={signal:abort.signal}, held=new Set(), queue=[]
  const edit=scene==='CustomModeScene'
  const canAim=scene==='AsylumScene'||scene==='RivalBakeryScene'
  const cameraMode=canAim||scene==='StalkerHouseScene'||scene==='BurazaTownScene'
  let field
  function send(...commands){
    if(!stop&&!field&&!dialog.open)queue.push(...commands)
  }
  const bindings=Object.fromEntries(Object.values(keys).map(key=>[key,()=>send(key)]))
  if(edit)bindings.editLabel=(index,{x,y,w,h,wid})=>{
    if(field||!s.edit.includes('EditingStudent'))return
    const id=s.selected
    const input=document.createElement(index===1?'textarea':'input')
    field=input
    input.className='customText'
    input.setAttribute('aria-label',['Name','Student information','Hairstyle'][index])
    input.value=wid.text??''
    input.spellcheck=false
    input.maxLength=index===2?4:4096
    if(index===2)input.inputMode='numeric'
    const width=Math.max(60,w),height=Math.max(25,h)
    Object.assign(input.style,{width:width+'px',height:height+'px',left:(x-width/2)+'px',top:(y-height/2)+'px',
      fontSize:Math.max(14,Math.min(42,innerHeight*(index===1?.028:.038)))+'px'})
    held.clear()
    queue.length=0
    function close(commit){
      if(field!==input)return
      field=null
      input.remove()
      if(stop)return
      if(commit&&input.value!==wid.text){
        guard(()=>{s=call('CustomEdit',id,index,input.value);forward()})
      }
      view.focus({preventScroll:true})
    }
    input.onkeydown=e=>{
      e.stopPropagation()
      if(e.isComposing)return
      if(e.key==='Escape'||(e.key==='Enter'&&!(index===1&&e.shiftKey))){
        e.preventDefault()
        close(e.key==='Enter')
      }
    }
    input.onblur=()=>close(true)
    document.body.append(input)
    input.focus()
    input.select()
  }
  let saved=s.customVersion
  let stop=false,frame,elapsed=0,last=performance.now(),mx=0,my=0
  function forward(){
    if(scene==='CustomModeScene'){
      view.dataset.menu=s.edit.join('/')
      view.dataset.choice=s.initial
      view.dataset.confirm=s.confirm
      view.dataset.selected=s.selected
    }
    if(cameraMode){
      let profile='menu'
      if(s.map)profile='townMap'
      else if(!s.loss&&!s.pickpocket){
        if(s.paused)profile='resumeStart'
        else if(s.canMove||s.sight||s.trajectory){
          const ready=scene==='RivalBakeryScene'||(scene==='AsylumScene'&&s.pebbles>0)
          profile=ready?'aimable':'stealth'
        }
      }
      if(view.dataset.touchMode!==profile)view.dataset.touchMode=profile
    }
    view.dataset.phase=s.phase
    view.dataset.time=s.timer
    updateStage(s,get)
    if(!studio)showOriginal(s,send,bindings)
  }
  if(scene.endsWith('DreamScene'))s.instances=call('StoryInstances')
  forward()
  function input(event,down){
    if(canAim&&event.fromTouch){
      if(event.code==='TouchAim'){
        if(down)held.add('Click1')
        else held.delete('Click1')
        return
      }
      if(event.code==='TouchFire'){
        if(down&&held.has('Click1'))send('Click0')
        return
      }
    }
    const code=event.code,control=scene==='CustomModeScene'&&code.startsWith('Control')
    if(!down)held.delete(code)
    if(dialog.open||event.altKey||event.metaKey||(event.ctrlKey&&code!=='ControlLeft'&&!control&&!canAim)||event.target.matches('input,textarea'))return
    const command=control?'RB':keys[code]
    if(!command&&!['KeyW','KeyA','KeyS','KeyD'].includes(code))return
    event.preventDefault()
    if(down){
      if(!event.repeat&&command)queue.push(command)
      held.add(code)
    }else held.delete(code)
  }
  window.addEventListener('keydown',e=>input(e,true),opts)
  window.addEventListener('keyup',e=>input(e,false),opts)
  window.addEventListener('blur',()=>{held.clear();queue.length=0;mx=my=0},opts)
  const deckTouch=e=>e.pointerType==='touch'&&document.documentElement.classList.contains('touchEnabled')
  if(cameraMode){
    // Side scenes use movement axes separately from look axes. Keep touch
    // stick events away from the global mouse listeners.
    const pan=document.createElement('div')
    pan.className='sidePan'
    pan.setAttribute('aria-hidden','true')
    // The game panel disables pointer events on #view while its canvas is up.
    view.after(pan)
    const blocked=()=>dialog.open||awaitingStage()||s.paused||s.map
    touchLook(pan,abort.signal,blocked,(x,y)=>{
      const scale=720/Math.max(340,Math.min(innerWidth,innerHeight))
      mx+=x*.055*scale
      my-=y*.028*scale
    })
    abort.signal.addEventListener('abort',()=>pan.remove(),{once:true})
    const pointer=(e,down)=>{
      if(deckTouch(e))return
      if(dialog.open||awaitingStage()||e.target.closest('dialog,input,button'))return
      if(e.button===2&&canAim){
        e.preventDefault()
        if(down)held.add('Click1')
        else held.delete('Click1')
      }
      if(down&&e.button===0&&(held.has('Click1')||held.has('ControlLeft')))send('Click0')
    }
    window.addEventListener('pointerdown',e=>pointer(e,true),opts)
    window.addEventListener('pointerup',e=>{if(e.button===2)held.delete('Click1')},opts)
    window.addEventListener('pointercancel',e=>{if(!deckTouch(e))held.delete('Click1')},opts)
    if(canAim)window.addEventListener('contextmenu',e=>{if(!dialog.open)e.preventDefault()},opts)
    const zoom=e=>{
      if(dialog.open||awaitingStage()||s.paused||!e.deltaY)return
      e.preventDefault()
      send(e.deltaY<0?'WheelUp':'WheelDown')
    }
    window.addEventListener('wheel',zoom,{...opts,passive:false})
    // Pinch dispatches a local wheel event. Native wheels bubble to window.
    pan.addEventListener('wheel',e=>{if(!e.bubbles)zoom(e)},opts)
  }
  window.addEventListener('pointermove',e=>{
    if(deckTouch(e)||dialog.open||awaitingStage()||(!document.pointerLockElement&&!(e.buttons&3)&&!held.has('ControlLeft')))return
    mx+=e.movementX*.055;my-=e.movementY*.028
  },opts)
  const axis=(a,b)=>Number(held.has(a))-Number(held.has(b))
  function draw(now){
    if(stop)return
    const dt=Math.min(.2,Math.max(0,(now-last)/1000))
    last=now
    if(!document.hidden&&!dialog.open&&!field&&!awaitingStage()){
      elapsed+=dt
      const n=Math.floor(elapsed*30)
      if(n>0){
        elapsed=studio?0:elapsed-n/30
        const buttons=[...held].map(k=>k==='Click1'?k:keys[k]).filter(Boolean)
        const [x,y]=padAxes()
        s=call('SideFrame',queue.shift()||'',buttons.join(','),studio?1:n,1/30,
          axis('KeyD','KeyA')+(cameraMode?x:0),axis('KeyW','KeyS')+(cameraMode?y:0),
          mx+axis('ArrowRight','ArrowLeft')*n,my+axis('ArrowUp','ArrowDown')*n*.4)
        mx=my=0
        if(saved!==s.customVersion){
          saved=s.customVersion
          files.save('custom',call('CustomBundle'))
        }
        if(s.scene!==scene||s.next){
          if(studio&&s.scene==='EightiesCutsceneScene')files.savePortraits(studioPrints())
          if(studio&&s.scene==='NewTitleScene')files.finishStudio(era,studioPrints())
          advance(s);return
        }
        forward()
      }
    }
    frame=requestAnimationFrame(next=>guard(()=>draw(next)))
  }
  frame=requestAnimationFrame(next=>guard(()=>draw(next)))
  return ()=>{stop=true;field?.remove();abort.abort();cancelAnimationFrame(frame)
    for(const k of ['confirm','menu','choice','selected','time','touchMode'])delete view.dataset[k]
  }
}
