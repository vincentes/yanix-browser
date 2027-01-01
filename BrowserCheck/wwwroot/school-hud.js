// Match the clock's visible cap height and right edge. The scene camera
// compresses x only in narrow windows, so use its two projection scales.
export function hudFrame(width,height,touch=false){
  // The clock and meters anchor to the edges, so in portrait they can
  // keep the same physical size as when the device is turned sideways.
  const tall=touch&&width<height
  const sy=(tall?width:height)*Math.sqrt(3)/2000
  const sx=tall?sy:Math.min(sy,width*9/16*Math.sqrt(3)/2000)
  const x=width/2/sx-74,y=height/2/sy-53
  return {sx,sy,left:-x,right:x,top:y,bottom:-y,marginX:74*sx,marginY:53*sy,
    mapWidth:300*sx,mapBottom:182*sy}
}

// The witness camera grows from a zero rect to 1/4 by 4/9 of the screen.
// Anchor its animated lower edge to the map, which can move with reputation,
// safe areas and the touch stick. Return a bottom-origin WebGL rectangle.
export function witnessViewport(width,height,view,map,touch=false){
  const frame=hudFrame(width,height,touch)
  const gap=Math.max(8,Math.round(frame.marginY*.48))
  const progress=Math.min(1,view.w*4,view.h*9/4)
  const inset=touch?Math.max(58,height*.13):Math.max(48,frame.marginY)
  const panel=map?.width?map:null
  let side=Math.min(height*.32,width*.23)
  let x=panel?.left??frame.marginX
  let bottom=panel?panel.top-gap:height-frame.mapBottom
  if(touch&&!panel)bottom=height*.48
  if(panel&&touch&&bottom-inset<side*.78&&width>height){
    // Short landscape screens have their tools directly above the map.
    x=panel.right+gap
    bottom=panel.bottom
    side=Math.min(side,width*.43-x,bottom-inset)
  }
  side=Math.max(0,Math.min(side,bottom-inset))*progress
  return {x:x/width,y:1-bottom/height,w:side/width,h:side/height}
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

// Icons share the clock's outline and two-tone fill. A positive discovery
// should not carry the same warning sign as a staff-only room.
const signs={
  warning:['M0 -16L17 14H-17Z','M-2 -7H2V4H-2ZM-2 6H2V10H-2Z'],
  bell:['M-3 -12Q0 -19 3 -12Q11 -9 11 0Q11 5 15 8V10H-15V8Q-11 5 -11 0Q-11 -9 -3 -12ZM-4 11Q0 20 4 11Z'],
  book:['M0 -9Q8 -14 16 -12V11Q7 9 0 14Q-7 9 -16 11V-12Q-8 -14 0 -9Z','M-1.3 -9H1.3V10H-1.3Z'],
  heart:['M0 15C-3 12 -16 4 -16 -5C-16 -14 -6 -18 0 -10C6 -18 16 -14 16 -5C16 4 3 12 0 15Z'],
  check:['M-16 0L-11 -5L-4 2L12 -14L17 -9L-4 13Z'],
  exit:['M-16 -3H3L-3 -10L2 -15L17 0L2 15L-3 10L3 3H-16Z'],
}
function noticeSign(kind){
  switch(kind){
    case 'ClassNow':case 'ClassSoon':case 'Late':return 'bell'
    case 'Friendship':return 'heart'
    case 'Topic':case 'Info':case 'Opinion':case 'Persona':return 'book'
    case 'Complete':case 'Evidence':return 'check'
    case 'Exfiltrate':return 'exit'
    default:return 'warning'
  }
}
const paths=new Map()
function noticeIcon(ctx,x,y,size,white,kind){
  const name=noticeSign(kind)
  if(!paths.has(name))paths.set(name,signs[name].map(d=>new Path2D(d)))
  const [shape,detail]=paths.get(name)
  ctx.save()
  ctx.translate(x,y)
  ctx.scale(size/34,size/34)
  const gradient=ctx.createLinearGradient(0,-17,0,17)
  gradient.addColorStop(0,'#fff8fc')
  gradient.addColorStop(1,white?'#ffffff':'#ff92cc')
  ctx.lineJoin='round'
  ctx.strokeStyle='#301b32'
  ctx.lineWidth=5
  ctx.stroke(shape)
  ctx.fillStyle=gradient
  ctx.fill(shape)
  ctx.strokeStyle=gradient
  ctx.lineWidth=2;ctx.stroke(shape)
  if(detail){
    ctx.shadowColor='transparent'
    ctx.fillStyle='#45213b'
    ctx.fill(detail)
  }
  ctx.restore()
}

function typeset(ctx,text,width,font,retro){
  let size=retro?37:48,lines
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
export function paintNotices(canvas,notices,frame,face,chase,mission,retro){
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
  ctx.letterSpacing=retro?'0px':'.65px'
  ctx.shadowColor='#190f23a0'
  ctx.shadowBlur=4*unit*dpr
  ctx.shadowOffsetY=2.5*unit*dpr
  let next=0
  for(let i=notices.length-1;i>=0;i--){
    const notice=notices[i]
    const raw=(notice.text||'').replace(/\[(?:[0-9a-f]{6}|-)\]/gi,'').trim()
    if(!raw||notice.alpha<=0)continue
    const text=raw.length<=38?raw.toUpperCase():raw
    const {size,lines,length}=typeset(ctx,text,limit,face,retro)
    // Spawn point and row spacing from NotificationManagerScript.
    const slot=(.55375-notice.y)/.049
    const top=Math.max(next,slot*53)
    const metrics=ctx.measureText('H')
    const ascent=metrics.actualBoundingBoxAscent||size*.75
    const icon=ascent*.92
    const left=-(length+icon+13)/2
    ctx.globalAlpha=Math.min(1,Math.max(0,notice.alpha))
    noticeIcon(ctx,left+icon*.5,top+ascent*.52,icon,mission||retro,notice.kind)
    const x=left+icon+13
    for(let j=0;j<lines.length;j++){
      const y=top+j*size+ascent
      const fill=ctx.createLinearGradient(0,y-ascent,0,y)
      fill.addColorStop(0,'#fff')
      fill.addColorStop(1,mission||retro?'#fff':'#ffe0f5')
      ctx.lineWidth=retro?5:3.8;ctx.strokeStyle=retro?'#080608':'#301b32e6'
      ctx.strokeText(lines[j],x,y,limit)
      ctx.fillStyle=fill
      ctx.fillText(lines[j],x,y,limit)
    }
    next=top+Math.max(53,size*lines.length+4)
  }
  ctx.restore()
}
