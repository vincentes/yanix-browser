import {drawPlace} from './school-places.js'

// Keep the key tied to the live map. Only an open key creates canvases,
// and the active era decides which clubs and room names are available.
export function placeIndex(floors){
  const groups=new Map()
  const grounds=[]
  floors.forEach((places,i)=>{
    const rooms=[]
    for(const p of places){
      if(i===0&&(p.grounds||Math.abs(p.x)>31||Math.abs(p.z)>37))grounds.push(p)
      else rooms.push(p)
    }
    if(rooms.length)groups.set(i===floors.length-1?'RF':(i+1)+'F',rooms)
  })
  if(grounds.length)groups.set('Grounds',grounds)
  for(const list of groups.values())list.sort((a,b)=>a.name.localeCompare(b.name))
  return groups
}

function element(parent,tag,text){
  const el=document.createElement(tag)
  if(text)el.textContent=text
  parent.append(el)
  return el
}

function entry(list,item){
  const row=element(list,'li')
  const icon=element(row,'canvas')
  icon.setAttribute('aria-hidden','true')
  icon.width=icon.height=96
  const ctx=icon.getContext('2d')
  ctx.lineJoin=ctx.lineCap='round'
  ctx.translate(48,48)
  if(item.paint){
    ctx.scale(3.2,3.2)
    item.paint(ctx)
  }else drawPlace(ctx,item,0,0,3.6)
  element(row,'span',item.name)
}

export function installMapKey(toggle,signal,places,canvas,visible,navigation){
  const dialog=document.querySelector('#player > dialog')
  if(!dialog||!toggle)return
  const button=document.createElement('button')
  button.textContent='Map key'
  button.id='mapKey'
  button.setAttribute('aria-haspopup','dialog')
  toggle.after(button)
  let panel
  function clear(){
    panel?.remove()
    panel=null
    dialog.classList.remove('keyOpen')
    dialog.removeAttribute('aria-labelledby')
  }
  function open(){
    if(dialog.open)return
    const groups=placeIndex(places)
    const showPlan=!canvas.hidden
    const here=showPlan?visible():[]
    const nearby=showPlan?'Nearby':'Navigation'
    const choices=[nearby,...groups.keys()]
    const plan=document.createElement('canvas')
    plan.className='keyPreview'
    plan.setAttribute('aria-label','Current minimap')
    plan.width=canvas.width;plan.height=canvas.height
    if(showPlan)plan.getContext('2d').drawImage(canvas,0,0)
    panel=element(dialog,'section')
    element(panel,'h2','Map key').id='mapKeyTitle'
    const tabs=element(panel,'div')
    tabs.setAttribute('role','group')
    tabs.setAttribute('aria-label','Places to show')
    const results=element(panel,'div')
    results.className='keyResults'
    results.setAttribute('aria-live','polite')
    function show(name){
      for(const tab of tabs.children)tab.setAttribute('aria-pressed',String(tab.textContent===name))
      results.replaceChildren()
      if(name===nearby){
        if(showPlan){
          const area=element(results,'div')
          area.className='keyArea'
          area.append(plan)
          if(here.length){
            const list=element(area,'ul')
            for(const place of here)entry(list,place)
          }else element(area,'span','No rooms or landmarks in view.')
        }
        if(showPlan)element(results,'h3','Navigation')
        const marks=element(results,'ul')
        for(const mark of navigation)entry(marks,mark)
      }else{
        const list=element(results,'ul')
        for(const place of groups.get(name))entry(list,place)
      }
      results.scrollTop=0
    }
    for(const name of choices)element(tabs,'button',name).onclick=()=>show(name)
    show(choices[0])
    // Share the existing modal, which suspends movement and the school clock.
    dialog.classList.add('keyOpen')
    dialog.setAttribute('aria-labelledby','mapKeyTitle')
    dialog.addEventListener('close',clear,{once:true,signal})
    dialog.showModal()
  }
  button.addEventListener('click',open,{signal})
  signal.addEventListener('abort',()=>{
    button.remove()
    if(panel){
      if(dialog.open)dialog.close()
      clear()
    }
  },{once:true})
}
