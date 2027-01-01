import {action,element} from './menus.js'
import {sprite} from './ngui.js'
import {timeDigits} from './clock.js'

// Keep the active era's artwork, including replacements parented to a
// regular phone icon. Drop-shadows are separate sprites, not extra apps.
export function phoneApps(state,entries){
  if(!state.icons?.length)return
  const apps=[]
  for(const [i,id] of state.icons.entries()){
    const icon=entries.find(e=>e.node.parent?.id===id&&e.node.name.startsWith('Eighties')&&!e.node.name.includes('Shadow'))
      ??entries.find(e=>e.node.id===id)
    if(!icon)return
    const name=state.iconNames?.[i]||icon.node.name.replace(/^Eighties/,'').replace(/Icon$/,'').replace(/([a-z])([A-Z])/g,'$1 $2')
    apps.push({id:i+1,name,icon,supported:state.iconSupport?.[i]!==false})
  }
  return apps
}

// The four collections have different numbers of entries and different
// spacing. Match each image to the caption below it, in its own group,
// rather than guessing the order or reading a second set of counts.
export function phoneCollection(state,entries,bounds){
  const visible=entries.filter(e=>e.node.tag==='Inventory')
  const icons=visible.filter(e=>/^Icon \(\d+\)$/.test(e.node.name))
  if(!icons.length)return
  const group=icons[0].node.parent
  const labels=visible.filter(e=>e.widget.kind==='UILabel'&&e.widget.text?.trim())
    .map(e=>({...bounds(e),name:e.widget.text.trim(),group:e.node.parent}))
  const tabs=labels.filter(e=>e.group!==group).sort((a,b)=>a.x-b.x)
  if(tabs.length!==4)return
  const remaining=labels.filter(e=>e.group===group)
  const items=icons.map(icon=>{
    const {x,y}=bounds(icon)
    const score=e=>e.y<y?Infinity:Math.hypot(e.x-x,e.y-y)
    remaining.sort((a,b)=>score(a)-score(b))
    return {name:remaining.shift()?.name,icon}
  })
  if(items.some(item=>!item.name))return
  // Frameworks prior to the category index still render the highlight.
  const highlight=visible.find(e=>e.node.name==='Highlight')
  const x=highlight?bounds(highlight).x:tabs[0].x
  const closest=tabs.reduce((a,b)=>Math.abs(a.x-x)<=Math.abs(b.x-x)?a:b)
  const index=state.index||1+tabs.indexOf(closest)
  return {items,tabs,index}
}

function picture(parent,{node,widget},art){
  const canvas=element(parent,'canvas')
  canvas.setAttribute('aria-hidden','true')
  canvas.width=canvas.height=128
  const ctx=canvas.getContext('2d')
  const ratio=128/Math.max(widget.w,widget.h)
  ctx.translate((128-widget.w*ratio)/2,(128-widget.h*ratio)/2)
  ctx.scale(ratio,ratio)
  ctx.globalAlpha=Math.max(.42,Math.min(1,node.alpha))
  sprite(ctx,widget,art)
}

export function touchPhone(state,{select,category,back,find,map,chooseSlot,input,adjustTime}){
  if(state.page==='Time'&&state.waitUntil)return timePanel(state,adjustTime,input)
  if(state.page==='SaveLoad'&&state.files)return savePanel(state.files,chooseSlot,input)
  const inventory=state.page==='Inventory'
  return (paper,entries,art,bounds)=>{
    const content=inventory?phoneCollection(state,entries,bounds):phoneApps(state,entries)
    if(!content)return
    let root=paper.querySelector('.phoneTouch')
    if(!root)root=element(paper,'div','phoneTouch')
    const scroll=root.querySelector('.phoneCollection')?.scrollTop??0
    root.replaceChildren()
    root.dataset.page=state.page
    const top=element(root,'div','phoneTop')
    action(top,'Q    '+(state.prompt[1]||'Back'),back,'phoneBack')
    const selected=inventory?null:content[state.selected-1]
    const title=state.description||selected?.name||state.page
    const unavailable=selected&&!selected.supported&&title===selected.name
    const heading=element(top,'h2',null,unavailable?title+' unavailable':title)
    heading.setAttribute('aria-live','polite')
    if(heading.textContent.length>22)heading.className='phoneReason'
    if(inventory&&find)action(top,'Find an item',find,'phoneNext')
    if(!inventory&&map)action(top,'Map',map,'phoneNext')
    if(inventory){
      const {tabs,index,items}=content
      const row=element(root,'div','phoneCategories')
      for(const [i,tab] of tabs.entries()){
        const b=action(row,tab.name,()=>category(index,i+1))
        b.setAttribute('aria-pressed',String(index===i+1))
      }
      const list=element(root,'div','phoneCollection')
      for(const {name,icon} of items){
        const item=element(list,'div','phoneItem')
        picture(item,icon,art)
        element(item,'span',null,name)
      }
      list.scrollTop=scroll
    }else{
      const grid=element(root,'div','phoneApps')
      for(const {id,name,icon,supported} of content){
        const button=action(grid,'',()=>select(id))
        button.setAttribute('aria-current',String(id===state.selected))
        // A blocked app can still have a native explanation on selection.
        // Save and Load already carry the game's own dimming tint.
        if(!supported){
          button.classList.add('locked')
          button.setAttribute('aria-description','Unavailable in this version')
        }
        picture(button,icon,art)
        element(button,'span',null,name)
      }
    }
  }
}

// Moving through a slot grid must never issue an implicit Save, Load or
// Delete. Use the running game's current slot, warning and confirmation.
function savePanel(files,choose,input){
  let deleting=false
  return (paper,entries,art)=>{
    const slots=[]
    const text=name=>entries.find(e=>e.node.name===name&&e.widget.kind==='UILabel')?.widget.text?.trim()
    for(const {node,widget} of entries){
      if(node.name!=='Data'||widget.kind!=='UILabel')continue
      const id=Number(/^SaveSlot \((\d+)\)$/.exec(node.parent?.name)?.[1])
      if(id>=1&&id<=10)slots[id-1]=widget.text?.trim()
    }
    const index=files.slot-1
    const preview=files.label?.trim()
    if(!files.warning&&!files.confirm&&(slots.filter(Boolean).length!==10||!slots[index]))return
    let root=paper.querySelector('.phoneTouch')
    if(!root)root=element(paper,'div','phoneTouch')
    root.dataset.page='SaveLoad'
    const render=()=>{
      const scroll=root.querySelector('.saveGrid')?.scrollTop
      root.replaceChildren()
      const top=element(root,'div','phoneTop')
      const goBack=()=>{if(deleting){deleting=false;render()}else input('B')}
      action(top,'Back',goBack,'phoneBack')
      element(top,'h2',null,files.saving?'Save game':'Load game')
      const title='Slot '+files.slot
      if(files.warning||files.confirm||deleting){
        const panel=element(root,'div','slotConfirm')
        const question=files.warning?text('ExplanationLabel'):
          deleting?'Delete '+title.toLowerCase()+'?':text('AreYouSureLabel')
        element(panel,'h3',null,files.warning?'Before you continue':title)
        if(!files.warning&&preview)element(panel,'span',null,preview)
        element(panel,'p',null,question||'Continue with this slot?')
        const row=element(panel,'div','slotActions')
        action(row,'Cancel',goBack)
        action(row,deleting?'Delete':files.warning?'Continue':'Yes',()=>input(deleting?'X':'A'),'slotPrimary')
        return
      }
      const list=element(root,'div','saveGrid')
      let active
      slots.forEach((label,i)=>{
        const id=i+1
        const b=action(list,'',()=>{if(i!==index)choose(id)})
        b.setAttribute('aria-pressed',String(i===index))
        b.dataset.slot=id
        element(b,'strong',null,'Slot '+id)
        const bitmap=art.images.get('school-thumb/'+id)
        if(bitmap?.width&&bitmap.height){
          const canvas=element(b,'canvas')
          canvas.width=240;canvas.height=135
          canvas.setAttribute('aria-hidden','true')
          canvas.getContext('2d').drawImage(bitmap,0,0,240,135)
        }
        element(b,'span',null,label)
        if(i===index)active=b
      })
      const row=element(root,'div','slotActions')
      if(preview)action(row,'Delete',()=>{deleting=true;render()})
      action(row,(files.saving?'Save to slot ':'Load slot ')+files.slot,()=>input('A'),'slotPrimary').disabled=!files.saving&&!preview
      if(scroll)list.scrollTop=scroll
      active?.scrollIntoView({block:'nearest',inline:'nearest'})
    }
    render()
  }
}

// Keep the original clock's limits, digit wrapping and time-skip checks.
function timePanel({waitUntil,index},adjust,input){
  return paper=>{
    const {description,current,available}=waitUntil
    if(!/^\s*\d{1,2}:\d{2}\s+[AP]M\s*$/i.test(description))return
    const root=paper.querySelector('.phoneTouch')??element(paper,'div','phoneTouch')
    root.dataset.page='Time'
    root.replaceChildren()
    const top=element(root,'div','phoneTop')
    action(top,'Back',()=>input('B'),'phoneBack')
    element(top,'h2',null,'Pass time')
    const body=element(root,'div','timeBody')
    if(current)element(body,'span',null,'Now '+current)
    timeDigits(body,description,index,adjust)
    const row=element(body,'div','slotActions')
    action(row,available?'Wait until '+description:'Choose a later time',()=>input('A'),'slotPrimary').disabled=!available
  }
}
