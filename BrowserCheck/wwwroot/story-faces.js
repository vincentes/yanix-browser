import * as T from './vendor/three.module.min.js'

// Reuse the original vertices, indices, skeleton and bind matrices. Expand
// the sparse deltas once per geometry. Each rig keeps separate weights.
export function expressions(source,part,mesh){
  const channels=part.expressions
  if(!channels?.length)return
  const {geometry}=mesh
  const {read}=source
  if(!geometry.morphAttributes.position){
    const count=geometry.attributes.position.count
    function targets(offset){
      return channels.map(([id,,,indices,...values])=>{
        const data=new Float32Array(count*3)
        if(values[offset]){
          const keys=read(indices,Uint32Array),delta=read(values[offset],Float32Array)
          for(let i=0;i<keys.length;i++){
            const j=keys[i]*3
            data[j]=delta[i*3]
            data[j+1]=delta[i*3+1]
            data[j+2]=delta[i*3+2]
          }
        }
        const target=new T.BufferAttribute(data,3)
        target.name=String(id)
        return target
      })
    }
    geometry.morphTargetsRelative=true
    geometry.morphAttributes.position=targets(0)
    if(channels.some(row=>row[5]))geometry.morphAttributes.normal=targets(1)
  }
  mesh.updateMorphTargets()
  return weights=>{
    for(let i=0;i<channels.length;i++){
      const [id,rest,limit]=channels[i]
      mesh.morphTargetInfluences[i]=((weights?.[id]??rest)-rest)/limit
    }
  }
}
