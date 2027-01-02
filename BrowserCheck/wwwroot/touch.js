import {touchActions} from './touch-actions.js'
import {touchLayout} from './touch-layout.js'
import {inputMode,touchKey,touchStick} from './controller.js'

// Feed the same axes and button edges as desktop. Keep each contact separate
// so lifting the action thumb cannot stop walking or cancel a camera drag.
export function stickVector(x,y,radius,assist=false){
  const d=Math.hypot(x,y)
  if(d<=radius*.12)return [0,0]
  const magnitude=Math.min(1,(d/radius-.12)/.88)
  // Some browsers round each finger to whole CSS pixels but report a
  // fractional stick centre. Ease out small lateral errors on straight walks.
  if(assist){
    const edge=d*.065
    const soften=n=>n*Math.min(1,Math.max(0,(Math.abs(n)-edge)/edge))
    x=soften(x);y=soften(y)
  }
  const scale=magnitude/Math.hypot(x,y)
  return [x?x*scale:0,y?-y*scale:0]
}

// The arcade controllers read buttons rather than analog axes. Divide the
// circle into eight equal sectors so one thumb can hold a diagonal.
export function arcadeDirections(x,y){
  const edge=Math.max(.14,Math.hypot(x,y)*Math.sin(Math.PI/8))
  const keys=[]
  if(Math.abs(x)>edge)keys.push(x>0?'Right':'Left')
  if(Math.abs(y)>edge)keys.push(y>0?'Up':'Down')
  return keys
}

export const icons={
  resume:'M7 4l12 8-12 8Z',
  target:'M12 2v5m0 10v5M2 12h5m10 0h5M4 12a8 8 0 1 0 16 0 8 8 0 1 0-16 0',
  pause:'M7 4h3v16H7zM14 4h3v16h-3z',
  wheel:'M22 12A10 10 0 1 1 2 12a10 10 0 1 1 20 0ZM16 12a4 4 0 1 1-8 0 4 4 0 1 1 8 0ZM9 9L5 5m10 4 4-4m-4 10 4 4M9 15l-4 4',
  phone:'M8 2h8a2 2 0 0 1 2 2v16a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2ZM11 18.5h2',
  map:'m2 5 7-3 6 3 7-3v17l-7 3-6-3-7 3ZM9 2v17m6-14v17',
  camera:'M3 7h4l2-3h6l2 3h4a1 1 0 0 1 1 1v11a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V8a1 1 0 0 1 1-1Zm13 6a4 4 0 1 1-8 0 4 4 0 0 1 8 0',
  shutter:'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0Zm-4 0a6 6 0 1 1-12 0 6 6 0 0 1 12 0',
  run:'M18 4a2 2 0 1 1-4 0 2 2 0 0 1 4 0ZM4 11l3-4 6 1 4 5h4m-8-5-4 7 6 2v5m-5-9-3 6-5 2',
  crouch:'M17 5a2 2 0 1 1-4 0 2 2 0 0 1 4 0Zm-4 4-6 6 8 1 2 5m-4-12 3 4h5m-9-5L6 9l-3 4m3 3 3 5H3',
  vision:'M2 12Q12-3 22 12 12 27 2 12Zm14 0a4 4 0 1 1-8 0 4 4 0 0 1 8 0',
  gear:'M9 5V3h6v2M5 13V9a4 4 0 0 1 4-4h6a4 4 0 0 1 4 4v4M5 12H3v8h2m14-8h2v8h-2M5 12v9h14v-9M8 20v-6h8v6m-6-11h4',
  view:'M8 3H3v5m13-5h5v5M8 21H3v-5m13 5h5v-5M8 12h8m-4-4v8',
  close:'M6 6l12 12M18 6 6 18',
  up:'m6 15 6-6 6 6',
  left:'m15 6-6 6 6 6',
  right:'m9 6 6 6-6 6',
  down:'m6 9 6 6 6-6',
}
function symbol(name){
  return '<svg aria-hidden="true" viewBox="0 0 24 24"><path d="'+icons[name]+'"/></svg>'
}
const storageKey='yanix.touch'
const root=()=>document.documentElement
const panels={
  game:[
    ['Digit1','Hands'],['Digit2','Slot 1'],['Digit3','Slot 2'],['Digit4','Case'],
    ['Digit5','Mask'],['Digit6','Bag'],['KeyV','View'],['KeyT','Trail'],
    ['KeyG','Guide'],['KeyH','Greet'],['KeyJ','Tease'],['KeyK','Praise'],['KeyU','Wave'],
    ['KeyM','Mission'],['Escape','Quit menu'],
  ],
  aim:[['KeyZ','Pose'],['ShiftLeft','Shift'],['Tab','Zoom in'],['Escape','Put away']],
  styles:[['Digit1','Style 1'],['Digit2','Style 2'],['Digit3','Style 3'],['Digit4','Style 4']],
  other:[['ShiftLeft','Shift'],['ControlLeft','Ctrl'],['KeyC','C'],['Space','Space'],
    ['KeyP','P'],['Tab','Tab'],['KeyZ','Z'],['Enter','Enter'],['Escape','Esc']],
}
export function installTouch(){
  const player=document.getElementById('player'),view=document.getElementById('view')
  const toggle=document.getElementById('touchToggle')
  const tools=document.getElementById('toolmenu')
  const coarse=matchMedia('(pointer: coarse)')
  let enabled=false,choice='auto',touched=false
  try{choice=localStorage.getItem(storageKey)||'auto'}catch{}
  if(!['auto','on','off'].includes(choice))choice='auto'
  const surface=document.createElement('div')
  surface.className='touchDeck'
  surface.setAttribute('role','group')
  surface.setAttribute('aria-label','Touch controls')
  surface.hidden=true
  document.body.append(surface)
  let contextual,primary,currentBar
  const editor=touchLayout({surface,dialog:player.querySelector('dialog'),edit:document.getElementById('touchLayout'),
    preview(container,simple){
      layout('game','SchoolScene',container)
      if(simple){primary.textContent='Talk';primary.hidden=false;primary.classList.add('hasMore')}
    },
    finish(){
      layout('disabled','',document.body)
      apply()
    },
  })
  const down=new Map(),held=new Map()
  let mode='',scene='',target,stick,tray,more,aim,run,joystick,trigger,range,showTray=false
  function group(name,parent=surface){
    const el=document.createElement('div')
    el.className=name
    parent.append(el)
    return el
  }
  function button(parent,code,name,icon,cls=''){
    const b=document.createElement('button')
    b.type='button'
    b.tabIndex=-1
    b.className='touchKey '+cls
    b.dataset.code=code
    b.setAttribute('aria-label',name)
    if(icon)b.innerHTML=symbol(icon)
    else b.textContent=name
    parent.append(b)
    return b
  }
  const extras=(...args)=>button(surface,...args)
  function setKey(el,on,cancel=false){
    const code=el.dataset.code
    el.classList.toggle('isDown',on)
    if(el.hasAttribute('aria-pressed'))el.setAttribute('aria-pressed',String(on))
    if(on){
      if(held.has(code))return
      held.set(code,el)
    }else if(!held.delete(code))return
    touchKey(code,on,cancel)
  }
  function stop(cancel=true){
    contextual?.close()
    down.clear()
    for(const b of [...held.values()])setKey(b,false,cancel)
    joystick=null
    touchStick(0,0)
    if(stick)stick.style.removeProperty('transform')
    if(tray)openTray(false)
  }
  function openTray(show){
    if(show){
      contextual?.close()
      tray.classList.remove('keys')
      const walk=tray.querySelector('.touchQuick [data-code=KeyG]')
      if(walk){
        const hint=player.querySelector('footer [data-hint^="G    "]')?.dataset.hint
        const label=hint?.replace(/^G +/,'').replace(/^Stop walking to .+/,'Stop walking')||'Auto-walk'
        walk.textContent=label
        walk.setAttribute('aria-label',label)
      }
    }
    showTray=show
    tray.hidden=!show
    more.setAttribute('aria-expanded',String(show))
  }
  function layout(next,level,container,rail=''){
    stop()
    currentBar=rail
    mode=next;scene=level
    target=container
    if(surface.parentNode!==container)container.append(surface)
    surface.replaceChildren()
    stick=tray=more=aim=run=trigger=range=primary=contextual=null
    surface.classList.toggle('simple',editor.simple)
    surface.classList.remove('aiming','takingPhoto','throwing')
    surface.dataset.mode=mode
    surface.dataset.scene=scene??''
    surface.hidden=mode==='disabled'
    if(surface.hidden)return
    if(rail){
      const bar=group('touchRail')
      const list=JSON.parse(rail)
      const school=list.some(([key,label])=>key==='KeyF'&&label==='Go to school')
      const submit=school?'KeyF':list.some(([code])=>code==='KeyE')?'KeyE':'Enter'
      const arrows=list.filter(([code])=>code.startsWith('Arrow'))
      for(const [code,label] of list){
        const icon=code.startsWith('Arrow')?code.slice(5).toLowerCase():null
        const b=button(bar,code,label,icon)
        if(code===submit)b.classList.add('submit')
      }
      bar.classList.toggle('long',list.length>4)
      bar.classList.toggle('arrows',arrows.length>0)
      return
    }
    if(mode==='exclusive'&&view.querySelector('canvas.schoolMap:not([hidden])')){
      const row=group('touchMapControls')
      button(row,'KeyQ','Exit')
      button(row,'KeyF','Lower floor','down')
      button(row,'KeyR','Higher floor','up')
      return
    }
    const game=mode==='game',school=scene==='SchoolScene'
    if(mode==='wheel'&&editor.simple){
      const groupKeys=group('touchReplies')
      button(groupKeys,'KeyQ','Back')
      return
    }
    const stealth=['stealth','aimable','townMap'].includes(mode)
    const special=mode==='snap'||mode==='mecha'
    if(game||special||stealth||mode==='wheel'||mode.startsWith('arcade')){
      const pad=group('touchStick')
      pad.setAttribute('aria-label',mode==='wheel'?'Choose a reply':'Move')
      pad.dataset.code='stick'
      for(const dir of ['up','right','down','left'])pad.insertAdjacentHTML('beforeend',symbol(dir))
      stick=group('touchThumb',pad)
    }else{
      const cross=group('touchCross')
      for(const name of ['Up','Left','Right','Down'])button(cross,'Arrow'+name,name,name.toLowerCase())
    }
    if(special){
      const panel=group('touchVehicle')
      if(mode==='snap'){
        button(panel,'ShiftLeft','Dash')
        button(panel,'KeyF','F')
      }else{
        run=extras('TouchRun','Run','run','touchRun')
        run.setAttribute('aria-pressed','false')
        button(panel,'KeyQ','Exit')
        button(panel,'KeyF','Switch')
        button(panel,'ControlLeft','Fire')
      }
      return
    }
    const actions=['arcade14','arcade21','arcade62'].includes(mode)
    if(!actions){
      const face=group('touchFace')
      const combat=mode==='arcade41'?{F:'Light',R:'Heavy',E:'Roll',Q:'Super'}:null
      for(const code of ['E','Q','F','R'])button(face,'Key'+code,combat?.[code]??code,null,combat?'touchWord':'')
    }
    if(game){
      if(editor.simple){
        primary=extras('KeyE','Interact',null,'touchMain')
        primary.hidden=true
        const list=group('touchShortcuts')
        contextual=touchActions({view,surface,main:primary,list,button})
      }
      if(scene!=='StreetScene')extras('Enter','Phone or notepad','phone','touchPhone')
      if(school){
        extras('Space','School map','map','touchMap')
        extras('Tab','Weapon wheel','wheel','touchGear')
        extras('KeyC','Crouch or hold to crawl','crouch','touchCrouch')
        extras('ControlLeft','Giggle or hold for vision','vision','touchVision')
        aim=extras('PadAim','Aim','camera','touchAim')
        aim.setAttribute('aria-pressed','false')
        trigger=extras('PadShoot','Take photo','shutter','touchShoot')
        trigger.hidden=true
        if(editor.simple)range=surface.querySelector('.touchFace [data-code="KeyQ"]')
      }else{
        extras('KeyV','Change view','view','touchAim')
        if(scene==='StreetScene')extras('KeyG','Open street guide','map','touchMap')
      }
      run=extras('TouchRun','Run','run','touchRun')
      run.setAttribute('aria-pressed','false')
    }
    if(mode==='resumeStart'||mode==='resumeEscape'){
      extras(mode==='resumeEscape'?'Escape':'KeyP','Resume','resume','touchPhone')
    }
    if(stealth){
      if(mode!=='townMap')extras('KeyP','Pause','pause','touchPhone')
      if(scene==='BurazaTownScene')extras('Space','Map','map','touchMap')
      if(mode==='townMap'){
        extras('ShiftLeft','−','','touchAim')
        extras('ControlLeft','+','','touchShoot')
      }else{
        extras('KeyC','Crouch','crouch','touchCrouch')
        extras('ControlLeft','Vision','vision','touchVision')
        run=extras('ShiftLeft','Run','run','touchRun')
        run.setAttribute('aria-pressed','false')
        if(mode==='aimable'){
          const throwing=scene==='AsylumScene'
          extras('TouchAim','Aim',throwing?'target':'camera','touchAim').setAttribute('aria-pressed','false')
          extras('TouchFire',throwing?'Throw':'Shutter',throwing?null:'shutter','touchShoot touchWord')
        }
      }
    }
    if(mode.startsWith('arcade')){
      if(mode!=='arcade14')extras(mode==='arcade62'?'Escape':'KeyP','Pause','pause','touchPhone')
      if(actions){
        const controls=group('touchArcade')
        if(mode==='arcade62'){
          button(controls,'KeyQ','Ult').setAttribute('aria-label','Ultimate')
          button(controls,'TouchLock','Lock')
          button(controls,'TouchAttack','Hit')
          extras('ShiftLeft','Dodge',null,'touchRun touchWord')
        }else if(mode==='arcade14'){
          button(controls,'KeyX','Jump')
          button(controls,'KeyZ','Hit')
          run=extras('ShiftLeft','Run','run','touchRun')
        }else{
          run=button(controls,'ShiftLeft','Slow')
          button(controls,'KeyZ','Fire')
        }
        run?.setAttribute('aria-pressed','false')
      }
    }
    if(mode!=='exclusive'&&mode!=='wheel'&&!(scene==='NewTitleScene'&&Number(view.dataset.phase)<4)){
      more=extras('Tools','More controls','gear','touchMore')
      tray=group('touchTray')
      openTray(false)
      if(school&&game&&editor.simple){
        tray.classList.add('touchSchoolBag')
        const quick=group('touchItems game touchQuick',tray)
        for(const b of player.querySelectorAll('footer [data-quick]')){
          button(quick,b.dataset.quick,b.textContent)
        }
        if(!quick.querySelector('[data-code=Wait]'))button(quick,'KeyM','Mission')
        button(quick,'KeyT','Show trail')
        button(quick,'KeyG','Auto-walk')
        button(quick,'KeyV','Change view')
        button(quick,'ShowKeys','Shortcuts')
        const keys=group('touchItems game touchSecondary',tray)
        for(const [code,label] of panels.game){
          if(!['KeyT','KeyG','KeyV','KeyM'].includes(code))button(keys,code,label)
        }
        button(keys,'HideKeys','Back')
      }
      // Keep the original face buttons available for uncommon scripted inputs.
      if(game&&editor.simple){
        const row=group('touchItems game',tray)
        for(const code of ['E','Q','F','R'])button(row,'Key'+code,code)
      }
      for(const [name,rows] of Object.entries(panels)){
        if(name==='game'&&editor.simple)continue
        if(name==='styles'&&mode!=='arcade62')continue
        if(name==='game'&&(!game||!school)||name==='aim'&&!aim||name==='other'&&game&&school)continue
        const section=group('touchItems '+name,tray)
        if(actions&&name==='other')for(const code of ['E','Q','F','R'])button(section,'Key'+code,code)
        for(const [code,label] of rows){
          if(actions&&['ShiftLeft','KeyZ'].includes(code))continue
          button(section,code,label)
        }
        if(name==='other'&&mode.startsWith('arcade')){
          button(section,'KeyY','Y')
          button(section,'KeyH','H')
        }
      }
    }
    if(game)editor.arrange()
  }
  function moveStick(e,record){
    const {x,y,r}=record
    const dx=e.clientX-x,dy=e.clientY-y
    const f=Math.min(1,r/Math.max(1,Math.hypot(dx,dy)))
    stick.style.transform='translate('+dx*f+'px,'+dy*f+'px)'
    const [h,v]=stickVector(dx,dy,r,mode==='game'&&editor.simple)
    touchStick(h,v)
  }
  function press(e){
    const b=e.target.closest('[data-code]')
    if(!b||e.button!==0||e.pointerType==='mouse'&&e.sourceCapabilities?.firesTouchEvents)return
    e.preventDefault()
    e.stopPropagation()
    const code=b.dataset.code
    if(b===primary||b.action)return contextual.start(e,b)
    if(code==='Tools'){openTray(!showTray);return}
    if(code==='ShowKeys'||code==='HideKeys'){
      tray.classList.toggle('keys',code==='ShowKeys')
      tray.scrollTop=0
      return
    }
    if(code==='Find'||code==='Wait'){
      openTray(false)
      player.querySelector('footer [data-quick="'+code+'"]')?.click()
      return
    }
    if(code==='stick'&&joystick!=null)return
    if(!b.closest('.touchTray')&&showTray)openTray(false)
    if(b===run||b===aim||code==='TouchAim'){
      if(held.has(code))setKey(b,false)
      else{
        setKey(b,true)
        if(b===aim&&!targetCamera())setKey(b,false)
      }
      return
    }
    if(held.has(code))return
    const touch={button:b}
    down.set(e.pointerId,touch)
    surface.setPointerCapture(e.pointerId)
    if(code==='stick'){
      joystick=e.pointerId
      const rect=b.getBoundingClientRect()
      Object.assign(touch,{x:rect.left+rect.width/2,y:rect.top+rect.height/2,r:rect.width*.33})
      moveStick(e,touch)
    }else{
      touch.once=!!b.closest('.touchTray')
      setKey(b,true)
    }
  }
  function release(e){
    contextual?.release(e)
    const touch=down.get(e.pointerId)
    if(!touch)return
    down.delete(e.pointerId)
    if(joystick===e.pointerId){
      touchStick(0,0)
      stick.style.removeProperty('transform')
      joystick=null
    }else{
      setKey(touch.button,false,e.type!=='pointerup')
      if(touch.once&&tray)openTray(false)
    }
  }
  // A touch can replace the whole deck before its compatibility click.
  // Suppress that one click even if the browser retargets it to a reply
  // directly underneath. A fresh physical press always starts a new gesture.
  let deckContact,ended
  window.addEventListener('pointerdown',e=>{
    ended=null
    if(surface.contains(e.target)&&e.isPrimary)deckContact=e.pointerId
  },true)
  window.addEventListener('pointerup',e=>{
    if(e.pointerId!==deckContact)return
    deckContact=null
    ended={x:e.clientX,y:e.clientY,at:performance.now()}
  },true)
  window.addEventListener('pointercancel',e=>{if(deckContact===e.pointerId)deckContact=null},true)
  window.addEventListener('click',e=>{
    if(!ended||!e.isTrusted||!e.detail||performance.now()-ended.at>550||
       Math.hypot(e.clientX-ended.x,e.clientY-ended.y)>10)return
    ended=null
    e.preventDefault();e.stopImmediatePropagation()
  },true)
  surface.addEventListener('pointerdown',press)
  surface.addEventListener('pointermove',e=>{
    contextual?.move(e)
    if(e.pointerId===joystick)moveStick(e,down.get(e.pointerId))
  })
  for(const event of ['pointerup','pointercancel','lostpointercapture'])surface.addEventListener(event,release)
  surface.addEventListener('contextmenu',e=>e.preventDefault())
  surface.addEventListener('click',e=>{e.preventDefault();e.stopPropagation()})
  matchMedia('(orientation: portrait)').addEventListener('change',()=>stop())
  window.addEventListener('blur',()=>stop())
  window.addEventListener('pagehide',()=>stop())
  document.addEventListener('visibilitychange',()=>{if(document.hidden)stop()})
  const targetCamera=(world=view.querySelector('canvas.world'))=>{
    return world?.dataset.throwing?'throw':world?.dataset.camera
  }
  let frame,lastSimple
  function sync(){
    frame=requestAnimationFrame(sync)
    if(editor.editing)return
    const field=document.activeElement
    const skip=player.hidden||document.hidden||!tools.hidden||player.querySelector('dialog:not(.sheet)[open]')||
      field?.matches('input:not([type=range]),textarea,select,[contenteditable=true]')||
      view.querySelector('.worldStatus:not([hidden]),.loadingPanel:not([hidden])')
    let next=skip?'disabled':view.dataset.touchMode||inputMode()
    const container=player.querySelector('dialog.sheet[open]')??document.body
    const sequence=next==='game'&&container!==document.body&&container.querySelector('.schoolLoss canvas')
    if(sequence)next='snap'
    else if(next==='game'&&view.querySelector('canvas.world[data-vehicle]'))next='mecha'
    const hints=container===document.body?view:container.querySelector('.paper h2[data-touch-bar]')
    const actions=editor.simple&&next==='menu'?hints?.dataset.touchBar||'':''
    if(mode!==next||scene!==view.dataset.scene||container!==target||currentBar!==actions)
      layout(next,view.dataset.scene,container,actions)
    if(sequence){
      const prompt=sequence.dataset.prompt==='1'
      surface.querySelector('[data-code="ShiftLeft"]').hidden=prompt
      surface.querySelector('[data-code="KeyF"]').hidden=!prompt
    }
    contextual?.sync(showTray||surface.classList.contains('aiming'))
    if(!aim)return
    const world=view.querySelector('canvas.world')
    const camera=targetCamera(world)
    const aiming=!!camera&&camera!=='review'
    if(held.has('PadAim')&&!aiming)setKey(aim,false)
    if(aiming&&!held.has('PadAim')){
      held.set('PadAim',aim)
      aim.classList.add('isDown')
      aim.setAttribute('aria-pressed','true')
    }
    if(mode==='game'){
      const photo=editor.simple&&(camera==='aim'||camera==='selfie')
      const throwing=!photo&&!!world?.hasAttribute('data-throwable')
      if(photo!==surface.classList.contains('takingPhoto')||throwing!==trigger.classList.contains('touchWord')){
        surface.classList.toggle('takingPhoto',photo)
        surface.classList.toggle('throwing',throwing)
        aim.setAttribute('aria-label',photo?'Close camera':'Aim')
        aim.innerHTML=symbol(photo?'close':throwing?'target':'camera')
        trigger.classList.toggle('touchWord',throwing)
        trigger.setAttribute('aria-label',throwing?'Throw':'Take photo')
        trigger.innerHTML=throwing?'Throw':symbol('shutter')
        if(!photo)surface.querySelector('.touchCameraTools')?.remove()
        editor.arrange()
      }
      if(range){
        const label=throwing?(world.dataset.throwing==='long'?'Short':'Long'):'Q'
        if(range.textContent!==label){
          range.textContent=label
          range.setAttribute('aria-label',throwing?'Switch to '+label.toLowerCase()+' throw':label)
        }
      }
      if(photo){
        const tools=world.dataset.cameraTools||'[]'
        const row=surface.querySelector('.touchCameraTools')??group('touchCameraTools')
        if(row.dataset.layout!==tools){
          row.dataset.layout=tools
          row.replaceChildren()
          for(const [code,name,active] of JSON.parse(tools)){
            const b=button(row,code,name)
            if(active!==undefined)b.setAttribute('aria-pressed',String(active))
          }
        }
      }
    }
    if(trigger.hidden===aiming){
      trigger.hidden=!aiming
      surface.classList.toggle('aiming',aiming)
      contextual?.sync(aiming||showTray)
      editor.arrange()
    }
  }
  function apply(){
    enabled=choice==='on'||choice==='auto'&&(coarse.matches||touched)
    document.getElementById('touchLayout').hidden=!enabled
    root().classList.toggle('simpleTouch',enabled&&editor.simple)
    root().classList.toggle('leftTouch',enabled&&editor.left)
    const changed=root().classList.contains('touchEnabled')!==enabled||root().classList.contains('simpleTouch')!==lastSimple
    lastSimple=enabled&&editor.simple
    root().classList.toggle('touchEnabled',enabled)
    if(changed)window.dispatchEvent(new Event('controlschemechange'))
    toggle.textContent='Touch controls '+({auto:'(auto)',on:'on',off:'off'}[choice])
    toggle.setAttribute('aria-pressed',String(enabled))
    cancelAnimationFrame(frame)
    if(enabled)sync()
    else layout('disabled','',document.body)
  }
  toggle.addEventListener('click',()=>{
    choice=choice==='auto'?(enabled?'off':'on'):choice==='off'?'on':'auto'
    try{localStorage.setItem(storageKey,choice)}catch{}
    apply()
  })
  window.addEventListener('pointerdown',e=>{
    if(!touched&&e.pointerType==='touch'){
      touched=true
      if(!enabled&&choice==='auto')apply()
    }
    contextual?.outside(e.target)
    if(showTray&&!surface.contains(e.target))openTray(false)
  },true)
  coarse.addEventListener('change',apply)
  apply()
}

// Client coordinates also work on browsers that report zero movementX/Y
// for touches. Measure the pair again after each contact change so lifting
// a thumb cannot cause a jump in the next drag.
export function touchGesture(canvas,signal,locked,move,press,tap){
  const fingers=new Map()
  let candidate
  const reset=()=>{fingers.clear();candidate=null}
  const pair=e=>({x:e.clientX,y:e.clientY})
  function measure(){
    const [a,b]=fingers.values()
    if(!b)return a
    return {x:(a.x+b.x)/2,y:(a.y+b.y)/2,gap:Math.hypot(a.x-b.x,a.y-b.y)}
  }
  // On a map, a mouse can also drag from a marker before releasing it.
  const use=e=>!!tap||e.pointerType==='touch'&&root().classList.contains('touchEnabled')
  const options={capture:true,signal}
  canvas.addEventListener('pointerdown',e=>{
    if(!use(e))return
    e.preventDefault();e.stopImmediatePropagation()
    if(locked()||fingers.size===2||!fingers.size&&press?.(e))return
    candidate=tap&&!fingers.size&&e.button===0?e:null
    canvas.setPointerCapture(e.pointerId)
    fingers.set(e.pointerId,pair(e))
  },options)
  canvas.addEventListener('pointermove',e=>{
    if(!use(e))return
    e.stopImmediatePropagation()
    if(!fingers.has(e.pointerId))return
    if(candidate){
      if(Math.hypot(e.clientX-candidate.clientX,e.clientY-candidate.clientY)<6)return
      candidate=null
    }
    const before=measure()
    fingers.set(e.pointerId,pair(e))
    if(!locked())move(before,measure())
  },options)
  function release(e){
    if(!fingers.delete(e.pointerId))return
    const start=candidate
    candidate=null
    if(start&&e.type==='pointerup'&&!locked()&&Math.hypot(e.clientX-start.clientX,e.clientY-start.clientY)<6)tap(start)
  }
  for(const type of ['pointerup','pointercancel','lostpointercapture'])canvas.addEventListener(type,release,options)
  window.addEventListener('blur',reset,{signal})
  matchMedia('(orientation: portrait)').addEventListener('change',reset,{signal})
  canvas.addEventListener('contextmenu',e=>{if(fingers.size)e.preventDefault()},options)
  return reset
}

export function touchLook(canvas,signal,locked,turn){
  return touchGesture(canvas,signal,locked,(before,after)=>{
    if(before.gap==null)turn(after.x-before.x,after.y-before.y)
    else if(before.gap!==after.gap){
      canvas.dispatchEvent(new WheelEvent('wheel',{deltaY:(before.gap-after.gap)*3,cancelable:true}))
    }
  })
}
