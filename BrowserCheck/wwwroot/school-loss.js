import * as T from './vendor/three.module.min.js'
import {scenePanel} from './ngui.js'
import {snapScene} from './school-snap.js'

// The secondary camera sees the character and black planes behind the GUI.
// Render that layer over the last gameplay view until the planes are opaque.
function lossCamera({camera,renderer,level,actor,definition},lens){
  const eye=new T.PerspectiveCamera(lens.fov,1,lens.near,lens.far)
  const stage=new T.Scene(),backdrop=new T.Group()
  stage.add(eye)
  eye.add(backdrop)
  eye.layers.mask=lens.mask
  const material=new T.MeshBasicMaterial({color:0,transparent:true,depthWrite:false,side:T.DoubleSide})
  const geo=new T.PlaneGeometry(1,1)
  const plane=definition.nodes.find(n=>n.tag==='LossBackground')
  for(const row of definition.nodes.filter(n=>n.parent===plane.t)){
    const mesh=new T.Mesh(geo,material)
    mesh.layers.mask=lens.mask
    const [sx,sy,sz]=plane.s
    mesh.scale.set(row.widgets[0].w*sx,row.widgets[0].h*sy,1)
    mesh.position.set(row.p[0]*sx,row.p[1]*sy,-plane.p[2]-row.p[2]*sz)
    if(row.name==='HeartbrokenGround')mesh.rotation.x=-Math.PI/2
    backdrop.add(mesh)
  }
  const hero=actor()
  const masks=[]
  function expose(node){
    masks.push([node,node.layers.mask])
    node.layers.mask|=lens.mask
  }
  const yaw=hero.root.rotation.y
  const at=new T.Vector3()
  function world(v){
    const [x,y,z]=v,base=hero.root.position,c=Math.cos(yaw),s=Math.sin(yaw)
    return at.set(base.x+c*x+s*z,base.y+y,-base.z+s*x-c*z)
  }
  hero.root.traverse(expose)
  for(const light of level.children)if(light.isLight)expose(light)
  const visible=hero.group.visible
  hero.setProps([])
  function draw(state){
    if(!state.show)return
    const background=level.background,auto=renderer.autoClear
    const aspect=camera.aspect
    if(eye.aspect!==aspect){
      eye.aspect=aspect
      eye.updateProjectionMatrix()
      backdrop.scale.x=Math.max(1,aspect*9/16)
    }
    eye.position.copy(world(state.eye))
    eye.lookAt(world(state.focus))
    material.opacity=Math.min(1,state.background)
    try{
      hero.group.visible=false
      if(material.opacity<1)renderer.render(level,camera)
      level.background=null
      renderer.autoClear=false
      renderer.clearDepth()
      renderer.render(stage,eye)
      hero.group.visible=true
      hero.seek(state.clip,state.time,state.clip==='f02_heartBrokenLoop_00')
      renderer.render(level,eye)
    }finally{
      renderer.autoClear=auto
      level.background=background
      hero.group.visible=visible
    }
  }
  function dispose(){
    for(const [node,mask] of masks)node.layers.mask=mask
    material.dispose()
    geo.dispose()
  }
  return {draw,dispose}
}

export function schoolLoss(options){
  const {definition,sheet,call,get,signal,notify,transition,files}=options
  let active=false,waiting=false,frame=0,last=0,time=0,shot,pane,canvas,panel,state,special,loading
  const started=new Map()
  const controls=Object.fromEntries(['A','Up','Down'].map(k=>[k,()=>send(k)]))
  function dispose(){
    cancelAnimationFrame(frame)
    shot?.dispose()
    special?.dispose()
    shot=special=loading=null
    started.clear()
    active=false
  }
  signal.addEventListener('abort',dispose,{once:true})
  function finish(){
    dispose()
    if(!signal.aborted&&pane?.contains(canvas))sheet.close()
    panel=canvas=pane=null
  }
  function fail(error){
    finish()
    if(!signal.aborted)notify(error.message)
  }
  async function resume(slot){
    waiting=true
    try{
      const store=files?.()
      if(!store)throw new Error('School save slots unavailable.')
      const result=await store.execute({action:'load',slot})
      if(signal.aborted)return
      if(!result?.loaded)throw new Error('Unable to resume this school save.')
      finish()
    }catch(error){
      if(signal.aborted)return
      state=call('SchoolLoss','ResumeFailed',0)
      waiting=false
      const message=document.createElement('output')
      message.textContent=error.message
      pane.querySelector('output')?.remove()
      pane.append(message)
      paint()
      last=performance.now()
    }
  }
  function paint(){
    if(state?.scene){
      finish()
      transition(state)
      return
    }
    if(state?.resume){resume(state.resume);return}
    if(!state?.loss){finish();return}
    const snap=state.snap
    if(snap?.doors)options.doors()?.restore(snap.doors)
    if((state.selected===5||snap)&&!loading){
      // The optional textures are never needed on an ordinary loss.
      loading=panel.loadGroup('Snap').catch(error=>{
        if(!signal.aborted)console.warn('Unable to load the loss overlay',error)
      })
    }
    const playing=snap&&snap.phase!=='cracks'
    if(playing){
      if(!special){
        shot.dispose()
        shot=null
        special=snapScene(options,canvas)
      }
      special.draw(snap)
    }else shot.draw(state)
    canvas.dataset.phase=state.phase
    canvas.dataset.choice=state.selected
    canvas.dataset.ready=state.ready
    canvas.dataset.sequence=snap?.phase??''
    canvas.dataset.cracks=snap?.cracks??0
    canvas.dataset.prompt=Number(!!snap?.prompt)
    const now=performance.now()
    const widgets=call('PanelFor','Loss,Snap')
    for(const row of widgets){
      if(row.t===147606&&playing)row.active=0
      if(row.t===129809&&state.count<5)row.active=0
      if(row.t===145045)row.active=Number(!!playing&&snap.eye[1]<100)
      // CrackScript fills each activated overlay at ten units per second.
      if(row.parent===185498&&row.active){
        if(!started.has(row.t))started.set(row.t,now)
        const texture=row.widgets[0]
        texture.fill=Math.min(1,texture.fill+.01*(now-started.get(row.t)))
      }
      if(row.t===145546)row.active=Number(!!snap?.prompt)
      // White script vanishes against the desaturated sky. Use the
      // label's own outline so its original fade and font stay intact.
      if(row.t===182445&&playing){
        const text=row.widgets[0]
        text.effect=3
        text.offset=[3,3]
      }
    }
    panel.paint({...state,scene:'SchoolScene'},widgets,state.ready&&!playing?controls:{})
  }
  function send(...buttons){
    if(!active||!panel||waiting||signal.aborted)return
    try{
      pane.querySelector('output')?.remove()
      for(const button of buttons){
        if(!Object.hasOwn(controls,button))return
        state=call('SchoolLoss',button,1)
        if(!state?.loss)break
      }
      paint()
    }catch(error){fail(error)}
  }
  function update(now){
    if(!active||signal.aborted)return
    if(!document.hidden&&!waiting)time+=Math.min(.2,(now-last)/1000)
    last=now
    const frames=Math.floor(time*30)
    time-=frames/30
    try{
      if(frames&&!waiting){
        state=state.snap?.live?special.step(frames):call('SchoolLoss','',frames)
        paint()
      }
      if(active)frame=requestAnimationFrame(update)
    }catch(error){fail(error)}
  }
  async function open(cause){
    if(active||signal.aborted)return
    active=true
    waiting=false
    try{
      state=call('SchoolLoss',cause?'Open/'+cause:'',0)
      if(!state?.loss){active=false;return}
      pane=sheet.show('schoolLoss',(button,event)=>{
        if(state?.snap?.live)special?.key(button,event)
        else send(button)
      })
      canvas=document.createElement('canvas')
      if(!state.show)canvas.style.background='black'
      pane.append(canvas)
      const view={nodes:definition.nodes.filter(n=>n.tag==='Loss'||n.tag==='Snap')}
      panel=await scenePanel(get,'SchoolScene',view,canvas,send)
      if(signal.aborted||!active)return
      shot=lossCamera(options,state.lens)
      canvas.onpointermove=e=>canvas.style.cursor=panel.hit(e)||state.phase===2?'pointer':'default'
      canvas.onclick=e=>{
        if(special)return
        if(state.phase===2)send('A')
        else panel.hit(e)?.action?.()
      }
      paint()
      time=0
      last=performance.now()
      frame=requestAnimationFrame(update)
    }catch(error){fail(error)}
  }
  return {open,get active(){return active},get interactive(){return active&&state?.snap?.live},dispose}
}
