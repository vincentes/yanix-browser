// Match the clock's visible cap height and right edge. The scene camera
// compresses x only in narrow windows, so use its two projection scales.
export function hudFrame(width,height){
  const sy=height*Math.sqrt(3)/2000
  const sx=Math.min(sy,width*9/16*Math.sqrt(3)/2000)
  const x=width/2/sx-74,y=height/2/sy-53
  return {sx,sy,left:-x,right:x,top:y,bottom:-y,marginX:74*sx,marginY:53*sy,
    mapWidth:300*sx,mapBottom:182*sy}
}

export function positionHud(row,v,w,frame,chase,location){
  const {left,top,bottom}=frame
  const right=frame.right-chase
  const repX=left+995,repY=bottom+572
  if(row.parent===143649||row.name==='FPS Label'){
    v.p[0]+=right-1020
    v.p[1]+=top-572
    return
  }
  switch(row.t){
    case 125699: // Move the whole reputation graph, including both pending markers.
    case 133890:
      v.p[0]+=repX;v.p[1]+=repY
      break
    case 141476: // Build date
      v.p[1]=bottom+9
      break
    case 129843: // Sanity uses a different face, with a shorter descent.
      v.p[0]=right;v.p[1]=bottom+30
      w.pivot=5;w.align=3
      break
    case 134596:
      v.p[0]=right-125;v.p[1]+=repY
      break
    case 133648: // Room name just above the sanity percentage
      v.p[0]=right;v.p[1]=bottom+98
      break
    case 146620: // Police countdown, preserve its own slide-in offset.
      v.p[0]+=left+1032
      v.p[1]+=top-575
      break
    case 187202:case 167999: // Checklists
      v.p[0]+=left+1025
      break
  }
  if(row.parent===133648){
    w.c[3]=location&&row.name==='Label'?1:0
    if(row.name==='Label'){
      w.text=location;w.pivot=5;w.align=3
      w.ink=[.12,.06,.15,.8];w.effect=3;w.offset=[1.65,1.65]
    }
  }
}

function warning(ctx,x,y,size,mission){
  ctx.save()
  ctx.translate(x,y)
  ctx.scale(size/34,size/34)
  const gradient=ctx.createLinearGradient(0,-17,0,17)
  gradient.addColorStop(0,'#fff8fc')
  gradient.addColorStop(1,mission?'#ffffff':'#ff92cc')
  ctx.lineJoin='round'
  ctx.strokeStyle='#301b32'
  ctx.lineWidth=5
  ctx.beginPath()
  ctx.moveTo(0,-16);ctx.lineTo(17,14);ctx.lineTo(-17,14);ctx.closePath()
  ctx.stroke()
  ctx.fillStyle=gradient
  ctx.fill()
  ctx.strokeStyle=gradient
  ctx.lineWidth=2;ctx.stroke()
  ctx.shadowColor='transparent'
  ctx.fillStyle='#45213b'
  ctx.beginPath()
  ctx.roundRect(-2.3,-7.5,4.6,11.5,2.3)
  ctx.fill()
  ctx.beginPath();ctx.arc(0,8.3,2.4,0,Math.PI*2);ctx.fill()
  ctx.restore()
}

function typeset(ctx,text,width,font){
  let size=48,lines
  do{
    ctx.font=size+'px '+font
    lines=[]
    for(const paragraph of text.split('\n')){
      let line=''
      for(const word of paragraph.split(/\s+/)){
        const next=line?line+' '+word:word
        if(line&&ctx.measureText(next).width>width){lines.push(line);line=word}
        else line=next
      }
      if(line)lines.push(line)
    }
    if(lines.length<=2||size<=29)break
    size-=3
  }while(true)
  return {size,lines,length:Math.min(width,Math.max(...lines.map(line=>ctx.measureText(line).width)))}
}

// The controller owns the text, stack order, motion and lifetime. Give the
// glyphs their own edge so they remain readable over sky, trees or a dark room.
export function paintNotices(canvas,notices,frame,face,chase,mission){
  if(!notices.length)return
  const ctx=canvas.getContext('2d')
  const dpr=canvas.width/innerWidth
  const inset=chase*frame.sx
  const unit=Math.min(frame.sy,frame.sx*1.22)
  const limit=Math.max(240,Math.min(870,(innerWidth-inset)*.43/unit))-55
  const center=(innerWidth-inset)*.5
  ctx.save()
  ctx.setTransform(unit*dpr,0,0,unit*dpr,center*dpr,frame.marginY*dpr)
  ctx.textAlign='left';ctx.textBaseline='alphabetic'
  ctx.lineJoin='round'
  ctx.letterSpacing='.65px'
  ctx.shadowColor='#190f23a0'
  ctx.shadowBlur=4*unit*dpr
  ctx.shadowOffsetY=2.5*unit*dpr
  let next=0
  for(let i=notices.length-1;i>=0;i--){
    const notice=notices[i]
    const raw=(notice.text||'').replace(/\[(?:[0-9a-f]{6}|-)\]/gi,'').trim()
    if(!raw||notice.alpha<=0)continue
    const text=raw.length<=38?raw.toUpperCase():raw
    const {size,lines,length}=typeset(ctx,text,limit,face)
    // Spawn point and row spacing from NotificationManagerScript.
    const slot=(.55375-notice.y)/.049
    const top=Math.max(next,slot*53)
    const metrics=ctx.measureText('H')
    const ascent=metrics.actualBoundingBoxAscent||size*.75
    const icon=ascent*.92
    const left=-(length+icon+13)/2
    ctx.globalAlpha=Math.min(1,Math.max(0,notice.alpha))
    warning(ctx,left+icon*.5,top+ascent*.52,icon,mission)
    const x=left+icon+13
    for(let j=0;j<lines.length;j++){
      const y=top+j*size+ascent
      const fill=ctx.createLinearGradient(0,y-ascent,0,y)
      fill.addColorStop(0,'#fff')
      fill.addColorStop(1,mission?'#fff':'#ffe0f5')
      ctx.lineWidth=3.8;ctx.strokeStyle='#301b32e6'
      ctx.strokeText(lines[j],x,y,limit)
      ctx.fillStyle=fill
      ctx.fillText(lines[j],x,y,limit)
    }
    next=top+Math.max(53,size*lines.length+4)
  }
  ctx.restore()
}
