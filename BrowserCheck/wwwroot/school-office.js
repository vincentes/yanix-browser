import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {packet,release} from './packet.js'
import {particleSystems} from './arcade-particles.js'
import {speechMotion} from './dialogue.js'

// The chair is animated in office-local coordinates. The two effect emitters
// follow the controller's contact points in the same reflected space as the cast.
export function schoolOffice({level,fetchBytes,signal,classic,actor,error}){
  let source,description,root,person,chair,pending,particles,emitters,elapsed
  let turn=0,tilt=0,base,previous
  const once=new Set(['HeadmasterScratch','HeadmasterRaiseTazer','HeadmasterLowerTazer'])
  const point=new T.Vector3(),aim=new T.Vector3()
  const lookTurn=new T.Quaternion(),facing=new T.Euler(0,0,0,'YXZ')
  async function load(){
    source=await packet(await fetchBytes('school-office'))
    if(signal.aborted){source.images.forEach(image=>image?.close());return}
    root=new T.Group()
    root.name='School office'
    root.scale.z=-1
    root.userData.images=source.images
    description=classic?source.data.classic:source.data.modern
    person=makeRig(source,description)
    chair=makeRig(source,source.data.chair)
    root.add(person.root,chair.root)
    level.add(root)
    particles=particleSystems({root,source,data:source.data})
    emitters=Object.keys(source.data.particles).map(Number)
    signal.addEventListener('abort',()=>{
      person.mixer.stopAllAction()
      chair.mixer.stopAllAction()
      release(root)
      root.removeFromParent()
    },{once:true})
  }
  function effects(state,dt){
    if(!state.shock&&elapsed==null)return
    elapsed=(elapsed??0)+dt
    const points=[person.bones[description.tip],actor().joint('Spine3')??actor().root]
    particles({particles:elapsed>1.4?[]:points.flatMap((bone,n)=>{
      bone.getWorldPosition(point)
      const p=[point.x,point.y,-point.z,0,0,0,1,1,1,1]
      return emitters.map(id=>({id,age:elapsed,p,serial:n*65536+id}))
    })})
  }
  return (state,dt,pos)=>{
    if(!state){
      if(root)root.visible=false
      return
    }
    if(!root){
      pending??=load().catch(e=>{if(!signal.aborted)error(e)})
      return
    }
    root.visible=true
    const {at,yaw,clip,time,blend,look,raised}=state
    const head=person.bones[description.head]
    if(base)head.quaternion.copy(base)
    person.root.position.fromArray(at)
    person.root.rotation.y=yaw
    chair.root.position.fromArray(state.chair)
    person.meshes[description.tazer].visible=raised
    if(clip!==previous){person.play(clip,previous?blend:0);previous=clip}
    const action=person.actions.get(clip)
    if(action){
      const duration=action.getClip().duration
      const cycle=clip==='HeadmasterDeskWritePingPong'
      const t=cycle?duration-Math.abs((time%(duration*2))-duration):
        once.has(clip)?Math.min(duration-.0001,time):time%duration
      action.time=t
      action.setEffectiveTimeScale(0)
    }
    person.update(dt)
    base??=new T.Quaternion()
    base.copy(head.quaternion)
    const f=1-Math.exp(-dt*10)
    aim.copy(pos).sub(person.root.position)
    const target=Math.atan2(aim.x,aim.z)-yaw
    turn+=f*((look?T.MathUtils.clamp(Math.atan2(Math.sin(target),Math.cos(target)),-1.05,1.05):0)-turn)
    tilt+=f*((look?Math.atan2((raised?1.6:1.16)-1.51,Math.max(1,Math.hypot(aim.x,aim.z))):0)-tilt)
    head.quaternion.multiply(lookTurn.setFromEuler(facing.set(tilt,turn,0)))
    person.bones[description.jaw].rotation.z=(30+5*speechMotion('office'))*Math.PI/180
    effects(state,dt)
  }
}
