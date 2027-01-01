import * as T from './vendor/three.module.min.js'

const rad=Math.PI/180

// The scripts can write one axis on top of an animated joint. Preserve the
// other axes and restore the sampled pose before the next animation update.
export function storyPose(world,rigs){
  const bones=[]
  for(const [key,rig] of rigs){
    const entry=world.data.cast[key]
    for(const [id,index] of Object.entries(entry.joints??{})){
      const bone=rig.bones[index]
      if(!bone)continue
      const depth=entry.bones[index][1].split('/').length
      bones.push({id,depth,bone,rig,p:bone.position.clone(),q:bone.quaternion.clone(),scale:bone.scale.clone()})
    }
  }
  // Correct the parents before applying absolute rotations to their children.
  bones.sort((a,b)=>a.depth-b.depth)
  const flip=new T.Matrix4().makeScale(1,1,-1)
  const parentMatrix=new T.Matrix4()
  const parent=new T.Quaternion(),worldQ=new T.Quaternion()
  const p=new T.Vector3(),scale=new T.Vector3(),direction=new T.Vector3()
  const angles=new T.Euler(0,0,0,'YXZ')
  function write(v,xyz,factor){
    if(xyz[0]!=null)v.x=xyz[0]*factor
    if(xyz[1]!=null)v.y=xyz[1]*factor
    if(xyz[2]!=null)v.z=xyz[2]*factor
  }
  return {
    restore(){
      // The mixer skips writes for repeated and constant keys.
      for(const row of bones){
        if(!row.changed)continue
        row.bone.position.copy(row.p)
        row.bone.quaternion.copy(row.q)
        row.bone.scale.copy(row.scale)
        row.changed=false
      }
    },
    set(s){
      if(!s.adjustments)return
      for(const row of bones){
        const adjustment=s.adjustments[row.id]
        if(!adjustment||!row.rig.root.visible)continue
        const [position,rotation,space,value]=adjustment
        const {bone}=row
        row.changed=true
        row.p.copy(bone.position)
        row.q.copy(bone.quaternion)
        row.scale.copy(bone.scale)
        if(position)write(bone.position,position,1)
        if(space==='scale')bone.scale.fromArray(value)
        if(!rotation)continue
        if(space==='target'||space==='world'){
          bone.parent.updateWorldMatrix(true,false)
          parentMatrix.multiplyMatrices(flip,bone.parent.matrixWorld).decompose(p,parent,scale)
          if(space==='target'){
            p.copy(bone.position).applyMatrix4(parentMatrix)
            direction.fromArray(rotation).sub(p)
            if(direction.lengthSq()<1e-10)continue
            const {x,y,z}=direction
            angles.set(-Math.atan2(y,Math.hypot(x,z)),Math.atan2(x,z),0,'YXZ')
            worldQ.setFromEuler(angles).premultiply(parent.invert())
            bone.quaternion.slerp(worldQ,value)
          }else{
            worldQ.multiplyQuaternions(parent,bone.quaternion)
            angles.setFromQuaternion(worldQ,'YXZ')
            write(angles,rotation,rad)
            bone.quaternion.setFromEuler(angles).premultiply(parent.invert())
          }
        }else {
          angles.setFromQuaternion(bone.quaternion,'YXZ')
          if(space==='offset'){
            angles.x+=rotation[0]*rad
            angles.y+=rotation[1]*rad
            angles.z+=rotation[2]*rad
          }else write(angles,rotation,rad)
          bone.quaternion.setFromEuler(angles)
        }
      }
    }
  }
}
