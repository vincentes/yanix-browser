// The browser's standard pad layout puts both triggers before Back and
// Start. Unity's Windows input table lists them as axes, not buttons.
const bindings=['KeyE','KeyQ','KeyF','KeyR','ShiftLeft','ControlLeft','PadAim','PadShoot',
  'Space','Enter','KeyT','KeyC','ArrowUp','ArrowDown','ArrowLeft','ArrowRight']
const directions=['ArrowUp','ArrowDown','ArrowLeft','ArrowRight']
const letters={Space:' ',ControlLeft:'Control',ShiftLeft:'Shift'}
const zero=[0,0,0,0]
let owner=null,analog=zero,installed=false,usingPad=false
export function padMode(){return usingPad}
let touchMotion=null
export function padAxes(){return touchMotion??analog}
export function touchStick(x,y){touchMotion=x||y?[x,y,0,0]:null}
export function inputMode(){return owner?.()??'menu'}
export function padOwner(mode,signal){
  owner=mode
  signal.addEventListener('abort',()=>{if(owner===mode){owner=null;analog=zero}},{once:true})
}
export function connectedPad(){
  // Some embedded browsers deny gamepad access. Keyboard and pointer
  // controls should keep working there.
  try{return Array.from(navigator.getGamepads?.()??[]).find(g=>g?.connected&&g.mapping==='standard')}
  catch{return undefined}
}
function device(pad){
  if(pad===usingPad)return
  usingPad=pad
  document.documentElement.dataset.device=pad?'gamepad':'keyboard'
  window.dispatchEvent(new Event('controlschemechange'))
}
export function touchKey(code,down,cancelled=false){
  send(code,down,false,true,cancelled)
}
function send(code,down,repeat=false,touch=false,cancelled=false){
  const key=letters[code]??(code.startsWith('Key')?code.slice(3).toLowerCase():code)
  const ev=new KeyboardEvent(down?'keydown':'keyup',{key,code,repeat,bubbles:true,cancelable:true})
  if(touch){
    Object.defineProperty(ev,'fromTouch',{value:true})
    if(cancelled)Object.defineProperty(ev,'cancelled',{value:true})
  }else Object.defineProperty(ev,'fromPad',{value:true})
  document.body.dispatchEvent(ev)
}
function axis(v){return Math.abs(v)>.25?Math.min(1,Math.max(-1,v)):0}
export function controller(sendKey,select){
  const pressed=new Map(),quarantine=new Set()
  let lastPad,lastDir
  function release(){
    for(const code of pressed.keys())sendKey(code,false)
    pressed.clear()
    quarantine.clear()
    lastDir=null
    analog=zero
  }
  function update(pad,mode,now){
    if(!pad||mode==='disabled'){
      if(lastPad!=null){release();lastPad=null}
      return
    }
    if(lastPad!=null&&lastPad!==pad.index)release()
    lastPad=pad.index
    const axes=[axis(pad.axes[0]),-axis(pad.axes[1]),axis(pad.axes[2]),-axis(pad.axes[3])]
    const [x,y]=axes
    const active=axes.some(v=>v!==0)
    const menu=mode==='menu',game=mode==='game',wheel=mode==='wheel'
    analog=(game||wheel)&&active?axes:zero
    const down=new Set()
    for(let i=0;i<bindings.length;i++){
      const b=pad.buttons[i]
      if(b?.pressed||(i===6||i===7)&&b?.value>.5)down.add(bindings[i])
    }
    const dir=Math.max(Math.abs(x),Math.abs(y))<.46?null:
      Math.abs(x)>Math.abs(y)?(x>0?'ArrowRight':'ArrowLeft'):(y>0?'ArrowUp':'ArrowDown')
    if(menu&&dir){
      down.add(dir)
      if(lastDir===dir&&!pressed.has(dir))quarantine.add(dir)
    }
    lastDir=dir
    for(const code of quarantine)if(!down.has(code))quarantine.delete(code)
    for(const code of pressed.keys())if(!down.has(code)){
      pressed.delete(code)
      sendKey(code,false)
    }
    if(active||down.size)select()
    for(const code of down){
      // Map, weapon wheel and struggle controllers consume raw input.
      // Never forward their closing button into the following screen.
      if(mode==='exclusive'||(!menu&&!wheel&&directions.includes(code))||
        (menu||wheel)&&(code==='PadAim'||code==='PadShoot')){
        quarantine.add(code)
        continue
      }
      if(quarantine.has(code))continue
      if(!pressed.has(code)){
        pressed.set(code,now+400)
        sendKey(code,true)
      }else if(menu&&directions.includes(code)&&now>=pressed.get(code)){
        pressed.set(code,now+105)
        sendKey(code,true,true)
      }
    }
  }
  return {update,release}
}
export function installController(){
  if(installed)return
  installed=true
  const input=controller(send,()=>device(true))
  const keyboard=e=>{if(!e.fromPad)device(false)}
  window.addEventListener('keydown',keyboard,true)
  window.addEventListener('pointerdown',keyboard,true)
  window.addEventListener('blur',input.release)
  function poll(now){
    const field=document.activeElement
    const skip=document.hidden||!document.hasFocus()||field?.matches('input:not([type=range]),textarea,select,[contenteditable=true]')
    const pad=skip?null:connectedPad()
    input.update(pad,skip?'disabled':inputMode(),now)
    if(!pad&&usingPad)device(false)
    requestAnimationFrame(poll)
  }
  requestAnimationFrame(poll)
}
