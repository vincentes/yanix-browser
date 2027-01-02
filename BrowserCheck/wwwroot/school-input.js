// One wheel notch maps to the 0.1 step used by the Windows scroll axis.
// Accept touchpads and browsers that report lines instead of CSS pixels.
export function wheelSteps({deltaY,deltaMode}){
  return -deltaY/(deltaMode===1?3:deltaMode===2?1:100)
}

export function schoolZoom(){
  const limit=x=>Math.min(.4,Math.max(0,x))
  const view={distance:2,height:1,focus:2}
  let desired=2,zoom=0,target=0
  function scroll(steps){
    target=limit(target+steps*.1)
    desired-=steps*1.5
  }
  function restore(distance){
    zoom=target=limit((2-distance)*.3)
    view.focus=2-zoom*3.75
    view.height=1+zoom
    view.distance=desired=distance
  }
  function step(dt,stance,boxed=false){
    // ZoomScript updates the pivot height and camera arm independently.
    // The box increases the maximum orbit distance but leaves the minimum.
    if(stance===2)target=Math.min(.3,target)
    const y=stance===2?.2:stance===1?.6:1
    view.height+=(y+zoom-view.height)*Math.min(1,5*dt)
    zoom+=Math.sign(target-zoom)*Math.min(Math.abs(target-zoom),dt)
    const min=2-zoom*3.33333
    view.distance=desired=Math.max(min,Math.min(min+(boxed?3:0),desired))
    view.focus=2-zoom*3.75
    return view
  }
  return {scroll,step,restore,view}
}

export function cameraFov(fov,dt,keys,pad){
  const zoomIn=Number(keys.has('Tab'))-Number(keys.has('ShiftLeft')||keys.has('TouchZoomOut'))
  const up=Number(!!pad?.buttons[12]?.pressed)-Number(!!pad?.buttons[13]?.pressed)
  return Math.max(30,Math.min(60,fov-zoomIn*dt*100-up))
}

// PromptScript chooses the first held button, resets the other circles
// and drains the nearest eligible prompt at two units per second.
const buttons=['KeyE','KeyQ','KeyF','KeyR']
export function promptCode(choice){
  if(choice?.key)return choice.key.startsWith('Key')?choice.key:'Key'+choice.key
  return buttons[['','B','X','Y'].indexOf(choice?.button??'')]??buttons[0]
}

// DialogueWheelScript reads two simultaneous axes. The smaller task
// wheels use cardinal directions instead of six diagonal sectors.
export function wheelDirection(x,y,count){
  if(count===4){
    if(Math.abs(x)>.5&&Math.abs(y)<.5)return x>0?2:4
    if(Math.abs(y)>.5&&Math.abs(x)<.5)return y>0?1:3
  }else{
    if(Math.abs(y)>.5&&Math.abs(x)<.5)return y>0?1:4
    if(x>.5&&y!==0)return y>0?2:3
    if(x<-.5&&y!==0)return y>0?6:5
  }
  return 0
}

// DialogueWheelScript integrates the second stick and relative Mouse X/Y
// into a small bounded cursor. One desktop mouse unit is 0.1 axis units.
// Accumulate pixels first to keep a 100-pixel movement exactly on the edge.
export function wheelCursor(){
  const clamp=x=>Math.max(-110,Math.min(110,x))
  let x=0,y=0
  return {
    move(dx,dy,count){
      x=clamp(x+dx)
      y=clamp(y+dy)
      if(count===4&&Math.abs(x)>=100&&Math.abs(y)>=100)return 0
      if(Math.abs(y)>100&&Math.abs(x)<100)return y>0?1:count/2+1
      if(Math.abs(x)<=100)return 0
      if(count===4)return x>0?2:4
      if(!y)return 0
      return x>0?(y>0?2:3):(y>0?6:5)
    },
    clear(){x=y=0}
  }
}

export function schoolInput({posture,setPosture,giggle,trail,windowForTrail}){
  let crouch,control,route,press
  function cancel(){
    press=crouch=control=route=null
  }
  function down(code,at){
    switch(code){
      case 'KeyC':{
        const from=posture()
        if(!crouch)crouch={from,at}
        if(from!==1)setPosture(1)
        control=null
        return true
      }
      case 'KeyT':
        if(!route){route={at};trail()}
        return true
      case 'ControlLeft':
        if(!control)control={at}
        return true
    }
    return false
  }
  function up(code,at,allowed){
    if(press?.code===code)press=null
    if(code==='KeyC'&&crouch){
      if(allowed&&posture()===1&&crouch.from!==2){
        if(at-crouch.at>500)setPosture(2)
        else if(crouch.from===1)setPosture(0)
      }
      crouch=null
    }
    if(code==='KeyT')route=null
    if(code==='ControlLeft'&&control){
      const tap=at-control.at<500
      control=null
      if(allowed&&tap&&!posture())giggle()
    }
  }
  function step(at,allowed){
    if(!allowed){cancel();return false}
    if(crouch&&crouch.from!==2&&posture()===1&&at-crouch.at>500)setPosture(2)
    if(route&&at-route.at>=1000){
      route=null
      windowForTrail()
    }
    return !!control&&at-control.at>=500
  }
  function progress(choice,keys,at){
    const code=buttons.find(key=>keys.has(key))
    if(code&&choice?.alternates&&promptCode(choice)!==code)
      choice=choice.alternates.find(row=>promptCode(row)===code)
    if(!choice||choice.locked||!code||code!==promptCode(choice)){
      if((press?.person||press?.campus)&&keys.has(press.code))press.done=true
      else if(!press?.done||!keys.has(press.code))press=null
      return false
    }
    if(press?.done)return false
    const target=choice.target??choice.label
    const anchor=choice.at
    // Do not transfer a held conversation to the next person crossing
    // the prompt. A fresh press selects a different student or object.
    if(press?.code===code&&(press.person&&press.person!==choice.social||
      (press.campus||choice.campus)&&press.target!==target)){
      press.done=true
      return false
    }
    if(!press||press.code!==code||press.target!==target||(!choice.social&&anchor&&press.anchor&&
      Math.hypot(anchor[0]-press.anchor[0],anchor[1]-press.anchor[1],anchor[2]-press.anchor[2])>.7)){
      press={code,target,at,person:choice.social,campus:choice.campus}
    }
    press.anchor=anchor?.slice()
    const duration=choice.hold??.5
    choice.held=duration>0?Math.max(0,1-(at-press.at)/(1000*duration)):0
    if(choice.held>0)return false
    press.done=true
    choice.action()
    return true
  }
  return {down,up,step,progress,cancel,get target(){return !press?.done?press?.person:null}}
}
