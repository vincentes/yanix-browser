import {menuSound} from './sound.js'
// Native HTML controls keep game text searchable, scalable and keyboard accessible.
export function element(parent,tag,cls,text){
  const e=document.createElement(tag)
  if(cls)e.className=cls
  if(text!=null)e.textContent=text
  parent.append(e)
  return e
}
// Control labels separate shortcuts from their descriptions with four spaces.
export function setHint(target,text){
  if(target.dataset.hint===text)return
  target.dataset.hint=text
  target.replaceChildren()
  const parts=text.split(/ {4,}/)
  for(let i=0;i<parts.length;i++){
    const keys=parts[i]
    if(i+1===parts.length||!/^([A-Z0-9]|WASD|Arrows|Arrow keys|Shift|Ctrl|Enter|Space|Esc|2 3|1–4|A D|↑ ↓|← →)$/.test(keys)){
      target.append(keys+" ")
      continue
    }
    const group=element(target,'span','controlHint')
    const list=keys==='WASD'?'W A S D':keys.startsWith('Arrow')?'← ↑ ↓ →':keys
    for(const key of list.split(' '))element(group,'kbd',null,key)
    group.append(' '+parts[++i])
  }
}
export function action(parent,text,run,cls){
  const b=element(parent,'button',cls)
  if(text?.includes('    '))setHint(b,text)
  else if(text!=null)b.textContent=text
  b.type='button'
  b.onclick=e=>{
    if(b.closest('dialog.sheet'))menuSound(text?.startsWith('Q    ')?'B':'A')
    return run(e)
  }
  return b
}
export const commands={
  ArrowUp:'Up',KeyW:'Up',ArrowDown:'Down',KeyS:'Down',
  ArrowLeft:'Left',KeyA:'Left',ArrowRight:'Right',KeyD:'Right',
  KeyE:'A',Enter:'A',KeyF:'X',KeyR:'Y',Escape:'B',KeyQ:'B',ShiftLeft:'LB',ControlLeft:'RB'
}
export function overlay(host,dialog,signal,error){
  const dialogBox=element(host,'dialog','sheet')
  const pane=element(dialogBox,'section','paper')
  let input=null
  function close(){
    input=null
    dialogBox.close()
    pane.replaceChildren()
  }
  function show(type,handler){
    pane.className='paper '+type
    pane.replaceChildren()
    input=handler
    if(!dialogBox.open)dialogBox.showModal()
    dialogBox.scrollTop=0
    dialogBox.focus({preventScroll:true})
    return pane
  }
  dialogBox.addEventListener('cancel',e=>{e.preventDefault();input?.('B')},{signal})
  window.addEventListener('keydown',e=>{
    if(!dialogBox.open||dialog.open||e.metaKey||e.ctrlKey&&e.code!=='ControlLeft'||e.altKey)return
    const isPhone=dialogBox.dataset.panel?.startsWith('Pause,')
    const button=isPhone&&e.code==='Enter'?'B':commands[e.code]??e.code
    if(e.key==='Tab'||(e.code==='Enter'&&e.target.matches('button:focus-visible')))return
    e.preventDefault()
    e.stopImmediatePropagation()
    if(e.repeat&&!['Left','Right','Up','Down'].includes(button))return
    if(commands[e.code])menuSound(button)
    try{input?.(button,e)}catch(ex){close();error(ex)}
  },{signal,capture:true})
  return {show,close,get open(){return dialogBox.open}}
}

export function study({call,sheet,finished,notify,interrupted}){
  function next(key){
    const s=call('ClassChoice',key)
    if(s.interrupted||s.evidence){interrupted(s);return}
    if(s.blocked){notify(s.reason||'You can’t attend class right now.');return}
    if(s.done){sheet.close();finished(s);return}
    const content=sheet.show('study',next,{tags:'Class,Controls',state:s,advance:!!s.rank,choose:(i,key)=>choose(i,key)})
    const top=element(content,'div','paperHead')
    element(top,'span','eyebrow',s.hour<13?'Morning class':'Afternoon class')
    if(s.rank||s.warning){
      element(content,'h2',null,s.warning?'Leave your points unspent?':s.rank[0])
      element(content,'p',null,s.warning?'You haven’t allocated any study points for this class.':s.rank[1])
      const buttons=element(content,'div','paperActions')
      if(s.warning)action(buttons,'Q    Allocate points',()=>next('B'))
      action(buttons,s.warning?'E    Finish class':'E    Continue',()=>next('A'),'ink')
      return
    }
    element(top,'strong','studyPoints',s.points+' study point'+(s.points===1?'':'s')+' left')
    element(content,'h2',null,'Study subjects')
    const split=element(content,'div','studyBody')
    const rows=element(split,'div','subjects')
    const choose=(i,button)=>{
      for(let j=s.selected;j!==i;j+=Math.sign(i-j))call('ClassChoice',i>j?'Down':'Up')
      next(button)
    }
    s.subjects.forEach((name,i)=>{
      const row=element(rows,'div','subject')
      const selected=s.selected===i
      row.setAttribute('aria-current',String(selected))
      const label=action(row,'',()=>choose(i,''),'subjectName')
      element(label,'strong',null,name)
      const value=s.values[i]+s.added[i]
      const meter=element(label,'span','subjectTrack')
      const bar=element(meter,'i')
      bar.style.width=value+'%'
      bar.style.setProperty('--progress',s.values[i]/Math.max(1,value)*100+'%')
      const minus=action(row,'−',()=>choose(i,'Left'),'adjust')
      minus.setAttribute('aria-label','Remove a point from '+name)
      minus.disabled=!s.added[i]
      element(row,'b',s.added[i]?'changed':null,String(value))
      const plus=action(row,'+',()=>choose(i,'Right'),'adjust')
      plus.setAttribute('aria-label','Add a point to '+name)
      plus.disabled=s.points===0||value>=100
    })
    const desc=element(split,'div','lessonText')
    const title=s.subjects[s.selected]
    element(desc,'h3',null,title)
    element(desc,'strong','rankLabel','Rank '+s.ranks[s.selected]+' of 5')
    if(s.details){
      const list=element(desc,'ol')
      s.benefits.filter(Boolean).forEach(b=>element(list,'li',null,b.replace(/^.+? Rank [0-9]+: /,'')))
    }else element(desc,'p',null,s.description)
    if(s.late)element(desc,'small',null,'Late penalty  −'+s.late)
    const actions=element(content,'div','paperActions')
    action(actions,s.details?'F    Description':'F    Rank details',()=>next('X'))
    action(actions,'E    Finish class',()=>next('A'),'ink')
  }
  next('Attend')
}
