// Keep the school's NGUI layer, camera projection and inherited opacity. The
// controller supplies both labels and moves the current marker from -980 to
// -680. Pending points belong beside the score, not on the current marker.
const root=125699, middle=124579, current=178811, pending=133645, label=143913
const texture='school-reputation'

export function reputationPosition(units){
  // Each third spans 100 game units. Inset only the ends so the chevron
  // stays inside the bar and crosses the gaps at the original thresholds.
  const distance=Math.min(150,Math.abs(units))
  const x=Math.sign(units)*(distance<=50?distance*1.28:64+distance-50)
  // Leave the eyes and mouths clear as the marker passes through them.
  return {x,stem:Math.min(30,Math.max(9,140-Math.abs(x)*1.6))}
}

export function reputationMeter(entries,art){
  const anchor=entries.find(e=>e.node.id===middle)
  const marker=entries.find(e=>e.node.id===current)
  const score=entries.find(e=>e.node.id===label)
  if(!anchor||!marker||!score)return entries
  const m=anchor.node.m.elements
  if(!m[0])return entries
  const units=(marker.node.m.elements[12]-m[12])/m[0]
  const delta=entries.find(e=>e.node.id===pending)?.widget.text||''
  const {text,font,gradient}=score.widget
  const family=art.fonts.get(font)
  if(!text||!family)return entries

  // One texture per school, refreshed only when the score, font or marker
  // changes. The 380px bar spans the same 300 HUD units as the minimap.
  let canvas=art.images.get(texture)
  if(!canvas){
    canvas=document.createElement('canvas')
    canvas.width=800
    canvas.height=360
    art.images.set(texture,canvas)
  }
  const key=[units.toFixed(2),text,delta,family,!!gradient].join('|')
  if(canvas.dataset.score!==key){
    const ctx=canvas.getContext('2d')
    ctx.setTransform(2,0,0,2,20,40)
    ctx.clearRect(-10,-20,400,180)
    paintBar(ctx,units)
    paintScore(ctx,family,!gradient,text,delta)
    canvas.dataset.score=key
  }
  anchor.widget={kind:'UITexture',texture,w:400*300/380,h:180*300/380,pivot:4,c:[1,1,1,1]}
  return entries.filter(e=>e===anchor||e.node.parent?.id!==root&&e.node.parent?.parent?.id!==root)
}

function paintBar(ctx,units){
  ctx.save()
  const blocks=['#706b77','#bbb8bf','#fffafd']
  for(const shadow of [true,false]){
    for(let i=0;i<3;i++){
      ctx.fillStyle=shadow?'#140e1bb5':blocks[i]
      ctx.beginPath()
      ctx.roundRect(i*128+(shadow?5:0),shadow?46:40,124,60,
        i===0?[15,6,6,15]:i===2?[6,15,15,6]:6)
      ctx.fill()
    }
  }

  ctx.lineCap=ctx.lineJoin='round'
  ctx.save()
  ctx.translate(26,48.4)
  ctx.scale(.9,.9)
  ctx.lineWidth=5.5
  ctx.strokeStyle='#fff7fe'
  const end=units < -50?38:28
  ctx.stroke(new Path2D('M6 12 Q16 14 28 10 M52 10 Q62 14 74 12 M32 33 Q40 28 48 33'))
  ctx.stroke(new Path2D(`M16 14 V${end} M64 14 V${end}`))
  ctx.translate(256/.9,0)
  ctx.fillStyle=ctx.strokeStyle='#393042'
  ctx.stroke(new Path2D('M7 22 Q13 16 17 10 Q22 14 26 20 M54 20 Q58 14 63 10 Q67 16 73 22'))
  const smile=new Path2D('M31 24 Q40 26 49 24 Q43 36 40 36 Q36 36 31 24Z')
  ctx.lineWidth=3
  ctx.fill(smile)
  ctx.stroke(smile)
  ctx.strokeStyle=units>50?'#ed80ac':'#ed80ac85'
  ctx.lineWidth=3.5
  ctx.stroke(new Path2D('M8 30l-3 5m11-5-3 5m54-5-3 5m11-5-3 5'))
  ctx.restore()

  const {x,stem}=reputationPosition(units)
  ctx.translate(190+x,0)
  const arrow=new Path2D('M-25 13 L-12 0 0 12 12 0 25 13 0 38Z')
  ctx.fillStyle='#150b1b88'
  ctx.translate(2,3)
  ctx.fill(arrow)
  ctx.translate(-2,-3)
  ctx.fillStyle='#f9bafc'
  ctx.fill(arrow)
  ctx.fillStyle='white'
  ctx.fill(new Path2D('M-20 8 L-12 0 0 12 12 0 20 8 0 28Z'))
  for(const top of [40,100-stem]){
    ctx.fillStyle='#24152d'
    ctx.fillRect(-8,top,16,stem)
    ctx.fillStyle='#f9befb'
    ctx.fillRect(-5.5,top,11,stem)
  }
  ctx.restore()
}

function paintScore(ctx,family,retro,text,delta){
  ctx.save()
  const score=text.replace(/: (?=([1-9]|0[.,][1-9]))/,': +')
  const change=delta?'('+delta+')':''
  const size=delta?44:49
  const font=n=>n+'px '+family
  ctx.font=font(size)
  const width=ctx.measureText(score).width
  ctx.font=font(36)
  const total=width+(change?8+ctx.measureText(change).width:0)
  // The 1980s use a wider, outlined VCR font. Fit the entire line together.
  const scale=Math.min(1,376/total)
  ctx.translate(190,104+(delta?36:41))
  ctx.scale(scale,scale)
  ctx.lineJoin='round'
  const fill=ctx.createLinearGradient(0,-35,0,0)
  fill.addColorStop(0,'white')
  fill.addColorStop(1,'#f9c0fc')
  function draw(str,x,n,color){
    ctx.font=font(n)
    if(!retro){
      ctx.fillStyle='#140e1bb5'
      ctx.fillText(str,x+3.5,4)
    }
    ctx.lineWidth=retro?6:1
    ctx.strokeStyle=retro?'#080608':color
    ctx.strokeText(str,x,0)
    ctx.fillStyle=color
    ctx.fillText(str,x,0)
  }
  draw(score,-total/2,size,retro?'white':fill)
  if(change)draw(change,width+8-total/2,36,delta.startsWith('-')?'#ff99b4':'#fff4ff')
  ctx.restore()
}
