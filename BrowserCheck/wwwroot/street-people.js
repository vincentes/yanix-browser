import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'

// The source animation object stays below the civilian controller, retaining
// the animated body's local offset, proportions and own expression layer.
export function streetPeople(root,source){
  const actors=source.data.pedestrians.map(person=>{
    const {path,walk,idle,face,frame}=person
    const rig=makeRig(source,person.rig,null,null,{clip:face})
    const model=rig.root
    model.name='Street '+person.animation
    new T.Matrix4().set(...frame).decompose(model.position,model.quaternion,model.scale)
    root.add(model)
    rig.play(path?walk:idle,0)
    rig.update(0)
    return {rig,advance:path?walker(model,rig,person):null}
  })
  let outline,rim
  return (dt,settings)=>{
    if(outline!==settings.DisableOutlines||rim!==settings.RimLight){
      outline=settings.DisableOutlines
      rim=settings.RimLight
      for(const {rig} of actors)rig.style.quality(settings)
    }
    if(!dt)return
    for(const {rig,advance} of actors){
      advance?.(dt)
      rig.update(dt)
    }
  }
}

function walker(model,rig,{path,walk,idle}){
  const {stops,routes,maxSpeed,maxAcceleration,rotationSpeed,pickNextWaypointDist}=path
  const acceleration=maxAcceleration<0?-maxAcceleration*maxSpeed:maxAcceleration
  const pos=model.position
  const turn=rotationSpeed*Math.PI/180
  let leg=0,route=path.approach,index=0,speed=0,dwell=0
  let yaw=new T.Euler().setFromQuaternion(model.quaternion,'YXZ').y
  const wrap=x=>Math.atan2(Math.sin(x),Math.cos(x))
  return dt=>{
    const [x,z,facing]=stops[leg]
    // StreetCivilianScript changes to idle inside .55 m, eases onto the
    // exact destination, then cycles to the next target after 13.5 s.
    if(dwell||Math.hypot(x-pos.x,z-pos.z)<.55){
      if(!dwell)rig.play(idle,.3)
      pos.x+=(x-pos.x)*dt
      pos.z+=(z-pos.z)*dt
      yaw+=wrap(facing-yaw)*Math.min(1,10*dt)
      model.rotation.y=yaw
      dwell+=dt
      if(dwell>13.5){
        leg=(leg+1)%stops.length
        route=routes[leg]
        index=dwell=speed=0
        rig.play(walk,.3)
      }
      return
    }
    // Follow the scanned route. AIPath looks ahead while approaching
    // turns, allowing a small amount of rounding at shop corners.
    const last=route.length-1
    while(index<last&&Math.hypot(route[index][0]-pos.x,route[index][1]-pos.z)<.18)index++
    let dx=route[index][0]-pos.x,dz=route[index][1]-pos.z
    const dist=Math.hypot(dx,dz)
    if(index<last&&dist<pickNextWaypointDist){
      const [nx,nz]=route[index+1]
      const ahead=Math.min(.18,pickNextWaypointDist-dist)
      const mix=ahead/Math.max(.001,Math.hypot(nx-route[index][0],nz-route[index][1]))
      dx+=mix*(nx-route[index][0])
      dz+=mix*(nz-route[index][1])
    }
    const bearing=Math.atan2(dx,dz)
    yaw+=T.MathUtils.clamp(wrap(bearing-yaw),-turn*dt,turn*dt)
    model.rotation.y=yaw
    const target=maxSpeed*(path.slowWhenNotFacingTarget?Math.max(.2,Math.cos(bearing-yaw)):1)
    speed+=T.MathUtils.clamp(target-speed,-acceleration*dt,acceleration*dt)
    pos.x+=Math.sin(bearing)*speed*dt
    pos.z+=Math.cos(bearing)*speed*dt
  }
}
