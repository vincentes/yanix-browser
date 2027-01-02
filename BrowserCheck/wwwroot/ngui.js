// Renderer for the recovered NGUI components. Layout, visibility and text
// are taken from the same component references that the CIL controller sees.
import {touchReplacesFooter} from './touch-menus.js'
import {touchCalendar} from './ngui-calendar.js'
import {padMode} from './controller.js'
import {theme,art} from './skin.js'
import {liveStoryPanel,attachStoryPanel} from './story-panel.js'
import {schoolLoading,loadingGuide,selectGuide,loadingFrame,drawTouchGuide} from './story-loading.js'
import {projectedControl,collectControls,pointedSleeve} from './ngui-pointer.js'
import * as T from './vendor/three.module.min.js'
import {decodeImages} from './bitmaps.js'
const banks=new Map()
const keys={A:'E_Key',B:'Q_Key',X:'F_Key',Y:'R_Key',LB:'Shift_Key',RB:'Ctrl_Key'}
let current
function color(v){return 'rgba('+v.slice(0,3).map(c=>Math.round(255*c)).join(',')+','+(v[3]??1)+')'}
function bank(get,scene){
  if(!banks.has(scene)){
    const pending=load(get,scene).catch(e=>{
      if(banks.get(scene)===pending)banks.delete(scene)
      throw e
    })
    banks.set(scene,pending)
  }
  return banks.get(scene)
}
// A closed title or calendar bank can otherwise survive every school day.
export function releasePanels(scene){
  for(const [name,pending] of banks){
    if(name===scene||name.startsWith(scene+'/')||name==='LoadingScene'&&scene==='SchoolScene')continue
    banks.delete(name)
    pending.then(loaded=>{
      loaded.closed=true
      loaded.decoded.forEach(image=>image.close())
      loaded.faces.forEach(font=>document.fonts.delete(font))
      loaded.tint.forEach(canvas=>{canvas.width=canvas.height=0})
      loaded.images.clear()
      loaded.tint.clear()
    },()=>{})
  }
}
async function load(get,scene){
  const raw=await(await get('panels/'+scene)).arrayBuffer()
  const n=new DataView(raw).getUint32(0,true)
  const meta=JSON.parse(new TextDecoder().decode(new Uint8Array(raw,4,n)))
  const bytes=([at,size])=>new Uint8Array(raw,4+n+at,size)
  const fonts=new Map()
  const faces=await Promise.all(Object.entries(meta.fonts).map(async([id,ref])=>{
    const name='gui'+scene.replace(/\W/g,'')+id
    fonts.set(id,name)
    return new FontFace(name,bytes(ref)).load()
  }))
  const ids=Object.keys(meta.images)
  const decoded=await decodeImages(Object.values(meta.images),bytes)
  const images=new Map(ids.map((key,i)=>[key,decoded[i]]))
  faces.forEach(font=>document.fonts.add(font))
  return {images,decoded,fonts,faces,borders:meta.borders,tint:new Map()}
}
// Mount a recovered interface within an already running world.
export async function scenePanel(get,scene,definition,canvas,send){
  const record={scene,canvas,bank:await bank(get,scene),send,hits:[]}
  return {
    async loadGroup(name){
      const extra=await bank(get,scene+'/'+name)
      if(record.bank.closed||extra.closed)return
      for(const [id,image] of extra.images)record.bank.images.set(id,image)
    },
    async picture(ref,signal){
      const {images}=record.bank
      if(!ref||images.has(ref))return
      const path=ref.startsWith('portrait/')?ref:'art/'+scene+'/'+ref
      const response=await get(path,signal)
      const image=await createImageBitmap(await response.blob())
      if(signal.aborted||record.bank.closed||images.has(ref))image.close()
      else images.set(ref,image)
    },
    has(ref){return record.bank.images.has(ref)},
    image(ref,color=[1,1,1]){return tint(record.bank,ref,color)},
    paint(s,snapshot,bindings={}){
      record.s=s
      record.bindings=bindings
      record.entries=compose(definition,snapshot,s)
      draw(record)
      canvas.dataset.widgets=record.entries.length
    },
    hit(event){return underPointer(record,event)}
  }
}
export function loadingPanel(view,definition,call,get){
  schoolLoading({view,definition,call,get,bank,compose,draw})
}
export function preloadPanels(get,...names){for(const name of names)bank(get,name).catch(console.warn)}
function tint(bank,key,c){
  const src=bank.images.get(key)
  if(!src||c.slice(0,3).every(v=>v===1))return src
  const id=key+c.slice(0,3).join('/')
  if(bank.tint.has(id))return bank.tint.get(id)
  const canvas=document.createElement('canvas')
  const w=canvas.width=src.width,h=canvas.height=src.height
  const ctx=canvas.getContext('2d')
  ctx.drawImage(src,0,0)
  ctx.globalCompositeOperation='multiply'
  ctx.fillStyle=color([...c.slice(0,3),1])
  ctx.fillRect(0,0,w,h)
  ctx.globalCompositeOperation='destination-in'
  ctx.drawImage(src,0,0)
  if(bank.tint.size<96)bank.tint.set(id,canvas)
  return canvas
}
function nineSlice(ctx,img,[l,t,r,b],w,h,center){
  const sx=[0,l,img.width-r,img.width],sy=[0,t,img.height-b,img.height]
  const dx=[0,l,w-r,w],dy=[0,t,h-b,h]
  if(l+r>w||t+b>h){ctx.drawImage(img,0,0,w,h);return}
  for(let y=0;y<3;y++)for(let x=0;x<3;x++){
    const sw=sx[x+1]-sx[x],sh=sy[y+1]-sy[y]
    if((x===1&&y===1&&!center)||dx[x]===dx[x+1]||dy[y]===dy[y+1])continue
    ctx.drawImage(img,sx[x],sy[y],Math.max(1,sw),Math.max(1,sh),dx[x],dy[y],dx[x+1]-dx[x],dy[y+1]-dy[y])
  }
}
function fillMask(ctx,{w,h,fill,fillDir,invert}){
  ctx.beginPath()
  if(fillDir>=2&&fill>0){
    // NGUI cuts normalized quadrants from the lower-left, bottom centre
    // or centre pivot. Map them through the sprite's actual aspect ratio.
    const quarter=Math.PI/2
    const [x,y,rx,ry,start,span]=fillDir===4?[.5,.5,.5,.5,-1,-4]:
      fillDir===3?[.5,1,.5,1,-2,2]:[0,1,1,1,0,-1]
    const angle=(start+(invert?span:0))*quarter
    const sweep=(invert?-span:span)*quarter*fill
    ctx.save()
    ctx.translate(x*w,y*h)
    ctx.scale(rx*w,ry*h)
    ctx.moveTo(0,0)
    ctx.arc(0,0,Math.SQRT2,angle,angle+sweep,sweep<0)
    ctx.closePath()
    ctx.restore()
  }else if(fillDir===1)ctx.rect(0,invert?0:h*(1-fill),w,h*fill)
  else ctx.rect(invert?w*(1-fill):0,0,w*fill,h)
  ctx.clip()
}
// Match the HTML keycaps within canvas menus, retaining the original hit areas.
function keycap(ctx,symbol,x,y,width,height){
  ctx.save()
  const rise=height*.11
  function face(top,color){
    ctx.fillStyle=color
    ctx.beginPath()
    ctx.roundRect(x,top,width,height-rise,height*.19)
    ctx.fill()
    ctx.strokeStyle='#19192166'
    ctx.lineWidth=height*.035
    ctx.stroke()
  }
  face(y+rise,'#acaeb6')
  face(y,'#fbfbfd')
  ctx.fillStyle='#191921'
  ctx.font='bold '+height*.56+'px Arial'
  ctx.textBaseline='middle'
  ctx.textAlign='center'
  ctx.fillText(symbol,x+width/2,y+height*.48,width*.84)
  ctx.restore()
}
const keySymbols={E_Key:'E',Q_Key:'Q',F_Key:'F',R_Key:'R',Shift_Key:'Shift',Ctrl_Key:'Ctrl',UpDown_Keys:'↑↓',LeftRight_Keys:'←→'}
function sprite(ctx,w,bank){
  const name=w.gamepad||padMode()&&bank.images.has(w.atlas+'/'+w.sprite)?w.sprite:keys[w.sprite]??w.sprite
  if(w.atlas&&!w.original&&Object.hasOwn(keySymbols,name)){
    const width=w.w*.92,height=Math.min(w.h*.92,width)
    keycap(ctx,keySymbols[name],(w.w-width)/2,(w.h-height)/2,width,height)
    return
  }
  const id=w.atlas?w.atlas+'/'+name:w.texture
  if(!id)return
  const image=tint(bank,id,w.c)
  if(!image)return
  if(w.type===3&&w.fill<1)fillMask(ctx,w)
  if(w.flip&1){ctx.translate(w.w,0);ctx.scale(-1,1)}
  if(w.flip&2){ctx.translate(0,w.h);ctx.scale(1,-1)}
  if(w.type===1&&bank.borders[id]?.some(x=>x)){
    nineSlice(ctx,image,bank.borders[id],w.w,w.h,w.fillCenter)
  }else{
    if(w.uv){
      const [x,y,width,height]=w.uv
      ctx.drawImage(image,x*image.width,(1-y-height)*image.height,width*image.width,height*image.height,0,0,w.w,w.h)
    }else ctx.drawImage(image,0,0,w.w,w.h)
  }
}
const markup=/\[(?:[a-f0-9]{6}(?:[a-f0-9]{2})?|[-]|\/?(?:b|c|i|s|u|sub|sup|url[^\]]*))\]/ig
function label(ctx,w,bank,measure){
  if(!w.text)return
  const source=(w.format?w.text.replace(markup,''):w.text).replaceAll('\r','')
  let size=w.size||16
  const family=bank.fonts.get(w.font)??'Arial'
  const style=(w.style&1?'bold ':'')+(w.style&2?'italic ':'')
  ctx.textBaseline='alphabetic'
  ctx.lineJoin='round'
  let lines,lh
  const free=w.overflow===2
  let maxLines=w.maxLines||Infinity
  function format(){
    ctx.font=style+size+'px '+family
    ctx.letterSpacing=w.spacing[0]+'px'
    lh=size+w.spacing[1]
    lines=[]
    for(const row of source.split('\n')){
      if(free||ctx.measureText(row).width<=w.w+1||maxLines===1){lines.push(row);continue}
      let start=''
      for(const word of row.split(' ')){
        const next=start?start+' '+word:word
        if(start&&ctx.measureText(next).width>w.w+1){lines.push(start);start=word}
        else start=next
      }
      lines.push(start)
    }
  }
  format()
  if(w.overflow===0){
    while(size>6&&(lines.length>maxLines||lh*lines.length>w.h+1||lines.some(s=>ctx.measureText(s).width>w.w+1))){
      size--
      format()
    }
  }
  if(lines.length>maxLines)lines.length=maxLines
  const horizontal=w.align>0&&w.align<4?w.align-1:w.pivot%3
  const vertical=Math.floor(w.pivot/3)
  ctx.textAlign=['left','center','right'][horizontal]||'center'
  const x=w.w*horizontal/2
  const metrics=ctx.measureText('Hg')
  const baseline=(metrics.actualBoundingBoxAscent-metrics.actualBoundingBoxDescent)/2
  const start=(w.h-lh*lines.length)*vertical/2+lh*.5+baseline
  lines.forEach((line,i)=>{
    const y=start+i*lh
    if(w.effect){
      // UILabel.ApplyShadow draws the glyph mesh again at each offset.
      const [dx,dy]=w.offset
      ctx.fillStyle=color(w.ink)
      ctx.fillText(line,x+dx,y+dy)
      if(w.effect>1){
        ctx.fillText(line,x-dx,y-dy)
        ctx.fillText(line,x+dx,y-dy)
        ctx.fillText(line,x-dx,y+dy)
      }
      if(w.effect===3){
        ctx.fillText(line,x+dx,y)
        ctx.fillText(line,x-dx,y)
        ctx.fillText(line,x,y+dy)
        ctx.fillText(line,x,y-dy)
      }
    }
    if(w.gradient){
      const g=ctx.createLinearGradient(x,y-size*.76,x,y)
      g.addColorStop(0,color(w.gradient[0]));g.addColorStop(1,color(w.gradient[1]))
      ctx.fillStyle=g
    }else ctx.fillStyle=color([...w.c.slice(0,3),1])
    ctx.fillText(line,x,y)
  })
  if(measure&&lines.length===1){
    const width=ctx.measureText(lines[0]).width
    return {x:x-width*horizontal/2,y:start-baseline-lh/2,w:width,h:lh}
  }
}
const titleGroups={0:'Congratulations',3:'Files',4:'Checklist',5:'Sponsors',6:'Settings',7:'Extras'}
function compose(definition,snapshot,s){
  if(s.scene==='LoadingScene'){
    s.guide=loadingGuide()
    selectGuide(definition.nodes,snapshot,s.guide)
  }
  const tree=new Map(),list=[],rows=new Map()
  const title=s.scene==='NewTitleScene'
  for(let i=0;i<definition.nodes.length;i++){
    const row=definition.nodes[i],v=snapshot[i]
    if(row.t!==v?.t)throw Error('Interface revision mismatch')
    if(title&&row.tag!==titleGroups[s.phase])continue
    if(s.scene==='HomeScene'&&row.t===23753)continue
    if(s.scene==='WeekSelectScene'&&row.tag==='Stats'&&s.mode==='week')continue
    if(s.scene==='MissionModeScene'&&row.t===3496)continue
    rows.set(row.t,{row,v})
  }
  function visit(id){
    if(tree.has(id))return tree.get(id)
    const pair=rows.get(id)
    if(!pair?.v.active)return
    tree.set(id,null)
    const {row,v}=pair
    const up=v.parent??row.parent
    const parent=visit(up)
    if(up&&!parent)return
    if(up&&v.widgets.length===1&&row.widgets[0].kind==='UILabel'){
      // Keyboard keycaps include the glyph. Suppress the old duplicate
      // child label without hiding standalone prompts or captions.
      const button=rows.get(up)?.v.widgets[0]?.sprite
      const symbol=keySymbols[keys[button]??button]
      if(symbol&&v.widgets[0].text?.trim()===symbol)return
    }
    const m=new T.Matrix4().compose(new T.Vector3(...v.p),new T.Quaternion(...(v.r??row.r)),new T.Vector3(...v.s))
    if(parent)m.premultiply(parent.m)
    else if(s.scene==='HomeScene'&&id===22530)m.premultiply(new T.Matrix4().makeScale(1/.389,1/.389,1/.389))
    else if(title||s.scene==='HomeScene'&&row.tag!=='Scheme')m.premultiply(new T.Matrix4().makeScale(.001,.001,.001))
    const node={m,name:row.name,tag:row.tag,id:row.t,student:row.student,parent,alpha:parent?.alpha??1,depth:parent?.depth??0,clip:parent?.clip}
    tree.set(id,node)
    for(let j=0;j<row.widgets.length;j++){
      const widget={...row.widgets[j],...v.widgets[j]}
      const alpha=widget.enabled?widget.c[3]:0
      if(widget.kind==='UIPanel'){
        node.alpha*=alpha
        node.depth=widget.z
        if(widget.clip)node.clip={node,range:widget.clip,outer:node.clip}
      }else if(widget.kind!=='UIRoot'){
        // Disabling a background suppresses its drawing. Its IRect opacity
        // still reaches child labels when the controller fades it out.
        node.alpha*=widget.c[3]
        if(!alpha||node.alpha<.001||!widget.w||!widget.h)continue
        if(widget.kind==='UISprite'&&!widget.sprite)continue
        list.push({widget,node,order:node.depth*10000+widget.z})
      }
    }
    return node
  }
  for(const id of rows.keys())visit(id)
  const layer={UISprite:0,UITexture:1,UILabel:2}
  return list.sort((a,b)=>a.order-b.order||layer[a.widget.kind]-layer[b.widget.kind])
}
function projection(s,width,height,frame){
  // Fit a whole panel to a narrow touch viewport instead of stretching
  // the vertical axis. The school HUD positions each corner independently.
  const tall=width<height&&document.documentElement.classList.contains('touchEnabled')
  const fit=Math.min(1,width/height*9/16)
  const xFit=frame?frame.sx/frame.sy:tall?1:fit
  const scale=frame?frame.sy*1000:(tall?fit:1)*height*(s.scene==='YancordScene'?.5:Math.sqrt(3)/2)
  // The congratulations panel is a child of the UI camera. File and
  // settings panels are anchored to the courtyard instead.
  const title=s.scene==='NewTitleScene'&&!s.congratulations
  const cam=new T.Vector3(...(title?s.camera:[0,0,0]))
  const forward=title?new T.Vector3(...s.lookAt).sub(cam).normalize():new T.Vector3(0,0,1)
  const right=new T.Vector3(0,1,0).cross(forward).normalize()
  const up=forward.clone().cross(right)
  return node=>{
    const t=node.m
    const delta=new T.Vector3().setFromMatrixPosition(t).sub(cam)
    const depth=title?delta.dot(forward):1
    if(depth<.001)return
    const f=scale/depth
    const a=new T.Vector3().setFromMatrixColumn(t,0)
    const b=new T.Vector3().setFromMatrixColumn(t,1)
    const x=width/2+f*xFit*delta.dot(right)+(frame?.x??0)
    const y=height/2-f*delta.dot(up)+(frame?.y??0)
    return [f*xFit*a.dot(right),-f*a.dot(up),-f*xFit*b.dot(right),f*b.dot(up),x,y]
  }
}
function draw(record){
  const {s,scene,bank,canvas,entries,send,bindings}=record
  if(!canvas.isConnected)return
  const width=innerWidth,height=innerHeight,dpr=Math.min(devicePixelRatio,2)
  const ctx=canvas.getContext('2d')
  const w=Math.round(width*dpr),h=Math.round(height*dpr)
  if(scene==='CalendarScene'&&canvas.width===w&&canvas.height===h){
    ctx.setTransform(1,0,0,1,0,0)
    ctx.globalAlpha=1
  }else{
    canvas.width=w
    canvas.height=h
  }
  let frame=record.hudFrame
  if(scene==='LoadingScene'){
    canvas.dataset.guide=s.guide
    frame=loadingFrame(s.guide,width,height)
  }
  const title=scene==='NewTitleScene'
  const directFooter=document.documentElement.classList.contains('simpleTouch')&&
    document.getElementById('view')?.dataset.touchBar&&scene===s.scene
  if(directFooter&&scene==='HomeScene'&&s.tag==='Scheme'){
    const rail=Math.max(54,document.querySelector('.touchRail')?.offsetHeight??0)
    const size=Math.min(width*.48,height*.866,Math.max(1,height-rail-16))
    frame={sx:size/1000,sy:size/1000,y:size*.05-rail/2}
  }
  const fitCalendar=directFooter&&scene==='CalendarScene'?
    touchCalendar(s,width,height,document.querySelector('.touchRail')?.offsetHeight??0):null
  const project=projection(s,width,height,frame)
  const hits=record.hits=[]
  const controls=[],interactive=Object.keys(bindings??{}).length>0
  if(scene==='CalendarScene'){
    canvas.dataset.motion=s.calendarMotion?'playing':'idle'
    canvas.dataset.day=s.day
    const gradient=ctx.createRadialGradient(width*.5*dpr,height*.5*dpr,0,width*.5*dpr,height*.5*dpr,width*.65*dpr)
    gradient.addColorStop(0,s.era?'#0000bf':'#ffcaff')
    gradient.addColorStop(1,s.era?'#000085':'#ef9bef')
    ctx.fillStyle=gradient;ctx.fillRect(0,0,canvas.width,canvas.height)
  }
  if(scene==='ResolutionScene'){ctx.fillStyle='#ffc0ff';ctx.fillRect(0,0,canvas.width,canvas.height)}
  for(const {node,widget} of entries){
    const footer=(directFooter||scene==='CalendarScene')&&touchReplacesFooter(scene,node)
    if(footer&&(directFooter||widget.kind==='UISprite'))continue
    const w={...widget}
    const transform=project(node)
    if(!transform||fitCalendar&&!fitCalendar(node,w,transform))continue
    const [a,b,c,d,x,y]=transform
    const sx=Math.hypot(a,b),sy=Math.hypot(c,d)
    if(sx<.0001||sy<.0001)continue
    ctx.save()
    if(scene==='HomeScene'&&s.tag==='Internet'){
      const k=height*Math.sqrt(3)/2*.384/.389*.001
      ctx.setTransform(dpr,0,0,dpr,0,0)
      ctx.beginPath()
      ctx.rect(width/2-909*k,height/2-481*k,1818*k,962*k)
      ctx.clip()
    }
    for(let clip=node.clip;clip;clip=clip.outer){
      const [xc,yc,wc,hc]=clip.range
      ctx.setTransform(...project(clip.node).map(n=>n*dpr))
      ctx.beginPath()
      ctx.rect(xc-wc/2,-yc-hc/2,wc,hc)
      ctx.clip()
    }
    if(footer&&scene==='CalendarScene')transform[4]-=32*sx
    if(scene==='CalendarScene'&&node.name==='DayName'&&w.pivot===0){
      w.pivot=4
      transform[5]-=175*sy
    }
    ctx.setTransform(...transform.map(n=>n*dpr))
    const ox=-w.w*(w.pivot%3)/2,oy=-w.h*Math.floor(w.pivot/3)/2
    ctx.translate(ox,oy)
    ctx.globalAlpha=Math.min(1,Math.max(0,node.alpha))
    let text
    if(w.kind==='UILabel')text=label(ctx,w,bank,interactive)
    else sprite(ctx,w,bank)
    ctx.restore()
    if(record.hit&&s.page!=='Students'){
      const action=record.hit(node,w)
      if(action)hits.push({action,x:x+a*(ox+w.w/2)+c*(oy+w.h/2),y:y+b*(ox+w.w/2)+d*(oy+w.h/2),
        rx:(Math.abs(a*w.w)+Math.abs(c*w.h))*.5,ry:(Math.abs(b*w.w)+Math.abs(d*w.h))*.5,node,exact:true})
    }
    if(scene==='HomeScene'&&s.page==='Students'&&node.name==='Portrait'&&node.id<0){
      const index=Math.floor(-node.id/100000)-1,old=(s.homePhone?s.student:s.selected)-1
      const dx=index%5-old%5,dy=Math.floor(index/5)-Math.floor(old/5)
      const action=()=>send(...Array(Math.abs(dx)).fill(dx>0?'Right':'Left'),...Array(Math.abs(dy)).fill(dy>0?'Down':'Up'),'A')
      hits.push({action,x:x+(ox+w.w/2)*sx,y:y+(oy+w.h/2)*sy,rx:w.w*sx*.5,ry:w.h*sy*.5,node,exact:true})
    }
    if(scene==='HomeScene'&&w.kind==='UILabel'){
      const choice=node.name.match(/^Option\s*(\d+)$/)
      if(choice){
        const n=Number(choice[1])-s.selected
        const action=()=>send(...Array(Math.abs(n)).fill(n>0?'Down':'Up'),...s.tag==='PartTime'?[]:['A'])
        hits.push({action,x:x+(ox+w.w/2)*sx,y:y+(oy+w.h/2)*sy,rx:w.w*sx*.5,ry:w.h*sy*.45,node,exact:true})
      }
    }
    if(interactive&&(node.id>=0||node.student!=null))projectedControl(controls,node,w,transform,ox,oy,text,project)
  }
  if(scene==='LoadingScene'&&s.guide==='Touch')drawTouchGuide(ctx,s.darkLoading,frame,dpr)
  collectControls(record,controls,keys)
  if(title&&s.phase===4&&controls.some(item=>item.node.name.startsWith('ConfirmBlock')))return
  if(directFooter&&(scene==='WalkToSchoolScene'||scene==='HomeScene'&&s.tag==='Scheme'))return
  if(title||scene==='MissionModeScene'||scene==='WalkToSchoolScene'||scene==='CustomModeScene'||scene==='HomeScene'&&s.prompts?.some(Boolean))drawPrompts(record,ctx,dpr)
}
function drawPrompts({s,bindings,hits},ctx,dpr){
  if(s.newGame||s.deleting||s.prompts&&s.prompts.length===0)return
  const k=Math.min(innerWidth/1280,innerHeight/720)
  const w=innerWidth/k,h=innerHeight/k
  const y=h-theme.barHeight/2
  ctx.setTransform(k*dpr,0,0,k*dpr,0,0)
  const labelsOnly=s.scene==='NewTitleScene'||s.scene==='HomeScene'&&s.tag==='Scheme'
  if(!labelsOnly){
    ctx.fillStyle='#120f1beb'
    ctx.fillRect(0,h-theme.barHeight,w,theme.barHeight)
  }
  const names=s.prompts||({
    3:[s.challenge?'Enable/Disable':'New Game','Go Back','','','Change Selection',s.difficulty?'Change Difficulty':''],
    4:['View Image','Go Back','Reset Progress','','Change Selection','Change Selection'],
    5:['','Go Back','','','Change Selection','Change Selection'],
    6:['Make Selection','Back','','','Change Selection'],
    7:['Make Selection','Back','','','Change Selection']
  }[s.phase]||[])
  ctx.textAlign='left'
  ctx.textBaseline='middle'
  let x=24
  const custom=s.scene==='CustomModeScene'
  const letters=s.controlKeys??(padMode()?['A','B','X','Y','↕','↔',custom?'Back':'LB']:['E','Q','F','R','↕','↔',custom?'Space':'Shift'])
  for(let i=0;i<letters.length;i++){
    if(!names[i])continue
    if(s.scene==='MissionModeScene'&&s.phase===2&&i!==0&&i!==4)continue
    const key=['A','B','X','Y','Down','Right','LB'][i]
    const arrow=i===4||i===5
    if(labelsOnly&&(arrow||!bindings[key]||names[i]==='Make Selection'))continue
    if(i===5&&names[4]===names[5])continue
    if(i===6)x=custom?650:620
    if(arrow)x=w-(i===4&&names[5]&&names[5]!==names[4]?425:220)
    const start=x
    const symbol=i===4&&names[5]===names[4]?'↕↔':letters[i]
    const width=i===6?56:symbol.length>1?38:24
    if(labelsOnly){
      ctx.font='25px menuFont'
      ctx.lineJoin='round'
      ctx.lineWidth=3
      ctx.strokeStyle='#3b1433'
      ctx.strokeText(names[i],x,y+1)
    }else{
      keycap(ctx,symbol,x,y-12,width,24)
      x+=width+8
      ctx.font='22px menuFont'
    }
    ctx.fillStyle='white'
    ctx.fillText(names[i],x,y+1)
    x+=ctx.measureText(names[i]).width+24
    if(bindings[key])hits.push({key,x:(x+start-24)*k/2,y:y*k,rx:(x-start-6)*k/2,ry:k*15})
  }
}
function underPointer(record,e){
  const {hits}=record
  let best=Infinity,action
  for(const h of hits){
    const dx=Math.abs(h.x-e.clientX),dy=Math.abs(h.y-e.clientY)
    const d=Math.hypot(dx,dy*3)
    if(dx<=h.rx&&dy<=h.ry&&d<best){action=h;best=d}
  }
  return action??pointedSleeve(record,e)
}
export function drawPortraits(record,get,valid){
  const loaded=record.bank
  const portraits=record.entries.map(e=>e.widget.texture).filter(id=>id?.startsWith('portrait/')&&!loaded.images.has(id))
  if(portraits.length)Promise.all([...new Set(portraits)].map(async id=>{
    const blob=await (await get(id)).blob()
    const face=await createImageBitmap(blob)
    if(loaded.closed||loaded.images.has(id))face.close()
    else loaded.images.set(id,face)
  })).then(()=>{if(valid())draw(record)}).catch(e=>console.warn('Portrait unavailable',e))
}
export function closePanel(){
  current?.canvas.remove()
  current=null
  document.querySelector('#player').classList.remove('guiScene','guiLoading')
}
export function presentPanel({view,bar,s,get,call,definition,bindings,send,guard}){
  if(!definition||s.next)return
  if(liveStoryPanel(s)){
    if(!current?.live||current.scene!==s.scene||current.s?.chapter!==s.chapter){
      closePanel()
      current=attachStoryPanel({s,view,definition,call,get,send,guard,compose,draw,bank,underPointer,closePanel,active:r=>r===current})
    }
    current.update(s,bindings)
    return
  }
  if(s.scene==='MissionModeScene'&&s.phase===7)return
  if(current?.scene===s.scene&&current.bank&&
     (s.scene==='CalendarScene'||s.scene==='MissionModeScene'&&s.voiced&&current.s.voiced)){
    current.s=s
    current.entries=compose(definition,call('Panel'),s)
    draw(current)
    return
  }
  if(!['NewTitleScene','ResolutionScene','SenpaiScene','CalendarScene','WelcomeScene','SponsorScene','OsanaWarningScene','MissionModeScene','WeekSelectScene','DiscordScene'].includes(s.scene))return
  if(s.scene==='NewTitleScene'&&(!titleGroups[s.phase]||s.phase===0&&!s.congratulations||s.phase===3&&!(s.deleting||s.difficulty||s.challenge||s.newGame)))return
  closePanel()
  const host=document.querySelector('#player')
  const canvas=document.createElement('canvas')
  canvas.className='gamePanel'
  canvas.dataset.scene=s.scene
  canvas.setAttribute('aria-hidden','true')
  const snapshot=call('Panel')
  const entries=compose(definition,snapshot,s)
  if(!entries.length)return
  const record=current={s,scene:s.scene,canvas,entries,send,bindings,hits:[]}
  host.classList.add('guiLoading')
  const key=definition.groups?s.scene+'/'+titleGroups[s.phase]:s.scene
  bank(get,key).then(loaded=>{
    if(record!==current)return
    record.bank=loaded
    host.classList.remove('guiLoading')
    host.classList.add('guiScene')
    view.before(canvas)
    canvas.onpointermove=e=>canvas.style.cursor=underPointer(record,e)?'pointer':'default'
    canvas.onclick=e=>{
      const hit=underPointer(record,e)
      if(hit)guard(hit.action??bindings[hit.key])
    }
    draw(record)
    if(s.scene==='NewTitleScene'&&s.phase===4&&!s.zoom&&record.hits.some(hit=>hit.node?.name.startsWith('Icon ('))){
      canvas.onwheel=e=>{
        if(e.ctrlKey||e.metaKey||!e.deltaY)return
        const key=e.deltaY>0?'Down':'Up'
        if(!bindings[key])return
        e.preventDefault()
        guard(bindings[key])
      }
    }
    drawPortraits(record,get,()=>current===record)
    canvas.dataset.widgets=entries.length
  }).catch(e=>{
    if(record!==current)return
    console.error('Original interface',e)
    closePanel()
  })
}
for(const event of ['resize','controlschemechange'])window.addEventListener(event,()=>{if(current?.bank)draw(current)})

export {bank,compose,draw,underPointer,label,sprite,tint,drawPrompts}
