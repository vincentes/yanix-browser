import * as T from './vendor/three.module.min.js'
import {action,element} from './menus.js'

export function objectives({host,bar,canvas,sheet,keys,call,transition,clearGuide,goTo,mission,notify}){
  let status=mission,resultVoice=0
  const tracker=action(host,'',show,'objectiveTracker')
  tracker.hidden=true
  function update(s){
    if(!s)return
    const opened=!status.exit&&s.exit
    const end=status.phase!==4&&s.phase===4
    status=s
    canvas.dataset.mission=s.phase
    canvas.dataset.exfiltrate=s.exit
    const line=s.exit?'Return to the gate':s.multi?s.checking.filter(Boolean).length+' targets left':s.done?'Complete remaining objectives':s.lines[0]
    const title='M    '+line+(s.remaining?'     '+s.remaining:'')
    if(title!==tracker.textContent)tracker.textContent=title
    tracker.hidden=s.phase===4
    if(opened){clearGuide();notify('Mission objectives complete. Return to the gate.')}
    if(end)result()
  }
  function choose(k){
    clearTimeout(resultVoice)
    const state=call('MissionChoice',k)
    if(state.scene){
      sheet.close()
      transition(state)
    }else update(state)
  }
  function result(){
    clearGuide();keys.clear()
    const content=sheet.show('results',k=>{if(['A','B','X'].includes(k))choose(k)})
    if(status.voiceDelay>=0)resultVoice=setTimeout(()=>{
      if(content.isConnected)call('MissionChoice','ResultVoice')
    },status.voiceDelay*1000)
    element(content,'span','eyebrow','Mission mode')
    element(content,'h2',null,status.failed?'Mission failed':'Mission accomplished')
    if(status.reason)element(content,'p',null,status.reason)
    const controls=element(content,'div','paperActions')
    action(controls,'F    Title',()=>choose('X'))
    action(controls,'Q    Missions',()=>choose('B'))
    action(controls,'E    Retry',()=>choose('A'),'ink')
  }
  function show(){
    if(tracker.hidden)return
    keys.clear()
    const panel=sheet.show('objectivesPanel',k=>{
      if(['B','KeyM'].includes(k))sheet.close()
      else if(k==='A'){sheet.close();goTo()}
    })
    const top=element(panel,'div','paperHead')
    element(top,'span','eyebrow','Mission mode')
    if(status.remaining)element(top,'strong',null,status.remaining)
    element(panel,'h2',null,status.exit?'Return to the gate':'Objectives')
    const list=element(panel,'div','goalList')
    for(const [i,text] of status.lines.entries()){
      if(!text||(status.multi&&!status.goals[i]))continue
      const id=status.goals[i]
      const done=status.exit||status.checking[i]===false
      const row=action(list,'',()=>{sheet.close();goTo(id)})
      row.disabled=done||!id
      element(row,'strong',null,text)
      if(status.methods?.[i])element(row,'span',null,status.methods[i])
      element(row,'small',null,done?'Complete':id?'Locate':'')
    }
    const controls=element(panel,'div','paperActions')
    action(controls,'Q    Back',sheet.close)
    if(!status.done||status.exit)action(controls,status.exit?'E    Walk to gate':'E    Locate target',()=>{sheet.close();goTo()},'ink')
  }
  return {update,show,exit:()=>choose('Exit'),get atGate(){return status.exit},
    get target(){return status.exit?0:status.goals.find((id,i)=>id&&status.checking[i])},
    dispose(){clearTimeout(resultVoice);tracker.remove()}}
}
