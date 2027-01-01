import {promptCode} from './school-input.js'

// Each world owns its prompts. They disappear with the world, even during a
// loading screen or a retry. Never retain an action callback in a held button.
const targets=new WeakMap()
export function bindTouchActions(view,read,invoke,signal){
  const target={read,invoke}
  targets.set(view,target)
  signal.addEventListener('abort',()=>{if(targets.get(view)===target)targets.delete(view)},{once:true})
}

export function samePrompt(a,b){
  if(!a||!b||a.locked||b.locked||a.label!==b.label||a.caption!==b.caption||
     a.id!==b.id||a.target!==b.target||a.social!==b.social||a.hold!==b.hold||promptCode(a)!==promptCode(b))return false
  if(a.social||!a.at&&!b.at)return true
  if(!a.at||!b.at)return false
  // Identical doors or pickups can share a label and a keyboard shortcut.
  return Math.hypot(...a.at.map((v,i)=>v-b.at[i]))<=.7
}

export function touchVerb(choice){
  const text=(choice.caption||choice.label||'').trim().replace(/\s+/g,' ')
  if(/^(?:pick ?up|take\b)/i.test(text))return 'Pick up'
  if(/^go to class|^attend class/i.test(text))return 'Class'
  if(/^corkboard\b/i.test(text))return 'View'
  if(/^computer\b/i.test(text))return 'Use'
  if(/^give snack/i.test(text))return 'Give'
  if(/^put away/i.test(text))return 'Put away'
  if(/^go home/i.test(text))return 'Go home'
  if(/^(open|close|talk|read|use|enter|exit|report|drop|hide|play|search|load|buy|sit|sleep|save|stop)\b/i.test(text))return text.split(' ')[0]
  if(text&&text.length<=10)return text
  const first=text.split(' ')[0]
  return first.length<=8?first:'Use'
}

export function requiresHold(choice){
  return /^(attack|confront|kill|poison|push|drown|burn|dispose|destroy|delete|incinerate|electrocute|strangle|stab|kidnap|eliminate|frame|expel|throw|set fire|dismember)\b/i.test(choice.caption||choice.label)
    ||(choice.hold??0)>.5
}

const gestures=[['KeyH','Greet'],['KeyU','Wave'],['KeyK','Compliment'],['KeyJ','Tease']]
const rows=choice=>[choice,...choice.alternates??[]].filter(c=>!c.locked)
export function touchActions({view,surface,main,list,button}){
  let press,panel,shown,source,displayed
  function read(){
    const owner=targets.get(view)
    const prompt=owner?.read()
    if(!prompt)return
    const first=prompt.locked?prompt.alternates?.find(row=>!row.locked):prompt
    if(!first)return
    return {owner,prompt,first}
  }
  function reset(){
    if(press){
      clearTimeout(press.timer)
      press.b.classList.remove('isDown','counting')
      press=null
    }
  }
  function close(){
    reset()
    panel=null
    list.hidden=true
    main.setAttribute('aria-expanded','false')
  }
  function matches(state,choice){
    return state?.owner===source&&!!state&&rows(state.prompt).some(c=>samePrompt(c,choice))
  }
  function fire(choice,key){
    const state=read()
    close()
    if(matches(state,choice))state.owner.invoke(choice,key)
  }
  function entries({prompt,first}){
    const options=rows(prompt).filter(row=>row!==first||requiresHold(first)).map(row=>({choice:row,label:row.caption||row.label}))
    if(first.social)for(const [key,label] of gestures)options.push({key,choice:first,label})
    if(first.street)options.push({key:'KeyF',choice:first,label:'Shopping street'})
    return options
  }
  function open(state){
    reset()
    if(!matches(read(),state.first))return
    panel=state.first
    list.replaceChildren()
    for(const item of entries(state)){
      const hold=requiresHold(item.choice)
      const el=button(list,item.key||promptCode(item.choice),item.label)
      el.action=item
      if(hold)el.classList.add('hold')
    }
    main.setAttribute('aria-expanded','true')
    list.hidden=false
    // Open toward the centre when the player moves the control to either edge.
    const {left,width,top,bottom}=main.getBoundingClientRect()
    list.style.left=Math.max(8,Math.min(innerWidth-list.offsetWidth-8,left+width/2-list.offsetWidth/2))+'px'
    list.style.top=(top>list.offsetHeight+10?top-list.offsetHeight-8:Math.min(innerHeight-list.offsetHeight-8,bottom+8))+'px'
  }
  function sync(hidden){
    const state=hidden?null:read()
    if(press&&!matches(state,press.choice)||panel&&!matches(state,panel))close()
    if(!state){
      if(!main.hidden)main.hidden=true
      displayed=shown=null
      return
    }
    const {first,prompt,owner}=state
    source=owner
    displayed=first
    const more=!!(first.social||first.street||prompt.alternates?.some(c=>!c.locked&&c!==first))
    const key=promptCode(first)
    const hold=requiresHold(first)
    const label=(first.caption||first.label)+'/'+first.label+'/'+key+'/'+more+'/'+hold
    if(shown===label)return
    shown=label
    main.hidden=false
    main.dataset.code=key
    main.classList.toggle('hold',hold)
    main.classList.toggle('hasMore',more)
    main.setAttribute('aria-label',(hold?'Hold to ':'')+first.label+(more?', hold for more actions':''))
    main.textContent=touchVerb(first)
  }
  function start(e,b){
    if(press)return
    if(panel&&b===main)close()
    const state=read()
    if(!state||source!==state.owner)return
    // A moving target can change after paint but before touch-down.
    if(b===main&&!samePrompt(displayed,state.first))return close()
    const {choice=state.first,key}=b.action??{}
    if(!matches(state,choice))return close()
    const menu=b===main&&main.classList.contains('hasMore')
    const hold=requiresHold(choice)
    const record=press={b,choice,key,pointer:e.pointerId,hold}
    b.classList.add('isDown')
    surface.setPointerCapture(e.pointerId)
    if(menu||hold){
      const ms=menu?370:Math.max(520,(choice.hold||0)*1000)
      b.style.setProperty('--duration',ms+'ms')
      b.classList.add('counting')
      record.timer=setTimeout(()=>{
        if(press!==record||document.hidden)return
        if(menu)open(state)
        else fire(choice,key)
      },ms)
    }
  }
  function inside(e,b){
    const r=b.getBoundingClientRect()
    return e.clientX>=r.left-8&&e.clientX<=r.right+8&&e.clientY>=r.top-8&&e.clientY<=r.bottom+8
  }
  function move(e){
    if(press?.pointer===e.pointerId&&!inside(e,press.b))reset()
  }
  function release(e){
    if(press?.pointer!==e.pointerId)return
    const {b,choice,key,hold}=press
    reset()
    if(e.type==='pointerup'&&!hold&&inside(e,b))fire(choice,key)
  }
  function outside(target){
    if(panel&&main!==target&&!list.contains(target))close()
  }
  close()
  return {sync,start,move,release,close,outside}
}
