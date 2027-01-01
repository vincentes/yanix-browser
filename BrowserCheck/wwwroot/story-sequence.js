import * as T from './vendor/three.module.min.js'
import {sampleScalar} from './story-curves.js'

const flip=new T.Matrix4().makeScale(1,1,-1)
// In gradient mode, Unity interpolates from the equator colour toward
// either pole by the surface normal's Y component. Lambert materials
// reproduce it with a constant term and two opposing directional lights.
export function courtyardLight(scene,[intensity,sky,equator,ground],hemi){
  hemi.visible=false
  const middle=new T.Color(...equator)
  const scale=Math.PI*intensity
  scene.add(new T.AmbientLight(middle,scale))
  for(const [color,y] of [[sky,1],[ground,-1]]){
    const pole=new T.DirectionalLight(new T.Color(...color).sub(middle),scale)
    pole.position.set(0,y,0)
    scene.add(pole)
  }
}

export function courtyard(world,actors,nodes,camera,canvas){
  const parts=world.root.children.filter(mesh=>mesh.userData.era)
  const entry=world.data.cast
  const eye=nodes.get(13798)
  const mount=nodes.get(entry.Book.mount)
  const book=actors.get('Book').root.parent
  const girl=actors.get('Girl')
  const heads=[nodes.get(10084),nodes.get(9469)]
  const offset=new T.Vector3(),forward=new T.Vector3()
  const focus=new T.Vector3(),view=new T.Matrix4(),scale=new T.Vector3()
  const right=new T.Vector3(),up=new T.Vector3()
  let focusDistance=2,lastMotion=0
  function followFocus(s){
    if(!s.focusTarget||!s.optics?.lens)return
    const target=nodes.get(s.focusTarget)
    if(target&&s.frame<4482)target.getWorldPosition(focus)
    else if(s.focusPoint)focus.set(s.focusPoint[0],s.focusPoint[1],-s.focusPoint[2])
    else return
    if(s.motion<lastMotion){focusDistance=2;lastMotion=0}
    const distance=focus.distanceTo(camera.position)
    const step=(s.motion-lastMotion)*s.focusSpeed
    focusDistance=s.focusSpeed<=.0001?distance:
      focusDistance+T.MathUtils.clamp(distance-focusDistance,-step,step)
    // The controller selected the target and rate. Only WebGL knows the
    // sampled world positions of the lens and its animated subject.
    s.optics.lens[0]=focusDistance
    lastMotion=s.motion
  }
  function frameSpeakers(){
    // Fast pans between close-ups briefly cross the actors' eyelines.
    // Move along the lens axis only while both faces would be cropped.
    const halfHeight=Math.tan(camera.fov*Math.PI/360)
    const aspect=canvas.clientWidth/Math.max(1,canvas.clientHeight)||camera.aspect
    camera.getWorldDirection(forward)
    right.setFromMatrixColumn(camera.matrixWorld,0)
    up.setFromMatrixColumn(camera.matrixWorld,1)
    let near=Infinity,far=0
    for(const joint of heads){
      joint.getWorldPosition(offset).sub(camera.position)
      if(offset.lengthSq()>6)return
      const depth=offset.dot(forward)
      const fit=Math.max(Math.abs(offset.dot(right))/(halfHeight*aspect*.68),
        Math.abs(offset.dot(up))/(halfHeight*.64),.25)-depth
      if(fit<=0)return
      near=Math.min(near,fit)
      far=Math.max(far,fit)
    }
    camera.position.addScaledVector(forward,-Math.min(1.5,2*near*far/(near+far)))
    camera.position.y=Math.max(11.45,camera.position.y)
  }
  return {
    pose(s,key,pose){
      if(!s.sequence||!pose)return null
      if(key==='Book'&&!s.reading)return null
      // Keep the camera and fountain for the final section.
      if(key!=='Camera'&&s.frame>=4482)return null
      return [pose[0]||entry[key].default,s.motion,...pose.slice(2)]
    },
    set(s){
      for(const mesh of parts){
        const id=mesh.userData.era
        if(id===13958)mesh.visible=!!s.sequence&&!!s.book
        if(id===14641)mesh.visible=!!s.sequence
        if(id===12601)mesh.visible=!s.sequence
      }
      const fade=s.sequence&&entry.Camera.fade?.length?sampleScalar(entry.Camera.fade,s.motion):0
      canvas.style.filter=fade>0?'brightness('+Math.max(0,1-fade)+')':''
      if(!s.sequence)return
      const [modern,classic]=entry.Girl.eras
      girl.meshes[modern].visible=!s.era
      girl.meshes[classic].visible=!!s.era
      if(s.reading){
        mount.updateWorldMatrix(true,false)
        book.matrix.multiplyMatrices(flip,mount.matrixWorld)
        book.matrixWorldNeedsUpdate=true
      }
      eye.updateWorldMatrix(true,false)
      view.copy(eye.matrixWorld).multiply(flip).decompose(camera.position,camera.quaternion,scale)
      // Keep the dialogue at eye height, preserving the recorded camera's
      // horizontal movement and focus as the two performers share the frame.
      if(s.frame<4482&&camera.position.y<11.45){
        camera.getWorldDirection(forward)
        let distance=1.9,score=.63,eyeLine=11.1
        for(const joint of heads){
          joint.getWorldPosition(offset).sub(camera.position)
          const depth=offset.dot(forward)
          if(depth<.25)continue
          const lateral=Math.abs(offset.x*forward.z-offset.z*forward.x)/depth
          if(lateral>=score)continue
          score=lateral
          distance=depth
          eyeLine=Math.max(eyeLine,camera.position.y+offset.y-.16*distance)
        }
        focus.copy(forward).multiplyScalar(distance).add(camera.position)
        focus.y=Math.max(eyeLine,focus.y)
        camera.position.y=11.45
        camera.lookAt(focus)
      }
      if(s.frame<4482)frameSpeakers()
      followFocus(s)
    }
  }
}
