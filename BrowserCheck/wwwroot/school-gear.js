// Match the school's D-pad spatial order, and keep the keyboard numbering.
const order=[1,3,4,2]
const directions={KeyW:1,ArrowUp:1,KeyA:2,ArrowLeft:2,KeyD:3,ArrowRight:3,KeyS:4,ArrowDown:4}

export function weaponSlots({slots,sprites,equipped}){
  return [1,2,3,4].map(number=>{
    const id=number-1
    const name=id?slots[id]:'Unarmed'
    return {number,name:name||'Empty',sprite:id?sprites[id]:'Hand',available:!!name,used:id===equipped}
  })
}

export function weaponSector(x,y,held=false){
  const distance=Math.hypot(x,y)
  if(distance<.465||(!held&&distance>1.04))return 0
  return Math.abs(x)>Math.abs(y)?(x>0?3:2):(y>0?4:1)
}

// The hand and each weapon come from the same HUD atlas as the native
// keyboard panel. Keep the sprite's aspect ratio, including thin blades.
function paint(canvas,image){
  const ctx=canvas.getContext('2d')
  const {width:w,height:h}=canvas
  const scale=Math.min(w/image.width,h/image.height)
  const x=image.width*scale,y=image.height*scale
  ctx.clearRect(0,0,w,h)
  ctx.drawImage(image,(w-x)/2,(h-y)/2,x,y)
  ctx.globalCompositeOperation='source-in'
  ctx.fillStyle='white'
  ctx.fillRect(0,0,w,h)
  ctx.globalCompositeOperation='source-over'
}

function wheelArt(){
  // Four quarter circles cut along the diagonals. The center stays open.
  let slices='',buttons=''
  for(const [i,n] of order.entries()){
    slices+='<g data-sector="'+n+'" transform="rotate('+i*90+')">'+
      '<path class="gearSlice" d="M-147 -150 A210 210 0 0 1 147 -150 L71 -74 A103 103 0 0 0 -71 -74 Z"/>'+
      '<path class="gearEdge" d="M-153 -156 A218.5 218.5 0 0 1 153 -156"/></g>'
    buttons+='<button data-slot="'+n+'" type="button" tabindex="-1">'+
      '<canvas aria-hidden="true" width="320" height="160"></canvas>'+
      '<span class="weaponText"></span><span class="weaponKey">'+n+'</span></button>'
  }
  return '<div class="gearFace"><svg class="gearRing" aria-hidden="true" viewBox="-250 -250 500 500">'+
    slices+'</svg>'+buttons+
    '<button class="gearCenter" type="button" aria-label="Close weapon wheel" tabindex="-1">'+
    '<span class="gearName"></span></button></div>'
}

export function schoolGear({host,signal,read,choose,shortcut,sound,sprite}){
  const root=document.createElement('section')
  root.className='gearWheel'
  root.hidden=true
  root.tabIndex=-1
  root.setAttribute('role','dialog')
  root.setAttribute('aria-label','Weapons')
  root.innerHTML=wheelArt()
  host.append(root)
  const face=root.querySelector('.gearFace')
  const name=root.querySelector('.gearName')
  const sectors=Array.from(root.querySelectorAll('.gearRing g'))
  const buttons=Array.from(root.querySelectorAll('[data-slot]'))
  let choices,selected=0,active=false,holding=false,aimed=false,pointer,timer
  function mark(slot,focus=false){
    if(slot!==selected&&active&&selected)sound('Right')
    selected=slot
    root.dataset.selected=slot
    const current=choices[slot-1]
    name.textContent=current.available?current.name:'Empty Slot'
    name.classList.toggle('long',current.name.length>14)
    for(const [i,button] of buttons.entries()){
      const on=order[i]===slot
      button.classList.toggle('selected',on)
      sectors[i].classList.toggle('selected',on)
      button.tabIndex=active&&on?0:-1
      if(focus&&active&&on)button.focus({preventScroll:true})
    }
  }
  function draw(slot,rows){
    clearTimeout(timer)
    choices=rows
    root.dataset.mode=active?'open':'preview'
    root.inert=!active
    root.hidden=false
    for(const [i,button] of buttons.entries()){
      const item=rows[order[i]-1]
      const image=item.available&&sprite(item.sprite,item.number)
      button.setAttribute('aria-label',item.number+' '+item.name)
      button.setAttribute('aria-disabled',!item.available)
      const canvas=button.querySelector('canvas')
      canvas.hidden=!image
      if(image)paint(canvas,image)
      button.querySelector('.weaponText').textContent=image||!item.available?'':item.name
      sectors[i].classList.toggle('used',item.used)
    }
    selected=0
    mark(slot,active)
  }
  function close(){
    clearTimeout(timer)
    if(active&&root.contains(document.activeElement))host.focus({preventScroll:true})
    active=holding=aimed=false
    pointer=undefined
    root.hidden=true
    delete root.dataset.mode
  }
  function cancel(){
    if(active)sound('B')
    close()
  }
  function open(touch){
    const weapons=read()
    active=true
    holding=!touch
    aimed=false
    draw(weapons.equipped+1,weaponSlots(weapons))
    sound('A')
  }
  function number(code){
    if(active)close()
    // Use the native press and release path for keyboard hold timers.
    if(!shortcut(code))return
    draw(Number(code.slice(-1)),weaponSlots(read()))
    for(const animation of root.getAnimations?.()??[])animation.currentTime=0
    timer=setTimeout(close,1100)
  }
  function select(slot){
    if(!choices[slot-1].available){sound('B');return}
    close()
    choose(slot)
    sound('A')
  }
  function at(e,dragging){
    const r=face.getBoundingClientRect(),radius=r.width*.465
    return weaponSector((e.clientX-r.x-r.width/2)/radius,(e.clientY-r.y-r.height/2)/radius,dragging)
  }
  function aim(e){
    if(!active||e.pointerType==='touch'&&pointer!==e.pointerId)return
    const slot=at(e,holding||pointer!=null)
    aimed=slot!==0
    if(slot&&slot!==selected)mark(slot,true)
  }
  root.addEventListener('pointermove',aim,{signal})
  root.addEventListener('pointerdown',e=>{
    if(!active||e.button!==0||pointer!=null)return
    e.preventDefault()
    pointer=e.pointerId
    root.setPointerCapture(pointer)
    aim(e)
  },{signal})
  root.addEventListener('pointerup',e=>{
    if(!active||pointer!==e.pointerId)return
    e.preventDefault()
    pointer=undefined
    const slot=at(e,false)
    if(slot)select(slot)
    else cancel()
  },{signal})
  root.addEventListener('pointercancel',e=>{if(e.pointerId===pointer)cancel()},{signal})
  root.addEventListener('contextmenu',e=>e.preventDefault(),{signal})
  root.addEventListener('click',e=>{
    // Assistive technology can activate a button without a pointer gesture.
    if(!active||e.detail)return
    const button=e.target.closest('button')
    if(button?.dataset.slot)select(Number(button.dataset.slot))
    else if(button)cancel()
  },{signal})
  window.addEventListener('keydown',e=>{
    if(!active||e.metaKey||e.altKey||e.ctrlKey||/^F\d+$/.test(e.code))return
    e.preventDefault()
    e.stopImmediatePropagation()
    if(e.repeat)return
    const code=e.code
    if(['Escape','KeyQ','Tab'].includes(code))cancel()
    else if(['KeyE','Enter','NumpadEnter','Space'].includes(code))select(selected)
    else if(/^Digit[1-4]$/.test(code)){
      const n=Number(code.slice(-1))
      mark(n,true)
      if(choices[n-1].available)select(n)
    }else if(directions[code]){
      aimed=true
      mark(directions[code],true)
    }
  },{signal,capture:true})
  window.addEventListener('keyup',e=>{
    if(e.code!=='Tab'||!active||e.fromTouch||!holding)return
    holding=false
    if(e.cancelled)close()
    else if(aimed&&choices[selected-1].available)select(selected)
    else if(aimed)cancel()
  },{signal})
  window.addEventListener('blur',close,{signal})
  document.addEventListener('visibilitychange',()=>{if(document.hidden)close()},{signal})
  signal.addEventListener('abort',()=>{close();root.remove()},{once:true})
  return {open,number,close,get active(){return active},get preview(){return !active&&!root.hidden}}
}
