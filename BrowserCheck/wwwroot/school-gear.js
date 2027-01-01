// The six choices correspond to the school's existing number shortcuts.
// A wheel selection may also use the current nearby "wear" prompt. The
// prompt has already passed the game's visibility, reach and role checks.
function label(name){
  return name.replace(/([a-z])([A-Z])/g,'$1 $2').replace(/^Wearable /,'')
}

export function gearSlots(bag,items=[]){
  const worn=(kind)=>bag.wear.find(i=>i.worn&&i.kind===kind)
  const hands=!(bag.equipped||bag.weight.held||bag.sign.held||bag.wear.some(i=>i.held)||
    bag.purchases.some(i=>i.carried)||bag.storage.some(i=>i.carrying)||bag.grip)
  const gloves=worn('GloveScript')
  const carrier=bag.storage.find(i=>i.worn&&i.kind!=='book')
  const book=bag.storage.find(i=>i.worn&&i.kind==='book')
  const mask=worn('MaskScript')
  const box=worn('CardboardBoxScript')
  function load(slot){
    const name=bag.slots[slot]
    const used=bag.equipped===slot
    return {name:name?label(name):'Slot '+slot,icon:name?toolIcon(name):'slot',used,
      hint:used?'Equipped':name?'Equip':'Empty',available:!!name}
  }
  function wearable(item,icon,title){
    return {name:item?label(item.name):title,icon,hint:item?'Take off':'Not worn',used:!!item,available:!!item}
  }
  const choices=[
    {name:gloves&&hands?label(gloves.name):'Empty hands',icon:gloves?outfitIcon(gloves):'hands',used:hands,
      hint:gloves&&hands?'Hold 1 to remove':hands?'Ready':'Put away',available:true},
    load(1),load(2),
    box?{...wearable(box,'box'),nearby:box,button:-1}:wearable(carrier,'case','Case'),wearable(mask,'mask','Mask'),wearable(book,'bag','Bookbag')
  ]
  for(const nearby of items){
    const {kind,buttons,name,open}=nearby
    const slot=kind==='GloveScript'&&hands&&!gloves?1:kind==='MaskScript'?5:
      kind==='book'?6:kind==='CardboardBoxScript'?4:['case','abc','bag'].includes(kind)&&!open?4:0
    const button=nearby.height?0:3
    if(slot&&buttons[button]&&!choices[slot-1].nearby&&(slot===1||!choices[slot-1].used)){
      const icon=slot===1?outfitIcon(nearby):kind==='CardboardBoxScript'?'box':choices[slot-1].icon
      choices[slot-1]={name:label(name),icon,hint:'Put on',available:true,nearby,button}
    }
  }
  return choices
}

function outfitIcon({name}){
  return /robe|coat/i.test(name)?'coat':'glove'
}

function toolIcon(name){
  if(/scissor|shear/i.test(name))return 'scissors'
  if(/driver|awl|pick/i.test(name))return 'driver'
  if(/knife|cutter|blade|dagger|sword/i.test(name))return 'knife'
  if(/hammer|mallet|wrench/i.test(name))return 'hammer'
  return 'tool'
}

// Slot one is at twelve o'clock. Radius is normalized to the outer edge.
export function gearSector(x,y,held=false){
  const radius=Math.hypot(x,y)
  if(radius<.445||(!held&&radius>1.04))return 0
  return 1+(Math.round(Math.atan2(x,-y)*3/Math.PI)+6)%6
}

function point(angle,r){
  const a=angle*Math.PI/180
  return [r*Math.sin(a),-r*Math.cos(a)].map(v=>+v.toFixed(3))
}
function arc(angle,inner,outer,half){
  const a=angle-half,b=angle+half
  return 'M'+point(a,outer)+'A'+outer+' '+outer+' 0 0 1 '+point(b,outer)+
    'L'+point(b,inner)+'A'+inner+' '+inner+' 0 0 0 '+point(a,inner)+'Z'
}

// Original line drawings, using the same stroke as the map and touch deck.
const strokes={
  hands:'M16 43l-5-9-7-9q-2-5 3-5l7 6V10a3 3 0 0 1 6 0v12M20 12V6a3 3 0 0 1 6 0v16M26 12V8a3 3 0 0 1 6 0v15M32 16v-2a3 3 0 0 1 6 0v15c0 6-4 9-4 14H16Z M14 26q8 1 9 8',
  coat:'M16 6l-8 5-5 17 6 2 5-12-3 24h26l-3-24 5 12 6-2-5-17-8-5-8 8ZM24 14v28M16 29h3m10 0h3',
  box:'M5 13l19-9 19 9v22l-19 9-19-9ZM5 13l19 9 19-9M24 22v22M15 8l19 9v6',
  glove:'M14 38l-7-11q-3-6 2-6l6 5V11a3 3 0 0 1 6 0v11M21 13V7a3 3 0 0 1 6 0v15M27 13V9a3 3 0 0 1 6 0v14M33 18v-3a3 3 0 0 1 6 0v16l-5 7M14 37h20v7H14zM20 27l4 4 6-6',
  slot:'M9 10h30v19q0 5-5 7l-10 5-10-5q-5-2-5-7Z M9 17h30M20 26h8',
  case:'M18 14V8h12v6M7 14h34q3 0 3 4v18q0 4-3 4H7q-3 0-3-4V18q0-4 3-4Z M4 24h40M14 21v7m20-7v7',
  mask:'M11 14L24 9l13 5v11q-1 11-13 14-12-3-13-14Z M11 15C2 10-2 27 12 30M37 15c9-5 13 12-1 15M17 19l7-2 7 2M17 26l7 2 7-2',
  bag:'M18 10V8a6 5 0 0 1 12 0v2M9 22C9 5 39 5 39 22v16q0 5-5 5H14q-5 0-5-5Z M15 38v-9q0-5 5-5h8q5 0 5 5v9Z M15 30h18M20 17h8M9 26H5v11h4m30-11h4v11h-4',
  knife:'M6 38L17 27l5 5-11 11q-5 1-5-5Z M17 27L40 4q4 17-18 28M13 24l12 12',
  driver:'M8 35l12-12 6 6-12 12a4 4 0 0 1-6-6Z M18 21l10 10M23 26l13-13 1-4 5-3-3 5-4 1',
  scissors:'M17 36a6 6 0 1 0-12 0 6 6 0 1 0 12 0ZM43 36a6 6 0 1 0-12 0 6 6 0 1 0 12 0ZM15 32L37 5q1 8-9 17M33 32L11 5q-1 8 9 17',
  hammer:'M6 36l18-18 6 6-18 18-6-6ZM15 11l7-7 18 18-7 7L15 11Z',
  tool:'M12 8h24q3 0 3 3v26q0 3-3 3H12q-3 0-3-3V11q0-3 3-3Z M17 8v32M23 17h10M23 24h7'
}

function wheelArt(){
  let sectors='',buttons=''
  for(let i=0;i<6;i++){
    const angle=i*60
    const [x,y]=point(angle,158)
    const [nx,ny]=point(angle,210)
    sectors+='<g><path class="gearSlice" d="'+arc(angle,109,231,29.45)+'"/>'+
      '<path class="gearEdge" d="'+arc(angle,233,240,29.45)+'"/>'+
      '<text x="'+nx+'" y="'+(ny+8)+'" text-anchor="middle">'+(i+1)+'</text>'+
      '<text class="gearCaption" x="'+x+'" y="'+(y+30)+'" text-anchor="middle"></text></g>'
    buttons+='<button type="button" tabindex="-1" data-slot="'+(i+1)+'" style="left:'+(50+x/5)+'%;top:'+(50+y/5)+'%">'+
      '<svg viewBox="0 0 48 48" aria-hidden="true"><path/></svg></button>'
  }
  return '<div class="gearFace"><svg class="gearRing" aria-hidden="true" viewBox="-250 -250 500 500">'+
    '<defs><linearGradient id="gearBlush" x1="0" x2="0" y1="0" y2="1">'+
    '<stop stop-color="#fff2ee"/><stop offset="1" stop-color="#ffb9d4"/></linearGradient></defs>'+
    sectors+'</svg>'+buttons+
    '<button class="gearCenter" type="button" aria-label="Close equipment wheel" tabindex="-1">'+
    '<span class="gearName"></span><span class="gearHint"></span></button></div>'+
    '<div class="gearHelp" aria-hidden="true"></div>'
}

export function schoolGear({host,signal,read,choose,shortcut,sound}){
  const root=document.createElement('section')
  root.className='gearWheel'
  root.hidden=true
  root.tabIndex=-1
  root.setAttribute('role','dialog')
  root.setAttribute('aria-label','Equipment')
  root.innerHTML=wheelArt()
  host.append(root)
  const face=root.querySelector('.gearFace'),help=root.querySelector('.gearHelp')
  const name=root.querySelector('.gearName'),hint=root.querySelector('.gearHint')
  const sectors=Array.from(root.querySelectorAll('.gearRing g'))
  const buttons=Array.from(root.querySelectorAll('[data-slot]'))
  let choices,selected=0,active=false,holding=false,aimed=false,pointer,timer
  function mark(slot,focus=false){
    if(slot!==selected&&active&&selected)sound('Right')
    selected=slot
    root.dataset.selected=slot
    const current=choices[slot-1]
    name.textContent=current.name
    name.classList.toggle('long',current.name.length>14)
    hint.textContent=current.hint
    for(const [i,button] of buttons.entries()){
      const on=i+1===slot
      button.classList.toggle('selected',on)
      sectors[i].classList.toggle('selected',on)
      button.tabIndex=active&&on?0:-1
    }
    if(focus&&active)buttons[slot-1].focus({preventScroll:true})
  }
  function draw(slot,rows){
    clearTimeout(timer)
    choices=rows
    root.dataset.mode=active?'open':'preview'
    root.inert=!active
    root.hidden=false
    for(const [i,item] of choices.entries()){
      const button=buttons[i]
      button.setAttribute('aria-label',(i+1)+' '+item.name+', '+item.hint)
      button.setAttribute('aria-disabled',!item.available)
      button.querySelector('path').setAttribute('d',strokes[item.icon])
      // Show the action before the first tap. Hover is unavailable on phones.
      const caption=active&&item.available&&(i>0||item.nearby)
      button.classList.toggle('captioned',!!caption)
      sectors[i].querySelector('.gearCaption').textContent=caption?item.hint:''
      sectors[i].classList.toggle('available',item.available)
      sectors[i].classList.toggle('used',!!item.used)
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
    const {bag,nearby}=read(true)
    active=true
    holding=!touch
    aimed=false
    help.textContent=touch?'Tap an item or tap the center to close':'Move to choose     E  Select     Q  Close'
    draw(bag.equipped===1||bag.equipped===2?bag.equipped+1:1,gearSlots(bag,nearby))
    sound('A')
  }
  // Real key presses still enter carry.key so holding 1, 2 or 3 retains
  // the original remove / drop timers. A wheel tap never latches a key.
  function number(code){
    if(active)close()
    const slot=Number(code.slice(-1))
    const before=gearSlots(read().bag)[slot-1]
    if(!shortcut(code))return
    const rows=gearSlots(read().bag)
    if(slot>3&&before.used&&!rows[slot-1].used)rows[slot-1]={...before,hint:'Removed',used:false}
    draw(slot,rows)
    for(const animation of root.getAnimations?.()??[])animation.currentTime=0
    timer=setTimeout(close,1100)
  }
  function select(slot){
    const item=choices[slot-1]
    if(!item.available){sound('B');return}
    close()
    choose(slot,item)
    sound('A')
  }
  function at(e,dragging){
    const r=face.getBoundingClientRect(),radius=r.width*.48
    return gearSector((e.clientX-r.x-r.width/2)/radius,(e.clientY-r.y-r.height/2)/radius,dragging)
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
    else if(/^Digit[1-6]$/.test(code))number(code)
    else if(/^Arrow(Left|Right|Up|Down)$/.test(code)||/^Key[WASD]$/.test(code)){
      const back=['ArrowLeft','ArrowUp','KeyW','KeyA'].includes(code)
      aimed=true
      mark(1+((selected+(back?4:6))%6),true)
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
