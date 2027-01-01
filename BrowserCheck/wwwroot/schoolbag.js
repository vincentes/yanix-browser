import * as T from './vendor/three.module.min.js'
import {attributes} from './packet.js'

export function bagModelKey(proto,id){
  const key='BookBag'+id
  return proto.props[key]?key:'BookBag0'
}

// StudentScript.PlaceBag moves the same mesh onto the desk and hides the
// student's hand prop. Keep it visible even when the rival leaves the room.
export function placedBag(source,group){
  let mesh
  const proto=source.data.students[0]
  return (state,scale)=>{
    if(!state){if(mesh)mesh.visible=false;return}
    const part=proto.props[bagModelKey(proto,state.id)]
    if(!part)return
    if(!mesh){
      const geom=attributes(new T.InterleavedBuffer(source.read(part.vertices,Float32Array),8))
      geom.setIndex(new T.BufferAttribute(source.read(part.index,Uint32Array),1))
      const [image,,uv]=part.materials[0]
      const mat=new T.MeshLambertMaterial({map:source.texture(image,uv),side:T.DoubleSide,alphaTest:.04})
      mesh=new T.Mesh(geom,mat)
      group.add(mesh)
    }
    mesh.visible=true
    mesh.scale.setScalar(scale)
    mesh.position.fromArray(state.at)
    mesh.rotation.y=state.yaw
  }
}

export function rivalBagMenu({settings,call,witnesses,refresh,sheet,keys,clearGuide,signal,view}){
  const {labels,scale}=settings.events.rivalBag
  let bag,state,frame,last,elapsed,loading,artwork
  function send(button){
    state=call('InspectRivalBag',button,button==='Open'?witnesses():[])
    return state.open
  }
  function choose(row){
    for(let i=0;i<state.limit&&state.row!==row;i++)send(row>state.row?'Down':'Up')
    if(state.row===row)input('A')
  }
  function hit({widget}){
    if(state.menu===5||state.menu===6)return
    const row=labels.indexOf(widget.id)
    if(row>0&&row<=state.limit)return ()=>choose(row)
  }
  function adjust(row,value,widget){
    if(row.tag!=='RivalBag')return
    if(!loading&&!artwork&&widget?.texture){
      loading=view.texture(widget.texture).then(()=>{
        artwork=true
        if(sheet.open&&!signal.aborted)sheet.repaint()
      })
    }
    const flip=row.name==='Pivot'
    const angle=flip?state.pivot:row.name==='Diary'?state.diary:row.name==='Magazine'?state.magazine:undefined
    if(angle===undefined)return
    if(!artwork)value.active=0
    const a=angle*Math.PI/360
    value.r=[0,flip?Math.sin(a):0,flip?0:Math.sin(a),Math.cos(a)]
  }
  function animate(now){
    if(!sheet.open||signal.aborted)return
    if(now-last>=32){
      last=now
      elapsed++
      if(!send('Tick'))return
      sheet.repaint()
    }
    if(elapsed<21)frame=requestAnimationFrame(animate)
  }
  function input(button){
    const reading=state?.reading
    keys.clear()
    clearGuide()
    if(!send(button)){
      if(button!=='Open')sheet.close()
      refresh()
      return
    }
    sheet.show('conversation',input,{tags:'RivalBag,Controls',hit,adjust,advance:(state.menu===5||state.menu===6)&&!state.reading})
    if((reading??false)!==state.reading||state.reading&&(button==='Left'||button==='Right')){
      cancelAnimationFrame(frame)
      elapsed=0;last=performance.now()
      frame=requestAnimationFrame(animate)
    }
  }
  function nearest(pos){
    if(!bag)return
    const [x,y,z]=bag.at
    if(Math.hypot(x-pos.x,y-pos.y,z-pos.z)>bag.distance)return
    return {at:[x,y+.25,z],label:bag.caption,action:()=>input('Open')}
  }
  return {nearest,update(value,crowd){bag=value;crowd.displayBag(bag,scale)}}
}
