import {cabinetArt} from './cabinet-surface.js'
import {sparringArt} from './school-sparring.js'
import {schoolPocket} from './school-pocket.js'
import {schoolActivities} from './school-activities.js'
import {schoolWater} from './school-water.js'
import {schoolRadio} from './school-radio.js'
import {schoolRummage} from './school-rummage.js'
import {schoolWorkbench} from './school-workbench.js'
import {schoolRival} from './school-rival.js'
import {schoolCounselor} from './school-counselor.js'
import {element,action} from './menus.js'

// Both controllers operate on the live school, not a second set of globals.
export function schoolCabinets({host,canvas,get,call,sheet,signal,notify,error,level,renderer,
    clearGuide,keys,view,back,classic}){
  const run=(command,held='',frames=1)=>call('SchoolCabinet',command,held,frames)
  const prompt=run('Locate')
  const panel=host.querySelector('dialog.sheet')
  const original=new Set(),buttons=new Set(),benchPresses=[]
  let gym,bout
  let loading,art,game,screen,mode,finished,previous,shown,origin,age=0,last=0,carry=0
  if(!document.querySelector('link[data-cabinets]')){
    const style=document.createElement('link')
    style.rel='stylesheet'
    style.href=new URL('./school-cabinets.css',import.meta.url).href
    style.dataset.cabinets='1'
    document.head.append(style)
  }
  function assets(){
    if(!loading)loading=get('arcade/SchoolScene',signal).then(r=>r.arrayBuffer())
      .then(bytes=>cabinetArt(bytes,view().actor)).then(bank=>{
        if(signal.aborted){bank.dispose();return}
        art=bank
        return bank
      }).catch(e=>{loading=null;throw e})
    return loading
  }
  function enter(name){
    keys.clear();clearGuide()
    mode=name;host.dataset.cabinet=name
    buttons.clear();benchPresses.length=0;last=age=carry=0
    previous=shown=null
  }
  function leave(){
    directions.clear()
    bout?.finish()
    bout=null
    if(mode==='Retro'&&origin)view().actor.play(origin,.14)
    if(mode==='Dance'){
      game?.root.removeFromParent()
      for(const mesh of original)mesh.visible=true
      const {crowd}=view()
      if(crowd)crowd.group.visible=true
    }
    mode=null
    delete host.dataset.cabinet
    screen?.remove()
    screen=null
    sheet.close()
    keys.clear();buttons.clear()
  }
  const directions=new Map()
  window.addEventListener('keyup',event=>directions.delete(event.code),{signal})
  window.addEventListener('blur',()=>directions.clear(),{signal})
  function input(key,event){
    // Preserve the order of fast taps when several land in a single frame.
    if(mode==='Workbench'){
      if(!event?.repeat)benchPresses.push(key)
      return
    }
    if((mode==='Cake'||mode==='Counselor')&&event?.code&&['Left','Right','Up','Down'].includes(key))
      directions.set(event.code,key)
    if(!event?.repeat)buttons.add(key)
  }
  function pad(){
    if(mode==='Cake'||mode==='Counselor')for(const key of directions.values())buttons.add(key)
    const held=[...buttons].join(',')
    buttons.clear()
    return held
  }
  function showScreen(name){
    screen=art.screen()
    screen.className='cabinetSurface'
    screen.dataset.game=name
    panel.append(screen)
  }
  async function launch(){
    if(mode)return
    enter('Loading')
    const pane=sheet.show('cabinetPanel',input)
    pane.textContent=prompt.label
    try{
      await assets()
      if(signal.aborted||!mode)return
      const state=run('Begin')
      if(!state.active){
        leave()
        if(state.notices.length)notify(state.notices.join(' '))
        return
      }
      pane.replaceChildren()
      enter('Dance')
      showScreen('Dance')
      game=art.dance()
      level.add(game.root)
      for(const mesh of original)mesh.visible=false
      const {crowd}=view()
      if(crowd)crowd.group.visible=false
      if(state.active)paintDance(state)
    }catch(e){
      if(!signal.aborted){leave();error(e)}
    }
  }
  function paintDance(state){
    if(!state.active){leave();back(state);return}
    previous=state
    screen.dataset.selected=state.selected
    screen.dataset.phase=state.won?'complete':state.failed?'failed':state.playing?'play':'select'
    game.draw(state,screen)
    renderer.render(level,game.camera)
  }
  function waiting(state){
    const pane=sheet.show('waiting',input,{tags:'Hud,Controls',waiting:true})
    const caption=element(pane,'h2',null,state?.current||'')
    caption.dataset.touchBar=JSON.stringify([['KeyQ','Stop waiting'],['KeyE','Minigame']])
    const controls=element(pane,'div','paperActions')
    action(controls,'E    Play',()=>input('A'))
    action(controls,'Q    Stop',()=>input('B'))
  }
  function wait(done){
    if(mode)return
    enter('Retro')
    finished=done
    origin=canvas.dataset.clip
    waiting()
    assets().catch(e=>{if(!signal.aborted){leave();error(e)}})
  }
  function retro(frames){
    const held=pad()
    const state=age>2.5&&!previous?.show&&!held.includes('A')
      ?call('PassTime',held.includes('B')?'B':'Tick')
      :run('Retro',held,frames)
    if(!state.active||state.ended){
      leave();finished(state);return
    }
    if(!state.show&&previous?.current!==state.current)waiting(state)
    if(state.show&&art){
      if(!screen){
        sheet.show('cabinetPanel',input,{tags:'Hud,Controls'})
        showScreen('Retro')
      }else if(previous?.current!==state.current)
        sheet.show('cabinetPanel',input,{tags:'Hud,Controls'})
      screen.dataset.phase=state.over?'over':'play'
      art.retro(state,screen)
    }
    if(art){
      const {actor,camera}=view()
      if(!shown)actor.extend(art.source,art.motion)
      actor.seek('f02_timeSkip_00',age,true)
      renderer.render(level,camera)
      shown=true
    }
    previous=state
  }
  async function spar(){
    enter('Loading')
    sheet.show('cabinetPanel',input)
    try{
      gym??=await sparringArt(await (await get('arcade/SchoolSparring',signal)).arrayBuffer())
      if(signal.aborted){gym.dispose();return}
      bout=gym.start(level,view())
      sheet.show('cabinetPanel',input,{tags:'Spar',keepEmpty:true})
      screen=element(panel,'div','sparTransition')
      enter('Sparring')
      sparFrame(1)
    }catch(e){if(!signal.aborted){leave();error(e)}}
  }
  function sparFrame(frames){
    const state=call('SchoolSparring',pad(),frames)
    if(!state.active){leave();back(state);return}
    screen.style.opacity=state.fade
    if(state.before)return
    sheet.repaint?.()
    bout.draw(state)
    renderer.render(level,view().camera)
  }
  const pocket=schoolPocket({call,get,signal,error,keys,view,padlock:prompt.padlock,launch(){
    enter('Pocket')
    sheet.show('cabinetPanel',input,{tags:'Pickpocket,Alarm',hideHud:false,keepEmpty:true})
  }})
  const activities=schoolActivities({view,call,keys,signal,error,locations:prompt,get,level,launch(game){
    enter(game.name)
    sheet.show('cabinetPanel',input,{tags:game.tags,hideHud:false,keepEmpty:true})
  }})
  const water=schoolWater({view,call,keys,signal,get,error,level,ids:prompt.buckets})
  const desk=schoolRummage({view,call,keys,spots:prompt.faculty,classic})
  const radio=schoolRadio({view,call,keys,signal,get,error,level,ids:prompt.radio,classic,desk})
  const workbench=schoolWorkbench({view,call,keys,signal,canvas,get,error,level,renderer,groups:prompt.workbench,launch(){
    enter('Workbench')
    sheet.show('cabinetPanel',input,{tags:'Workbench,Controls',keepEmpty:true,adjust(row,value){
      // The result camera renders the same darkening layer below the model.
      for(const widget of value.widgets)if(widget.id===277650)widget.enabled=0
    }})
  }})
  const rival=schoolRival({view,call,keys,spots:prompt.rival,launch(){
    enter('Ventilation')
    sheet.show('cabinetPanel',input,{tags:'Ventilation,Controls',keepEmpty:true})
  }})
  const office=schoolCounselor({view,get,call,canvas,signal,level,renderer,classic,ids:prompt.office})
  async function counselor(done){
    if(mode)return
    enter('Loading')
    try{
      const panel=await office.start(done)
      if(signal.aborted)return
      enter('Counselor')
      sheet.show('cabinetPanel',input,panel)
    }catch(e){if(!signal.aborted){leave();error(e)}}
  }
  function nearby(dt,allowed){
    const busy=activities.inspect(dt,allowed)
    const tuning=radio.inspect(dt,allowed&&!busy)
    const faculty=desk.inspect(dt,allowed&&!busy&&!tuning)
    const making=workbench.inspect(dt,allowed&&!busy&&!tuning&&!faculty)
    const occupied=busy||tuning||faculty||making
    const acting=rival.inspect(dt,allowed&&!occupied)
    if(!water.inspect(dt,allowed&&!occupied&&!acting)&&!occupied&&!acting)pocket.inspect(dt,allowed)
  }
  function pocketFrame(frames){
    const state=(activities.active?activities:pocket).tick(pad(),frames/60)
    if(!state.active){leave();back(state,true);return}
    sheet.repaint?.()
    renderer.render(level,view().camera)
  }
  function draw(time){
    if(!mode)return false
    if(document.hidden||mode==='Loading'){last=time;return true}
    carry+=last?Math.min(6,(time-last)*.06):1
    last=time
    const frames=Math.floor(carry)
    if(frames<=0)return true
    carry-=frames
    age+=frames/60
    if(mode==='Counselor'){
      const state=office.tick(pad(),frames/60)
      if(state.active)sheet.repaint?.()
      else{leave();back(state);office.finish(state)}
    }else if(mode==='Ventilation'){
      const state=rival.tick(pad(),frames/60)
      if(state.active)sheet.repaint?.()
      else{leave();back(state,true)}
    }else if(mode==='Workbench'){
      const state=workbench.tick(benchPresses.shift()??'',frames/60)
      if(state.show)sheet.repaint?.()
      else{leave();back(state,true)}
    }else if(mode==='Pocket'||activities.active)pocketFrame(frames)
    else if(mode==='Sparring')sparFrame(frames)
    else if(mode==='Retro')retro(frames)
    else paintDance(run('Dance',pad(),frames))
    return true
  }
  signal.addEventListener('abort',()=>{if(mode)leave();art?.dispose();gym?.dispose()},{once:true})
  return {
    wait,draw,spar,counselor,holdKey:pocket.canHold,holdAction:()=>activities.canHold()||radio.ready()||desk.ready()||workbench.ready()||rival.ready()||water.ready(),nearby,
    // These can share a location with a switch or another pickup. A
    // running activity or animation stays exclusive.
    reservedKeys(){
      if(radio.ready())return ['KeyE','KeyR']
      return water.reservedKeys()
    },
    gameAction:dt=>desk.gameAction(dt)??workbench.gameAction(dt)??water.gameAction(),
    carryingBundle:workbench.carrying,throwCamera:workbench.throwCamera,bundleButton:workbench.button,
    waterKey:code=>water.key(code)||radio.key(code)||workbench.key(code)||rival.key(code),
    attach(joints){
      pocket.attach(joints)
      water.attach(joints)
      radio.attach(joints)
      workbench.attach(joints)
      office.attach(joints)
      joints.set(prompt.handset,{attach(mesh){mesh.visible=false}})
      if(!classic)joints.set(prompt.original,{attach(mesh){
        original.add(mesh)
        mesh.userData.unregister=()=>original.delete(mesh)
      }})
    },
    nearest(pos){
      if(classic||!prompt.active||mode)return
      const [x,y,z]=prompt.at
      const distance=Math.hypot(pos.x-x,pos.y+1-y,pos.z-z)
      if(distance>prompt.distance)return
      return {label:prompt.label,at:[x,y,z],action:launch}
    }
  }
}
