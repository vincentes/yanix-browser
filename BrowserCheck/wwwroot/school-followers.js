import * as T from './vendor/three.module.min.js'

// FollowCountdown and Countdown have different heights and colours. Use
// each prefab's own world-space panel with the same radial fill treatment.
export function countdownSprite(rows,level,view,signal){
  const base=rows[0]
  const ring=rows.find(r=>r.name==='Timer').widgets[0]
  const shade=rows.find(r=>r.name==='TimerBG').widgets[0]
  const canvas=document.createElement('canvas')
  canvas.width=ring.w;canvas.height=ring.h
  const ctx=canvas.getContext('2d')
  const texture=new T.CanvasTexture(canvas)
  texture.colorSpace=T.SRGBColorSpace
  const timer=new T.Sprite(new T.SpriteMaterial({map:texture,depthWrite:false,transparent:true}))
  timer.name=base.name
  timer.visible=false
  timer.scale.set(ring.w*base.s[0],ring.h*base.s[1],1)
  level.add(timer)
  let drawn
  signal.addEventListener('abort',()=>{
    timer.removeFromParent()
    timer.material.dispose()
    texture.dispose()
  },{once:true})
  return (owner,fill)=>{
    timer.visible=!!owner&&!owner.finished
    if(!timer.visible)return
    timer.position.set(owner.x+base.p[0],owner.y+base.p[1],-owner.z-base.p[2])
    if(drawn===fill)return
    drawn=fill
    ctx.clearRect(0,0,ring.w,ring.h)
    view.drawSprite(ctx,shade)
    ctx.save()
    const x=ring.w/2,y=ring.h/2
    ctx.beginPath()
    ctx.moveTo(x,y)
    ctx.arc(x,y,Math.hypot(x,y),Math.PI/2,Math.PI/2+Math.PI*2*fill)
    ctx.closePath()
    ctx.clip()
    view.drawSprite(ctx,{...ring,fill:1})
    ctx.restore()
    texture.needsUpdate=true
  }
}

export function schoolFollowers({definition,level,view,crowd,call,signal}){
  const timer=countdownSprite(definition.prefabs.Follow,level,view,signal)
  let state,owner,left=0
  function status(id=0){
    const info=call('SchoolFavor',id)
    const people=crowd.people
    owner=info.id?people.find(p=>p.info.id===info.id):undefined
    for(const p of people){
      p.busy=info.busy.includes(p.info.id)
      if(p.info.id>89)p.report=info.report
    }
    if(info.speech!==state?.speech)view.speech(info.speech)
    state=info
    left=owner?.rig?.root.visible ? .08 : .32
    if(!owner)timer()
  }
  function tick(dt){
    if((left-=dt)<=0)status()
    timer(owner?.rig?.root.visible?owner:null,state?.fill)
  }
  function stop(person){
    if(person!==owner)return
    return {at:[person.x,person.y+1.5,person.z],caption:state.caption,
      label:state.caption+' '+person.info.name,action:()=>status(person.info.id)}
  }
  return {tick,stop,refresh:()=>status()}
}
