import * as T from './vendor/three.module.min.js'
import {trueEnding} from './story-ending.js'
import {streetDialogue} from './story-street.js'
import {courtyard} from './story-sequence.js'
import {physicalFov} from './story-curves.js'

const rad=Math.PI/180
const flip=new T.Matrix4().makeScale(1,1,-1)
const scale=new T.Vector3(1,1,1)
function aim(angles){return new T.Euler(angles[0]*rad,angles[1]*rad,angles[2]*rad,'YXZ')}
function frameValue(points,t){
  let a=0,b=points.length-1
  if(t<=points[a][0])return points[a][1]
  if(t>=points[b][0])return points[b][1]
  while(a+1<b){
    const mid=(a+b)>>1
    if(points[mid][0]<t)a=mid
    else b=mid
  }
  return T.MathUtils.lerp(points[a][1],points[b][1],(t-points[a][0])/(points[b][0]-points[a][0]))
}

export function cameraTracks(name,world,rigs,camera,canvas){
  const bus=name==='BusStopScene',kitchen=name==='PostAmaiScene',weekend=name==='HomeScene'
  const nodes=new Map()
  const actors=new Map(rigs.map(([key,rig])=>[key,rig]))
  let cameraTrack
  for(const [key,rig] of rigs){
    const actor=world.data.cast[key]
    for(const [id,index] of Object.entries(actor.joints??{}))nodes.set(+id,rig.bones[index])
    if(kitchen&&key==='Camera')cameraTrack=actor
    if(actor.outfits)for(const mesh of rig.meshes)mesh.visible=false
  }
  if(name==='StreetScene')return streetDialogue(world,actors,nodes,camera)
  if(name==='GenocideScene')return courtyard(world,actors,nodes,camera,canvas)
  const ending=name==='TrueEndingScene'?trueEnding(world,actors,nodes,camera):null
  const tutorialHead=name==='KokonaTutorialScene'&&actors.get('AyanoAnim')?.bones[
    world.data.cast.AyanoAnim.bones.findIndex(b=>b[1].endsWith('/Neck/Head'))]
  const view=new T.Matrix4()
  const temp=new T.Vector3()
  let attachedBook=false,friendshipPosition,lensTime=0,lensAspect
  function updateLens(){
    if(!cameraTrack?.lens)return
    lensAspect=camera.aspect
    camera.fov=physicalFov(cameraTrack.lens,lensAspect,lensTime)
    camera.updateProjectionMatrix()
  }
  return {
    draw(){if(cameraTrack?.lens&&camera.aspect!==lensAspect)updateLens()},
    pose(s,key,pose,actor){
      if(name==='AbductionScene')return [actor.default,s.motion]
      if(weekend){
        if(actor.animator)return [actor.default,s.motion]
        if(key==='Ayano'&&!s.showHero)return null
      }
      if(kitchen&&!s.phone){
        const time=s.motion??0
        // Two recorded performances share the controller's fixed frame clock.
        const second=key==='SecondTake'||key==='SecondBoard'
        const first=key==='FirstTake'||key==='FirstBoard'
        if(first&&time>=18||second&&time<18)return null
        const elapsed=key==='Book'?Math.min(time,26+2/3):time
        return [actor.default,Math.max(0,elapsed-(second?18:0))]
      }
      if(key==='FriendshipCamera'&&pose)return [pose[0],pose[1]]
      return pose
    },
    set(s){
      if(ending)return ending(s)
      if(tutorialHead){
        // The controller follows AyanoHead. Its animated transform only
        // exists here, and the lens uses depth along the viewing axis.
        const depth=-camera.worldToLocal(tutorialHead.getWorldPosition(temp)).z
        camera.userData.storyFocus=depth>camera.near?depth:null
      }
      if(weekend)canvas.style.filter='brightness('+Math.max(0,1-(s.dark??0))+')'
      if(bus){
        canvas.style.filter='brightness('+Math.max(0,1-(s.dark??0))+')'
        // Keep both faces and the carried box in frame as she crosses.
        if(s.phase===1)camera.position.y=Math.max(camera.position.y,1.07)
      }
      for(const [id,[p,r,up]] of Object.entries(s.parts??{})){
        const joint=nodes.get(+id)
        if(!joint||kitchen&&+id===1520)continue
        if(name==='LivingRoomScene'&&+id===3033){
          // The level is offset from the recorded camera path.
          const [x,y,z]=s.cameraOffset
          const rig=actors.get('FriendshipCamera')
          const [clip,time]=s.cast.FriendshipCamera
          const action=rig.actions.get(clip)
          if(action){
            friendshipPosition??=action.getClip().tracks.find(row=>row.name==='joint0.position').createInterpolant()
            joint.position.fromArray(friendshipPosition.evaluate(time)).add(temp.set(x,y,z))
          }
          continue
        }
        if(kitchen&&+id===2828&&up===2133){
          // Preserve world position on parenting. The controller can seek
          // across the handoff in one tick, including a held skip.
          if(!attachedBook){
            const take=actors.get('SecondTake')
            const clip=world.data.cast.SecondTake.default
            take.seek(clip,26+2/3-18)
            nodes.get(up).attach(actors.get('Book').root)
            take.seek(clip,Math.max(0,s.motion-18))
            attachedBook=true
          }
          continue
        }
        const parent=nodes.get(up)
        if(parent&&parent!==joint.parent)parent.add(joint)
        if(p)joint.position.fromArray(p)
        if(r)joint.rotation.copy(aim(r))
      }
      if(weekend){
        const eye=nodes.get(36191)
        eye.updateWorldMatrix(true,false)
        view.copy(eye.matrixWorld)
      }else if(kitchen&&nodes.has(1520)){
        const eye=nodes.get(1520)
        eye.updateWorldMatrix(true,false)
        view.copy(eye.matrixWorld)
        if(cameraTrack.lens){
          lensTime=s.motion??0
          updateLens()
        }else if(cameraTrack.fov?.length){
          camera.fov=frameValue(cameraTrack.fov,s.motion??0)
          camera.updateProjectionMatrix()
        }
      }else if(s.camera&&nodes.has(s.cameraParent)){
        const parent=nodes.get(s.cameraParent)
        parent.updateWorldMatrix(true,false)
        const local=temp.fromArray(s.camera)
        if(s.cameraParent===3033&&s.osana&&s.branch!==3){
          const close=parent.position.z-s.cameraOffset[2]<=2.4
          local.x+=(close?-.65:-1.55)-(local.x< -1?-1.55:-.65)
        }
        view.compose(local,new T.Quaternion().setFromEuler(aim(s.angles)),scale)
        view.premultiply(parent.matrixWorld)
      }else return
      view.multiply(flip).decompose(camera.position,camera.quaternion,temp)
      if(nodes.has(s.cameraTarget))camera.lookAt(nodes.get(s.cameraTarget).getWorldPosition(temp))
    }
  }
}
