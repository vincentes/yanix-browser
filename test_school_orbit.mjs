// Camera recovery and clipping against synthetic school geometry.
import assert from 'node:assert/strict'
import {registerHooks} from 'node:module'
registerHooks({load(url,context,next){
  return next(url,url.endsWith('.js')?{...context,format:'module'}:context)
}})
const {visibility}=await import('./BrowserCheck/wwwroot/visibility.js')
const {schoolCamera}=await import('./BrowserCheck/wwwroot/school-orbit.js')
const lens={near:.1,fov:60,aspect:844/390}
const point=(x=0,y=1.1,z=0)=>({x,y,z})
const block=(x,y,z,w,h,d)=>['Box',[w,0,0,x,0,h,0,y,0,0,d,z,0,0,0,1],false,0]
const view=(boxes=[],geometry=[])=>visibility(boxes,geometry,115146033)
const camera=(boxes=[],geometry=[])=>schoolCamera(view(boxes,geometry),boxes)
const close=(a,b,t=1e-5)=>assert.ok(Math.abs(a-b)<t,`${a} != ${b}`)

// The Class 1-1 door is moved to layer 26 by DoorScript. Keep the old
// visibility, photograph and movement settings, but protect the follow eye.
const portal={aperture:0}
const panels=[-1,1].map((sign,i)=>({
  id:i+10,layer:26,acousticDoor:portal,disabled:false,x:sign*.57,y:1.12,z:0,
  a:1,b:0,w:.57,d:.035,r:.905,dy:1.12
}))
const near=()=>point(0,1.1,.9)
assert.equal(view(panels).clipCamera(near(),0,-.16,2,lens),2)
function doors(fps){
  portal.aperture=0
  const cam=camera(panels),dt=1/fps
  function pose(aperture){
    portal.aperture=aperture
    panels.forEach((b,i)=>{
      b.x=(i?1:-1)*(.57+aperture)
      b.disabled=aperture>0
    })
    const p=near(),arm=cam.step(p,0,0,-.16,2,lens,dt)
    if(aperture<.12)assert.ok(arm<.8,'the near plane must stay in front of both panels')
    return arm
  }
  let last=pose(0)
  assert.ok(last>.74&&last<.80)
  assert.ok(cam.visible)
  let maxCut=0
  for(const target of [1,0]){
    for(let i=0;i<fps*2;i++){
      const arm=pose(portal.aperture+(target-portal.aperture)*3.6*dt)
      maxCut=Math.max(maxCut,Math.abs(last-arm))
      last=arm
    }
    if(target)close(last,2)
  }
  assert.ok(maxCut<14/fps,'no single-frame cut through a closing door')
  close(last,pose(0))
}
for(const fps of [30,60,120])doors(fps)
const closeUp=camera(panels)
const atDoor=near()
closeUp.step(atDoor,0,0,-.16,2,lens,1/60)
assert.ok(atDoor.y>1.3&&atDoor.y<1.4)
const crouched=near()
closeUp.step(crouched,0,0,-.16,2,lens,1/60,2)
close(crouched.y,1.1)

// The pivot must not start inside the wall, even if the shoulder offset
// is larger than the room available at the player's current position.
const wall=block(0,1.5,0,10,3,.24)
for(const side of [-.25,.25]){
  const cam=camera([],[wall]),focus=point(0,1.1,-.34)
  const arm=cam.step(focus,side,-Math.sign(side)*Math.PI/2,-.17,2,lens,1/60)
  assert.ok(focus.z<-.24)
  close(arm,2)
}
const wallCam=camera([],[wall])
const first=wallCam.step(point(0,1.1,2.13),0,0,0,2,lens,1/60)
const second=wallCam.step(point(0,1.1,2.11),0,0,0,2,lens,1/60)
assert.ok(first-second<.03,'no discontinuity at the far end of a cast')
wallCam.reset()
close(wallCam.step(point(0,1.1,5),0,0,0,2,lens,1/60),2)
close(wallCam.step(point(0,1.1,5),0,0,0,.667,lens,1/60),.667)
assert.equal(wallCam.visible,false)

// A repeated mobile drag across a jamb formerly retracted the whole arm
// in one frame. The final angle and zoom are still controlled by the game.
const jambs=[-1,1].map(s=>block(s*3.1,1.5,0,4,3,.24))
const drag=camera(panels,jambs)
let previous,maxCut=0
for(const yaw of [-.76,-.74,-.69,-.6,-.45,-.30,-.12,.05,.22,.36,.48,.56,.62,.67,.71,.75,.78,.8]){
  const origin=point(-.6,1.1,1.2)
  const arm=drag.step(origin,0,yaw,-.16,2,lens,1/60)
  if(previous)maxCut=Math.max(maxCut,previous-arm)
  previous=arm
}
assert.ok(maxCut<.23)

// Replay the same path with irregular input delivery and dropped frames.
// The final view is independent of cadence and the player stays visible.
let end
for(const pattern of [[1/60],[.008,.026,.016,.034,.012,.018,.048,.013,.025],[.019,.04,.065,.013,.047,.018]]){
  const cam=camera(panels,jambs)
  let t=0,i=0,arm
  while(t<1.6){
    const dt=pattern[i++%pattern.length]
    const yaw=-.76+1.56*Math.min(1,t/.19)
    const next=cam.step(point(-.6,1.1,1.2),0,yaw,-.16,2,lens,dt)
    if(arm)assert.ok(Math.abs(next-arm)<.36)
    assert.ok(cam.visible)
    arm=next
    t+=dt
  }
  end??=arm
  close(arm,end,.001)
}

// A tilted ramp should clip the camera only when the boom hits it.
// Sweep back down the same route to catch stale collision history.
const slope=['Ramp',[3.59,.05,0,-23.79,-1.99,.09,0,.96,0,0,4,-20,0,0,0,1],false,8,1]
const sight=view([],[slope])
const stairs=schoolCamera(sight,[])
for(const dir of [-1,1]){
  for(let i=0;i<=90;i++){
    const x=dir<0?-22-i*.04:-25.6+i*.04
    const focus=point(x,1.1+(-22-x)*.554,-20)
    const arm=stairs.step(focus,0,Math.PI/2,.24,2,lens,1/60)
    assert.ok(arm<=sight.clipCamera(focus,Math.PI/2,.24,2.2,lens)+1e-4)
  }
}
console.log('PASS mobile orbit, shoulder clearance, door movement, zoom recovery and stair clips')
