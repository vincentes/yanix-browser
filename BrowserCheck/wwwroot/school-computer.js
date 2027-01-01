import * as T from './vendor/three.module.min.js'
import {element,action} from './menus.js'

function selectComputerRow(entries,bounds,ui){
  const mark=entries.find(e=>e.node.name==='Highlight')
  const background=entries.find(e=>e.node.name==='BG')
  if(!mark||!background)return
  const point=bounds(mark),box=bounds(background)
  const spacing=box.ry*100/background.widget.h
  return (e,click)=>{
    if(Math.abs(e.clientX-box.x)>box.rx)return false
    const row=ui.state.selected+Math.round((e.clientY-point.y)/spacing)
    if(row<1||row>11)return false
    if(click)ui.choose(row)
    return true
  }
}

function articleHit(entry,{input}){
  for(let n=entry.node;n;n=n.parent){
    const name=n.name
    const key=/^([ABXY])_Button$/.exec(name)?.[1]??
      (name.startsWith('Improve Rep')?'A':name.startsWith('Damage Rep')?'X':
       name.startsWith('Improve Atmosphere')?'Y':name==='Close'?'B':null)
    if(key)return ()=>input(key)
  }
}

export function schoolComputer({call,sheet,schoolView,definition,level,actor,clearGuide,keys,signal,error}){
  const send=(key,dt=0)=>call('SchoolComputer',key,dt)
  const info=send('Info')
  const head=actor.joint('Head')
  const [x,y,z]=info.at
  const surface=definition.nodes.find(n=>n.tag==='GamingScreen'&&n.widgets.length)?.widgets[0]
  const title=definition.nodes.find(n=>n.tag==='PowerUp'&&n.widgets[0]?.kind==='UILabel')?.widgets[0]
  let state,nextCheck=0,enabled=info.enabled,screen,power,generation=0
  function clearScreen(){
    generation++
    if(!screen)return
    const plane=screen.children[0]
    plane.material.map.dispose()
    plane.material.dispose()
    plane.geometry.dispose()
    screen.removeFromParent()
    screen=undefined
  }
  function refresh(){
    state=undefined
    nextCheck=0
    if(power)power.visible=false
    clearScreen()
    return display(send('Info').texture)
  }
  function nearest(pos){
    if(Math.hypot(pos.x-x,pos.z-z)>info.range||Math.abs(pos.y-y)>1.5)return
    if(performance.now()>=nextCheck){
      nextCheck=performance.now()+250
      enabled=send('Info').enabled
    }
    if(enabled)return {at:[x,y+info.offset,z],label:info.label,action:()=>{
      call('Move',pos.x,pos.y,pos.z,info.at[3],0,0,false,0)
      input('Open')
    }}
  }
  function choose(id){
    const offset=id-state.selected
    for(let n=0;n<Math.abs(offset);n++)send(offset>0?'Down':'Up')
    input('A')
  }
  function input(key){
    const accepted=info.typewriter?['Open','A','B','X','Y']:['Open','Up','Down','A','B']
    if(signal.aborted||!accepted.includes(key))return
    clearGuide()
    keys.clear()
    state=send(key)
    if(!state.show){
      sheet.close()
      nextCheck=0
      if(state.active){
        enabled=false
        display(state.texture).catch(e=>{if(!signal.aborted)error(e)})
      }
      return
    }
    if(info.typewriter){
      const pane=sheet.show('conversation',input,{state,tags:'Typewriter',hit:articleHit})
      pane.dataset.mode='Typewriter'
      const controls=element(pane,'div','paperActions')
      for(const [key,title] of [['A','Improve reputation'],['X','Damage reputation'],['Y','Improve atmosphere'],['B','Back']])
        action(controls,title,()=>input(key),'ink')
      return
    }
    const pane=sheet.show('conversation',input,{state,tags:'Gaming,Controls',pointer:selectComputerRow,choose})
    pane.dataset.mode='Gaming'
    element(pane,'p',null,state.description)
    const controls=element(pane,'div','paperActions')
    action(controls,'Confirm',()=>input('A'),'ink')
    action(controls,'Back',()=>input('B'),'ink')
  }
  async function display(key){
    if(!key||!surface)return
    const current=++generation
    const image=await schoolView.texture(key)
    if(!image||signal.aborted||generation!==current)return
    const map=new T.Texture(image)
    map.colorSpace=T.SRGBColorSpace
    map.needsUpdate=true
    const plane=new T.Mesh(new T.PlaneGeometry(surface.w,surface.h),new T.MeshBasicMaterial({map,side:T.DoubleSide}))
    plane.matrixAutoUpdate=false
    plane.matrix.set(...info.matrix)
    screen=new T.Group()
    screen.scale.z=-1
    screen.add(plane)
    level.add(screen)
  }
  function powerUp(){
    if(!title)return
    const [root,row]=call('PanelFor','PowerUp')
    if(!row?.widgets?.length)return
    if(!power){
      const target=document.createElement('canvas')
      target.width=title.w
      target.height=title.h
      const map=new T.CanvasTexture(target)
      map.colorSpace=T.SRGBColorSpace
      power=new T.Sprite(new T.SpriteMaterial({map,transparent:true,depthWrite:false}))
      level.add(power)
    }
    const {map}=power.material
    const ctx=map.image.getContext('2d')
    ctx.clearRect(0,0,title.w,title.h)
    ctx.save()
    schoolView.drawLabel(ctx,title,row.widgets[0])
    ctx.restore()
    map.needsUpdate=true
    const [px,py,pz]=state.position
    if(head)head.getWorldPosition(power.position)
    else power.position.set(px,py+1.5,-pz)
    power.position.y+=row.p[1]*root.s[1]
    power.scale.set(title.w*root.s[0],title.h*root.s[1],1)
    power.visible=true
  }
  function tick(dt){
    if(!state?.active&&!state?.power)return
    const playing=state.active
    state=send('Tick',dt)
    if(state.power)powerUp()
    else if(power)power.visible=false
    if(playing)return {position:state.position,clip:state.clip,yaw:state.position[3],busy:state.active}
  }
  signal.addEventListener('abort',()=>{
    clearScreen()
    if(power){
      power.material.map.dispose()
      power.material.dispose()
      power.removeFromParent()
    }
  },{once:true})
  return {nearest,tick,refresh,get active(){return !!state?.active}}
}
