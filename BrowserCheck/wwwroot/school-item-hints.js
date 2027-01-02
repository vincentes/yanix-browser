// Keep the text in the same canvas, typeface and coordinate system as the clock.
// A pickup with no hand slot gets a brief turn here before the held tool returns.
export function itemLines(item,touch=false,pad=false){
  if(!item)return []
  const {title,use,more,slot,control}=item
  const lines=[title.toUpperCase()]
  if(control==='sweep')lines.push(touch?'Hold Sweep to clean':pad?'Hold A to sweep':'Hold E to sweep')
  else if(control==='dip')lines.push(touch?'Tap Dip to rinse':pad?'A to dip':'E to dip')
  else if(use)lines.push(use)
  else if(slot)lines.push(touch?'Attack near a student':pad?'X to attack':'F to attack')
  if(more)lines.push(more)
  else if(control==='throw')lines.push(touch?'Tap Aim, then Throw':pad?'Hold LT, then RT':'Hold right click, then left click')
  else if(control==='smoke')lines.push(touch?'Hold Detonate':pad?'Hold A to release':'Hold E to release')
  else if(slot){
    const short=slot<3
    if(touch)lines.push(short?'Select Unarmed to conceal':'Select Unarmed to drop')
    else if(!pad)lines.push(short?'1 to conceal    Hold '+(slot+1)+' to drop':'1 to drop')
    else lines.push(short?'D-pad down to conceal':'D-pad down to drop')
  }
  return lines
}

export function itemHints(){
  const duration=5500
  let held=null,brief=null,until=0
  function collect(pickup,now){
    brief=pickup
    until=now+duration
  }
  return {
    collect,
    reset(){held=brief=null;until=0},
    update(item,pickup,now){
      if(held?.title!==item?.title||held?.slot!==item?.slot||held?.use!==item?.use)brief=null
      held=item
      if(pickup)collect(pickup,now)
    },
    // When there is only one line below the name, give each pickup
    // instruction half the time. Keep a held item's control visible.
    showDetail(now){
      if(brief&&now<until)return now>=until-duration/2
      return held?.control==='throw'||held?.control==='smoke'
    },
    current(now){
      if(now>=until)brief=null
      return brief??held
    },
  }
}

// Use the last row of controls, including on narrow screens that wrap the
// backpack button. On shorter phones keep the main use above the minimap.
export function itemLayout(frame,w,h,touch,toolsBottom=0,mapTop=h,safeLeft=0){
  const portrait=touch&&w<h
  const x=Math.max(frame.marginX,safeLeft)
  const y=Math.max(frame.marginY,toolsBottom+(mapTop-toolsBottom<57?5:10))
  const room=mapTop-y-5
  const unit=Math.max(touch ? .41 : .37,Math.min(frame.sy,frame.sx*1.18))
  const count=room>=unit*130 ? 3 : 2
  const scale=Math.min(unit,room/(count===3?130:88))
  const width=(w*(portrait ? .59 : touch ? .325 : .277)-x)/scale
  return {x,y,scale,count,width}
}

export function paintItemHint(canvas,lines,frame,font,mono,retro,touch,showDetail){
  if(!lines.length||!font)return
  const ctx=canvas.getContext('2d')
  const dpr=canvas.width/innerWidth
  const tools=touch&&document.querySelector('.touchDeck[data-mode=game] .touchGear')?.getBoundingClientRect()
  const map=touch&&document.querySelector('canvas.schoolMinimap')?.getBoundingClientRect()
  const {x,y,scale:unit,width,count}=itemLayout(frame,innerWidth,innerHeight,touch,
    tools?.bottom,map?.top||innerHeight,map?.left)
  if(unit<=0||width<100)return
  ctx.save()
  ctx.setTransform(dpr*unit,0,0,dpr*unit,dpr*x,dpr*y)
  ctx.textAlign='left'
  ctx.textBaseline='alphabetic'
  ctx.lineJoin='round'
  ctx.shadowColor='#140b20be'
  ctx.shadowOffsetY=2*unit*dpr
  ctx.shadowBlur=2*unit*dpr
  ctx.strokeStyle=retro?'#080608':'#301b32ec'
  let top=0
  const visible=count===2&&lines.length===3&&showDetail?[lines[0],lines[2]]:lines.slice(0,count)
  for(const [i,line] of visible.entries()){
    const size=(retro?[41,32,30]:[53,42,39])[i]
    ctx.font=size+'px '+font
    ctx.letterSpacing=retro?'0px':'.55px'
    const height=ctx.measureText('H').actualBoundingBoxAscent||size*.75
    const y=top+height
    const gradient=ctx.createLinearGradient(0,top,0,y)
    gradient.addColorStop(0,'#fff')
    gradient.addColorStop(1,mono?'#fff':i?'#ffedf9':'#ffc4ee')
    ctx.lineWidth=retro?4.3:i?3.4:4
    ctx.strokeText(line,0,y,width)
    ctx.fillStyle=gradient
    ctx.fillText(line,0,y,width)
    top=y+(i?11:13)
  }
  ctx.restore()
}
