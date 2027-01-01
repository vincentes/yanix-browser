import {padMode,connectedPad} from './controller.js'
import {icons} from './touch.js'

// The room controller saves a Unity input enum before leaving home. It
// cannot observe a browser device change during the transition.
export function loadingGuide(){
  const pad=padMode()&&connectedPad()
  if(pad)return /dualshock|dualsense|playstation|054c/i.test(pad.id)?'GamepadSony':'GamepadXbox'
  return document.documentElement.classList.contains('touchEnabled')?'Touch':'Keyboard'
}
export function selectGuide(nodes,snapshot,guide){
  for(let i=0;i<nodes.length;i++){
    const {name}=nodes[i],v=snapshot[i]
    if(name==='Keyboard'||name==='GamepadSony'||name==='GamepadXbox'){
      v.active=Number(name===guide)
    }else if(guide==='Touch'&&(name==='PatienceLabel'||name==='CrashLabel')){
      v.active=0
    }else if(guide==='Keyboard'&&name==='CrashLabel'){
      Object.assign(v.widgets[0],{text:'Hold Tab to choose a weapon',w:820})
    }
  }
}

// Keep the original runner and loading caption below the last row, even
// when the viewport rotates while the world is still uploading.
export function loadingFrame(guide,w,h){
  if(guide!=='Touch'){
    const size=Math.min(w/2112,h/1155)
    return {sx:size,sy:size}
  }
  const narrow=w<h
  const k=Math.min(w/(narrow?620:1240),h/(narrow?1080:680))
  const size=k*(narrow?.67:.45)
  return {sx:size,sy:size,x:-720*size,y:(narrow?130:53)*k,narrow,k}
}

export function drawTouchGuide(ctx,dark,{narrow,k},dpr){
  const {width:w,height:h}=ctx.canvas
  const simple=document.documentElement.classList.contains('simpleTouch')
  const rows=[
    ['run','Move with the stick. Tap to run.'],
    ['camera','Drag to look. Tap to aim.'],
    ['map','Open the map and pick a route.'],
    ['wheel','Choose a weapon.'],
    ['crouch','Tap to crouch. Hold to crawl.'],
    ['vision','Tap to giggle. Hold for Vision.'],
  ]
  ctx.save()
  ctx.translate(w/2,h/2)
  ctx.scale(k*dpr,k*dpr)
  ctx.textBaseline='middle'
  ctx.textAlign='center'
  ctx.fillStyle=dark?'#ff3838':'#c64091'
  ctx.font='58px menuFont, sans-serif'
  ctx.fillText('Touch controls',0,narrow?-413:-244)
  ctx.font='40px menuFont, sans-serif'
  ctx.fillStyle=dark?'#ffd5d5':'#452638'
  ctx.fillText(simple?'Use the action button to talk or pick things up.':'Use E to talk and R to pick things up.',0,narrow?-338:-174,570)
  ctx.textAlign='left'
  ctx.lineWidth=1.75
  ctx.lineJoin=ctx.lineCap='round'
  ctx.strokeStyle=dark?'#ff3838':'#c64091'
  for(const [i,[icon,caption]] of rows.entries()){
    const x=narrow?-238:i%2?44:-528
    const y=narrow?-230+i*94:-68+Math.floor(i/2)*99
    ctx.save()
    ctx.translate(x,y-27)
    ctx.scale(2.25,2.25)
    ctx.stroke(new Path2D(icons[icon]))
    ctx.restore()
    ctx.fillText(caption,x+78,y,436)
  }
  ctx.restore()
}

// Keep the original load screen visible until the browser finishes building
// the school. Release it on an error, on cancellation or on the first frame.
export function schoolLoading({view,definition,call,get,bank,compose,draw}){
  const status=view.querySelector('.worldStatus')
  if(!status||status.hidden||!definition)return
  const saved=call('LoadingPanel')
  if(!saved)return
  const {dark,snapshot,sprite,frames,interval}=saved
  const scene='LoadingScene',s={scene,darkLoading:dark}
  const canvas=document.createElement('canvas')
  canvas.className='loadingPanel'
  canvas.dataset.scene=scene
  canvas.setAttribute('aria-hidden','true')
  Object.assign(canvas.style,{
    position:'fixed',inset:0,width:'100vw',height:'100dvh',zIndex:20,
    background:dark?'#000':'#fff'
  })
  const record={scene,s,canvas,bindings:{}}
  let image
  let timer,done=false
  const start=performance.now()
  function paint(){
    if(!canvas.isConnected)return dispose()
    const guide=loadingGuide()
    if(guide!==s.guide){
      record.entries=compose(definition,JSON.parse(snapshot),s)
      image=record.entries.find(({node})=>node.id===sprite)?.widget
    }
    if(image&&frames.length){
      const index=Math.floor((performance.now()-start)/(interval*1000))%frames.length
      image.sprite=frames[index]
      canvas.dataset.frame=String(index)
    }
    draw(record)
  }
  const message=status.textContent
  const changes=new MutationObserver(()=>{
    if(!status.isConnected||status.hidden||status.textContent!==message)dispose()
  })
  function dispose(){
    done=true
    changes.disconnect()
    clearInterval(timer)
    canvas.remove()
  }
  changes.observe(status,{attributes:true,attributeFilter:['hidden'],childList:true})
  changes.observe(view,{childList:true})
  bank(get,scene).then(loaded=>{
    if(done||!status.isConnected||status.hidden)return dispose()
    record.bank=loaded
    document.querySelector('#player').append(canvas)
    paint()
    timer=setInterval(paint,interval*1000)
  }).catch(error=>{dispose();console.warn('Loading panel',error)})
}
