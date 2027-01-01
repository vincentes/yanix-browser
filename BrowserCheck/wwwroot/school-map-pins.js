import {drawPlace} from './school-places.js'

export const mapZoom=1.18

// The full plan, markers, walks and pointer gestures use the same projection.
export function mapProjection(state,width,height){
  const [x,y,rw,rh]=state.rect
  const left=x*width,top=(1-y-rh)*height,right=left+width*rw,bottom=top+height*rh
  const [cx,,cz]=state.camera
  const k=height*rh/(2*state.size*mapZoom)
  return {left,right,top,bottom,k,
    X:p=>(left+right)/2+(p-cx)*k,
    Y:p=>(top+bottom)/2-(p-cz)*k}
}

// Decide which captions fit without hiding a second destination. The icon
// remains selectable when the name can only be shown on hover or selection.
export function mapLabels(places,projection,size,measure){
  const {X,Y,left,right,top,bottom}=projection
  const entries=places.map(place=>({place,x:X(place.x),y:Y(place.z)}))
    .filter(({x,y})=>x>left&&x<right&&y>top&&y<bottom)
  const taken=entries.map(({x,y})=>[x-size*.55,y-size*.55,x+size*.55,y+size*.55])
  const line=Math.max(15,size*.92)
  for(const entry of entries){
    const {place,x,y}=entry
    if(place.kind==='Classroom'||projection.k<8&&
       (place.kind.endsWith('restroom')||['Fountain','Drink machine','Shoe locker'].includes(place.kind)))continue
    const words=place.name.split(' ')
    const rows=[[place.name]]
    if(words.length>1){
      const cut=Math.ceil(words.length/2)
      const wrapped=[words.slice(0,cut).join(' '),words.slice(cut).join(' ')]
      if(place.name.endsWith(' Club')&&measure(place.name)>projection.k*11)rows.unshift(wrapped)
      else rows.push(wrapped)
    }
    for(const lines of rows){
      const w=Math.max(...lines.map(measure))/2+3
      const a=x-w,b=y+size*.56,c=x+w,d=b+line*lines.length+3
      if(a<left||c>right||d>bottom)continue
      if(taken.some(([l,t,r,f])=>a<r&&l<c&&b<f&&t<d))continue
      taken.push([a,b,c,d])
      entry.label=lines.join('\n')
      break
    }
  }
  return entries
}

export function drawMapTrail(ctx,projection,route,floor,pose){
  if(!route?.points.length)return
  const {X,Y}=projection
  ctx.save()
  ctx.beginPath()
  let join=false
  for(let i=route.i-1;i<route.points.length;i++){
    const point=i<route.i?pose:route.points[i]
    const here=Math.abs(point.y-floor.center[1])<2.25
    if(here){
      if(join)ctx.lineTo(X(point.x),Y(point.z))
      else ctx.moveTo(X(point.x),Y(point.z))
    }
    join=here
  }
  ctx.lineCap=ctx.lineJoin='round'
  const weight=Math.max(3,Math.min(6,innerHeight/180))
  ctx.strokeStyle='#fffdfa';ctx.lineWidth=weight+3;ctx.stroke()
  ctx.strokeStyle='#ae1457';ctx.lineWidth=weight;ctx.stroke()
  ctx.restore()
}

export function mapPins(chart,choose){
  const panel=document.createElement('div')
  panel.className='mapDestinations'
  panel.setAttribute('role','group')
  panel.setAttribute('aria-label','Destinations')
  chart.append(panel)
  const buttons=new Map()
  const measure=document.createElement('canvas').getContext('2d')
  function button(place){
    const b=document.createElement('button')
    b.className='mapDestination'
    b.type='button'
    b.setAttribute('aria-label',place.name)
    const image=document.createElement('canvas')
    image.width=image.height=96
    image.setAttribute('aria-hidden','true')
    const ctx=image.getContext('2d')
    ctx.lineJoin=ctx.lineCap='round'
    drawPlace(ctx,place,48,48,3.6)
    b.append(image,document.createElement('span'))
    // Pointer taps go through the gesture recognizer so a pan or pinch can
    // begin over a pin. Native keyboard and assistive clicks work separately.
    b.onclick=e=>{if(!e.detail)choose(place)}
    b.place=place
    panel.append(b)
    buttons.set(place,b)
    return b
  }
  let previous=[]
  function sync(places,projection,selected,family){
    const {left,right,top,bottom,k}=projection
    panel.style.clipPath='inset('+top+'px '+(innerWidth-right)+'px '+(innerHeight-bottom)+'px '+left+'px)'
    const size=Math.min(32,Math.max(16,Math.min(k*4.3,innerHeight*.038)))
    const font=Math.max(15,size*.92)
    panel.style.setProperty('--mark',size+'px')
    panel.style.setProperty('--caption',font+'px')
    panel.style.setProperty('--place-face',family??'system-ui')
    measure.font=font+'px '+(family??'system-ui')
    const entries=mapLabels(places,projection,size,text=>measure.measureText(text).width)
    const visible=new Set(entries.map(e=>e.place))
    for(const b of previous)if(!visible.has(b.place))b.hidden=true
    previous=[]
    for(const {place,x,y,label} of entries){
      const b=buttons.get(place)??button(place)
      previous.push(b)
      b.hidden=false
      b.style.left=x+'px'
      b.style.top=y+'px'
      b.setAttribute('aria-pressed',String(selected===place))
      b.classList.toggle('iconOnly',!label)
      const caption=label||place.name
      if(b.lastChild.textContent!==caption)b.lastChild.textContent=caption
    }
  }
  return {sync,hide(){for(const b of previous)b.hidden=true}}
}
