import {touchPhone} from './school-phone-touch.js'
import {departureMenu} from './touch-menus.js'
import {effect,menuSound} from './sound.js'
// The game owns trigger availability, menu contents and routing. We only supply
// player proximity, the projected camera and input from the browser.
import {currentPortrait,furnishings} from './home-props.js'
import {portraits,phoneAdjust,chart,pauseHit} from './school-phone.js'
import {photoAlbum} from './photos.js'
import {schoolFiles} from './school-save.js'
import {photoBoard} from './board.js'
import * as T from './vendor/three.module.min.js'
import {bank,compose,draw,drawPortraits,underPointer} from './ngui.js'

const actions={
  KeyE:'A',Enter:'A',KeyQ:'B',Escape:'B',KeyF:'X',KeyR:'Y',
  ShiftLeft:'LB',ControlLeft:'RB',ArrowUp:'Up',ArrowDown:'Down',ArrowLeft:'Left',ArrowRight:'Right',
  KeyW:'Up',KeyS:'Down',KeyA:'Left',KeyD:'Right',
}
function television(model,classic){
  const material=new T.MeshBasicMaterial({side:T.DoubleSide,toneMapped:false})
  const screen=new T.Mesh(new T.PlaneGeometry(1.28*1.03,.72*.95),material)
  screen.position.set(classic?-3.48:2.319,classic?.948:1.128,classic?.025:0)
  screen.rotation.y=classic?-Math.PI/2:Math.PI/2
  screen.visible=false
  model.root.add(screen)
  let showing
  return image=>{
    screen.visible=!!image
    if(!image||showing===image)return
    showing=image
    material.map?.dispose()
    const map=new T.Texture(image)
    map.colorSpace=T.SRGBColorSpace
    map.repeat.y=-1
    map.offset.y=1
    map.needsUpdate=true
    material.map=map
    material.needsUpdate=true
  }
}
export function bedroom({host,model,definition,renderer,get,call,transition,signal,notify,classic,camera,actor,changed,photoStore,schoolStore,saveProfile}){
  const decor=furnishings(model,renderer,call,get,signal)
  const sites=call('Bedroom','Sites')
  const scene='HomeScene'
  const target=new T.Vector3(),focus=new T.Vector3(),look=new T.Vector3()
  const canvas=document.createElement('canvas')
  canvas.className='roomPanel gamePanel'
  canvas.dataset.scene=scene
  const display=television(model,classic)
  const departure=departureMenu({host,canvas,send,signal})
  const handset=document.createElement('section')
  handset.className='homeHandset'
  function paintHandset(){
    handset.remove()
    canvas.classList.remove('hasHandset')
    if(!state?.homePhone||!['Phone','SaveLoad'].includes(state.page)||!record?.bank||
        !document.documentElement.classList.contains('simpleTouch'))return
    const active=record
    const phone={...state,description:state.choice,prompt:state.prompts??[]}
    handset.replaceChildren()
    touchPhone(phone,{
      select:id=>{if(active===record)choose(id,3,'A')},
      chooseSlot:id=>{if(active===record)choose(id,5,'')},
      input:key=>{if(active===record)send(key)},
      back:()=>{if(active===record)send('B')},
    })(handset,record.entries,record.bank)
    // Leave the original menu operable if an icon atlas is incomplete.
    if(!handset.childElementCount)return
    canvas.classList.add('hasHandset')
    host.append(handset)
  }
  window.addEventListener('controlschemechange',paintHandset,{signal})
  let record,state,clock=0,settling=0,waiting=false
  const bindings=Object.fromEntries([...new Set(Object.values(actions))].map(key=>[key,()=>send(key)]))
  const pictures=new Map()
  function phoneDisplay(key,image){
    if(signal.aborted){image?.close();return}
    if(image)pictures.set(key,image)
    else pictures.delete(key)
    if(record?.s.homePhone&&record.bank){
      if(image)record.bank.images.set(key,image)
      else record.bank.images.delete(key)
      draw(record)
    }
  }
  const board=sites.some(s=>s.id===4)?photoBoard({call,get,signal,store:photoStore,model,camera,definition,send,notify,phoneDisplay}):null
  const photos=board?.album??photoAlbum({store:photoStore,call,signal,notify,display:(slot,image)=>{
    pictures.get('photo/'+slot)?.close()
    phoneDisplay('photo/'+slot,image)
  }})
  const files=schoolFiles({store:schoolStore,call,signal,notify,thumb:(slot,image)=>{
    pictures.get('school-thumb/'+slot)?.close()
    phoneDisplay('school-thumb/'+slot,image)
  },fromHome(slot,data){
    const next=call('Depart')
    if(next.scene!=='SchoolScene')throw new Error('Cannot enter school to open this slot.')
    close()
    transition({...next,homeSlot:{slot,data}})
    return true
  }})
  signal.addEventListener('abort',()=>{
    for(const [key,image] of pictures)if(!board||!key.startsWith('photo/'))image.close()
    pictures.clear()
  },{once:true})
  let writing=false
  async function changeFile(result){
    if(writing)return
    writing=true
    try{
      if(result.files?.action){
        if(!files)throw new Error('School files unavailable.')
        if(await files.execute(result.files))return
      }else if(result.album?.removed)await photos?.write(result.album.removed)
    }catch(e){
      if(!signal.aborted)notify(e.message)
    }finally{writing=false}
    if(!signal.aborted)send('')
  }
  function choose(n,columns=1,button){
    const start=state.page==='Phone'?state.selected:state.index
    const dx=(n-1)%columns-(start-1)%columns
    const dy=Math.floor((n-1)/columns)-Math.floor((start-1)/columns)
    send(...Array(Math.abs(dx)).fill(dx>0?'Right':'Left'),...Array(Math.abs(dy)).fill(dy>0?'Down':'Up'),
         button??(start===n?'A':''))
  }
  function close(){
    display(null)
    canvas.style.background=''
    record=state=null
    canvas.remove()
    departure.clear()
    handset.remove()
    canvas.classList.remove('hasHandset')
    host.classList.remove('atWindow')
    changed()
  }
  function paint(){
    const {tag}=state
    const nodes=definition.nodes.filter(n=>n.tag===tag)
    const s={...state,scene,era:Number(classic)}
    const rows=call('PanelFor',tag)
    departure.paint(state,nodes,rows)
    if(s.page){
      const adjust=phoneAdjust(s)
      rows.forEach((v,i)=>{
        if(nodes[i].name==='PromptBar')v.active=0
        adjust(nodes[i],v,v.widgets[0])
      })
    }
    const next=record={s,scene,canvas,entries:[],send,bindings,hits:[]}
    if(tag==='Hardware'||tag==='Prisoner'){
      const index=tag==='Hardware'?state.choice:state.selected
      const labels=tag==='Hardware'?nodes.filter(n=>n.name==='Label'&&n.widgets[0]?.text).slice(1,11):[]
      next.hit=node=>{
        if(s.confirming||s.playing)return
        const n=tag==='Hardware'?labels.findIndex(label=>label.t===node.id)+1:
          Number(/^Option(\d+)Label$/.exec(node.name)?.[1])
        if(n)return ()=>n===index?send('A'):send(...Array(Math.abs(n-index)).fill(n>index?'Down':'Up'))
      }
    }
    if(s.homePhone)next.hit=(node,widget)=>pauseHit({node,widget},{
      state:s,input:send,select:n=>choose(n,3,'A'),
      choose:n=>choose(n,s.album||s.files?5:1),
    },node)
    canvas.dataset.page=s.page??''
    canvas.dataset.tag=tag
    canvas.dataset.selected=state.selected
    canvas.dataset.choice=state.choice
    canvas.dataset.phase=state.phase??''
    canvas.dataset.line=state.line??''
    delete canvas.dataset.widgets
    bank(get,scene+'/'+tag).then(loaded=>{
      if(next!==record||signal.aborted)return
      if(s.homePhone)loaded={...loaded,images:new Map([...loaded.images,...pictures]),tint:new Map()}
      next.bank=loaded
      if(s.page&&currentPortrait())loaded.images.set('portrait/Live/1',currentPortrait())
      if(s.portraits)portraits(s)(nodes,rows,definition.prefabs)
      if(s.chart)chart(s.chart)(nodes,rows,definition.prefabs,loaded,definition)
      next.entries=compose({nodes},rows,s).filter(e=>e.node.id!==23294&&
        !(s.board&&[22403,23376,26081].includes(e.node.id)))
      if(s.board)board?.attach(next,s.board)
      waiting=false
      display(loaded.images.get(s.tv))
      draw(next)
      paintHandset()
      drawPortraits(next,get,()=>record===next&&!signal.aborted)
      canvas.dataset.widgets=next.entries.length
    }).catch(e=>{
      if(next!==record||signal.aborted)return
      console.error(e)
      notify('Could not load the '+tag+' interface. Press Q to return.')
    })
  }
  function send(...keys){
    if(signal.aborted||writing)return
    try{
      for(const key of keys){
        const opening=key.startsWith('Open:')||key==='Intro'||!state&&(key==='Quit'||key==='Start')
        const result=call('Bedroom',key)
        if(key==='Intro'&&!result.tag)return
        if(result.homePhone&&result.album)photos?.show()
        if(result.files?.action||result.album?.removed){changeFile(result);return}
        if(key==='Open:1')effect('open')
        else if(state?.id===1&&(result.scene||result.next))effect('close')
        else if(key!=='Intro'&&!key.startsWith('Step:'))menuSound(opening?'A':key)
        if(result.close&&state?.board){
          board?.leave()
          const checkpoint=call('Checkpoint')
          if(checkpoint)saveProfile?.(checkpoint.id,checkpoint.values)
        }
        state=result
        if(state.scene||state.next){
          close()
          transition(result)
          return
        }
        if(state.close){
          if(Number.isFinite(state.money))host.querySelector('.hud div:last-child').textContent='$'+state.money.toFixed(2)
          close()
          return
        }
        if(opening){
          waiting=state.tag==='Scheme'
          clock=0
          host.classList.add('atWindow')
          host.append(canvas)
          camera.getWorldDirection(look)
          changed()
          if(state.tag==='Games'){
            actor.root.position.set(classic?-2:1,0,0)
            actor.root.rotation.y=classic?-Math.PI/2:Math.PI/2
            actor.play('f02_gaming_00',0)
          }else if(state.tag==='Scheme'){
            actor.root.position.set(-2,0,-2.5)
            actor.root.rotation.y=Math.PI
            actor.play('f02_thinkLoop_00',0)
          }else actor.play(classic?'f02_ryobaIdle_00':'f02_idleShort_00',.15)
        }
      }
      if(state.homePhone){paint();return}
      // The downstairs room isn't part of the bedroom mesh. Keep its
      // controller and menu active over the existing home camera.
      if(state.tag==='Prisoner'){
        if(state.playing){
          departure.clear()
          record=null
          canvas.dataset.tag=state.tag
          canvas.getContext('2d').clearRect(0,0,canvas.width,canvas.height)
          canvas.style.background='#170e1b'
        }else{
          canvas.style.background=''
          paint()
        }
        return
      }
      canvas.style.background=''
      const [x,y,z]=state.camera
      target.set(x,y,-z)
      if(state.tag==='Scheme'){
        const angle=state.yaw*Math.PI/180
        focus.set(x+Math.sin(angle),y,-z-Math.cos(angle))
        if(keys.some(k=>!k.startsWith('Step:')))settling=.52
      }else{
        const [a,b,c]=state.focus
        focus.set(a,b,-c)
        decor?.camera(state,target,focus)
      }
      paint()
    }catch(e){
      console.error(e)
      notify('Could not open this interaction. Press Q to return.')
    }
  }
  function near(pos){
    let best,dist=Infinity
    for(const site of sites){
      const {center,radius}=site.meta
      const dx=Math.abs(pos.x-center[0]),dz=Math.abs(pos.z-center[2])
      const d=Math.hypot(Math.max(0,dx-radius[0]),Math.max(0,dz-radius[2]))
      if(d>(site.id===1?.75:.47)||d>=dist)continue
      dist=d
      best=site
    }
    if(best)return {label:best.text.replaceAll('\n',' '),id:best.id,action:()=>send('Open:'+best.id)}
  }
  function update(dt){
    decor?.update(state,dt)
    if(!state)return false
    if(state.homePhone)return true
    if(state.tag==='Prisoner'&&state.playing){
      clock+=dt
      if(clock>=.08){clock-=.08;send('Step:30')}
      return true
    }
    const intro=state.tag==='Scheme'
    const posting=state.tag==='Internet'&&state.posting
    if(posting||intro&&!waiting&&(settling>0||![5,7].includes(state.phase))){
      if(intro)settling-=dt
      clock+=dt*30
      const n=Math.floor(clock)
      if(n>=1){
        clock-=n
        send('Step:'+n)
        if(!state)return true
      }
    }
    const direction=focus.clone().sub(target).normalize()
    const t=intro?1:1-Math.exp(-11*dt)
    camera.position.lerp(target,t)
    look.lerp(direction,t)
    camera.lookAt(look.clone().add(camera.position))
    actor.group.visible=state.visible&&!['Hardware','Internet','Directory','Cyberstalk'].includes(state.tag)
    actor.update(dt)
    return true
  }
  canvas.onpointermove=e=>{
    const hit=record&&underPointer(record,e)
    const boardHit=!hit&&state?.board&&board?.pointer(e,false)
    canvas.style.cursor=hit||boardHit?'pointer':'default'
  }
  canvas.onclick=e=>{
    const hit=record&&underPointer(record,e)
    if(hit)(hit.action??bindings[hit.key])()
    else if(state?.board)board?.pointer(e,true)
  }
  window.addEventListener('resize',()=>{if(record?.bank)draw(record)},{signal})
  signal.addEventListener('abort',()=>{record=state=null;canvas.remove();handset.remove();host.classList.remove('atWindow')},{once:true})
  send('Intro')
  return {
    near,update,draw:decor?.draw,ready:Promise.all([board?.ready,decor?.ready,files?.ready,photos?.ready]),
    get active(){return !!state},
    handle(e){
      if(!state){
        if(!['Escape','Enter','NumpadEnter'].includes(e.code))return false
        e.preventDefault()
        if(!e.repeat)send(e.code==='Escape'?'Quit':'Start')
        return true
      }
      const key=state.homePhone&&['Enter','NumpadEnter'].includes(e.code)?'Start':actions[e.code]
      // Consume the retired Town shortcut without a menu sound or a redraw.
      if(state.tag==='Exit'&&key==='X')return true
      if(key&&(!e.repeat||e.code.startsWith('Arrow')||state.board?.adjusting&&['Up','Down','Left','Right','LB','RB','X','Y'].includes(key))){e.preventDefault();send(key)}
      return true
    },
  }
}
