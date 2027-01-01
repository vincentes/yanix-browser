import * as T from './vendor/three.module.min.js'
import {packet,attributes,release} from './packet.js'
import {tint} from './ngui.js'

const rgb=color=>'rgb('+color.slice(0,3).map(n=>Math.round(n*255)).join(',')+')'
const surface=(width=1920,height=1080)=>Object.assign(document.createElement('canvas'),{width,height})
const sample=(points,t)=>{
  let i=0
  while(points[i]&&points[i][0]<t)i++
  if(!i)return points[0][1]
  if(i===points.length)return points[i-1][1]
  const [a,x,,u]=points[i-1],[b,y,v]=points[i]
  const span=b-a,h=(t-a)/span
  return x+(y-x)*h*h*(3-2*h)+span*h*(1-h)*(u*(1-h)-v*h)
}

function lettering(ctx,{fonts},{ui,shadow},color,text,w,h){
  if(!text)return
  ctx.textAlign=['left','center','right'][ui.align%3]
  ctx.textBaseline='middle'
  const font=size=>size+'px '+(fonts[ui.font]?.family||'sans-serif')
  let size=ui.fit?Math.min(h*.9,ui.fit):ui.size
  ctx.font=font(size)
  if(ui.fit){
    const width=ctx.measureText(text).width
    if(width>w)ctx.font=font(size*w/width)
  }
  const x=w*(ui.align%3)/2
  if(shadow){
    const [shade,[dx,dy]]=shadow
    ctx.save()
    ctx.fillStyle=rgb(shade)
    ctx.globalAlpha*=shade[3]
    ctx.fillText(text,x+dx,h/2-dy)
    ctx.restore()
  }
  ctx.fillStyle=rgb(color)
  ctx.fillText(text,x,h/2)
}

// Three Unity canvases. The cabinet screen and the overlay on the player's
// camera both sample the same gameplay canvas through its RenderTexture.
function canvases(bank){
  const {data}=bank
  const machine=surface(),game=surface()
  const byId=new Map(data.nodes.map(node=>[node.t,node]))
  const overlay=data.nodes.find(n=>n.name==='OverlayCanvas')
  const projection=data.nodes.find(n=>n.up===overlay.t&&n.name==='GameUI')
  bank.images.set(projection.ui.image,game)
  function image(ctx,key,c,w,h,fill,scroll){
    if(!key){ctx.fillStyle=rgb(c);ctx.fillRect(0,0,w,h);return}
    const bitmap=tint(bank,key,c)
    if(!bitmap)return
    if(fill<1||scroll){
      ctx.beginPath()
      ctx.rect(0,0,w*(fill??1),h)
      ctx.clip()
    }
    if(scroll){
      const dx=(scroll%1)*w,dy=(scroll%1)*h
      for(const x of [-dx,w-dx])for(const y of [dy,dy-h])ctx.drawImage(bitmap,x,y,w,h)
    }else ctx.drawImage(bitmap,0,0,w,h)
  }
  function paint(state,front){
    const children=new Map()
    for(const row of state.rows){
      if(!children.has(row[1]))children.set(row[1],[])
      children.get(row[1]).push(row)
    }
    function branch(ctx,row,parent,animation=[],t=0){
      const [id,,px,py,rotation,text,c,fill,icon,age]=row
      const desc=byId.get(id)
      if(!desc||state.playing&&desc.name==='LevelSelect')return
      const [,,w,baseHeight,ax,ay,hx,hy]=desc.rect
      if(desc.clip){
        animation=data.animations[desc.clip]||[]
        t=Math.max(0,age)
      }
      const props={}
      for(const [path,name,keys] of animation)
        if(!path||desc.name===path)props[name]=sample(keys,t)
      const height=props['m_SizeDelta.y']??baseHeight
      const sx=props['scale.x']??desc.s[0],sy=props['scale.y']??desc.s[1]
      if(!sx||!sy)return
      ctx.save()
      ctx.translate(px+(ax-parent.x)*parent.w,-py+(parent.y-ay)*parent.h)
      ctx.rotate(-rotation*Math.PI/180)
      ctx.scale(sx,sy)
      if(desc.ui&&w>0&&height>0){
        ctx.save()
        ctx.translate(-hx*w,-(1-hy)*height)
        ctx.globalAlpha=Math.max(0,Math.min(1,props['m_Color.a']??c[3]))
        if(ctx.globalAlpha){
          if(desc.ui.type==='Text')lettering(ctx,bank,desc,c,text,w,height)
          else image(ctx,icon||desc.ui.image,c,w,height,fill??1,desc.scroll?state.scroll:0)
        }
        ctx.restore()
      }
      const pivot={x:hx,y:hy,w,h:height}
      for(const child of children.get(id)||[])branch(ctx,child,pivot,animation,t)
      ctx.restore()
    }
    for(const frame of [game,machine,front]){
      const ctx=frame.getContext('2d')
      ctx.clearRect(0,0,frame.width,frame.height)
      const name=frame===game?'GameCanvas':frame===machine?'MachineCanvas':'OverlayCanvas'
      const row=(children.get(0)||[]).find(r=>byId.get(r[0])?.name===name)
      if(!row)continue
      const animation=data.animations[byId.get(row[0]).clip]||[]
      ctx.save()
      ctx.translate(frame.width/2,frame.height/2)
      const pivot={x:.5,y:.5,w:frame.width,h:frame.height}
      for(const child of children.get(row[0])||[])branch(ctx,child,pivot,animation,Math.max(0,row[9]))
      ctx.restore()
    }
  }
  return {machine,paint}
}

function handheld(bank){
  const {data}=bank
  const frame=data.nodes.find(n=>n.t===data.frame[4])
  const camera=data.nodes.find(n=>n.name==='RetroMinigameCamera').camera
  const objects=new Map(data.nodes.map(node=>[node.name,node]))
  const [,,,extent,x,y,w,h]=camera
  const width=1920*w,height=1080*h,zoom=height/(2*extent)
  const raster=surface(160,144)
  const pixels=raster.getContext('2d',{willReadFrequently:true})
  const colors=[[15,56,15],[48,98,48],[139,172,15],[155,188,15]]
  function draw(name,position){
    const node=objects.get(name)
    const [map,shade]=data.materials[node.material]
    const [u,v]=position||node.p
    const [sx,sy]=node.s
    const rect=[(u-sx/2)*zoom,(-v-sy/2)*zoom,sx*zoom,sy*zoom]
    if(map>=0)pixels.drawImage(tint(bank,'texture'+map,shade),...rect)
    else{pixels.fillStyle=rgb(shade);pixels.fillRect(...rect)}
  }
  return (state,screen)=>{
    const ctx=screen.getContext('2d')
    ctx.clearRect(0,0,screen.width,screen.height)
    if(!state.show)return
    const [classic,modern,fw,fh]=data.frame
    const sprite=bank.images.get(state.vintage?classic:modern)
    ctx.save()
    const unit=screen.height*Math.sqrt(3)/2000
    ctx.translate(960,540)
    ctx.scale(unit,unit)
    ctx.translate(frame.p[0],-state.slide-frame.p[1])
    ctx.scale(frame.s[0],frame.s[1])
    ctx.drawImage(sprite,-fw/2,-fh/2,fw,fh)
    ctx.restore()
    if(!state.camera)return
    pixels.save()
    pixels.scale(raster.width/width,raster.height/height)
    pixels.translate(width/2,height/2)
    pixels.fillStyle='white'
    pixels.fillRect(-width/2,-height/2,width,height)
    for(const [u,v] of state.pipes){
      pixels.save()
      pixels.translate(u*zoom,-v*zoom)
      draw('TopPipe');draw('BottomPipe')
      pixels.restore()
    }
    draw('Heart',state.heart)
    if(state.over)draw('GameOver')
    const [font,size]=data.label
    const scale=objects.get('Panel').s[1]*zoom
    pixels.font=(scale*size)+'px '+(bank.fonts[font]?.family||'monospace')
    pixels.textBaseline='middle'
    pixels.textAlign='center'
    pixels.fillStyle='black'
    pixels.strokeStyle='white'
    pixels.lineWidth=scale*2
    const top=-scale*objects.get('Score').p[1]
    pixels.strokeText(state.score,0,top)
    pixels.fillText(state.score,0,top)
    pixels.restore()
    const bitmap=pixels.getImageData(0,0,raster.width,raster.height)
    for(let i=0;i<bitmap.data.length;i+=4){
      const color=colors[bitmap.data[i]>>6]
      for(let j=0;j<3;j++)bitmap.data[i+j]=color[j]
    }
    pixels.putImageData(bitmap,0,0)
    ctx.imageSmoothingEnabled=false
    ctx.drawImage(raster,1920*x,1080*(1-y-h),width,height)
  }
}

function dancer(actor,motion,source){
  actor.extend(source,motion)
  const layers=new Map()
  for(const name of Object.keys(motion.clips)){
    if(!/^f02_dance(Left|Right|Up|Down)_/.test(name))continue
    actor.play(name,0)
    const animation=actor.actions.get(name)?.getClip()
    if(!animation)continue
    const tracks=animation.tracks.map(track=>{
      const [target,property]=track.name.split('.')
      return [actor.root.getObjectByName(target)[property],track.createInterpolant()]
    })
    layers.set(name,{duration:animation.duration,tracks})
  }
  return state=>{
    actor.group.visible=true
    actor.root.position.fromArray(state.position)
    actor.root.rotation.y=state.position[3]
    actor.seek('f02_danceMachineIdle_00',state.layers.find(r=>r.clip==='f02_danceMachineIdle_00')?.age||0,true)
    for(const {clip,age} of state.layers){
      const lane=layers.get(clip)
      if(!lane||age>lane.duration)continue
      for(const [value,sample] of lane.tracks)value.fromArray(sample.evaluate(age))
    }
  }
}

function cabinet(source,bank,actor){
  const {data,read}=source
  const {machine,paint}=canvases(bank)
  const {v,i,parts,materials}=data.machine
  const geometry=attributes(new T.InterleavedBuffer(read(v,Float32Array),8))
  geometry.setIndex(new T.BufferAttribute(read(i,Uint32Array),1))
  parts.forEach(([start,count],index)=>geometry.addGroup(start,count,index))
  const [image,tint,uv]=data.materials[materials[0]]
  const body=new T.MeshLambertMaterial({map:source.texture(image,uv),side:T.DoubleSide,
    color:new T.Color().setRGB(...tint.slice(0,3),T.SRGBColorSpace)})
  const map=new T.CanvasTexture(machine)
  map.colorSpace=T.SRGBColorSpace
  map.generateMipmaps=false
  map.minFilter=T.LinearFilter
  const display=new T.MeshBasicMaterial({map,side:T.DoubleSide})
  const mesh=new T.Mesh(geometry,[body,display])
  const root=new T.Group()
  root.scale.z=-1
  root.add(mesh)
  const [fov,near,far]=data.nodes.find(n=>n.name==='MinigameCamera').camera
  const camera=new T.PerspectiveCamera(fov,16/9,near,far)
  const move=dancer(actor,data.motion,source)
  function draw(state,screen){
    const p=state.camera
    camera.position.set(p[0],p[1],-p[2])
    camera.quaternion.set(-p[3],-p[4],p[5],p[6])
    mesh.position.fromArray(state.machine)
    mesh.quaternion.fromArray(state.machine,3)
    paint(state,screen)
    map.needsUpdate=true
    move(state)
  }
  return {root,camera,draw}
}

export async function cabinetArt(bytes,actor){
  const source=await packet(bytes)
  const {data,read}=source
  const images=new Map(),fonts={}
  source.images.forEach((image,i)=>{
    const flipped=surface(image.width,image.height)
    const ctx=flipped.getContext('2d')
    ctx.setTransform(1,0,0,-1,0,image.height)
    ctx.drawImage(image,0,0)
    images.set('texture'+i,flipped)
  })
  for(const [name,[index,x,y,w,h]] of Object.entries(data.sprites)){
    const texture=images.get('texture'+index)
    if(!texture)continue
    if(!w||w===texture.width&&h===texture.height){images.set(name,texture);continue}
    const rect=surface(w,h)
    rect.getContext('2d').drawImage(texture,x,texture.height-y-h,w,h,0,0,w,h)
    images.set(name,rect)
  }
  await Promise.all(Object.entries(data.fonts).map(async([key,section])=>{
    const font=new FontFace('Cabinet'+key.replace('-','_'),read(section))
    try{
      await font.load()
      document.fonts.add(font)
      fonts[key]=font
    }catch(e){console.warn('Cabinet typeface unavailable',e)}
  }))
  const bank={data,images,fonts,tint:new Map()}
  const retro=handheld(bank)
  let game
  return {retro,motion:data.motion,source,screen:surface,dance:()=>game??=cabinet(source,bank,actor),dispose(){
    if(game)release(game.root)
    for(const image of source.images)image?.close()
    for(const font of Object.values(fonts))document.fonts.delete(font)
  }}
}
