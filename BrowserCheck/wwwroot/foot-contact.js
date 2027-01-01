import {Vector3} from './vendor/three.module.min.js'

// The two FootprintSpawner children in SchoolScene sit below the ankle.
// Home and street use FootstepScript on the ankle itself. Both student
// prefabs use the ankle as well, including the longer male lower leg.
const school={up:.025,down:.02},other={up:.15,down:.10},student={up:.10,down:.10}
export function audibleMotion(p,distanceSquared){
  if(distanceSquared>19*19||p.finished||p.fallen||p.pose>=8&&p.pose<=10)return false
  return p.pose===1||p.pose===2||p.pose===34||!!p.response||!!p.staging
}

function pair(rig,person){
  function foot(left){
    const name=left?'LeftFoot':'RightFoot'
    const bone=person?rig.bones[person.proto.bones.findIndex(b=>b[1].endsWith('/'+name))]:rig.joint(name)
    return {left,bone,up:false,age:0}
  }
  return {feet:[foot(true),foot(false)],distance:0,still:0,since:1}
}

function running(rig,person,speed){
  // During a crossfade the older action can still have more weight than
  // the sprint that already controls the player's speed.
  if(person?.pose===2||person?.role==='run'||!person&&speed>3)return true
  let weight=0,clip=''
  for(const [name,action] of rig.actions){
    if(action.isRunning()&&action.getEffectiveWeight()>weight){
      weight=action.getEffectiveWeight()
      clip=name
    }
  }
  if(/run|sprint|dash/i.test(clip))return true
  return !/walk/i.test(clip)&&speed>(person?2.2:3)
}

export function footContacts(emit){
  const active=new Map(),point=new Vector3()
  let frame=0,closed=false

  function sample(dt,rig,at,person,threshold,ground){
    let trail=active.get(rig)
    if(!trail){
      trail=pair(rig,person)
      active.set(rig,trail)
      trail.x=at.x;trail.y=at.y;trail.z=at.z
    }
    trail.frame=frame
    trail.since+=dt
    trail.still+=dt
    const travel=Math.hypot(at.x-trail.x,at.z-trail.z)
    const rise=Math.abs(at.y-trail.y)
    trail.x=at.x;trail.y=at.y;trail.z=at.z
    // Crowd snapshots arrive at up to 40 Hz. Their animation can continue
    // on an intervening render frame even when root coordinates repeat.
    const elapsed=Math.min(.1,trail.still)
    if(travel>.0001){
      trail.speed=travel/elapsed
      trail.still=0
    }
    const stillLimit=person ? .055 : 0
    if(rise>.8||travel>Math.max(.5,elapsed*12)||trail.still>stillLimit||!(trail.speed>.09)){
      trail.distance=0
      for(const foot of trail.feet){foot.up=false;foot.age=0}
      return
    }
    trail.distance+=travel
    for(const foot of trail.feet){
      if(!foot.bone)continue
      if(threshold===school)point.set(foot.left ? .007 : -.007,-.07,.06)
      else point.set(0,0,0)
      foot.bone.localToWorld(point)
      // Rigs are under a reflected group. Emit the same game coordinates
      // as pos and crowd.people even before the next renderer traversal.
      const x=at.x+point.x-rig.root.position.x
      const z=at.z-point.z-rig.root.position.z
      const h=point.y-rig.root.position.y
      foot.age+=dt
      if(h>threshold.up)foot.up=true
      else if(foot.up&&h<threshold.down){
        foot.up=false
        // Suppress a second crossing by the same ankle during a blend.
        const gap=trail.last===foot.left ? .44 : .16
        if(trail.since>gap&&trail.distance>.04){
          const fraction=Math.max(0,Math.min(1,(foot.h-threshold.down)/(foot.h-h)))
          const px=foot.x+(x-foot.x)*fraction,pz=foot.z+(z-foot.z)*fraction
          const floor=ground?.(px,pz,at.y)??at.y
          const run=running(rig,person,trail.speed)
          const fall=(foot.h-h)/foot.age
          const normal=run ? (person ? .5 : 1.3) : .24
          const strength=.88+Math.min(.31,Math.max(0,fall/normal)*.12)
          emit({x:px,y:floor,z:pz,left:foot.left,running:run,strength,person})
          trail.last=foot.left
          trail.since=trail.distance=0
        }
      }
      if(foot.h!==h)foot.age=0
      foot.h=h;foot.x=x;foot.z=z
    }
  }

  function update(dt,hero,pos,crowd,stance=0,canMove=true,ground){
    if(closed)return
    if(!pos||!(dt>0&&dt<=.2)){active.clear();return}
    frame++
    // FootprintSpawner.Update suppresses crouching and crawling.
    if(hero&&canMove&&!stance)sample(dt,hero,pos,null,crowd?school:other,ground)
    if(crowd)for(const p of crowd.people){
      if(!p.rig)continue
      const dx=p.x-pos.x,dy=p.y-pos.y,dz=p.z-pos.z
      if(audibleMotion(p,dx*dx+dy*dy+dz*dz))
        sample(dt,p.rig,p,p,student,ground)
    }
    for(const [rig,trail] of active)if(trail.frame!==frame)active.delete(rig)
  }
  return {update,dispose(){closed=true;active.clear()}}
}
