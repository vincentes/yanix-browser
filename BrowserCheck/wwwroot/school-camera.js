import {effect} from './sound.js'
// ShutterScript owns the shutter animation, classification, slot allocation
// and review. Use the visible student's face to answer its physics query.
import * as T from './vendor/three.module.min.js'
import {cameraArcade} from './school-augmented.js'
import {schoolPhone} from './school-phone.js'
import {photograph} from './photos.js'
import {action,element} from './menus.js'

function face(camera,crowd,pos,blocked){
  const point=new T.Vector3()
  let score=Infinity,subject=0
  for(const p of crowd.people){
    if(!p.rig?.root.visible||p.finished)continue
    const x=pos.x-p.x,z=pos.z-p.z,d=Math.hypot(x,z)
    if(d<.7||d>13||Math.abs(p.y-pos.y)>1.15)continue
    if((Math.sin(p.angle)*x+Math.cos(p.angle)*z)/d<.32)continue
    point.set(p.x,p.y+(p.info.male?1.59:1.5),-p.z).project(camera)
    if(Math.abs(point.z)>=1)continue
    const radius=Math.hypot(point.x*camera.aspect,point.y)
    if(radius>Math.min(.35,.092+.22/d)||radius+.005*d>=score||blocked(-x,-z,d))continue
    score=radius+.005*d
    subject=p.info.id
  }
  return subject
}

export function schoolCamera({call,camera,canvas,get,level,signal,classic,photos,notify,view,sheet,transition,error,prepare,refreshSettings}){
  let state,shot,frame,busy=false,pose=0
  const overlay=cameraArcade({get,call,level,camera,canvas,error,signal})
  const step=(input,id=0)=>call('SchoolCamera',input,id)
  function aim(){
    overlay.show(state.augmented&&!state.selfie)
    view.aim({classic,selfie:state.selfie,guide:state.guide})
    canvas.dataset.camera=state.selfie?'selfie':'aim'
  }
  function open(){
    if(state)return false
    if(!photos?.available){notify('Photo album unavailable.');return false}
    const s=step('Open')
    if(!s.available){notify('Join the Photography Club to use a camera.');return false}
    state=s
    aim()
    return true
  }
  function close(){
    if(!state)return
    cancelAnimationFrame(frame)
    step('Close')
    if(sheet.open)sheet.close()
    state=shot=null
    overlay.show(false)
    view.aim(null)
    delete canvas.dataset.camera
    prepare(false)
  }
  function tick(){
    if(signal.aborted||!state)return
    try{advance('Tick')}catch(e){close();error(e)}
  }
  async function save(s){
    busy=true
    let message=''
    try{await photos.write(s.slot,s.flags,shot)}
    catch(e){message=e.message}
    finally{busy=false}
    if(signal.aborted)return
    close()
    if(message)notify(message)
  }
  function advance(input){
    if(busy||!state)return
    if(state.snapping&&input!=='Tick')return
    if(!['Tick','A','B','X'].includes(input))return
    if(input==='X'&&!state.recognized)return
    state=step(input)
    if(state.slot){save(state);return}
    if(state.page){
      schoolPhone({call,sheet,signal,transition,error,fromCamera:true,finished:close,refreshSettings,notify,photos})
      return
    }
    if(!state.snapping&&!state.review&&!state.full){close();return}
    review()
  }
  function review(){
    const pane=sheet.show('picture',advance,{tags:'Capture,Controls',state,advance:state.full})
    if(state.snapping){
      frame=requestAnimationFrame(tick)
      return
    }
    canvas.dataset.camera='review'
    element(pane,'h2',null,state.caption)
    for(const [i,key] of ['A','B','X'].entries()){
      if(state.prompt[i])action(pane,state.prompt[i],()=>advance(key))
    }
  }
  function snap(){
    if(!state||sheet.open)return
    const {crowd,pos,blocked,render}=prepare(true)
    render()
    shot=photograph(canvas)
    effect('shutter')
    state=step('Snap',state.selfie?0:face(camera,crowd,pos,blocked))
    review()
  }
  function key(code){
    if(!state)return false
    if(code==='Escape')close()
    else if(code==='ControlLeft')snap()
    else if(code==='KeyZ'&&state.selfie)pose=1-pose
    else if(code==='ShiftLeft'&&!state.selfie&&!classic){
      state=step('AR')
      aim()
    }else if(code==='KeyF'&&state.augmented)overlay.fire()
    else if(code==='KeyE'||code==='KeyQ'){
      state=step(code==='KeyE'?'Selfie':'Guide')
      aim()
    }else if(code.startsWith('Arrow'))return false
    return true
  }
  return {open,close,snap,key,subject:(crowd,pos,blocked)=>face(camera,crowd,pos,blocked),draw:overlay.draw,get active(){return !!state},get selfie(){return state?.selfie},get pose(){return 'f02_selfie_0'+pose},get zoom(){return state?.club&&!classic}}
}
