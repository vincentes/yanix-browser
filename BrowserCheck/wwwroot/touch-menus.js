// The touch bar uses the same actions as keyboard/controller hints for the
// current page. Never infer a menu action from a key on the previous page.
const codes={A:'KeyE',B:'KeyQ',X:'KeyF',Y:'KeyR',LB:'ShiftLeft',Start:'Enter',
  Up:'ArrowUp',Down:'ArrowDown',Left:'ArrowLeft',Right:'ArrowRight'}

export function titleActions(state,bar){
  const title=state.scene==='NewTitleScene',calendar=state.scene==='CalendarScene'
  const setup=state.scene==='SenpaiScene'&&(state.phase===1||state.confirm)
  const mainTitle=title&&(state.phase===1||state.phase===2||
    state.phase===3&&!state.difficulty&&!state.challenge)
  const cutscene=['NewIntroScene','KokonaTutorialScene','EightiesCutsceneScene','WalkToSchoolScene','VisualNovelScene','PhoneScene'].includes(state.scene)
  if(state.next||!(mainTitle||calendar||setup||cutscene))return ''
  // Mode cards and main menu entries accept a direct tap, including Back.
  if(title&&state.phase<=2)return '[]'
  // The 1989 intro exposes its prompts during the fade, before it reads Y.
  if(state.scene==='EightiesCutsceneScene'&&!state.confirmSkip&&state.ready===false)return '[]'
  if(state.scene==='PhoneScene'&&!state.ready)return '[]'
  // The tutorial window already has two touch targets on its canvas.
  if(state.scene==='KokonaTutorialScene'&&state.phase===5)return '[]'
  const buttons=[]
  for(const hint of bar.querySelectorAll('button[data-action]')){
    const key=hint.dataset.action,code=codes[key]
    if(!code)continue
    let label=hint.querySelector('span')?.textContent
    if(!label){
      if(!title||state.phase===1||!['Up','Down'].includes(key))continue
      label=key
    }
    if(state.newGame&&key==='B')label='Difficulty'
    if(cutscene&&state.confirmSkip)label=key==='A'?'Skip tutorial':'Keep playing'
    buttons.push([code,label])
  }
  if(!buttons.length)return ''
  buttons.sort(([a],[b])=>Number(a==='KeyE')-Number(b==='KeyE'))
  return JSON.stringify(buttons)
}

export function showTouchBar(view,state,bar){
  const actions=titleActions(state,bar)
  if(actions){
    if(view.dataset.touchBar!==actions)view.dataset.touchBar=actions
  }else delete view.dataset.touchBar
}

// These native prompts are part of the same canvas as the scene artwork.
// Skip their entire subtree, including pointer hit areas, when the touch bar
// provides the corresponding actions. Leave confirmation windows intact.
const footerGroups={
  NewIntroScene:new Set(['SkipPanel']),
  PhoneScene:new Set(['Buttons','Skip (In Top Right)']),
  HomeScene:new Set(['PromptBar','SkipPanel']),
  KokonaTutorialScene:new Set(['SkipPanel','A_Button','B_Button']),
  SenpaiScene:new Set(['Skip','Quick Start']),
  CalendarScene:new Set(['Reset Week','Stats','Skip','Continue','BackButton','BackLabel']),
  EightiesCutsceneScene:new Set(['NextLabel','NextButton','SkipButton','SkipLabel','SkipTutorialButton']),
  VisualNovelScene:new Set(['Next Label','Skip Label','A_Button','X_Button']),
  WalkToSchoolScene:new Set(['PromptBar']),
}
export function touchReplacesFooter(scene,node){
  const groups=footerGroups[scene]
  if(!groups)return false
  for(let part=node;part;part=part.parent){
    if(groups.has(part.name)){
      if(scene==='HomeScene'&&part.tag!=='Scheme')continue
      if(scene==='SenpaiScene'&&part.tag!=='Gender')continue
      if(scene==='CalendarScene'&&part.tag!=='Calendar'&&part.tag!=='Stats')continue
      return true
    }
  }
  return false
}

export function schemeActions(phase){
  if(phase<3)return [['KeyF','Skip'],['KeyE','Next']]
  if(phase===5)return [['KeyE','Okay']]
  if(phase===7)return [['ArrowLeft','Left'],['ArrowUp','Up'],['ArrowDown','Down'],['ArrowRight','Right'],['KeyE','Choose']]
  return [['KeyE','Next']]
}
export function homeChoiceActions({tag,confirming,prompts}){
  const out=[['KeyQ','Back']]
  if(!confirming)out.push(['ArrowUp','Up'],['ArrowDown','Down'])
  if(tag==='Prisoner'&&!confirming){
    if(prompts?.[2])out.push(['KeyF',prompts[2]])
    if(prompts?.[3])out.push(['KeyR',prompts[3]])
  }
  if(tag==='Hardware'||confirming||prompts?.[0])out.push(['KeyE',confirming?'Confirm':tag==='Hardware'?'Choose':prompts[0]])
  return out
}
const rails={
  Exit:[['KeyQ','Back'],['KeyE','Go']],
  BringItem:[['KeyQ','Back'],['KeyR','Hardware'],['KeyE','Toggle'],['KeyF','Go to school']],
}
const tidy=text=>String(text||'').trim().replace(/\s+/g,' ')

// Read the current labels and availability from the same UI snapshot that
// the native canvas paints. Locked options and the packed item change by day.
export function departureOptions(nodes,rows){
  const options=[]
  let checked,description=''
  for(let i=0;i<nodes.length;i++){
    const {name,widgets}=nodes[i],node=rows[i]
    if(!node?.active)continue
    const w=node.widgets[0]
    const item=/^Option(\d+)$/.exec(name)
    if(item&&w){
      const label=tidy(w.text??widgets[0].text)
      if(label)options.push({id:Number(item[1]),label,y:node.p[1],locked:(w.c?.[3]??1)<.7})
    }else if(name==='Checkmark'&&w?.enabled)checked=node.p[1]
    else if(name==='DescLabel'&&w)description=tidy(w.text??widgets[0].text)
  }
  return {options,description,packed:options.find(o=>Math.abs(o.y-checked)<.5)}
}

function child(parent,tag,cls,label){
  const element=document.createElement(tag)
  element.className=cls
  if(label)element.textContent=label
  parent.append(element)
  return element
}

export function departureMenu({host,canvas,send,signal}){
  let root,current,remember,scheme
  function clear(){
    if(scheme&&host.dataset.touchBar===scheme)delete host.dataset.touchBar
    scheme=null
    if(!root)return
    root.remove()
    root=null
    delete host.dataset.touchBar
    canvas.classList.remove('hasDeparture')
    remember=null
  }
  function paint(state,nodes,rows){
    current=state
    if(state.tag==='Scheme'||state.tag==='Hardware'||state.tag==='Prisoner'){
      if(root)clear()
      scheme=JSON.stringify(state.tag==='Scheme'?schemeActions(state.phase):homeChoiceActions(state))
      if(host.dataset.touchBar!==scheme)host.dataset.touchBar=scheme
      return
    }
    const rail=rails[state.tag]
    if(!rail)return clear()
    const {options,description,packed}=departureOptions(nodes,rows)
    const index=state.selected
    if(!options.some(o=>o.id===index))return clear()
    const exit=state.tag==='Exit'
    if(!root||root.dataset.tag!==state.tag){
      clear()
      root=child(host,'section','touchDeparture')
      root.dataset.tag=state.tag
      root.setAttribute('aria-label',exit?'Destinations':'School bag')
      child(root,'h2','',exit?'Where would you like to go?':'Bring an item to school')
      child(root,'div','departureChoices')
      if(!exit)child(root,'aside','departureNote')
      canvas.classList.add('hasDeparture')
    }
    const list=root.querySelector('.departureChoices')
    const currentOption=options.find(o=>o.id===index)
    const signature=JSON.stringify(options)
    if(remember!==signature){
      remember=signature
      list.replaceChildren()
      for(const item of options){
        const row=child(list,'button','',item.label)
        row.type='button'
        row.dataset.item=item.id
        row.disabled=item.locked
        row.onclick=()=>{
          if(current?.tag!==state.tag||signal.aborted||row.disabled)return
          const d=item.id-current.selected
          // Destinations open directly. Choosing an item first previews it.
          const input=Array(Math.abs(d)).fill(d>0?'Down':'Up')
          if(exit||!d)input.push('A')
          send(...input)
        }
      }
    }
    for(const button of list.children){
      const id=Number(button.dataset.item)
      button.setAttribute('aria-current',String(id===index))
      if(!exit)button.setAttribute('aria-pressed',String(id===packed?.id))
    }
    const active=list.querySelector('[aria-current=true]')
    if(active.offsetTop<list.scrollTop||active.offsetTop+active.offsetHeight>list.scrollTop+list.clientHeight)
      list.scrollTop=active.offsetTop-(list.clientHeight-active.offsetHeight)/2
    if(!exit){
      const note=root.querySelector('.departureNote')
      note.replaceChildren()
      child(note,'strong','',currentOption.label)
      child(note,'p','',description)
      child(note,'span','',packed?'Packed  '+packed.label:'Nothing packed')
    }
    const controls=rail.map(([code,label])=>code!=='KeyE'?[code,label]:
      [code,exit?'Go':packed?.id===index?'Remove':'Pack'])
    host.dataset.touchBar=JSON.stringify(controls)
  }
  signal.addEventListener('abort',clear,{once:true})
  return {paint,clear}
}
