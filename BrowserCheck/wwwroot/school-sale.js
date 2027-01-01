import * as T from './vendor/three.module.min.js'
import {model,local} from './school-props.js'
import {release} from './packet.js'

// Keep the table's actual NGUI labels on the sloping sign. The heading wraps
// to fit its serialized rectangle and the live amount shrinks on longer totals.
function profitLabel(parent,spec,font){
  const {width,height}=spec
  const canvas=document.createElement('canvas'),ctx=canvas.getContext('2d')
  const density=5
  canvas.width=density*width
  canvas.height=density*height
  const map=new T.CanvasTexture(canvas)
  map.colorSpace=T.SRGBColorSpace
  const face=new T.MeshBasicMaterial({map,side:T.DoubleSide,transparent:true,depthWrite:false,toneMapped:false})
  local(parent,spec.local,new T.Mesh(new T.PlaneGeometry(width,height),face))
  let previous
  function update(value=spec.text){
    if(previous===value)return
    previous=value
    ctx.setTransform(density,0,0,density,0,0)
    ctx.clearRect(0,0,width,height)
    ctx.textAlign='center'
    ctx.textBaseline='middle'
    const [r,g,b,a]=spec.color
    ctx.fillStyle='rgba('+[r*255,g*255,b*255,a].join(',')+')'
    let lines,size=spec.size
    for(;size>1;size--){
      ctx.font=size+'px '+font
      lines=['']
      for(const word of value.split(' ')){
        const line=lines.at(-1),next=line?line+' '+word:word
        if(line&&ctx.measureText(next).width>width)lines.push(word)
        else lines[lines.length-1]=next
      }
      if(lines.length*size<=height&&lines.every(line=>ctx.measureText(line).width<=width))break
    }
    lines.forEach((line,i)=>ctx.fillText(line,width/2,height/2+(i-(lines.length-1)/2)*size))
    map.needsUpdate=true
  }
  update()
  return update
}

export async function saleCounter(source,parent,people){
  const spec=source?.data.sale
  if(!spec)return
  const font=new FontFace('SaleHand',source.read(spec.font))
  await font.load()
  document.fonts.add(font)
  const root=new T.Group()
  root.visible=false
  root.userData.images=source.images
  parent.add(root)
  const panel=spec.sign.reduce((node,pose)=>local(node,pose),root)
  let profit
  for(const label of spec.labels){
    const write=profitLabel(panel,label,font.family)
    if(label.amount)profit=write
  }
  const jar=local(root,spec.jar)
  const cash=model(source,jar,spec.money)
  cash.geometry.morphTargetsRelative=true
  cash.geometry.morphAttributes.position=[new T.BufferAttribute(source.read(spec.money.delta,Float32Array),3)]
  cash.updateMorphTargets()
  const posters=spec.images.map(i=>source.texture(i,[1,1,0,0]))
  // All six trays use the same model with fifteen individually placed desserts.
  // One geometry and two material groups are shared by every instance.
  const template=model(source,root,spec.tray)
  template.visible=false
  const trays=new Map()
  function update(state){
    root.visible=!!state
    for(const tray of trays.values())tray.visible=false
    if(!state)return
    profit(state.profit??undefined)
    cash.morphTargetInfluences[0]=state.weight/spec.money.max
    for(const item of state.trays){
      const owner=item.angles&&people.find(p=>p.info.id===item.id)
      const target=item.angles?owner?.rig?.bones[owner.proto.lunch.right]:root
      if(!target)continue
      let tray=trays.get(item.id)
      if(!tray)trays.set(item.id,tray=template.clone())
      if(tray.parent!==target)target.add(tray)
      tray.position.fromArray(item.at)
      if(item.angles){
        const [x,y,z]=item.angles,r=Math.PI/180
        tray.rotation.set(x*r,y*r,z*r,'YXZ')
      }else tray.rotation.set(0,item.yaw,0)
      tray.visible=true
    }
  }
  return {update,posters,dispose(){
    for(const tray of trays.values())tray.removeFromParent()
    for(const image of posters)image?.dispose()
    document.fonts.delete(font)
    root.removeFromParent()
    release(root)
  }}
}

// Classroom counters and hallway posters are streamed in and out independently
// of the cast. Retain shared campus materials for every unrelated sign.
export function saleDecor(spec){
  const boards=new Set(),signs=new Map()
  let open=false,images,patterns=[]
  function apply(obj,record){
    // The same index drives a stand and up to two corridor posters.
    const index=patterns[record.index]
    const map=open&&images?.[index?index-1:record.wall?record.index+2:-1]
    if(record.copy?.map===map&&map)return
    if(record.copy){obj.material=record.original;record.copy.dispose();record.copy=null}
    if(!map)return
    record.copy=record.original.clone()
    record.copy.map=map
    obj.material=record.copy
  }
  function bind(joints){
    if(!spec)return
    for(const id of spec.boards)joints.set(id,{attach(obj){
      boards.add(obj)
      obj.visible=!open
      obj.userData.unregister=()=>boards.delete(obj)
    }})
    for(const [id,index,material,wall] of spec.posters)joints.set(id,{attach(obj){
      if(obj.material.name!==material)return
      const record={index,original:obj.material,wall}
      signs.set(obj,record)
      obj.userData.unregister=()=>{record.copy?.dispose();signs.delete(obj)}
      apply(obj,record)
    }})
  }
  function update(state,maps){
    const next=state?.posters??[]
    if(open===!!state&&images===maps&&patterns.length===next.length&&patterns.every((v,i)=>next[i]===v))return
    open=!!state
    images=maps
    patterns=next
    for(const board of boards)board.visible=!open
    signs.forEach((record,obj)=>apply(obj,record))
  }
  return {bind,update}
}
