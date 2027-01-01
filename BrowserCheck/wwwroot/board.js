// The gallery belongs to the UI camera. Photographs, pins and the reticle
// belong to the corkboard in the bedroom, in two different coordinate spaces.
import * as T from './vendor/three.module.min.js'
import {draw,sprite} from './ngui.js'
import {photoAlbum} from './photos.js'

export function photoBoard({call,get,signal,store,model,camera,definition,send,notify,phoneDisplay}){
  const images=new Map()
  const cursor=definition.nodes.find(n=>n.t===22403)?.widgets[0]
  const highlight=definition.nodes.find(n=>n.t===23376)?.widgets[0]
  const glow=definition.nodes.find(n=>n.t===26081)?.widgets[0]
  const canvas=document.createElement('canvas')
  canvas.width=2000;canvas.height=1280
  const g=canvas.getContext('2d')
  const surface=new T.CanvasTexture(canvas)
  surface.colorSpace=T.SRGBColorSpace
  const layer=new T.Mesh(new T.PlaneGeometry(2,1.28),new T.MeshBasicMaterial({
    map:surface,transparent:true,depthWrite:false,side:T.DoubleSide,toneMapped:false,
  }))
  // Panel 23561 has a 180 degree yaw and .0002 world units per pixel.
  layer.position.set(-1.266667,1.5,-2.9219)
  layer.rotation.y=Math.PI
  layer.renderOrder=36
  const strings=new T.Group()
  strings.position.set(-1.266667,1.5,-2.922)
  model.root.add(layer,strings)
  const head=new T.SphereGeometry(.0125,20,12)
  const line=new T.CylinderGeometry(.005,.005,1,14)
  const white=new T.MeshStandardMaterial({color:0xffffff})
  const red=new T.MeshStandardMaterial({color:0xff0000})
  const vertical=new T.Vector3(0,1,0)
  let current,record,art
  const album=photoAlbum({store,call,signal,notify,display})
  function display(id,image){
    const key='photo/'+id
    phoneDisplay?.(key,image)
    images.get(key)?.close()
    if(image)images.set(key,image)
    else images.delete(key)
    if(record){
      if(image)record.bank.images.set(key,image)
      else record.bank.images.delete(key)
      draw(record)
    }
    paint()
  }
  function widget(w,x,y,width=w.w,height=w.h){
    if(!art)return
    g.save()
    g.translate(x-width/2,-y-height/2)
    sprite(g,{...w,w:width,h:height},art)
    g.restore()
  }
  function paint(){
    if(!current||signal.aborted)return
    const {photographs,adjusting,cursor:point,moving,thread}=current
    g.setTransform(.2,0,0,.2,1000,640)
    g.clearRect(-5000,-3200,10000,6400)
    for(const photo of photographs){
      const image=images.get('photo/'+photo.slot)
      if(!image)continue
      g.save()
      g.translate(photo.position[0],-photo.position[1])
      g.rotate(-photo.angle*Math.PI/180)
      g.scale(photo.scale,photo.scale)
      if(adjusting&&!moving&&photo.selected&&highlight)widget(highlight,0,0,1280*1.12,720*1.2)
      g.drawImage(image,-640,-360,1280,720)
      g.restore()
    }
    let i=0
    function part(geometry,material){
      const mesh=strings.children[i]??new T.Mesh(geometry,material)
      if(!mesh.parent)strings.add(mesh)
      mesh.visible=true
      i++
      return mesh
    }
    for(const {a,b,selected} of current.strings){
      const from=part(head,white),to=part(head,white)
      from.position.set(-a[0]*.0002,a[1]*.0002,0)
      to.position.set(-b[0]*.0002,b[1]*.0002,0)
      const wire=part(line,red)
      wire.position.addVectors(from.position,to.position).multiplyScalar(.5)
      const length=from.position.distanceTo(to.position)
      wire.visible=length>.0001
      wire.scale.y=length
      wire.quaternion.setFromUnitVectors(vertical,to.position.clone().sub(from.position).normalize())
      if(adjusting&&selected&&glow)widget(glow,...(selected===1?a:b))
    }
    for(;i<strings.children.length;i++)strings.children[i].visible=false
    if(adjusting&&!moving&&!thread&&cursor)widget(cursor,point[0],point[1])
    surface.needsUpdate=true
  }
  const ray=new T.Raycaster(),mouse=new T.Vector2()
  function pointer(e,confirm){
    if(!current||!record)return false
    if(current.adjusting){
      mouse.set(e.clientX/innerWidth*2-1,1-e.clientY/innerHeight*2)
      ray.setFromCamera(mouse,camera)
      const hit=ray.intersectObject(layer,false)[0]
      if(!hit)return false
      const x=Math.round((hit.uv.x-.5)*10000),y=Math.round((hit.uv.y-.5)*6400)
      const input='Point:'+x+','+y
      if(confirm)send(input,'A')
      else send(input)
      return true
    }
    for(const {node,widget:w} of record.entries){
      if(current.viewing?node.name!=='ViewPhoto':!/^Photo\d+$/.test(node.name))continue
      const [sx,,,,,sy,,,,,,,px,py]=node.m.elements
      const dy=innerHeight*Math.sqrt(3)/2,dx=Math.min(dy,innerWidth*(9/16)*Math.sqrt(3)/2)
      if(Math.abs(innerWidth*.5+px*dx-e.clientX)>Math.abs(w.w*dx*sx/2)||
         Math.abs(innerHeight*.5-py*dy-e.clientY)>Math.abs(w.h*dy*sy/2))continue
      if(confirm){
        if(current.viewing)send('A')
        else{
          const to=Number(node.name.slice(5))-1,from=current.index-1
          const h=to%5-from%5,v=Math.floor(to/5)-Math.floor(from/5)
          send(...Array(Math.abs(h)).fill(h>0?'Right':'Left'),...Array(Math.abs(v)).fill(v>0?'Down':'Up'),'A')
        }
      }
      return true
    }
    return false
  }
  function attach(next,data){
    record=next
    art=record.bank={...next.bank,images:new Map([...next.bank.images,...images]),tint:new Map()}
    current=data
    paint()
    album?.show()
  }
  function leave(){
    record=null
    current=call('Bedroom','Pins')
    paint()
  }
  async function prepare(){
    await album?.ready
    if(signal.aborted)return
    current=call('Bedroom','Pins')
    // Only the images on the wall are needed before the menu opens.
    if(current.photographs?.length)album?.show(current.photographs.map(p=>p.slot))
    paint()
  }
  const ready=prepare().catch(e=>{if(!signal.aborted)console.warn('Unable to load the corkboard',e)})
  signal.addEventListener('abort',()=>{
    head.dispose();line.dispose();white.dispose();red.dispose()
    for(const image of images.values())image.close()
    images.clear()
    layer.geometry.dispose();layer.material.dispose();surface.dispose()
    layer.removeFromParent();strings.removeFromParent()
  },{once:true})
  return {ready,attach,leave,pointer,album}
}
