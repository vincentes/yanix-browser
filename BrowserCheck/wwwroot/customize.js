import {celEdges} from './room.js'
const palette=[0xffffff,0x808080,0xff0000,0xffff00,0x00ff00,0x00ffff,0x0000ff,0xff00ff,0xff8000,0x804000,0xffffff]
// Change only mesh visibility and material bindings. The walking cycle never
// restarts when a user changes an item in the editor.
export function customizeModel(source,entry,rig,name){
  const male=name==='Senpai'
  const {meshes}=rig
  for(const m of meshes)m.material=m.material.map(v=>v.clone())
  celEdges(rig)
  function tint(i,n){
    for(const mat of meshes[i].material)mat.color.set(palette[n]??0xffffff)
  }
  function texture(i,material,key){
    const m=meshes[i].material[material]
    if(m&&key>=0)m.map=source.texture(key,[1,1,0,0])
  }
  return s=>{
    const [skin,hair,shade,eyes,eyewear,beard,m,f]=s.custom
    const body=entry.uniforms[(male?m:f)||1]??0
    const selected=new Set([body])
    if(male){
      const [skinSlot,faceSlot]=m===1?[0,2]:m<4?[2,1]:[1,0]
      texture(body,skinSlot,entry.skin[skin])
      texture(body,faceSlot,entry.face[skin])
      for(const id of entry.eyes)selected.add(id)
      for(const id of entry.eyes.slice(0,2))tint(id,eyes)
      for(const id of [...entry.styles[hair]||[],...entry.facial[beard]||[]]){
        tint(id,shade);selected.add(id)
      }
      for(const id of entry.glasses[eyewear]||[])selected.add(id)
    }else selected.add(entry.hair)
    meshes.forEach((mesh,i)=>{
      mesh.visible=selected.has(i)
      if(mesh.userData.edge)mesh.userData.edge.visible=mesh.visible
    })
    rig.bones[0].position.fromArray(male?s.senpai:s.partner)
  }
}
