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

function entry(list,item,waypoint,select,caption=item.name){
  const li=element(list,'li')
  const row=select?element(li,'button'):li
  if(select){
    const pinned=waypoint.place===item
    row.setAttribute('aria-pressed',String(pinned))
    row.title=(pinned?'Clear pin for ':'Pin ')+item.name
    row.onclick=()=>select(pinned?null:item)
  }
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
  element(row,'span',caption)
}

export function installMapKey(toggle,signal,places,canvas,visible,navigation,waypoint){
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
    const pinned=waypoint.place
    const here=showPlan?visible().filter(p=>p!==pinned):[]
    const section=pinned&&[...groups].find(([,items])=>items.includes(pinned))?.[0]
    const nearby=showPlan?'Nearby':'Navigation'
    const choices=[nearby,...groups.keys()]
    const plan=document.createElement('canvas')
    plan.className='keyPreview'
    plan.setAttribute('aria-label','Current minimap')
    plan.width=canvas.width;plan.height=canvas.height
    if(showPlan)plan.getContext('2d').drawImage(canvas,0,0)
    panel=element(dialog,'section')
    function select(place){
      waypoint.select(place)
      dialog.close()
    }
    const head=element(panel,'div')
    head.className='keyHeading'
    element(head,'h2','Map key').id='mapKeyTitle'
    if(waypoint.place){
      const clear=element(head,'button','Clear pin')
      clear.title='Clear pin for '+waypoint.place.name
      clear.onclick=()=>select(null)
      const caption=element(head,'span',waypoint.place.name)
      caption.className='pinCaption'
    }else element(head,'span','Choose a place to pin')
    const tabs=element(panel,'div')
    tabs.setAttribute('role','group')
    tabs.setAttribute('aria-label','Places to show')
    const results=element(panel,'div')
    results.className='keyResults'
    results.setAttribute('aria-live','polite')
    function show(name){
      for(const tab of tabs.children)tab.setAttribute('aria-pressed',String(tab.textContent===name))
      results.replaceChildren()
      const caption=head.querySelector('.pinCaption')
      if(caption)caption.hidden=showPlan&&name===nearby
      if(name===nearby){
        if(showPlan){
          const area=element(results,'div')
          area.className='keyArea'
          area.append(plan)
          if(pinned||here.length){
            const list=element(area,'ul')
            if(pinned)entry(list,pinned,waypoint,select,pinned.name+' ('+section+')')
            for(const place of here)entry(list,place,waypoint,select)
          }else element(area,'span','No rooms or landmarks in view.')
        }
        if(showPlan)element(results,'h3','Navigation')
        const marks=element(results,'ul')
        for(const mark of navigation)entry(marks,mark)
      }else{
        const list=element(results,'ul')
        for(const place of groups.get(name))entry(list,place,waypoint,select)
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
