import {holdStorySpeech,waitingForStorySpeech} from './dialogue.js'
import {awaitingStage,updateStage} from './stages.js'

// The mission controller plays a farewell during its original camera fade.
// Run that fade at display speed, including the frame that loads the school.
export function missions(options){
  presentMission(options)
  const {s,call,get,showOriginal,guard,dialog,advance}=options
  if(!s.voiced&&!awaitingStage())return
  let task=0,last=performance.now(),carry=0,held=false
  function hold(on){
    if(held!==on)holdStorySpeech(held=on)
  }
  function blocked(){
    const waiting=document.hidden||dialog.open||awaitingStage()||!!document.querySelector('#player.guiLoading')
    hold(waiting)
    return waiting||waitingForStorySpeech()
  }
  function run(now){
    const elapsed=Math.min(.2,(now-last)/1000)
    last=now
    if(!blocked()){
      if(!s.voiced)return
      carry+=elapsed
      const frames=Math.floor(carry*30)
      if(frames){
        carry-=frames/30
        const state=call('Tick','',frames,1/30)
        if(state.scene!==s.scene||state.next||!state.voiced){advance(state);return}
        updateStage(state,get)
        showOriginal(state)
      }
    }
    task=requestAnimationFrame(step)
  }
  const step=t=>guard(()=>run(t))
  blocked()
  task=requestAnimationFrame(step)
  return ()=>{cancelAnimationFrame(task);hold(false)}
}

// All selections, validation, generated IDs and restrictions come from
// MissionModeMenuScript and NewMissionWindowScript, not a second generator.
function presentMission({s,view,heading,stack,move,send,arrows,hint,button,node,call}){
  const opponent=s.era?'Yakuza':'Nemesis'
  const actions=()=>{
    for(const [i,key] of ['A','B','X','Y'].entries()){
      if(s.prompts[i])hint(key,s.prompts[i])
    }
  }
  if(s.phase<2){
    heading('Mission Mode',s.era?'1989':'2026')
    button(view,'Continue',()=>send('A'),true,'primary')
    hint('A','Continue')
    return
  }
  if(s.phase===2){
    heading('Mission Mode',s.era?'1989':'2026')
    stack(['Generate a mission','Create a mission','Multi mission','Load a mission','Back'],s.selected-1,i=>send(...move(i+1-s.selected),'A'))
    hint('A','Choose')
    hint('B','Back',()=>send(...move(5-s.selected),'A'))
    arrows('Up Down')
    return
  }
  if(s.phase===3){
    heading(s.targetName,'Difficulty '+s.difficulty)
    const list=node('div',view,null,'objectives')
    s.conditions.slice(0,s.difficulty).forEach(line=>{if(line)node('div',list,line)})
    node('p',view,opponent+' '+(s.opponent||'off')+(s.aggressive?' (aggressive)':''))
    actions()
    hint('Left','Easier')
    hint('Right','Harder')
    hint('Up',opponent)
    hint('Down',opponent)
    return
  }
  if(s.phase===5){
    heading('Create a mission','Difficulty '+s.difficulty)
    const list=node('div',view,null,'missionOptions')
    const row=i=>(i-1)%6,col=i=>Math.floor((i-1)/6)
    for(let i=1;i<=17;i++){
      const name=i===6?'Start mission':i===12?opponent+' '+(s.opponent||'off')+(s.aggressive?' (aggressive)':''):s.goalLabels[i]
      const command=()=>send(...move(-row(s.customChoice)),...move(col(i)-col(s.customChoice),'Right','Left'),...move(row(i)),'A')
      const b=button(list,null,command,s.customChoice===i)
      if(i!==1&&i!==6&&i!==12){
        node('span',b,s.options[i]===1?'✓':'□','tick')
        if(s.options[i]===0)b.disabled=true
      }
      node('span',b,name)
    }
    list.querySelector('[aria-pressed=true]')?.scrollIntoView({block:'nearest'})
    const info=node('div',view,null,'missionCode')
    node('span',info,'Mission ID')
    node('code',info,s.missionID)
    arrows('Up Down Left Right')
    actions()
    return
  }
  if(s.phase===6){
    heading('Multi mission',opponent+' '+(s.opponent||'off'))
    const list=node('div',view,null,'multipleMissions')
    for(let i=0;i<20;i++){
      const row=Math.floor(i/5)+1,column=i%5+1,slot=column-1+(row>2?5:0)
      const label=(row%2?s.names:s.methods)[slot]
      const b=button(list,label,()=>send(...move(row-s.row),...move(column-s.column,'Right','Left'),'X'),row===s.row&&column===s.column)
      b.disabled=s.editing
      if(row%2)b.className='person'
    }
    const controls=node('div',view,null,'multiButtons')
    for(const [i,label] of ['Start mission','Randomize',opponent].entries())button(controls,label,()=>send(...move(5-s.row),...move(i+1-Math.min(s.column,3),'Right','Left'),'A'),s.row===5&&s.column===i+1)
    arrows('Up Down Left Right')
    actions()
    return
  }
  if(s.phase===7){
    heading('Load a mission','Mission Mode')
    const input=node('input',view,null,'missionInput')
    input.inputMode='numeric'
    input.autocomplete='off'
    input.maxLength=19
    input.placeholder='19-digit mission ID'
    input.setAttribute('aria-label','Mission ID')
    input.value=s.code||''
    const status=node('p',view,s.error)
    const confirm=()=>{if(!submit.disabled)send('A')}
    const submit=button(view,'Load mission',confirm,true,'primary')
    submit.disabled=!s.valid
    input.oninput=()=>{
      const clean=input.value.replace(/[^0-9]/g,'').slice(0,19)
      input.value=clean
      const state=call('Tick','ID:'+clean,2,1/30)
      status.textContent=state.error||''
      submit.disabled=!state.valid
    }
    input.focus()
    hint('A','Load mission',confirm)
    hint('B','Back')
    return
  }
  heading('Preparing mission','Mission Mode')
}
