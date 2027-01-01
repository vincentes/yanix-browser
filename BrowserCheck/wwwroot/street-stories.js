import {scenePanel} from './ngui.js'
import {holdStorySpeech,waitingForStorySpeech} from './dialogue.js'
import {updateStage,awaitingStage} from './stages.js'

// The street services use a separate perspective camera behind the GUI.
// The quads share their texture, UV scroll and tint.
function scales(canvas,pattern,tile,s){
  if(!pattern||!s.alpha)return
  const {width,height}=canvas
  const f=height/(2*tile.z*Math.tan(tile.fov*Math.PI/360))
  const w=tile.w*f,h=tile.h*f,uv=(tile.offset+s.timer*tile.speed)%1
  const ctx=canvas.getContext('2d')
  ctx.save()
  ctx.globalCompositeOperation='destination-over'
  ctx.globalAlpha=s.alpha
  const fill=ctx.createPattern(pattern,'repeat')
  fill.setTransform(new DOMMatrix([w/pattern.width,0,0,h/pattern.height,width/2-w*(.5+uv),height/2-h*(.5-uv)]))
  ctx.fillStyle=fill
  ctx.fillRect(0,0,width,height)
  ctx.globalAlpha=s.alpha*.25
  ctx.fillStyle='red'
  ctx.fillRect(0,0,width,height)
  ctx.restore()
}

function contactPanel(snapshot,s,picture){
  const speaking=s.streetStory==='Conversation'
  for(const node of snapshot){
    if(node.t===13191)node.active=0
    if(node.t===17115)node.active=Number(!speaking)
    if(node.t===15402)node.active=Number(speaking)
    if(node.parent===12406)node.active=Number(speaking?node.t===11365:node.t===12128)
    if(!speaking&&(s.menu===2||s.menu===4)){
      for(const widget of node.widgets)
        if(widget.texture?.startsWith('portrait/'))picture(widget.texture)
    }
  }
}

function shopInterface(snapshot,s,portrait){
  const store=s.streetStory==='Store',cafe=s.streetStory==='Cafe'
  for(const node of snapshot){
    if(node.t===13191)node.active=Number(!!s.dialogue)
    if(node.t===12406)node.active=Number(!s.dialogue)
    if(node.t===15402||node.t===17115)node.active=0
    if(node.parent!==12406)continue
    if(node.t===10365){
      // Resolve only the active clerk. The shop controller omits portraits
      // for counters that do not use a character view.
      if(!portrait||cafe)node.active=0
      else node.widgets[0].texture=portrait
    }else if(node.t===12128)node.active=Number(store)
    else if(node.t===9900)node.active=Number(cafe)
    else if(node.t===13958||node.t===10327)node.active=Number(!cafe)
    else node.active=0
  }
}

// Keep the shopping street and its current position alive behind the
// active camera. The world controls resume when the script returns.
export function streetStories({get,call,sheet,signal,notify}){
  let frame=0,layout,filming=false,held=false
  function hold(on){
    if(held!==on)holdStorySpeech(held=on)
  }
  function releaseCamera(){
    if(filming)updateStage({scene:''},get)
    filming=false
  }
  function stop(){
    cancelAnimationFrame(frame)
    hold(false)
    releaseCamera()
  }
  signal.addEventListener('abort',stop,{once:true})
  async function play(state,act,resume){
    let panel,canvas,previous,signature,portrait,time=0
    hold(state.streetStory==='Conversation')
    const pane=sheet.show('streetStory',button=>send(button))
    const loading=new Set()
    const controls=Object.fromEntries(['A','B','Up','Down','Left','Right','X'].map(k=>[k,()=>send(k)]))
    function finish(){
      stop()
      if(signal.aborted||!pane.contains(canvas))return
      sheet.close()
      resume(state)
    }
    function fail(error){
      stop()
      if(!signal.aborted){
        sheet.close()
        notify(error.message)
      }
    }
    function picture(ref){
      if(!ref||panel.has(ref)||loading.has(ref))return
      loading.add(ref)
      panel.picture(ref,signal).then(()=>{
        loading.delete(ref)
        if(!signal.aborted&&pane.contains(canvas)){signature=null;paint()}
      }).catch(error=>{if(!signal.aborted)console.warn('Street portrait',error)})
    }
    function paint(){
      const shop=state.store
      const id=[innerWidth,innerHeight,state.streetStory,state.dialogue,state.id,state.line,
        state.dialogue?'':state.timer,shop?.portrait,shop?.speech,shop?.selected,state.money].join('|')
      if(signature===id&&state.dialogue)return
      signature=id
      canvas.dataset.mode=state.dialogue?'dialogue':state.streetStory
      const snapshot=call('Panel')
      if(state.streetStory==='Conversation'){
        filming=true
        updateStage({...state,storyStage:'StreetScene'},get)
        if(!awaitingStage()){
          const camera=document.querySelector('canvas.set[data-scene="StreetScene"]')
          if(camera&&!pane.contains(camera))pane.prepend(camera)
        }
      }else if(filming)releaseCamera()
      if(filming||state.streetStory==='Services')contactPanel(snapshot,state,picture)
      else{
        if(!shop?.portrait||panel.has(shop.portrait))portrait=shop?.portrait
        else picture(shop.portrait)
        shopInterface(snapshot,state,portrait)
      }
      panel.paint(state,snapshot,state.streetStory==='Barber'||state.closing?{}:controls)
      if(state.streetStory==='Services'&&layout.scales){
        scales(canvas,panel.image(layout.scales.texture,[1,0,0]),layout.scales,state)
      }
    }
    function send(...buttons){
      if(!panel||signal.aborted||!pane.contains(canvas))return
      if(state.streetStory==='Barber'&&(!state.dialogue||buttons[0]!=='A'))return
      try{
        for(const button of buttons){
          if(!Object.hasOwn(controls,button))return
          state=act(button)
          if(!state.streetStory){finish();return}
        }
        signature=null
        paint()
      }catch(error){fail(error)}
    }
    function update(now){
      if(signal.aborted||!pane.contains(canvas))return
      const paused=document.hidden||(filming&&awaitingStage())
      hold(paused)
      if(!paused&&!(filming&&waitingForStorySpeech()))time+=Math.min(.2,(now-previous)/1000)
      previous=now
      const steps=Math.floor(time*30)
      time-=steps/30
      try{
        if(steps){
          state=call('StreetStory','',steps)
          if(!state.streetStory){finish();return}
          paint()
        }
        frame=requestAnimationFrame(update)
      }catch(error){fail(error)}
    }
    try{
      canvas=document.createElement('canvas')
      canvas.dataset.scene=state.scene
      pane.append(canvas)
      layout??=call('StreetLayout')
      const graphics=await scenePanel(get,state.scene,layout,canvas,send)
      if(state.store?.portrait)await graphics.picture(state.store.portrait,signal)
      panel=graphics
      if(signal.aborted||!pane.contains(canvas))return
      canvas.onclick=e=>{
        if(state.dialogue)send('A')
        else panel.hit(e)?.action?.()
      }
      canvas.onpointermove=e=>canvas.style.cursor=state.dialogue||panel.hit(e)?'pointer':'default'
      paint()
      previous=performance.now()
      frame=requestAnimationFrame(update)
    }catch(error){fail(error)}
  }
  return play
}
