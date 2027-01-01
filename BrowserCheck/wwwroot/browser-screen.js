// The managed Screen calls choose a 3D resolution. Keep DOM and NGUI at
// browser resolution so scaling the 3D buffer cannot move input targets.
import {mobile} from './device.js'
const changes=new EventTarget()
let mode,pending=false,owner=false
const active=()=>owner&&document.fullscreenElement===document.documentElement

export function readScreen(call){
  const next=call('BrowserScreen',active())
  const changed=mode&&(mode.width!==next.width||mode.height!==next.height||mode.selected!==next.selected)
  mode=next
  if(changed)changes.dispatchEvent(new Event('resolution'))
  return next
}
export function sizeScreen(renderer,w,h,cap,factor=1){
  if(w<=0||h<=0)return
  // No explicit selection retains the adaptive backing scale. A selected
  // resolution is a maximum, fitted to the actual aspect and display pixels.
  const scale=mode?.selected?Math.min(mode.width/w,mode.height/h):cap
  const pixels=mobile?Math.sqrt(921600/(w*h)):Infinity
  const native=Math.min(scale,pixels,devicePixelRatio,renderer.capabilities.maxTextureSize/Math.max(w,h))
  // Respect an explicit resolution. Avoid reducing a small buffer below 480p.
  const floor=480/Math.min(w,h)
  const ratio=mode?.selected?native:Math.min(native,Math.max(native*factor,floor))
  if(mode?.selected)renderer.setDrawingBufferSize(Math.round(w*ratio),Math.round(h*ratio),1)
  else renderer.setDrawingBufferSize(w,h,ratio)
}
export function watchResolution(resize,signal){
  changes.addEventListener('resolution',resize,{signal})
}
export function watchWindow(refresh,signal){
  changes.addEventListener('window',refresh,{signal})
  return ()=>changes.removeEventListener('window',refresh)
}
function refreshWindow(call){
  if(!active())owner=false
  if(!mode)return
  readScreen(call)
  changes.dispatchEvent(new Event('window'))
}
export function installScreen(call,refresh){
  watchWindow(refresh)
  document.addEventListener('fullscreenchange',()=>refreshWindow(call))
}
async function changeWindow(call,wanted){
  if(pending||wanted===active())return
  pending=true
  try{
    if(wanted){
      // Only a direct menu edit may enter fullscreen. Never replace or
      // dismiss another browser surface that already has fullscreen.
      if(document.fullscreenElement||!document.fullscreenEnabled||navigator.userActivation?.isActive===false){
        queueMicrotask(()=>refreshWindow(call))
        return
      }
      owner=true
      await document.documentElement.requestFullscreen()
    }else if(active())await document.exitFullscreen()
  }catch{
    // Permissions Policy and the browser may reject even a valid gesture.
    // Put both Windowed labels back in sync with the visible mode.
    queueMicrotask(()=>refreshWindow(call))
  }finally{
    pending=false
  }
}
export function displayKey(s,key,call){
  if(key!=='Left'&&key!=='Right')return
  const startup=s.scene==='ResolutionScene'
  if(!startup&&s.page!=='Settings'&&!(s.scene==='NewTitleScene'&&s.phase===6))return
  const menu=startup?6:s.submenu??s.menu
  const row=startup?s.id:s.choice??s.index
  if(menu===6&&row===1)readScreen(call)
  if((menu===6&&row===2)||(menu===2&&row===7))changeWindow(call,readScreen(call).wanted)
}
