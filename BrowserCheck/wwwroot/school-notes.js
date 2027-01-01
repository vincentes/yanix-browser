import * as T from './vendor/three.module.min.js'
import {action,element} from './menus.js'
import {model} from './school-props.js'

// All selection, visibility, topic knowledge and time checks belong to the
// installed NoteWindow. Mouse clicks use the same up/down inputs as a pad.
export function schoolNotes({call,sheet,keys,clearGuide,signal,openFinder,refresh,actor}){
  let locker,state,pulse,help
  const step=key=>call('SchoolNote',key)
  const stop=()=>{clearInterval(pulse);pulse=undefined}
  signal.addEventListener('abort',stop,{once:true})
  // Match the native Xbox_A edge. Holding the prompt key must not skip
  // the first line or leak the release into another school interaction.
  window.addEventListener('keydown',e=>{
    if(!help?.action||sheet.open||document.hidden||e.metaKey||e.altKey||
       !['KeyE','Enter'].includes(e.code))return
    e.preventDefault();e.stopImmediatePropagation()
    if(!e.repeat)help=call('SchoolHelp','A')
  },{signal,capture:true})
  function nearest(pos){
    if(help?.action)return
    for(const [button,command] of [[help?.button,'Begin'],[locker?.write,'Compose'],[locker?.find,'Find']]){
      if(!button?.enabled)continue
      const {at,caption,radius}=button,[x,y,z]=at
      if(Math.abs(y-pos.y-1.35)>1||Math.hypot(x-pos.x,z-pos.z)>=radius)continue
      return {at,caption,label:caption,hold:.5,action(){
        keys.clear();clearGuide()
        if(command==='Begin'){
          help=call('SchoolHelp',command)
          if(help?.action)refresh()
          return
        }
        state=step(command)
        locker=state.locker
        if(state.finding)openFinder()
        else if(state.show)paint()
      }}
    }
  }
  function input(key){
    if(signal.aborted||!state?.show||!['A','B','X','Up','Down'].includes(key))return
    state=step(key)
    locker=state.locker
    if(!state.show){stop();sheet.close();keys.clear();return}
    paint()
  }
  function hit({node}){
    const choice=state.selecting?/^Option(\d+)$/:/^Slot(\d+)$/
    const m=choice.exec(node.name)
    if(!m)return
    return ()=>{
      const start=state.selecting?state.choice:state.slot
      const offset=Number(m[1])-start
      for(let i=0;i<Math.abs(offset);i++)state=step(offset>0?'Down':'Up')
      input('A')
    }
  }
  function paint(){
    const pane=sheet.show('note',input,{tags:'Note,Controls',state,hit})
    element(pane,'h2',null,locker.write.caption)
    const codes=['A','B','X','Y','Down','Right']
    for(const [i,label] of state.prompt.entries())if(label)action(pane,label,()=>input(codes[i]))
    pulse??=setInterval(()=>{
      if(!sheet.open||signal.aborted)return stop()
      if(document.hidden)return
      step('Pulse')
      sheet.repaint()
    },66)
  }
  return {nearest,
    get action(){return help?.action},
    motion(){
      const action=help?.action
      if(action)actor()?.root.position.set(...action.position)
      return action
    },
    update(next,meeting){
      const show=meeting?.gallery&&!help?.gallery
      locker=next;help=meeting
      if(show&&!sheet.open)openFinder()
    }
  }
}

// MeshFilter quads come from the installed note and locker marker. Their
// reverse faces share the same signed orientation and texture.
export function paperModels(source,group){
  const assets=source.data.notes
  if(!assets)return
  const arrow=model(source,group,assets.arrow,{unlit:true})
  const note=model(source,group,assets.Note)
  const ball=model(source,group,assets.Ball)
  const landing=assets.radius
  const radians=Math.PI/180,origin=new T.Vector3()
  arrow.visible=note.visible=ball.visible=false
  let toss,elapsed=0
  function sync(state,people){
    arrow.visible=!!state?.mark
    if(arrow.visible){
      arrow.position.fromArray(state.write.at)
      arrow.position.y+=state.height
      arrow.rotation.y=state.turn
    }
    const paper=state?.paper
    const actor=paper&&people.find(p=>p.info.id===paper.id)
    const bone=actor?.rig?.bones[actor.proto.shoes.noteHand]
    note.visible=!!(paper?.scale&&bone&&actor.rig.root.visible)
    if(note.visible){
      if(note.parent!==bone)bone.add(note)
      note.position.fromArray(paper.at)
      const [x,y,z]=paper.angles
      note.rotation.set(x*radians,y*radians,z*radians,'YXZ')
      note.scale.fromArray(paper.scale)
    }else if(note.parent!==group)group.add(note)
    if(!state?.ball){ball.visible=false;toss=null;return}
    if(toss===state.ball.serial)return
    toss=state.ball.serial
    const student=people.find(p=>p.info.id===state.ball.id)
    const hand=student?.rig?.bones[student.proto.shoes.noteHand]
    if(!hand||!student.rig.root.visible){ball.visible=false;return}
    group.worldToLocal(hand.getWorldPosition(origin))
    ball.position.copy(origin)
    ball.visible=true
    ball.userData.speed=state.ball.velocity
    elapsed=0
  }
  function update(dt){
    if(!ball.visible||ball.position.y<=landing)return
    const [x,y,z]=ball.userData.speed
    elapsed+=dt
    ball.position.set(origin.x+x*elapsed,origin.y+y*elapsed-4.905*elapsed*elapsed,origin.z+z*elapsed)
    ball.position.y=Math.max(landing,ball.position.y)
  }
  return {sync,update,reset(){arrow.visible=note.visible=ball.visible=false;group.add(note);toss=null}}
}
