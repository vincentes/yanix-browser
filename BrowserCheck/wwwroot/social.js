import {wheelCursor,wheelDirection} from './school-input.js'
import {padAxes} from './controller.js'
import {subtitleActive} from './dialogue.js'
import {exchanges} from './conversation.js'
import {pauseHit,phoneAdjust,portraits} from './school-phone.js'
import {element,action} from './menus.js'

export function nearbyStudent(crowd,pos,look,blocked,armed=false,held){
  const x=Math.sin(look),z=Math.cos(look)
  let nearest,score=Infinity
  for(const p of crowd.people){
    const id=p.info.id
    if(p.finished||p.busy&&!armed||id===1||Math.abs(p.y-pos.y)>.95)continue
    if(id>89&&(armed||!p.report))continue
    const u=p.x-pos.x,v=p.z-pos.z,d=Math.hypot(u,v)
    if(d>1.96||d<.025)continue
    const aim=(x*u+z*v)/d
    if(aim<-.15)continue
    // NearestPrompt compares the horizontal screen projection, using
    // distance as a tie-breaker when students are walking in a column.
    if(held===p&&!blocked(u,v,d))return p
    const cost=Math.abs(x*v-z*u)/(2.2+d*aim)+d*.012
    if(cost<score&&!blocked(u,v,d)){
      nearest=p
      score=cost
    }
  }
  return nearest
}

// Resolve each slice from its real transform. The NGUI segments overlap when
// selected, so hit-testing their rectangular bounds would select neighbours.
function wheelPointer(entries,bounds,{state:s,input}){
  const origin=entries.find(e=>e.node.name==='Center')
  const slice=entries.find(e=>e.node.name==='Segment_1')
  if(!origin||!slice)return
  const {x,y}=bounds(origin),radius=bounds(slice)
  const count=s.options.length
  const reach=(Math.hypot(x-radius.x,y-radius.y)+radius.ry)*1.22
  return (e,click)=>{
    const dx=e.clientX-x,dy=e.clientY-y,d=Math.hypot(dx,dy)
    if(d>reach)return false
    const index=d<reach*.22?0:1+(Math.round(count*Math.atan2(dx,-dy)/(2*Math.PI))+count)%count
    if(index!==s.selected)input('Select'+index)
    if(click&&index)input('A')
    return index!==0
  }
}

function hit(entry,ui,source){
  const {state:s,input,choose}=ui
  if(['Students','Student'].includes(s.page))return pauseHit(entry,ui,source)
  for(let n=entry.node;n;n=n.parent){
    if(s.page==='Wheel'){
      if(n.name==='TaskDialogueWindow'||n.name==='SwitchTopicsWindow')return ()=>input('X')
      if(n.name==='LockerWindow'||n.name.startsWith('SendToLocker'))return ()=>input('B')
    }
    if(s.page==='Study'&&n.name.startsWith('Discuss ')){
      const id=['Biology','Chemistry','Language','Phys Ed','Psychology'].indexOf(n.name.slice(8))
      if(id>=0)return ()=>choose(id+1)
    }
    if(s.page==='Practice'){
      const row=/^(?:Text|Portrait)Box \((\d+)\)$/.exec(n.name)
      if(row)return ()=>choose(+row[1])
    }
    const pattern={Social:/^Option(\d)$/,Compliment:/^Compliment \((\d+)\)$/,Topics:/^Topic(\d+)$/}[s.page]
    const id=pattern?.exec(n.name)
    if(id)return ()=>choose(+id[1])
  }
}

export function talk({person,call,sheet,finish,signal,transition,club,activity}){
  const invoke=key=>call('SchoolDialogue',person.info.id,key)
  let s,advance,patience,wheelPane,extra=false,wheelFrame,stickActive=false
  const held=new Set(),cursor=wheelCursor()
  function lockedMove(e){
    if(!document.pointerLockElement||!wheelPane||s?.page!=='Wheel')return
    const index=cursor.move(e.movementX,-e.movementY,s.options.length)
    if(index!==s.selected)input('Select'+index)
  }
  function dropSelection(){
    held.clear()
    cursor.clear()
    stickActive=false
    if(wheelPane&&s?.page==='Wheel'&&s.selected)input('Select0')
  }
  const release=e=>{if(held.delete(e.code))chooseDirection()}
  function chooseDirection(){
    if(s?.page!=='Wheel'||!wheelPane)return
    const x=Number(held.has('KeyD'))-Number(held.has('KeyA'))
    const y=Number(held.has('KeyW'))-Number(held.has('KeyS'))
    const index=wheelDirection(x,y,s.options.length)
    if(index!==s.selected)input('Select'+index)
  }
  function pollStick(){
    if(!wheelPane||signal.aborted)return
    const [x,y,u,v]=padAxes()
    if(x||y||stickActive){
      cursor.clear()
      const index=wheelDirection(x,y,s.options.length)
      if(index!==s.selected)input('Select'+index)
    }else if(u||v){
      const index=cursor.move(u*10,v*10,s.options.length)
      if(index!==s.selected)input('Select'+index)
    }
    stickActive=!!(x||y)
    if(wheelPane)wheelFrame=requestAnimationFrame(pollStick)
  }
  function stopWheel(){
    clearInterval(patience)
    cancelAnimationFrame(wheelFrame)
    window.removeEventListener('keyup',release)
    window.removeEventListener('mousemove',lockedMove)
    window.removeEventListener('blur',dropSelection)
    cursor.clear()
    held.clear()
    stickActive=false
    patience=wheelPane=wheelFrame=null
  }
  function stopTimers(){
    clearTimeout(advance)
    stopWheel()
  }
  function tickWheel(){
    if(signal.aborted||!wheelPane?.isConnected||s?.page!=='Wheel')return stopWheel()
    if(!document.hidden)input('Tick')
  }
  const close=()=>{stopTimers();sheet.close();finish(s)}
  function choose(id){
    const count={Topics:5,Students:5,Compliment:3}[s.page]??1
    const x=(id-1)%count-(s.selected-1)%count
    const y=Math.floor((id-1)/count)-Math.floor((s.selected-1)/count)
    for(let i=0;i<Math.abs(x);i++)invoke(x>0?'Right':'Left')
    for(let i=0;i<Math.abs(y);i++)invoke(y>0?'Down':'Up')
    input('A')
  }
  function input(key,event){
    if(signal.aborted)return
    if(s?.page==='Wheel'&&/^Key[WASD]$/.test(event?.code)){
      cursor.clear()
      held.add(event.code)
      chooseDirection()
      return
    }
    if(s?.page==='Wheel'&&!s.prefix&&/^(Digit|Numpad)2$/.test(key)&&s.enabled[1]){
      extra=true
      invoke('Select2')
      key='A'
    }
    if(!['Open','Club','Tick','A','B','X','Y','Up','Down','Left','Right','LB','RB'].includes(key)&&!key.startsWith('Select'))return
    clearTimeout(advance)
    try{
      const previous=s
      s=invoke(key)
      if(s.page!=='Wheel')stopWheel()
      else if(previous?.prefix!==s.prefix)cursor.clear()
      if(s.scene){stopTimers();sheet.close();transition(s);return}
      if(s.done){close();return}
      if(key==='Tick'&&s.page==='Wheel'&&wheelPane){
        // Update the radial fill without replacing the focused buttons.
        if(s.line!==previous.line)wheelPane.querySelector('.reply').textContent=s.line||''
        if(s.clip&&s.clip!==previous.clip)person.rig.play(s.clip,.18)
        sheet.repaint()
        return
      }
      paint()
    }catch(e){
      try{invoke('Cancel')}catch{}
      close()
      throw e
    }
  }
  function paint(){
    person.closeUp=['Social','Compliment','Study','Topics'].includes(s.page)
    if(s.page==='Wheel')extra=false
    if(s.page==='Social'&&extra){
      exchanges({person,sheet,call,signal,
        back:()=>input('B'),
        classic:()=>{extra=false;s=invoke('ResumeSocial');paint()},
        finish:()=>{s=invoke('Cancel');close()}
      })
      return
    }
    if(s.activity)activity(s.activity)
    else person.rig.play(s.clip||person.proto.names.idle,.18)
    const tags=({
      Wheel:'Wheel,Subtitle',Reply:'Subtitle,Controls',Task:'Task,Controls',Complete:'Task',
      Students:'Pause,Students,Controls',Student:'Pause,Student,Controls',
      Topics:'Topics,Controls',Practice:'Practice,Controls',Club:'Club,Controls',Activity:'Club,Controls',
    })[s.page]??'Social,Controls'
    const pane=sheet.show('conversation',input,{
      tags,state:s,hit,choose,student:choose,advance:s.page==='Reply'||s.page==='Activity',
      pointer:s.page==='Wheel'?wheelPointer:null,
      expand:s.portraits?portraits(s):null,adjust:phoneAdjust(s),
    })
    pane.dataset.mode=s.page
    pane.dataset.student=s.id
    pane.dataset.selected=s.selected
    element(pane,'h2',null,s.name)
    element(pane,'p','reply',s.line)
    if(s.page==='Wheel'){
      wheelPane=pane
      window.addEventListener('keyup',release)
      window.addEventListener('mousemove',lockedMove)
      window.addEventListener('blur',dropSelection)
      wheelFrame??=requestAnimationFrame(pollStick)
      patience??=setInterval(tickWheel,100)
      for(const [i,name] of s.options.entries()){
        const option=action(pane,name,()=>{
          if(i===1&&!s.prefix&&document.documentElement.classList.contains('simpleTouch'))input('Digit2')
          else{input('Select'+(i+1));input('A')}
        })
        option.disabled=!s.enabled[i]
        if(i+1===s.selected)option.setAttribute('aria-current','true')
      }
    }
    if(s.buttons)for(const [i,label] of s.buttons.entries()){
      const option=action(pane,label,()=>choose(i+1))
      if(i+1===s.selected)option.setAttribute('aria-current','true')
    }
    if(s.page==='Complete'){
      advance=setTimeout(()=>input('Tick'),33)
    }else if(s.page==='Reply'){
      action(pane,'Continue',()=>input('A'))
      if(s.seconds>0&&s.seconds<70){
        // Auto-advance after the native timer and the final syllable.
        // A manual confirm or Back still interrupts immediately.
        const end=performance.now()+Math.max(1500,s.seconds*1000)
        const serial=s.voice
        const next=()=>{
          if(signal.aborted)return
          if(document.hidden||subtitleActive(serial)&&performance.now()<end+30000)
            advance=setTimeout(next,90)
          else input('A')
        }
        advance=setTimeout(next,Math.max(0,end-performance.now()))
      }
    }else if(s.page!=='Wheel'){
      const keys=['A','B','X','Y','Down','Right','LB']
      for(const [i,label] of s.prompt.entries())if(label)action(pane,label,()=>input(keys[i]))
    }
  }
  signal.addEventListener('abort',stopTimers,{once:true})
  input(club?'Club':'Open')
}
