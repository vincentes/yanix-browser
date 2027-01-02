import * as T from './vendor/three.module.min.js'
import {joint} from './school-handling.js'
import {placeCollider} from './collision.js'

const identity=new T.Matrix4()
const turn=(pitch,yaw,roll)=>new T.Quaternion().setFromEuler(new T.Euler(pitch,yaw,roll,'YXZ'))
const point=(x,y,z)=>new T.Vector3(x,y,z)
const unit=point(1,1,1)
function surface(kind){
  // Keep the edge slightly uneven, including when the water changes size.
  if(kind!=='water')return new T.BoxGeometry()
  const disk=new T.CircleGeometry(1,40)
  const pos=disk.attributes.position
  for(let i=1;i<pos.count;i++){
    const a=(i-1)*Math.PI/20
    const r=1+.058*Math.cos(a*5)+.026*Math.sin(a*9)
    pos.setXY(i,Math.cos(a)*r,Math.sin(a)*r)
  }
  return disk.rotateX(-Math.PI/2)
}

function effects(){
  const nodes=new Map(),geometry=new Map()
  function draw(root,devices){
    const active=new Set()
    for(const {at,site,kind,radius,live,yaw} of devices){
      const key=kind+'/'+site
      active.add(key)
      let obj=nodes.get(key)
      if(!obj){
        if(!geometry.has(kind))geometry.set(kind,surface(kind))
        const wet=kind==='water'
        const mat=new T.MeshPhongMaterial({transparent:wet,depthWrite:!wet,opacity:wet?.51:1,
          shininess:wet?120:24,specular:wet?0xddeafa:0x303030})
        obj=new T.Mesh(geometry.get(kind),mat)
        nodes.set(key,obj)
        root.add(obj)
      }
      obj.position.fromArray(at)
      obj.rotation.y=yaw
      if(kind==='water'){
        obj.position.y+=.012
        obj.scale.set(radius,1,radius*.94)
        obj.material.color.set(live?0x9edfff:0xb9d3df)
        obj.material.emissive.set(live?0x397ba2:0x15202b)
      }else if(kind==='wire'){
        obj.scale.set(.009,.009,Math.max(.01,2*radius))
        obj.material.color.set(0xada999)
      }else{
        obj.position.y+=.02
        obj.scale.set(.09,.04,radius*2)
        obj.material.color.set(kind==='damaged'?0x575055:0xe9e8df)
        obj.material.emissive.set(live?0x352315:0)
      }
    }
    for(const [key,obj] of nodes)if(!active.has(key)){
      obj.removeFromParent()
      obj.material.dispose()
      nodes.delete(key)
    }
  }
  return {draw,dispose(){
    draw(null,[])
    for(const shape of geometry.values())shape.dispose()
    geometry.clear()
  }}
}

// Meshes may load long after the action. A joint holds the last transform
// independently of its attached cells and applies the same delta to solids.
export function campusProps(fixtures,bag,plots=[]){
  let root,previous={}
  const parts=new Map(),devices=effects(),leaves=new Map()
  const colors=[0,0xff0000,0x00ff00,0x0000ff,0x808080]
  let crops={}
  function updateCrop(id,node){
    const kind=crops[id]
    node.visible=!!colors[kind]
    if(node.visible)node.material.color.setHex(colors[kind])
  }
  function bind(joints,boxes,terrain){
    root=terrain
    for(const {id} of plots){
      const nodes=new Set()
      leaves.set(id,nodes)
      joints.set(id,{attach(node){
        nodes.add(node)
        node.userData.unregister=()=>nodes.delete(node)
        updateCrop(id,node)
      }})
    }
    for(const [tid,spec] of Object.entries(fixtures??{})){
      const link=joint(),alternate=spec.alternate?joint():null
      if(alternate){
        alternate.move(identity,false)
        joints.set(spec.alternate,alternate)
      }
      const [x,y,z,yaw]=spec.at
      const inverse=spec.pivot?new T.Matrix4().set(...spec.pivot).invert():
        new T.Matrix4().compose(point(x,y,z),turn(0,yaw,0),unit).invert()
      const parent=spec.parent&&new T.Matrix4().set(...spec.parent)
      const scale=spec.scale?point(...spec.scale):unit
      for(const id of spec.ids)if(!joints.has(id))joints.set(id,link)
      const blockers=boxes.filter(b=>spec.ids.includes(b.id)&&!b.acousticDoor).map(box=>
        ({box,base:new T.Matrix4().set(...box.m),disabled:box.disabled}))
      const delta=new T.Matrix4(),world=new T.Matrix4()
      parts.set(tid,(frame,held,closed)=>{
        const visible=frame?!!frame[4]:!spec.hidden
        if(frame){
          delta.compose(point(...frame),turn(frame[5],frame[3],frame[6]),scale)
          if(parent)delta.premultiply(parent)
          delta.multiply(inverse)
        }else delta.copy(identity)
        link.move(delta,visible&&!(alternate&&closed))
        alternate?.move(delta,visible&&!!closed)
        for(const {box,base,disabled} of blockers){
          box.disabled=!!disabled||!visible||held
          placeCollider(boxes,box,world.multiplyMatrices(delta,base).elements)
        }
      })
      if(spec.hidden)parts.get(tid)(null,false)
    }
  }
  function apply(props,states=[],carried=0,closed=false,tool=0,plants={}){
    if(!root)return
    for(const tid in previous)if(!props[tid])parts.get(tid)?.(null,false)
    if(props[124934]||previous[124934])bag.weightDrop(props[124934])
    for(const [tid,frame] of Object.entries(props))parts.get(tid)?.(frame,Number(tid)===carried,closed)
    bag.boxTool?.(tool,props[134766])
    devices.draw(root,states??[])
    crops=plants??{}
    for(const [id,nodes] of leaves)for(const node of nodes)updateCrop(id,node)
    previous=props
  }
  return {bind,apply,dispose:devices.dispose}
}
