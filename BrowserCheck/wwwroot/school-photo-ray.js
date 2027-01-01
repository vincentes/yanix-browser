import * as T from './vendor/three.module.min.js'

// Ray versus the collider's local unit cube. Retain the transformed
// direction's length so distances remain comparable across rig scales.
function entry(matrix,origin,direction){
  const m=matrix.elements
  let near=0,far=Infinity
  for(let i=0;i<3;i++){
    const p=m[i]*origin.x+m[i+4]*origin.y+m[i+8]*origin.z+m[i+12]
    const d=m[i]*direction.x+m[i+4]*direction.y+m[i+8]*direction.z
    if(Math.abs(d)<1e-8){
      if(Math.abs(p)>.5)return Infinity
    }else{
      const a=(-.5-p)/d,b=(.5-p)/d
      near=Math.max(near,Math.min(a,b))
      far=Math.min(far,Math.max(a,b))
      if(near>far)return Infinity
    }
  }
  return near>0?near:Infinity
}

// ShutterScript's OnlyPhotography query includes the scene and the Face
// and NotFace boxes on each animated head. Negative IDs mean the nearer
// box blocked identification. Only positive IDs may trigger a reaction.
export function photoRay(camera,geometry){
  const cache=new WeakMap()
  const eye=new T.Vector3(),dir=new T.Vector3()
  const inverse=new T.Matrix4(),local=new T.Matrix4()
  const origin=new T.Vector3(),forward=new T.Vector3()
  return crowd=>{
    camera.getWorldPosition(eye)
    camera.getWorldDirection(dir)
    let closest=camera.far,subject=0
    for(const p of crowd.people){
      const boxes=p.proto?.photoBoxes
      if(p.finished||!p.rig?.root.visible||!p.head||!boxes)continue
      let pair=cache.get(boxes)
      if(!pair){
        pair={face:new T.Matrix4().set(...boxes.face),back:new T.Matrix4().set(...boxes.back)}
        cache.set(boxes,pair)
      }
      p.head.updateWorldMatrix(true,false)
      inverse.copy(p.head.matrixWorld).invert()
      const front=entry(local.multiplyMatrices(pair.face,inverse),eye,dir)
      const rear=entry(local.multiplyMatrices(pair.back,inverse),eye,dir)
      const distance=Math.min(front,rear)
      if(distance<camera.near||distance>=closest)continue
      closest=distance
      subject=front<rear?p.info.id:-p.info.id
    }
    if(!subject)return 0
    // The scene query is in school coordinates. Rig transforms and the
    // rendered camera are both in Three.js coordinates, reflected on z.
    origin.set(eye.x,eye.y,-eye.z)
    forward.set(dir.x,dir.y,-dir.z)
    const wall=geometry?.().photoRange?.(origin,forward,closest)
    return wall<closest?0:subject
  }
}
