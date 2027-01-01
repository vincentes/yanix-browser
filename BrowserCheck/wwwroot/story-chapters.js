// Keep scene-specific artwork separate from the persistent font and sprite bank.
export async function chapterBank(graphics,scene,get,references){
  const [base,...entries]=await Promise.all([
    graphics,...references.map(async ref=>{
      const response=await get('art/'+scene+'/'+ref)
      return [ref,await createImageBitmap(await response.blob())]
    })
  ])
  return {...base,images:new Map([...base.images,...entries]),tint:new Map()}
}

// Each image marker spawns another UITexture above the preceding frame.
// Use its actual depth and alpha, preserving the old image below the fade.
export function chapterFrames(definition,snapshot,frames,original){
  if(!frames.length)return definition
  const nodes=definition.nodes.slice()
  const template=nodes.find(n=>n.t===original.t)
  for(const [i,[texture,alpha,z]] of frames.entries()){
    const w={...original.widgets[0],texture,z,c:[1,1,1,alpha]}
    if(i===0){
      original.widgets[0]=w
      continue
    }
    const t=-i
    nodes.push({...template,t})
    snapshot.push({...original,t,widgets:[w]})
  }
  return {...definition,nodes}
}
