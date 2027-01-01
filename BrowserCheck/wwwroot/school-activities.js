import * as T from './vendor/three.module.min.js'
import {packet,release} from './packet.js'
import {local,model,place,aim} from './school-props.js'
import {cake} from './school-cake.js'

function alarm(source,root){
  const {data}=source
  const body=model(source,root,data.body,{texture:data.case})
  model(source,local(body,data.pivot),data.charm)
  const screen=model(source,body,data.screen,{unlit:true})
  const on=screen.material[0].map
  const off=source.texture(data.off,data.materials[data.screen.materials[0]][2])
  return state=>{
    place(body,state.phone)
    screen.material[0].map=state.off?off:on
  }
}

function handset(source,root){
  const {data}=source
  const phone=new T.Group()
  root.add(phone)
  const body=model(source,phone,data.body)
  const base=body.material[0].map
  const uv=data.materials[data.body.materials[0]][2]
  return state=>{
    phone.visible=!!state.phone
    if(!state.phone)return
    place(phone,state.phone)
    phone.scale.fromArray(state.scale)
    const image=data.skins[state.owner]
    body.material[0].map=image==null?base:source.texture(image,uv)
  }
}

export function schoolActivities({view,call,keys,signal,error,locations,get,level,launch}){
  const games=[
    {name:'Alarm',at:locations.alarm,art:alarm,tags:'Pickpocket,Alarm'},
    {name:'Handset',at:[],art:handset,campus:true,dynamic:true}
  ]
  if(locations.cake)games.push({name:'Cake',at:locations.cake,art:cake,tags:'Controls',campus:true})
  let playing,ready,prior
  function load(game){
    game.loading??=get('arcade/School'+game.name,signal).then(r=>r.arrayBuffer()).then(packet).then(source=>{
      if(signal.aborted)return
      game.root=new T.Group()
      game.root.scale.z=-1
      game.root.userData.images=source.images
      game.draw=game.art(source,game.root,view)
      level.add(game.root)
      game.root.visible=false
    }).catch(e=>{if(!signal.aborted)error(e)})
  }
  function refresh(game,buttons,dt){
    const {actor,pos,witnesses}=view()
    const extra=game.campus?[buttons==='A'&&witnesses().length>0]:[]
    const state=call('School'+game.name,buttons,dt,pos.x,pos.y,pos.z,actor.root.rotation.y,...extra)
    if(game.dynamic)game.at=state?.at??[]
    if(!game.root){
      if(state?.visible)load(game)
      return state
    }
    game.root.visible=!!state?.visible
    if(state?.visible)game.draw(state)
    return state
  }
  function inspect(dt,allowed){
    const {actor,pos,schoolView,camera,blocked}=view()
    let found
    for(const game of games){
      const [x,y,z]=game.at
      const d=Math.hypot(x-pos.x,z-pos.z)
      if(!game.campus&&(d>23||Math.abs(y-pos.y)>4)){
        if(game.root)game.root.visible=false
        continue
      }
      const near=allowed&&d<3&&Math.abs(y-pos.y)<2&&!blocked(x-pos.x,z-pos.z,d)
      const held=ready===game&&near&&(schoolView.holding||keys.has('KeyE'))
      const state=refresh(game,held?'A':'',dt)
      if(!game.root||!state)continue
      if(state.active){
        playing=game
        prior={near:camera.near,fov:camera.fov,visible:actor.group.visible}
        schoolView.holdPrompt()
        launch(game)
        return true
      }
      if(near&&state.available){
        found=game
        schoolView.holdPrompt({at:state.at,key:'E',label:state.label,held:state.held},camera)
        break
      }
    }
    if(!found&&ready)schoolView.holdPrompt()
    ready=found
    return !!ready
  }
  function tick(buttons,dt){
    const {actor,camera}=view()
    const state=refresh(playing,buttons,dt)
    if(state.active){
      if(state.camera)aim(camera,state)
      actor.root.position.fromArray(state.position)
      actor.root.rotation.y=state.position[3]
    }else{
      camera.near=prior.near
      camera.fov=prior.fov
      camera.updateProjectionMatrix()
      actor.group.visible=prior.visible
      ready=playing=null
    }
    return state
  }
  signal.addEventListener('abort',()=>{
    for(const game of games)if(game.root){game.root.removeFromParent();release(game.root)}
  },{once:true})
  return {inspect,tick,canHold:()=>!!ready,get active(){return !!playing}}
}
