// The roaming camera uses the game's normal wall and ramp casts. Door
// panels move to a vision-only layer when they start animating, so test
// their live transforms separately without changing anyone's sight mask.
function panelLimit(panels,p,yaw,pitch,length,lens,padding=0){
  if(!panels.length)return length
  const s=Math.sin(yaw),c=Math.cos(yaw),tilt=Math.sin(pitch),up=Math.cos(pitch)
  const h=lens.near*Math.tan(lens.fov*Math.PI/360),w=h*lens.aspect
  // Sweep the projected near plane, including both sides of sliding and
  // swinging doors. A disabled movement collider can still be visible.
  panel:for(const b of panels){
    const x=p.x-b.x,y=p.y-b.y,z=p.z-b.z
    const range=length+b.r+w+padding
    if(Math.abs(x)>range||Math.abs(z)>range||Math.abs(y)>b.dy+h+length*Math.abs(tilt))continue
    const dx=-s*b.a-c*b.b,dz=-c*b.a+s*b.b
    let lo=-Infinity,hi=length+lens.near
    for(let i=0;i<3;i++){
      const from=i===0?x*b.a+z*b.b:i===1?z*b.a-x*b.b:y
      const dir=i===0?dx*up:i===1?dz*up:-tilt
      const radius=i===0?b.w+padding+Math.abs(dz)*w+Math.abs(dx*tilt)*h:
        i===1?b.d+Math.abs(dx)*w+Math.abs(dz*tilt)*h:b.dy+up*h
      if(Math.abs(dir)<1e-7){
        if(Math.abs(from)>radius)continue panel
      }else{
        const a=(-radius-from)/dir,d=(radius-from)/dir
        lo=Math.max(lo,Math.min(a,d))
        hi=Math.min(hi,Math.max(a,d))
        if(hi<lo||hi<=0)continue panel
      }
    }
    // A closing panel can pass through the pivot. Keep the side facing
    // away from the door free to move back out of the occupied volume.
    if(lo<=0&&hi<2*lens.near)continue
    length=Math.min(length,Math.max(.05,lo-lens.near))
  }
  return length
}

const clamp=(x,min,max)=>Math.max(min,Math.min(max,x))

export function schoolCamera(sight,boxes){
  const panels=boxes.filter(b=>b.acousticDoor)
  const opening=new Float32Array(panels.length),closing=[]
  const ahead={x:0,y:0,z:0}
  let ready=false,visible=true,arm,offset,velocity
  let x=0,y=0,z=0,yaw=0,pitch=0
  function limit(p,a,b,d,lens){
    // Query beyond the requested endpoint by the safety margin. A wall
    // entering the last centimetre should not snap the view 20 cm closer.
    const wall=sight.clipCamera(p,a,b,d+2*lens.near,lens)
    return panelLimit(panels,p,a,b,Math.min(wall,d),lens)
  }
  function frame(focus,distance,lens,stance){
    // With the boom compressed a level view can crop the top of the
    // character's head. Lift the aim modestly, without defeating a low
    // ceiling, manual zoom or the deliberately low crawling camera.
    const weight=clamp((distance-1.3)/.7,0,1)*clamp(1.6-2*Math.abs(pitch),0,1)
    const lift=clamp((1.42-arm)*.39,0,.34)*weight*(stance===2?0:stance===1?.6:1)
    if(lift>.005){
      const allowed=limit(focus,yaw,-Math.PI/2,lift,lens)
      if(allowed>.05||allowed===lift){
        focus.y+=allowed
        if(limit(focus,yaw,pitch,arm,lens)<arm-.0001)focus.y-=allowed
      }
    }
    return arm
  }
  // Input is the raw pivot each frame. Move it in place to the safe
  // shoulder and eye position used by the renderer.
  function step(focus,side,look,tilt,distance,lens,elapsed,stance=0){
    const dt=clamp(elapsed,0,.1)
    const dx=focus.x-x,dy=focus.y-y,dz=focus.z-z
    const turn=Math.atan2(Math.sin(look-yaw),Math.cos(look-yaw)),rise=tilt-pitch
    const travel=dx*dx+dy*dy+dz*dz
    if(elapsed>.3||travel>1.44||Math.abs(turn)>1.5)ready=false
    x=focus.x;y=focus.y;z=focus.z;yaw=look;pitch=tilt
    // Clamp the shoulder pivot before tracing the arm. Starting the casts
    // inside a wall makes the wall invisible to the physics line test.
    if(side){
      const direction=Math.sign(side)
      const room=limit(focus,look-direction*Math.PI/2,0,Math.abs(side),lens)
      const wanted=room<=.05?0:room
      offset=direction*(!ready?wanted:Math.min(wanted,Math.abs(offset)+1.35*dt))
      focus.x+=offset*Math.cos(look)
      focus.z-=offset*Math.sin(look)
    }else offset=0
    const safe=limit(focus,look,tilt,distance,lens)
    // A sliding panel moves across the arm, not along it. Anticipate
    // the final part of its closing travel before it reaches the lens.
    closing.length=0
    for(let i=0;i<panels.length;i++){
      const value=panels[i].acousticDoor.aperture
      if(ready&&value<opening[i]-.00001)closing.push(panels[i])
      opening[i]=value
    }
    const hide=distance<=.8?.8:.62+.18*Math.max(0,-Math.sin(tilt))
    if(!ready){
      ready=true
      arm=safe
      velocity=0
      visible=safe>hide
      return frame(focus,distance,lens,stance)
    }
    let target=safe
    // A short prediction starts the inward move before the view crosses
    // a jamb or stair landing. Never use it to relax the current hard cap.
    if(dt>0&&travel+turn*turn+rise*rise>1e-7){
      const lead=Math.min(4,.075/dt)
      const angle=look+clamp(turn*lead,-.44,.44)
      const pitchNext=clamp(tilt+clamp(rise*lead,-.25,.25),-1.57,1.57)
      ahead.x=x+clamp(dx*lead,-.4,.4)+offset*Math.cos(angle)
      ahead.y=y+clamp(dy*lead,-.22,.22)
      ahead.z=z+clamp(dz*lead,-.4,.4)-offset*Math.sin(angle)
      const preview=limit(ahead,angle,pitchNext,distance,lens)
      if(preview<safe)target+=.8*(preview-safe)
    }
    const predicted=closing.length?panelLimit(closing,focus,look,tilt,target,lens,.18):target
    const closingAcross=predicted<target
    target=predicted
    // Critically damp the return after passing an obstruction. Integrate
    // in real seconds, with no stored spring momentum pushing into a wall.
    const speed=target>=arm?14:closingAcross?20:35
    const delta=arm-target
    const impulse=velocity+speed*delta,falloff=Math.exp(-speed*dt)
    arm=target+(delta+impulse*dt)*falloff
    velocity=(velocity-speed*impulse*dt)*falloff
    if(arm>=safe){arm=safe;velocity=0}
    arm=Math.max(.05,arm)
    visible=arm>hide+(visible?-.04:.04)
    return frame(focus,distance,lens,stance)
  }
  return {step,reset(){ready=false},get visible(){return visible}}
}
