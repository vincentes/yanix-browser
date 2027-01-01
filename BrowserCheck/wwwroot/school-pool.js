// Osana's separate Animation component moves both ponytails while her
// ordinary dynamic bones are disabled. Keep the normal rig for reattachment.
import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {particleSystems} from './arcade-particles.js'
import {effect} from './sound.js'

export function poolTrip(source,root){
  const spec=source.data.pool
  if(!spec)return
  const draw=particleSystems({root,source,data:source.data})
  const inverse=new T.Matrix4(),local=new T.Matrix4(),center=new T.Vector3()
  const rotation=new T.Quaternion(),scale=new T.Vector3()
  const splashes=new Set()
  let hair,owner,active=false
  function release(){
    if(!owner)return
    owner.rig.meshes[3].visible=true
    hair.root.removeFromParent()
    owner=null
  }
  function update(event,crowd,quality){
    if(!event&&!active&&!owner&&!crowd.people.some(p=>p.staging?.pool?.sleep))return
    const particles=[]
    const person=event&&crowd.people.find(p=>p.staging?.pool?.hair)
    if(owner&&person!==owner)release()
    const stage=person?.staging,pool=stage?.pool
    if(person&&event.fallen===person.info.id&&(!person.fallen||!owner)){
      const rig=crowd.show(person)
      rig.root.position.set(person.x,person.y,person.z)
      rig.root.rotation.y=person.angle
      rig.setProps([])
      rig.costume(pool.swim?'swim':'')
      rig.seek(stage.clip,stage.time)
      person.fallen=person.finished=true
    }
    if(person?.rig&&person.rig.root.visible){
      if(!owner){
        if(!hair){
          hair=makeRig(source,spec.hair)
          // OsanaHairPhysics[2] and [3] move with the parent of the left
          // ponytail. attach() preserves both accessories' initial positions.
          const joint=name=>hair.bones[spec.hair.bones.findIndex(b=>b[1]===name)]
          const pivot=joint('Hair/TwintailLeft1').parent
          pivot.attach(joint('Bow'))
          pivot.attach(joint('FrontHair'))
        }
        owner=person
        owner.rig.meshes[3].visible=false
        owner.rig.root.add(hair.root)
      }
      hair.style.quality(quality)
      hair.seek(pool.hair,pool.time,/Loop|Sleep/.test(pool.hair))
    }
    for(const student of crowd.people){
      const age=student.staging?.pool?.sleep
      if(!spec.sleep||!age||!student.head||!student.rig.root.visible)continue
      student.head.updateWorldMatrix(true,false)
      inverse.copy(root.matrixWorld).invert()
      local.multiplyMatrices(inverse,student.head.matrixWorld).decompose(center,rotation,scale)
      center.y+=spec.sleep.offset[1]
      particles.push({id:spec.sleep.id,serial:-student.info.id,age,p:[...center,...spec.sleep.q,...spec.sleep.s]})
    }
    for(const row of event?.effects??[]){
      const model=row.steam?spec.steam:spec.splash
      if(!row.steam&&!splashes.has(row.serial)){
        splashes.add(row.serial)
        if(row.age<.25)effect('BigWaterSplash',{at:row.at})
      }
      if(model)particles.push({id:model.id,serial:row.serial,age:row.age,p:[...row.at,...model.q,...model.s]})
    }
    if(!event?.effects.length)splashes.clear()
    active=particles.length>0
    draw({particles})
  }
  function dispose(){release();hair?.dispose()}
  return {update,dispose}
}
