import * as T from './vendor/three.module.min.js'

// The plate mesh lies in its local XY plane. Preserve the release angle
// in flight, then settle onto the floor about its lower edge.
function plateDrop(plate){
  const gravity=9.81
  const start=plate.position.clone(),release=plate.quaternion.clone()
  const box=new T.Box3().setFromObject(plate,true)
  const radius=.5*Math.max(box.max.x-box.min.x,box.max.z-box.min.z)
  const impact=Math.sqrt(2*Math.max(0,box.min.y)/gravity)
  const up=new T.Vector3(0,1,0)
  const normal=new T.Vector3(0,0,1).applyQuaternion(release)
  const flat=new T.Quaternion().setFromUnitVectors(normal,up).multiply(release)
  const tilt=normal.angleTo(up)
  const settle=Math.max(.02,Math.sqrt(2*radius*tilt/gravity))
  const center=plate.position.clone()
  center.y=0
  plate.quaternion.copy(flat)
  plate.position.copy(center)
  center.y=-box.setFromObject(plate,true).min.y
  return t=>{
    if(t<impact){
      plate.position.copy(start)
      plate.position.y-=.5*gravity*t*t
      plate.quaternion.copy(release)
    }else if(t<impact+settle){
      const fraction=(t-impact)/settle
      plate.quaternion.copy(release).slerp(flat,fraction*(2-fraction))
      plate.position.copy(center)
      plate.position.y-=box.setFromObject(plate,true).min.y
    }else{
      plate.quaternion.copy(flat)
      plate.position.copy(center)
    }
  }
}

// The pause, prop release and handoff are driven by the controller clock.
// Sample the hand at release even if a dialogue advance skips that frame.
export function trueEnding(world,actors,nodes,camera){
  const ryoba=actors.get('Ryoba')
  const plate=nodes.get(700)
  const letter=world.root.children.filter(m=>m.userData.era===719)
  const scale=new T.Vector3()
  let drop
  const target=new T.Vector3(.5,1.3,0),neck=new T.Vector3()
  let previous=0,following=false
  return s=>{
    if(s.controller==='TimelineScript')return
    if(s.wait<4.9&&s.phase<=1){
      // Follow her descent from eye level until the controller cuts away.
      if(s.phase===0)neck.set(-1.85,2.4,1.2)
      else nodes.get(624).getWorldPosition(neck)
      camera.position.y=Math.min(1.89,neck.y+.09)
      camera.lookAt(neck.x,Math.min(2.22,neck.y-.1),neck.z)
    }
    if(s.dropped&&!drop){
      const [clip,t]=s.cast.Ryoba
      ryoba.seek(clip,7)
      world.root.attach(plate)
      drop=plateDrop(plate)
      ryoba.seek(clip,t)
    }
    if(drop)drop(Math.max(0,s.wait-9))
    const held=s.parts?.[719]
    if(held&&held[2]===594){
      const [p,r]=held
      const hand=nodes.get(594)
      hand.updateWorldMatrix(true,false)
      const parent=new T.Matrix4().copy(world.root.matrixWorld).invert().multiply(hand.matrixWorld)
      const rotation=new T.Euler(...r.map(a=>a*Math.PI/180),'YXZ')
      const local=new T.Matrix4().compose(new T.Vector3(...p),new T.Quaternion().setFromEuler(rotation),scale.set(-100,100,100))
      for(const m of letter){
        m.matrix.multiplyMatrices(parent,local)
        m.matrixWorldNeedsUpdate=true
      }
    }
    if(s.cameraTarget===637){
      nodes.get(624).getWorldPosition(neck)
      const dt=Math.max(0,s.wait-previous)
      if(!following&&dt>1)target.copy(neck)
      else target.lerp(neck,1-Math.exp(-dt))
      camera.lookAt(target)
      if(s.optics?.lens)s.optics.lens[0]=camera.position.distanceTo(neck)
      following=true
    }
    previous=s.wait
  }
}
