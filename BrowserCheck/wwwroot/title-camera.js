import * as T from './vendor/three.module.min.js'

// NewTitleScreenScript runs with timeScale=2. Its camera accelerates at
// 2 units per script second, producing an exp(-t*t) approach to each pose.
// The controller advances in batches between inputs, while both the campus
// and its world-space title widgets need the camera at the live render time.
const entry=new T.Vector3(0,.5,17.29)
const entryAim=new T.Vector3(0,5.055138,0)
const menuEnd=Math.exp(-(1.935**2))
export function titleFrame(s){
  const eye=new T.Vector3(s.camera[0],s.camera[1],-s.camera[2])
  const aim=new T.Vector3(s.lookAt[0],s.lookAt[1],-s.lookAt[2])
  if(s.phase<=1){
    // The two captured mode views land at slightly different instants
    // during the opening dolly from 18 to 17.
    eye.z=s.era?17.16:entry.z
  }else if(s.phase===2){
    // Hold the view at the prompt's entrance, as in DisplayPatch/Preview/Menu.
    eye.lerp(entry,menuEnd)
    aim.lerp(entryAim,menuEnd)
  }
  return {eye,aim}
}

export function titleZoom(phase,aspect){
  return phase<=2?Math.min(1,aspect/(phase===2?1.17:1.12)):1
}
export function titleCamera(camera,s,dt,t,look){
  const zoom=titleZoom(s.phase,camera.aspect)
  if(camera.zoom!==zoom){
    camera.zoom=zoom
    camera.updateProjectionMatrix()
  }
  const {eye,aim}=titleFrame(s)
  const next=Math.min(1,t+dt*(s.phase===2?1.035:1.65))
  const residual=x=>Math.max(0,Math.exp(-((1.935*x)**2))-menuEnd)
  const step=next===1?1:1-residual(next)/residual(t)
  camera.position.lerp(eye,step)
  look??=aim.clone()
  look.lerp(aim,step)
  camera.lookAt(look)
  camera.updateMatrixWorld()
  return [next,look]
}
