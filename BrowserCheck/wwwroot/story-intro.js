import * as T from './vendor/three.module.min.js'

const rad=Math.PI/180

export function introduction(world,rigs,camera){
  const p=new T.Vector3()
  const actor=world.data.cast.Yandere
  const bones=rigs.find(([key])=>key==='Yandere')[1].bones
  const spine=bones[actor.bones.findIndex(b=>b[1].endsWith('/Spine1'))]
  const head=bones[actor.bones.findIndex(b=>b[1].endsWith('/Neck/Head'))]
  function frameMeeting(s){
    // Keep the seated shot above the waist during the pan and handoff.
    const seated=s.cast?.Yandere&&s.timer>93&&s.timer<118
    const weight=seated?T.MathUtils.smoothstep(s.timer,93,94.5)*(1-T.MathUtils.smoothstep(s.timer,113,118)):0
    camera.zoom=1+weight*.36*(1-T.MathUtils.smoothstep(s.timer,101,105))
    camera.updateProjectionMatrix()
    camera.userData.storyFocus=s.cast?.Reflection?Math.abs(camera.position.z):null
    if(!weight)return
    camera.worldToLocal(spine.getWorldPosition(p))
    const half=-p.z*Math.tan(camera.fov*rad*.5)/camera.zoom
    camera.translateY(Math.max(0,p.y+half)*weight)
    camera.translateX(p.x*(1-1/camera.zoom))
    // The corrected camera is closer to her eyes than the original path.
    camera.worldToLocal(head.getWorldPosition(p))
    const focus=s.optics?.lens?.[0]
    if(focus&&p.z<-.05)camera.userData.storyFocus=T.MathUtils.lerp(focus,-p.z,weight)
  }
  return frameMeeting
}
