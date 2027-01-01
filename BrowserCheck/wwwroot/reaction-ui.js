import * as T from './vendor/three.module.min.js'
import {witnessViewport} from './school-hud.js'
import {studentMotion} from './crowd.js'
import {countdownSprite} from './school-followers.js'

// DetectionCamera looks down on a panel five metres below it. Each
// marker's bottom pivot is offset from the centre in the student's direction.
export function reactionUI({host,canvas,camera,level,signal,definition,schoolView}){
  const meta=definition.reaction
  const point=definition.prefabs.Detection.find(r=>r.widgets.some(w=>w.kind==='UITexture'))
  const widget=point.widgets.find(w=>w.kind==='UITexture')
  const flashes=['Streaks','MurderStreaks'].map(name=>definition.nodes.find(n=>n.name===name))
  const layer=document.createElement('canvas')
  layer.className='campusDetection'
  layer.setAttribute('aria-hidden','true')
  // Match the campus canvas viewport and keep detection below all HUD labels.
  layer.style.cssText='position:fixed;inset:0;width:100vw;height:100dvh;z-index:1;pointer-events:none'
  layer.hidden=true
  canvas.after(layer)
  const ctx=layer.getContext('2d')
  const forward=new T.Vector3()
  const portrait=new T.PerspectiveCamera(meta.witness.fov,1,meta.witness.near,meta.witness.far)
  const chase=new T.PerspectiveCamera(meta.chase.fov,1,meta.chase.near,meta.chase.far)
  const chaseFacing=new T.Quaternion(...meta.chase.rotation)
  const timers=[]
  function drawTimers(){
    let count=0
    for(const row of chasing?.reports??[]){
      const p=chasing.crowd.people.find(a=>a.info.id===row.id)
      if(!p||p.finished||p.fallen)continue
      const timer=timers[count++]??=countdownSprite(definition.prefabs.ReportTimer,level,schoolView,signal)
      timer(p,row.fill)
    }
    for(;count<timers.length;count++)timers[count]()
  }
  const eye=new T.Vector3(...meta.eye)
  const pov=new T.Quaternion(...meta.rotation)
  const offset=new T.Vector3(),turn=new T.Quaternion(),up=new T.Vector3(0,1,0)
  const viewport=new T.Vector4(),scissor=new T.Vector4()
  let pending,chasing,spoken,disposed=false

  function markers(rows,streaks){
    layer.hidden=!rows.length&&!streaks?.some(a=>a>0)
    if(layer.hidden)return
    if(layer.width!==canvas.width||layer.height!==canvas.height){
      layer.width=canvas.width
      layer.height=canvas.height
    }
    const {width,height}=layer
    ctx.clearRect(0,0,width,height)
    if(streaks)for(const [i,node] of flashes.entries()){
      if(!node||streaks[i]<=0)continue
      const w=node.widgets[0],scale=definition.rootScale[node.t]
      const unit=height*Math.sqrt(3)/2
      ctx.save()
      ctx.translate(width/2,height/2)
      ctx.scale(unit*scale[0]*node.s[0]*Math.min(1,width/height*9/16),unit*scale[1]*node.s[1])
      ctx.translate(-w.w/2,-w.h/2)
      ctx.globalAlpha=Math.min(1,streaks[i])
      schoolView.drawSprite(ctx,w)
      ctx.restore()
    }
    camera.getWorldDirection(forward)
    const yaw=Math.atan2(forward.x,-forward.z)
    const unit=height/(2*meta.distance*Math.tan(meta.fov*Math.PI/360))
    const radius=unit*point.p[2]*meta.scale[2]
    for(const [,heading,extent,alpha,r,g,b] of rows){
      ctx.save()
      ctx.translate(width/2,height/2)
      ctx.rotate(heading-yaw)
      ctx.translate(0,-radius)
      ctx.scale(unit*meta.scale[0],unit*meta.scale[2]*extent)
      ctx.translate(-widget.w*(widget.pivot%3)/2,-widget.h*Math.floor(widget.pivot/3)/2)
      ctx.globalAlpha=Math.min(1,alpha)
      schoolView.drawSprite(ctx,{...widget,c:[r,g,b,alpha]})
      ctx.restore()
    }
  }

  function draw(ui,crowd,dt=0){
    if(disposed)return
    const hidden=host.querySelector('dialog[open]')||canvas.hidden
    markers(hidden?[]:ui?.markers??[],hidden?null:ui?.streaks)
    if(ui?.speech!==spoken){
      spoken=ui?.speech
      schoolView.speech(spoken)
    }
    pending=chasing=null
    if(!hidden&&ui?.chase){
      const p=crowd.people.find(a=>a.info.id===ui.chase.id)
      if(p&&!p.finished&&!p.fallen)chasing={p,crowd,view:meta.chase.rect,dt,reports:[ui.chase,...ui.chase.others]}
    }
    drawTimers()
    if(!hidden&&ui?.witness?.w&&ui.witness.h){
      const p=crowd.people.find(a=>a.info.id===ui.witness.id)
      if(p&&!p.finished&&!p.fallen)pending={p,crowd,view:ui.witness,dt}
    }
  }

  // Reuse the live rig, lighting and renderer. The installed WitnessPOV is
  // parented to the speaker, facing back at their head from one metre away.
  function witness(renderer,level){
    if(disposed)return
    if(chasing){
      drawTimers()
      drawPass(renderer,level,chasing,chase)
    }
    if(pending)drawPass(renderer,level,pending,portrait)
  }
  function drawPass(renderer,level,shot,lens){
    const {p,crowd}=shot
    const view=lens===chase?shot.view:witnessViewport(innerWidth,innerHeight,shot.view,
      host.querySelector('canvas.schoolMinimap:not([hidden])')?.getBoundingClientRect(),
      document.documentElement.classList.contains('touchEnabled'))
    if(!view.w||!view.h)return
    const visible=p.rig?.root.visible??false
    const rig=crowd.show(p)
    if(!visible){
      rig.root.position.set(p.x,p.y,p.z)
      rig.root.rotation.y=p.angle
      // The main camera may have culled this student behind the player.
      studentMotion(p,p.pose,p.role)
      if(!(p.response?.time>=0&&p.proto.clips[p.response.clip])&&
         (p.pose!==20||!p.staging?.clip||!p.proto.clips[p.staging.clip]))rig.update(shot.dt)
      shot.dt=0
    }
    if(lens===chase)offset.fromArray(meta.chase.at)
    else offset.set(0,0,shot.view.z).applyQuaternion(pov).add(eye)
    turn.setFromAxisAngle(up,p.angle)
    offset.applyQuaternion(turn)
    lens.position.set(p.x+offset.x,p.y+offset.y,-p.z-offset.z)
    lens.quaternion.multiplyQuaternions(turn,lens===chase?chaseFacing:pov)
    lens.quaternion.x*=-1
    lens.quaternion.y*=-1
    renderer.getViewport(viewport)
    renderer.getScissor(scissor)
    const clipped=renderer.getScissorTest()
    const x=viewport.x+viewport.z*view.x,y=viewport.y+viewport.w*view.y
    const width=viewport.z*view.w,height=viewport.w*view.h
    lens.aspect=width/height
    lens.updateProjectionMatrix()
    // Unity's witness camera clears depth only and culls by layer.
    // Expose the witness and its lights to the secondary camera for this pass.
    const previous=level.background,autoClear=renderer.autoClear,masks=[]
    lens.layers.mask=lens===chase?meta.chase.mask:meta.witness.mask
    function expose(node){
      masks.push([node,node.layers.mask])
      node.layers.mask|=lens.layers.mask
    }
    try{
      rig.root.traverse(expose)
      for(const light of level.children)if(light.isLight)expose(light)
      renderer.setViewport(x,y,width,height)
      renderer.setScissor(x,y,width,height)
      renderer.setScissorTest(true)
      if(lens===chase)renderer.autoClear=true
      else if(meta.witness.depthOnly){
        renderer.autoClear=false
        level.background=null
        renderer.clearDepth()
      }
      renderer.render(level,lens)
    }finally{
      for(const [node,mask] of masks)node.layers.mask=mask
      renderer.autoClear=autoClear
      level.background=previous
      renderer.setScissorTest(clipped)
      renderer.setScissor(scissor)
      renderer.setViewport(viewport)
      rig.root.visible=visible
    }
  }

  function dispose(){
    disposed=true
    pending=chasing=null
    layer.remove()
  }
  signal.addEventListener('abort',dispose,{once:true})
  return {draw,witness,dispose}
}
