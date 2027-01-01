// The CIL controllers own game state and transitions. This adapter projects the
// installed renderers and widgets through the original cameras at a 16:9 aspect.
import {arcadeDirections,touchLook} from './touch.js'
import {padAxes} from './controller.js'
import {bank,label,sprite} from './ngui.js'
import {setHint,element} from './menus.js'
import {stage3d} from './arcade-stage.js'

const keyMap={
  ArrowUp:'Up',KeyW:'Up',ArrowDown:'Down',KeyS:'Down',ArrowRight:'Right',KeyD:'Right',ArrowLeft:'Left',KeyA:'Left',
  KeyZ:'z',KeyY:'y',KeyE:'A',KeyQ:'B',KeyF:'X',KeyR:'Y',KeyH:'h',Enter:'Enter',Space:'Space',Escape:'Escape',
  ShiftLeft:'LB',ShiftRight:'LB',KeyP:'Start'
}

function projection(scene,width,height,pose){
  const [x,y,z,xx,xy,yx,yy]=pose
  const half=scene.ortho||Math.max(.0001,z)*Math.tan(scene.fov*Math.PI/360)
  const f=height/(2*half)
  return [xx*f,-xy*f,-yx*f,yy*f,width/2+x*f,height/2-y*f]
}

function hud(canvas,panels,art){
  const ctx=canvas.getContext('2d')
  const defaults=new Map(panels.nodes.filter(n=>n.tag!=='Ring').flatMap(n=>n.widgets.map(v=>[v.id,v])))
  const photo=new Set(panels.nodes.filter(n=>n.tag==='Photo').flatMap(n=>n.widgets.map(w=>w.id)))
  if(panels.dialogue)defaults.set(panels.dialogue.id,panels.dialogue)
  return a=>{
    for(const record of a.ui.sort((x,y)=>x.order-y.order)){
      if(a.level===14&&photo.has(record.id)!==a.finished)continue
      const props=defaults.get(record.id)
      if(!props)continue
      const w={...props,...record}
      if(w.texture&&w.border)art.borders[w.texture]=w.border
      if(w.atlas&&art.images.has(w.atlas+'/'+w.sprite)){
        w.texture=w.atlas+'/'+w.sprite
        w.atlas=null
      }
      ctx.save()
      ctx.setTransform(...projection(a,canvas.width,canvas.height,record.p))
      ctx.translate(-w.w*(w.pivot%3)/2,-w.h*Math.floor(w.pivot/3)/2)
      ctx.globalAlpha=Math.max(0,Math.min(1,record.alpha))
      if(w.kind==='UILabel')label(ctx,w,art)
      else if(w.uv&&w.uv.some(v=>Math.abs(v)>1)&&art.images.has(w.texture)){
        const [u,v,width,height]=w.uv
        const image=art.images.get(w.texture)
        ctx.beginPath()
        ctx.rect(0,0,w.w,w.h)
        ctx.clip()
        ctx.scale(w.w/width,w.h/height)
        for(let i=Math.floor(u);i<u+width;i++)for(let j=Math.floor(v);j<v+height;j++)
          ctx.drawImage(image,i-u,v+height-1-j,1,1)
      }else sprite(ctx,w,art)
      ctx.restore()
    }
    if(a.points){
      ctx.save()
      ctx.font='28px '+(art.fonts.get(a.font)||'monospace')
      ctx.fillStyle='white'
      ctx.textAlign='right'
      ctx.fillText(a.points,canvas.width-42,45)
      ctx.restore()
    }
  }
}

function drawSprites(canvas,art){
  const ctx=canvas.getContext('2d')
  const scratch=document.createElement('canvas'),paint=scratch.getContext('2d')
  const priority=name=>name==='Black'?100:name.endsWith('BG')||name==='BG'?-10:name==='HalfBlack'?-1:0
  const color=c=>'rgb('+c.slice(0,3).map(n=>Math.round(255*n)).join(',')+')'
  function tile(a,row){
    const [,name,pose,c,flash]=row
    const [xx,xy,yx,yy,x,y]=projection(a,canvas.width,canvas.height,pose)
    if(Math.abs(xx*yy-xy*yx)<.01)return
    const image=art.images.get(name)
    ctx.save()
    ctx.setTransform(xx,xy,yx,yy,x,y)
    ctx.globalAlpha=Math.min(1,Math.max(0,c[3]))
    if(image){
      const tinted=c.slice(0,3).some(v=>v<.998)
      if(flash>0||tinted){
        const w=image.width,h=image.height
        if(scratch.width!==w||scratch.height!==h){scratch.width=w;scratch.height=h}
        paint.globalCompositeOperation='copy'
        paint.drawImage(image,0,0)
        paint.globalCompositeOperation=flash?'source-in':'multiply'
        paint.fillStyle=flash?'white':color(c)
        paint.fillRect(0,0,w,h)
        if(!flash){
          paint.globalCompositeOperation='destination-in'
          paint.drawImage(image,0,0)
        }
        ctx.drawImage(scratch,-.5,-.5,1,1)
      }else ctx.drawImage(image,-.5,-.5,1,1)
    }else{
      ctx.fillStyle=color(c)
      ctx.fillRect(-.5,-.5,1,1)
    }
    ctx.restore()
  }
  return (a,widgets)=>{
    ctx.fillStyle='black'
    ctx.fillRect(0,0,canvas.width,canvas.height)
    const rows=a.tiles.sort((a,b)=>b[2][2]-a[2][2]||priority(a[0])-priority(b[0]))
    for(const row of rows)if(row[0]!=='Black')tile(a,row)
    widgets(a)
    for(const row of rows)if(row[0]==='Black')tile(a,row)
  }
}

export function arcade({s,view,bar,dialog,call,get,panels,guard,advance}){
  const cancel=new AbortController(),signal=cancel.signal
  const stage=element(view,'div','cafeStage')
  const canvas=element(stage,'canvas','arcade')
  Object.assign(canvas.style,{width:'100%',height:'100%',display:'block'})
  canvas.width=1600
  canvas.height=900
  const spatial=!!s.arcade.camera
  const hns=s.arcade.level===62
  const playable=[14,21,41,62].includes(s.arcade.level)
  function controls(a){
    if(!playable)return
    const mode=a.pause&&a.level!==14?(hns?'resumeEscape':'resumeStart'):'arcade'+a.level
    if(view.dataset.touchMode!==mode)view.dataset.touchMode=mode
  }
  controls(s.arcade)
  if(spatial)Object.assign(canvas.style,{position:'absolute',inset:0,zIndex:1})
  const load=element(stage,'span','worldStatus','Loading…')
  const footer=element(bar,'span',null)
  const down=new Map()
  let state=s,draw,frame=0,last=0,acc=0
  let dx=0,dy=0,wheel=0
  function render(){
    const a=state.arcade
    controls(a)
    draw(a)
    for(const [key,val] of Object.entries(a))if(typeof val==='number'||typeof val==='boolean')canvas.dataset[key]=String(val)
    setHint(footer,hns?'WASD    Move    Click    Attack    Right click    Lock    Shift    Dodge    1–4    Style    Q    Ultimate    Esc    Pause':a.level===14?'Arrows    Move    Double tap    Run    Z    Attack    X    Jump':a.level===41?'WASD    Move    Drag to look    F    Light    R    Heavy    E    Roll    Q    Super    Esc    Pause':[13,20,61].includes(a.level)?'↑ ↓    Choose     E    Select     Q    Back':a.level===23?'Arrow keys    Match symbols':a.level===21?'Arrows    Move     Z    Shoot     Shift    Slow     Esc    Pause':'Press any key')
  }
  function step(n){
    const held=new Set(down.values())
    if(playable&&!state.arcade.pause){
      const [x,y]=padAxes()
      if(x||y)for(const direction of arcadeDirections(x,y))held.add(direction)
    }
    let buttons=[...held].join(',')
    if(dx||dy||wheel){
      buttons+='@'+[dx/n,dy/n,wheel/n].join('|')
      dx=dy=wheel=0
    }
    state=call('PlayArcade',buttons,n)
    if(state.scene!==s.scene||state.next){advance(state);return}
    render()
  }
  function loop(t){
    if(signal.aborted)return
    if(!dialog.open&&!document.hidden){
      acc+=last?Math.min(.13,(t-last)/1000):0
      const n=Math.floor(acc*60)
      if(n>0){acc-=n/60;step(n)}
    }
    last=t
    if(!signal.aborted)frame=requestAnimationFrame(t=>guard(()=>loop(t)))
  }
  if(spatial){
    touchLook(canvas,signal,()=>dialog.open||!draw,(x,y)=>{
      const scale=720/Math.max(340,Math.min(innerWidth,innerHeight))
      dx+=x*.12*scale
      dy-=y*.12*scale
    })
    function buttons(e){
      if(!hns||dialog.open||!draw)return
      let changed=false
      for(const [flag,action] of [[1,'Attack'],[2,'Lock']]){
        if(!!(e.buttons&flag)===down.has(action))continue
        if(e.buttons&flag)down.set(action,action)
        else down.delete(action)
        changed=true
      }
      if(changed)guard(()=>{acc=Math.max(-.05,acc-1/60);step(1)})
    }
    canvas.addEventListener('pointerdown',e=>{
      canvas.setPointerCapture(e.pointerId)
      buttons(e)
    },{signal})
    if(hns){
      canvas.addEventListener('contextmenu',e=>e.preventDefault(),{signal})
      canvas.addEventListener('pointerup',buttons,{signal})
      canvas.addEventListener('pointercancel',buttons,{signal})
    }
    canvas.addEventListener('pointermove',e=>{
      if((!e.buttons&&!hns)||dialog.open)return
      buttons(e)
      dx+=e.movementX*.12
      dy-=e.movementY*.12
    },{signal})
    canvas.addEventListener('wheel',e=>{
      if(dialog.open)return
      e.preventDefault()
      wheel-=Math.sign(e.deltaY)*.2
    },{signal,passive:false})
  }
  window.addEventListener('keydown',event=>{
    if(dialog.open||event.metaKey||event.altKey||event.ctrlKey||!draw)return
    const action=hns&&event.fromTouch?{TouchAttack:'Attack',TouchLock:'Lock',
      Digit1:'1',Digit2:'2',Digit3:'3',Digit4:'4'}[event.code]:null
    const key=action||keyMap[event.code]||event.key
    if(event.code==='F1'||event.key==='Tab')return
    if(key.includes('@')||key.includes(','))return
    if(hns&&event.code==='KeyQ')down.set(event.code,'q')
    else if(state.arcade.level===41&&['Enter','Escape'].includes(event.code))down.set(event.code,'Start')
    else if(state.arcade.level===21&&event.code==='Enter')down.set(event.code,'Start')
    else down.set(event.code,key)
    event.preventDefault()
    if(!event.repeat)guard(()=>{acc=Math.max(-.05,acc-1/60);step(1)})
  },{signal})
  window.addEventListener('keyup',e=>{
    if(!down.delete(e.code)||dialog.open||!draw)return
    guard(()=>{acc=Math.max(-.05,acc-1/60);step(1)})
  },{signal})
  window.addEventListener('blur',()=>down.clear(),{signal})
  const models=spatial?get('arcade/'+s.scene+(s.arcade.classic?'/classic':''),signal).then(r=>r.arrayBuffer()):null
  Promise.all([bank(get,s.scene),models]).then(async([art,packet])=>{
    if(signal.aborted)return
    const renderHUD=hud(canvas,panels,art)
    if(packet){
      const arena=await stage3d(stage,packet,panels,art,signal)
      if(signal.aborted)return
      draw=a=>{
        arena(a)
        const ctx=canvas.getContext('2d')
        if(a.black||a.finished){
          ctx.fillStyle='black'
          ctx.fillRect(0,0,canvas.width,canvas.height)
        }else ctx.clearRect(0,0,canvas.width,canvas.height)
        if(a.vignette){
          const [r,g,b,alpha]=a.vignette
          const shade=ctx.createRadialGradient(800,450,225,800,450,920)
          shade.addColorStop(0,'transparent')
          shade.addColorStop(1,`rgba(${r*255},${g*255},${b*255},${alpha})`)
          ctx.fillStyle=shade
          ctx.fillRect(0,0,canvas.width,canvas.height)
        }
        if(a.bars){
          const height=canvas.height*Math.max(0,1-a.bars)*.5
          ctx.fillStyle='black'
          ctx.fillRect(0,0,canvas.width,height)
          ctx.fillRect(0,canvas.height-height,canvas.width,height)
        }
        renderHUD(a)
      }
    }else{
      const renderTiles=drawSprites(canvas,art)
      draw=a=>renderTiles(a,renderHUD)
    }
    if(s.arcade.level===20)bank(get,'MiyukiGameplayScene').catch(console.warn)
    load.remove()
    guard(()=>{render();loop(0)})
  }).catch(err=>{if(!signal.aborted)guard(()=>{throw err})})
  return ()=>{cancel.abort();cancelAnimationFrame(frame);delete view.dataset.touchMode}
}
