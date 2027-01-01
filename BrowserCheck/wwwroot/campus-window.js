// The collision grid and the building shells always use their original
// ranges. Only draw nearby rooms on phones. The wider exit band keeps
// a few metres of overlap when walking back and forth through a door.
export function retainCell(exterior,distance,height,loaded,mobile){
  if(exterior)return loaded?distance<=92:distance<76
  if(!mobile)return loaded?distance<=52&&height<=10:distance<41&&height<6.5
  return loaded?distance<=33&&height<=6.5:distance<25&&height<4.25
}

// Re-evaluate after a batch at the same distance that would trigger an idle
// refresh. A sprint up a staircase can cross a whole floor during a download.
export function leftWindow(center,position){
  return !center||Math.abs(center.y-position.y)>1.25||center.distanceToSquared(position)>25
}

export function materialImages([image,,,,fx]){
  return [image,fx?.distortion,fx?.normal,...Object.values(fx?.maps??{})].filter(i=>Number.isInteger(i)&&i>=0)
}

// Materials and texture IDs are shared across cell boundaries. Count the
// original material IDs, since a display or a door can swap its mesh's map.
// Keep multipass effects with their dependent textures until the scene exits.
export function pruneCampus(loaded,materials,records,stored,permanent,source){
  const active=new Set(),keep=new Set(permanent)
  for(const group of loaded.values())for(const id of group.userData.materials)active.add(id)
  for(let id=0;id<materials.length;id++){
    const mat=materials[id]
    if(!mat)continue
    const info=records[id],fx=info[4]
    if(active.has(id)||fx?.maps||fx?.normal>=0||fx?.distortion>=0||fx?.fountain){
      for(const image of materialImages(info))keep.add(image)
    }else{
      mat.userData.stroke?.material?.dispose()
      mat.dispose()
      materials[id]=null
    }
  }
  const unused=new Set()
  for(const id of stored)if(!keep.has(id)){
    unused.add(id)
    stored.delete(id)
  }
  if(unused.size)source.releaseImages(unused)
}
