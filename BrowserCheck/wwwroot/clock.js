import {element,action} from './menus.js'
export function timeDigits(content,description,selected,adjust){
  const digits=element(content,'div','clockEditor')
  const [h,m,ampm]=description.trim().split(/[:\s]+/)
  for(const [i,text] of [h,m[0],m[1]].entries()){
    const cell=element(digits,'div',i+1===selected?'current':'')
    for(const [label,direction] of [['⌃','Up'],[text,null],['⌄','Down']]){
      if(direction)action(cell,label,()=>adjust(i+1,direction)).setAttribute('aria-label',
        (direction==='Up'?'Increase ':'Decrease ')+['hours','tens of minutes','minutes'][i])
      else element(cell,'strong',null,label)
    }
    if(!i)element(digits,'span',null,':')
  }
  element(digits,'span',null,ampm)
}

export function passTime({call,sheet,signal,notify,finished,cabinets}){
  let frame=0,bar,time,origin
  const ticking=key=>{
    const state=call('PassTime',key)
    if(state.blocked){notify('Choose a later time.');return}
    if(!state.active||state.ended){
      cancelAnimationFrame(frame);sheet.close();finished(state);return
    }
    if(key==='A'&&cabinets){cabinets.wait(finished);return}
    if(key==='A'){
      origin=state.minute
      const panel=sheet.show('waiting',k=>{if(k==='B')ticking('B')})
      element(panel,'span','eyebrow','Waiting until '+state.description)
      time=element(panel,'h2')
      bar=element(panel,'progress')
      bar.max=1
      action(element(panel,'div','paperActions'),'Q    Stop waiting',()=>ticking('B'))
    }
    time.textContent=state.current
    bar.value=(state.minute-origin)/(state.target-origin)
    frame=requestAnimationFrame(()=>{if(!signal.aborted)ticking('Tick')})
  }
  function change(k){
    if(k==='A'){ticking('A');return}
    if(['B','KeyT'].includes(k)){sheet.close();return}
    if(!['Open','Up','Down','Left','Right'].includes(k))return
    const s=call('PassTime',k)
    const content=sheet.show('waiting',change)
    element(content,'span','eyebrow',s.current+'   '+s.period)
    element(content,'h2',null,'Pass time')
    timeDigits(content,s.description,s.selected,(digit,dir)=>{
      if(s.selected!==digit)call('PassTime',s.selected%3===digit-1?'Right':'Left')
      change(dir)
    })
    const buttons=element(content,'div','paperActions')
    action(buttons,'Q    Back',sheet.close)
    action(buttons,'E    Wait until '+s.description,()=>change('A'),'ink').disabled=s.target<=s.minute
  }
  change('Open')
}
