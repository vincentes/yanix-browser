// The local game's HUD and title art. All images and fonts stay scoped to this session.
import * as T from './vendor/three.module.min.js'
import {titleFrame,titleZoom} from './title-camera.js'

export const art=Object.create(null)
export const theme={clockTop:19,clockRight:19,saveTitle:'Save files',emptyTitle:'New game',emptyHint:'Start a new story in this slot',saveScale:1,saveRight:72,saveOffsetY:0,saveGap:14,headingSize:21,statSize:14,accent:'#ae295e',ink:'#2a2235',muted:'#64576f',shade:.92,cardSpacing:195,cardElevation:8,cardBottom:133,switchSeconds:.2,barHeight:36,bloom:.33}
const defaults={...theme}
const limits={clockTop:[0,120],clockRight:[0,160],saveScale:[.75,1.12],saveRight:[20,200],saveOffsetY:[-90,90],saveGap:[4,40],headingSize:[15,26],statSize:[11,18],shade:[0,1],cardSpacing:[186,250],cardElevation:[0,30],cardBottom:[119,210],switchSeconds:[.05,1],barHeight:[29,56],bloom:[0,2]}
const patch='rail left0 left1 right0 right1 newKeys customKeys loadKeys'.split(' ')
let previous,layout,themeSource,loading=false
let scale=1,width=1280,height=720
function resize(){
  scale=Math.min(innerWidth/1280,innerHeight/720)
  width=innerWidth/scale
  height=innerHeight/scale
  const style=document.documentElement.style
  style.setProperty('--game-unit',scale)
  style.setProperty('--clock-top',theme.clockTop+'px')
  style.setProperty('--clock-right',theme.clockRight+'px')
  layout?.()
}
async function readTheme(get){
  if(loading)return
  loading=true
  try{
    const raw=await (await get('theme')).text()
    if(raw===themeSource)return
    const update={...defaults}
    for(let line of raw.split(/\r?\n/)){
      line=line.trim()
      if(!line||line.startsWith('#'))continue
      const i=line.indexOf('='),key=line.slice(0,i).trim(),v=line.slice(i+1).trim()
      if(i<1||!v||!Object.hasOwn(update,key))throw Error('Unrecognized theme setting')
      if(limits[key]){
        const [min,max]=limits[key]
        if(!(Number(v)>=min&&Number(v)<=max))throw Error('Invalid '+key)
        update[key]=Number(v)
      }else{
        if(['ink','muted','accent'].includes(key)&&!/^#[0-9a-f]{6}$/i.test(v))throw Error('Invalid '+key)
        update[key]=v
      }
    }
    Object.assign(theme,update)
    themeSource=raw
    resize()
  }catch(e){console.warn('Kept previous display theme',e.message)}
  finally{loading=false}
}
async function readUI(get){
  const packet=await (await get('interface')).arrayBuffer()
  const n=new DataView(packet).getUint32(0,true)
  const table=JSON.parse(new TextDecoder().decode(new Uint8Array(packet,4,n)))
  await Promise.all(Object.entries(table).map(async ([id,[offset,len]])=>{
    const bytes=new Uint8Array(packet,4+n+offset,len)
    if(id.endsWith('Font')){
      const face=new FontFace(id,bytes)
      await face.load()
      document.fonts.add(face)
    }else art[id]=URL.createObjectURL(new Blob([bytes],{type:'image/png'}))
  }))
}
async function readArt(get){
  const old=patch.map(k=>art[k])
  const images=await Promise.all(patch.map(async k=>await(await get(k)).blob()))
  images.forEach((file,i)=>art[patch[i]]=URL.createObjectURL(file))
  layout?.()
  old.filter(Boolean).forEach(u=>URL.revokeObjectURL(u))
}
let requestPortraits
export async function loadSkin(get){
  let pending=false
  requestPortraits=()=>{
    if(pending||art.BloodyAyano)return
    pending=true
    Promise.all(['BloodyAyano','BloodyRyoba'].map(async key=>(await get('title/'+key)).blob()))
      .then(([ayano,ryoba])=>{
        art.BloodyAyano=URL.createObjectURL(ayano)
        art.BloodyRyoba=URL.createObjectURL(ryoba)
        layout?.()
      })
      .catch(e=>console.warn('Alternate portraits unavailable',e))
      .finally(()=>{pending=false})
  }
  resize()
  window.addEventListener('resize',resize)
  await Promise.all([readTheme(get),readUI(get),readArt(get)])
  const hot=()=>['NewTitleScene','HomeScene'].includes(document.querySelector('#view').dataset.scene)
  window.addEventListener('keydown',e=>{
    if(e.code!=='F5'||!hot())return
    e.preventDefault()
    readTheme(get)
    readArt(get).catch(e=>console.warn(e))
  })
  setInterval(()=>{if(!document.hidden&&hot())readTheme(get)},650)
}
const px=x=>x+'px'
function place(el,x,y,w,h){
  Object.assign(el.style,{position:'absolute',left:px(x),top:px(y),width:px(w),height:px(h)})
  return el
}
function sprite(parent,id,x,y,w,h,alt=''){
  const im=place(new Image(),x,y,w,h)
  im.src=art[id];im.alt=alt;im.draggable=false
  parent.append(im)
  return im
}
function part(parent,cls,x,y,w,h){
  const div=place(document.createElement('div'),x,y,w,h)
  div.className=cls
  parent.append(div)
  return div
}
function text(parent,value,x,y,w,h,size,color,bold=false,align='left'){
  const cell=place(document.createElement('span'),x,y,w,h)
  cell.textContent=value??''
  Object.assign(cell.style,{lineHeight:px(h),fontSize:px(size>=19?size*1.025:size),textAlign:align,fontWeight:bold?'700':'400',color})
  parent.append(cell)
  return cell
}
function tween(el,from,to,duration=theme.switchSeconds){
  if(!matchMedia('(prefers-reduced-motion: reduce)').matches)el.animate([from,to],{duration:duration*1000,easing:'ease-in-out'})
}
// Match Unity's left-handed panel transforms, projected through the level camera.
// The DOM's local Y axis points down. A homogeneous transform keeps the buttons
// clickable right through the perspective change.
const camera=new T.PerspectiveCamera(60,1,.035,380)
const projection=new T.Matrix4()
let planes=[]
function panel(el,x,y,z,rx,ry,unit,ox=0,oy=0){
  const m=new T.Matrix4().makeRotationFromEuler(new T.Euler(-rx,-ry,0,'YXZ'))
  m.setPosition(x,y,-z)
  m.scale(new T.Vector3(unit,-unit,unit))
  m.multiply(new T.Matrix4().makeTranslation(-ox,-oy,0))
  el.style.transformOrigin='0 0'
  planes.push([el,m])
}
function project(s){
  if(!planes.length)return
  const {eye,aim}=titleFrame(s)
  camera.aspect=innerWidth/innerHeight
  camera.zoom=titleZoom(s.phase,camera.aspect)
  camera.position.copy(eye)
  camera.lookAt(aim)
  camera.updateProjectionMatrix()
  camera.updateMatrixWorld()
  projectTitle(camera)
}
export function projectTitle(camera){
  if(!planes.length)return
  const w=innerWidth/2,h=innerHeight/2
  projection.set(w,0,0,w, 0,-h,0,h, 0,0,1,0, 0,0,0,1)
  projection.multiply(camera.projectionMatrix).multiply(camera.matrixWorldInverse)
  for(const [el,m] of planes){
    const p=projection.clone().multiply(m)
    const clipped=p.elements[15]<=camera.near
    el.style.visibility=clipped?'hidden':''
    if(clipped)continue
    // Normalize W so transforms of very small world-space panels rasterize reliably.
    const a=p.elements.map(v=>v/p.elements[15])
    el.style.transform='matrix3d('+a.join(',')+')'
  }
}
function titleArt(s,parent,prev){
  const retro=!!s.era
  const logo=retro?sprite(parent,'retroLogo',0,0,2048,1024):sprite(parent,'logo',0,0,1024,256)
  logo.alt=retro?'Yandere Simulator 1980s Mode':'Yandere Simulator'
  logo.className=retro?'nativeRetro':'nativeLogo'
  if(retro)panel(logo,0,1.563333,-15,0,0,.0017,1024,512)
  else panel(logo,0,1.8,-15,0,0,1/256,512,128)
  if(s.phase===0)return
  const tilt=Math.PI/12
  if(s.titleDisplay.darkPortraits)requestPortraits()
  for(let i=0;i<2;i++){
    const side=i?1:-1
    const id=s.titleDisplay.darkPortraits&&art.BloodyAyano?(i?'BloodyRyoba':'BloodyAyano'):(i?'classic':'modern')
    const portrait=sprite(parent,id,0,0,1024,2048)
    portrait.className='nativePortrait'
    const fit=Math.min(1,(innerWidth/innerHeight)/(16/9)/titleZoom(s.phase,innerWidth/innerHeight))
    panel(portrait,1.9*side*fit,1.1*Math.cos(tilt),-14.5-1.1*Math.sin(tilt),-tilt,0,.001*fit,512,1024)
    portrait.style.opacity=s.era===i?'1':'.25'
    if(prev&&prev.era!==s.era)tween(portrait,{opacity:s.era===i?.25:1},{opacity:s.era===i?1:.25},.1)
  }
}
function mainMenu(s,parent,buttons,prev){
  const group=part(parent,'stack originalMenu',0,0,500,600)
  panel(group,0,1.23333333,-2.75,0,Math.PI/2,.00095,250,262.5)
  for(const [i,b] of buttons.entries()){
    group.append(place(b,50,75*i,400,75))
  }
  const cursor=part(group,'heartCursor',18+s.position,75*(s.selection-1)+5.5,64,64)
  cursor.setAttribute('aria-hidden','true')
  if(prev&&prev.selection!==s.selection)tween(cursor,{translate:(prev.position-s.position)+'px '+(75*(prev.selection-s.selection))+'px'},{translate:'0 0'},.23)
}
function savePanel(layer,group,prev){
  // Keep the three rows in the same place as the selection and details change.
  const available=height-theme.barHeight
  const u=Math.min(Math.max(theme.saveScale,.8/scale),width/490,available/600)
  const w=364, h=80+3*66+2*theme.saveGap
  const x=width/u<760?(width-(w-42)*u)/2:width-theme.saveRight-(w+22)*u
  const y=Math.max(12,Math.min(available-(h+154)*u,(available-h*u)/2+theme.saveOffsetY))
  const wash=part(layer,'fileShade',x-310*u,0,width-x+310*u,height)
  wash.style.opacity=theme.shade
  layer.append(place(group,x,y,w,h))
  group.style.setProperty('--file-gap',px(theme.saveGap))
  group.style.transform='scale('+u+')'
  if(!prev)tween(group,{opacity:0},{opacity:1},.18)
}
function footer(s,bar,hints,files){
  if(s.phase===0)return
  const y=height-theme.barHeight
  const strip=part(bar,'nativeStrip',0,0,width,height)
  strip.style.transform='scale('+scale+')'
  sprite(strip,'rail',0,y,width,theme.barHeight)
  const btnY=y+(theme.barHeight-36)/2
  const file=s.phase===3,full=file&&s.files[s.slot-1]
  const id=file?full?'loadKeys':s.era?'customKeys':'newKeys':s.phase===1?'left0':'left1'
  if(!file||!files.unavailable(s.prefix+s.slot))sprite(strip,id,25,btnY,file?full?420:650:236,36)
  else text(strip,'Q  Back',25,btnY,236,36,15,'white')
  sprite(strip,s.phase===1?'right0':'right1',width-247,btnY,222,36)
  const keys=[...hints]
  const bounds=file?full?[20,131,218,343,443]:[20,133,219,342,479,672]:[20,107,205]
  keys.forEach((b,i)=>{
    const x=i<2?width-260+i*116:bounds[i-2]
    strip.append(place(b,x,y,i<2?116:bounds[i-1]-x,theme.barHeight))
  })
}
export function paintSkin({s,view,bar,files}){
  const native=s.scene==='NewTitleScene'&&!s.next&&!s.congratulations&&
    (s.phase<=2||s.phase===3&&!s.deleting&&!s.newGame&&!s.difficulty&&!s.challenge)
  const host=document.querySelector('#player')
  host.classList.toggle('nativeTitle',native)
  layout=null
  planes=[]
  if(!native){previous=null;return}
  const eras=view.querySelector('.eras')
  const saveList=view.querySelector('.nativeFiles')
  const buttons=Array.from(view.querySelectorAll('button'))
  const hints=Array.from(bar.querySelectorAll('button'))
  let prev=previous?.phase===s.phase?previous:null
  previous=s
  layout=()=>{
    planes=[]
    view.replaceChildren()
    bar.replaceChildren()
    const base=part(view,'nativeBase',0,0,width,height)
    base.style.transform='scale('+scale+')'
    if(s.phase<=1){
      const world=part(view,'nativeWorld',0,0,innerWidth,innerHeight)
      view.prepend(world)
      titleArt(s,world,prev)
      if(s.phase===1){
        eras.style.bottom=(theme.barHeight+44)*scale+'px'
        view.append(eras)
      }else base.append(place(buttons[0],width/2-125,height-130,250,70))
    }
    if(s.phase===2)mainMenu(s,view,buttons,prev)
    if(s.phase===3)savePanel(base,saveList,prev)
    footer(s,bar,hints,files)
    project(s)
    prev=null
  }
  layout()
}
