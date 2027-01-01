const storage='yanix.touch.layout.1'
const movable=['Stick','Run','Main','Face','Crouch','Vision','Aim','Shoot']
const orientation=()=>innerWidth>innerHeight?'landscape':'portrait'
const clamp=(v,a,b)=>Math.max(a,Math.min(b,v))
const defaults=()=>({simple:true,left:false,landscape:{},portrait:{}})

export function decodeLayout(value){
  const prefs=defaults()
  try{
    const saved=JSON.parse(value)
    prefs.simple=saved.simple!==false
    prefs.left=saved.left===true
    for(const direction of ['landscape','portrait']){
      for(const name of movable){
        const point=saved[direction]?.[name]
        if(Array.isArray(point)&&point.length===2&&point.every(v=>Number.isFinite(v)&&v>=0&&v<=1))
          prefs[direction][name]=point
      }
    }
  }catch{}
  return prefs
}

const overlaps=(a,b)=>a.x<b.x+b.w+2&&a.x+a.w+2>b.x&&a.y<b.y+b.h+2&&a.y+a.h+2>b.y
function translate(item,pos){
  item.el.style.translate=(pos.x-item.base.x)+'px '+(pos.y-item.base.y)+'px'
  item.position=pos
}
function position(item,point){
  const {w,h}=item.base
  return {x:clamp(point[0]*innerWidth-w/2,item.pad,innerWidth-w-item.pad),
    y:clamp(point[1]*innerHeight-h/2,Math.max(66,innerHeight*.16),innerHeight-h-item.foot),w,h}
}

// Re-evaluate saved thumb positions on rotation, split view and browser chrome
// changes. A control that would cover another one keeps its default position.
export function touchLayout({surface,dialog,edit,preview,finish}){
  let saved=defaults(),draft,drag,items=[],guard=[],toolbar
  try{saved=decodeLayout(localStorage.getItem(storage))}catch{}
  const prefs=()=>draft??saved
  function arrange(){
    if(surface.hidden||surface.dataset.mode!=='game')return
    drag=null
    const state=prefs(),points=state[orientation()]
    const aiming=surface.classList.contains('aiming')
    const main=surface.querySelector('.touchMain')
    const restore=main?.hidden
    if(restore)main.hidden=false
    const found=movable.map(name=>({name,el:surface.querySelector('.touch'+name)})).filter(i=>i.el)
    for(const {el} of found)el.style.removeProperty('translate')
    items=[]
    guard=[]
    const school=surface.dataset.scene==='SchoolScene'
    const map=document.querySelector('#view canvas.schoolMinimap')?.getBoundingClientRect()
    if(school){
      const unit=surface.querySelector('.touchStick').offsetWidth/2.55
      const portrait=orientation()==='portrait'
      const w=clamp(portrait?innerWidth*.32:innerHeight*.315,98,166)
      const pad=Math.max(12,Math.min(innerWidth,innerHeight)*.027)
      const bottom=innerHeight*.146+unit*2.55+(portrait?74:12)
      guard.push(map?.width?{x:map.left,y:map.top,w:map.width,h:map.height}:
        {x:pad,y:innerHeight-bottom-w,w,h:w})
    }
    for(const {name,el} of found){
      const {x,y,width:w,height:h}=el.getBoundingClientRect()
      if(!w||!h)continue
      const base={x,y,w,h}
      const item={name,el,base,position:base,pad:8,foot:Math.min(42,Math.max(12,innerHeight*.04))}
      if(state.left){
        const mirrored={...base,x:innerWidth-x-w}
        // The minimap stays anchored on the left in both layouts.
        if(['Aim','Shoot'].includes(name)&&guard.some(r=>overlaps(r,mirrored))){
          mirrored.x=guard[0].x+guard[0].w+8+(name==='Shoot'?w+5:0)
        }
        translate(item,mirrored)
      }
      items.push(item)
    }
    for(const item of items){
      if(aiming||!points[item.name])continue
      const next=position(item,points[item.name])
      if(valid(item,next))translate(item,next)
    }
    if(restore)main.hidden=true
  }
  function valid(item,rect){
    return !guard.some(obstacle=>overlaps(rect,obstacle))&&
      !items.some(other=>other!==item&&overlaps(rect,other.position))
  }
  function paint(){
    toolbar.querySelector('[data-style]').textContent=draft.simple?'Simple':'Classic'
    toolbar.querySelector('[data-hand]').setAttribute('aria-pressed',String(draft.left))
    preview(dialog,draft.simple)
    arrange()
  }
  function start(){
    if(draft||dialog.open)return
    draft=decodeLayout(JSON.stringify(saved))
    toolbar=document.createElement('div')
    toolbar.className='touchSettings'
    toolbar.innerHTML='<p id="editTouchLabel">Drag the controls where your thumbs rest.</p>'+
      '<div><button data-style aria-label="Switch layout"></button>'+
      '<button data-hand>Left-handed</button><button data-reset>Reset</button>'+
      '<button data-cancel>Cancel</button><button data-save>Save</button></div>'
    toolbar.onclick=e=>{
      const key=e.target.dataset
      if('style' in key)draft.simple=!draft.simple
      else if('hand' in key){
        draft.left=!draft.left
        for(const side of ['landscape','portrait'])for(const point of Object.values(draft[side]))point[0]=1-point[0]
      }else if('reset' in key)draft=defaults()
      else if('save' in key){
        saved=draft
        try{localStorage.setItem(storage,JSON.stringify(saved))}catch{}
        dialog.close()
        return
      }else if('cancel' in key){dialog.close();return}
      else return
      paint()
    }
    dialog.append(toolbar)
    dialog.classList.add('editTouch')
    dialog.setAttribute('aria-labelledby','editTouchLabel')
    dialog.showModal()
    paint()
  }
  edit.addEventListener('click',start)
  dialog.addEventListener('close',()=>{
    if(!draft)return
    toolbar.remove()
    dialog.classList.remove('editTouch')
    dialog.removeAttribute('aria-labelledby')
    draft=drag=toolbar=null
    finish()
  })
  surface.addEventListener('pointerdown',e=>{
    if(!draft)return
    e.stopImmediatePropagation()
    e.preventDefault()
    const item=items.find(i=>i.el.contains(e.target))
    if(!item||drag)return
    const from=item.position
    drag={id:e.pointerId,item,from,x:e.clientX,y:e.clientY}
    surface.setPointerCapture(e.pointerId)
    item.el.classList.add('moving')
  },true)
  surface.addEventListener('pointermove',e=>{
    if(e.pointerId!==drag?.id)return
    const {item,from,x,y}=drag
    const point=[(from.x+from.w/2+e.clientX-x)/innerWidth,(from.y+from.h/2+e.clientY-y)/innerHeight]
    const next=position(item,point)
    const blocked=!valid(item,next)||next.y<toolbar.getBoundingClientRect().bottom+4
    item.el.classList.toggle('blocked',blocked)
    translate(item,next)
  })
  function drop(e){
    if(e.pointerId!==drag?.id)return
    const {item,from}=drag,{el,name}=item
    if(e.type!=='pointerup'||el.classList.contains('blocked'))translate(item,from)
    else{
      const {x,y,w,h}=item.position
      draft[orientation()][name]=[(x+w/2)/innerWidth,(y+h/2)/innerHeight]
    }
    el.classList.remove('moving','blocked')
    drag=null
  }
  for(const type of ['pointerup','pointercancel','lostpointercapture'])surface.addEventListener(type,drop)
  window.addEventListener('resize',arrange)
  return {arrange,get left(){return prefs().left},get editing(){return !!draft},get simple(){return prefs().simple}}
}
