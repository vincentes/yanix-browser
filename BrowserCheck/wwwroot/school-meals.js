import * as T from './vendor/three.module.min.js'

// Child transforms stay on their serialized joints until the controller moves
// them to another hand or gives them a position in campus coordinates.
const radians=Math.PI/180
const inverse=new T.Quaternion()
function place(p,key,item){
  const {bones,root}=p.rig
  const table=p.proto.lunch
  const index=table[key]
  const joint=bones[index]
  const parent=item.parent==='bench'?root:item.parent==='right'?bones[table.right]:bones[p.proto.bones[index][0]]
  if(joint.parent!==parent)parent.add(joint)
  joint.position.fromArray(item.position)
  joint.rotation.set(item.angles[0]*radians,item.angles[1]*radians,item.angles[2]*radians,'YXZ')
  if(parent===root){
    inverse.copy(root.quaternion).invert()
    joint.position.sub(root.position).applyQuaternion(inverse)
    joint.quaternion.premultiply(inverse)
  }
  // Detaching a lid in Transform.parent preserves its world scale.
  joint.scale.fromArray(p.proto.bones[index][4])
  if(key==='lid'&&item.parent!=='box')joint.scale.multiply(bones[table.box].scale)
}

export function placeLunch(p){
  const {dish,box,lid,sticks}=p.tray
  const table=p.proto.lunch
  const state=dish*4+Number(!!lid)+2*Number(sticks)
  if(p.meal!==state){
    const parts=[...table.LunchBox,...(table['LunchFood'+dish]??[])]
    if(lid)parts.push(...table.LunchLid)
    if(sticks)parts.push('Chopsticks0','Chopsticks1')
    p.rig.setProps(parts.map(key=>({key})))
    p.meal=state
  }
  place(p,'box',box)
  if(lid)place(p,'lid',lid)
}
