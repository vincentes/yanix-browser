import * as T from './vendor/three.module.min.js'

export function streetDialogue(world,actors,nodes,camera){
  const dealer=actors.get('Dealer')
  const customer=actors.get('Customer')
  const suitcase=actors.get('Case')
  const mount=nodes.get(17539)
  const flip=new T.Matrix4().makeScale(1,1,-1)
  // The supplied face uses a different UV island in the hair texture.
  customer.meshes[0].material[2].alphaTest=0
  return {
    pose(s,key,pose){
      if(!pose||!pose[0])return null
      return pose
    },
    set(s){
      const visible=s.visible
      if(!visible)return
      // Cull the matching face and hair along with the body when a
      // reverse camera passes inside a character's model.
      for(let i=0;i<3;i++)dealer.meshes[i].visible=!!visible[9814]
      dealer.meshes[3].visible=!!visible[5738]
      dealer.meshes[4].visible=!!visible[5669]
      customer.meshes[0].visible=!!visible[7105]
      customer.meshes[1].visible=!!visible[7105]&&!!visible[5593]
      suitcase.meshes[0].visible=!!visible[7870]
      if(suitcase.root.visible){
        mount.updateWorldMatrix(true,false)
        const parent=suitcase.root.parent
        parent.matrix.multiplyMatrices(flip,mount.matrixWorld)
        parent.matrixWorldNeedsUpdate=true
      }
      // Keep the opening approach at eye height.
      if(camera.position.y<1.25){
        camera.position.y=1.42
        camera.lookAt(-1.70,1.36,3.6)
      }
    }
  }
}
