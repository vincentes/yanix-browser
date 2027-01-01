import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {actorAtlas} from './actor-materials.js'

const up=new T.Vector3(0,1,0)
const floor=new T.Vector3(),toe=new T.Vector3()

// Uniform materials are shared by all students. Keep each material variant
// immutable so one student changing at a locker does not alter another.
export function lockerModels(source){
  const swaps=new Map()
  function uniform(p,phase){
    if(p.uniformPhase===phase)return
    p.uniformPhase=phase
    const mesh=p.rig.meshes[0]
    p.schoolOutfit??=mesh.material
    const maps=p.variant.shoeMaps??p.proto.shoes.uniforms[p.variant.body]
    if(phase<0||!maps||!(maps[phase]>=0)){mesh.material=p.schoolOutfit;return}
    mesh.material=p.schoolOutfit.map((m,i)=>{
      if(p.info.male?i!==maps[2]:i>1)return m
      const k=m.uuid+'/'+maps[phase]
      if(!swaps.has(k)){
        const copy=actorAtlas(m,source.texture(maps[phase],[1,1,0,0]))
        swaps.set(k,copy)
      }
      return swaps.get(k)
    })
  }
  function setup(p){
    const data=p.proto.shoes
    const locker=new T.Group(),pair=new T.Group()
    p.rig.root.add(locker)
    locker.add(pair)
    const model=makeRig(source,data.model)
    const hand=data.hand.map(i=>p.rig.bones[i])
    const foot=data.foot.map(i=>p.rig.bones[i])
    const casual=data.pair.casual.map(([i])=>model.meshes[i])
    const school=data.pair.school.map(([i])=>model.meshes[i])
    for(const shoe of model.meshes)pair.add(shoe)
    return {locker,pair,hand,foot,casual,school}
  }
  function place(object,parent,at){
    if(object.parent!==parent)parent.add(object)
    object.position.fromArray(at)
    object.quaternion.identity()
    object.visible=true
  }
  function update(p){
    const data=p.proto.shoes
    if(!data)return
    const state=p.staging?.shoes
    const job=p.info.plan[p.phase]?.[1]
    if(!state){
      uniform(p,(p.phase===1&&job==='Locker'||job==='Exit')?0:-1)
      if(p.shoes?.active){
        for(const shoe of [...p.shoes.casual,...p.shoes.school])shoe.visible=false
        for(const joint of p.shoes.foot)joint.scale.setScalar(1)
        p.shoes.active=false
      }
      return
    }
    const {phase,exit,at,position,yaw}=state
    uniform(p,phase<8?1:exit?0:-1)
    if(!at)return
    const objects=p.shoes??=setup(p)
    const {locker,pair,hand,foot,casual,school}=objects
    const old=exit?school:casual,next=exit?casual:school
    const restart=!objects.active||objects.exit!==exit||objects.phase>phase
    locker.position.set(at[0]-p.x,at[1]-p.y,at[2]-p.z).applyAxisAngle(up,-p.angle)
    locker.rotation.y=at[3]-p.angle
    // Transform.parent preserves world poses. The two hands move the pairs
    // between the floor and the locker at separate points in the same clip.
    if(phase===2||phase===9){
      const joint=hand[phase===2?0:1]
      if(restart)place(pair,joint,[0,0,0])
      else if(pair.parent!==joint)joint.attach(pair)
    }else{
      place(pair,locker,position)
      pair.rotation.y=yaw
    }
    for(let i=0;i<2;i++){
      const size=phase<7?.9:1
      foot[i].scale.set(size,1,size)
      old[i].scale.setScalar(1)
      if(phase>=8)next[i].visible=false
      else if(phase===7&&i===0)place(next[i],foot[i],data.pair.casual[i][1])
      else place(next[i],pair,data.pair.school[i][1])
      if(phase<6-i){
        place(old[i],foot[i],data.pair.casual[i][1])
        old[i].scale.set(1/size,1,1/size)
      }else if(phase<9){
        if(restart||old[i].parent!==locker){
          place(old[i],foot[i],data.pair.casual[i][1])
          locker.worldToLocal(old[i].getWorldPosition(floor))
          locker.worldToLocal(old[i].localToWorld(toe.set(0,0,1)))
          place(old[i],locker,[floor.x,.05-at[1],floor.z])
          old[i].rotation.y=Math.atan2(toe.x-floor.x,toe.z-floor.z)
        }
      }else place(old[i],pair,[i?.041:-.041,.04271515,0])
    }
    objects.active=true
    objects.exit=exit
    objects.phase=phase
  }
  return {update,dispose(){
    for(const m of swaps.values())m.dispose()
    swaps.clear()
  }}
}
