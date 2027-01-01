// Keep the actor's animated skeleton from each level. Read the player's
// selected clothing and accessories from the same packet as the editor.
const colors={Black:[.5,.5,.5],Red:[1,0,0],Yellow:[1,1,0],Green:[0,1,0],Cyan:[0,1,1],
  Blue:[0,0,1],Purple:[1,0,1],Orange:[1,.5,0],Brown:[.5,.25,0],White:[1,1,1]}
const shade=name=>[...(colors[name]??colors.Black),1]
let cached

function select(bytes,look,signature){
  const length=new DataView(bytes).getUint32(0,true)
  const data=JSON.parse(new TextDecoder().decode(new Uint8Array(bytes,4,length)))
  const male=data.cast.Senpai
  const [skin,face]=[male.skin[look.skin],male.face[look.skin]]
  // Copy just the selected typed sections. Holding a view would retain every
  // mesh, texture and camera in the editor after the player left that scene.
  const read=([offset,size])=>bytes.slice(4+length+offset,4+length+offset+size)
  const textures=new Map()
  function part(index,tint){
    const item={...male.renderers[index]}
    for(const key of ['vertices','index','inverse','weights','joints']){
      if(item[key])item[key]=read(item[key])
    }
    item.materials=item.materials.map(([id,color,uv])=>[id,tint??color,uv])
    return item
  }
  const body=part(male.uniforms[look.uniform])
  const [skinSlot,faceSlot]=look.uniform===1?[0,2]:look.uniform<=3?[2,1]:[1,0]
  body.materials[skinSlot][0]=skin
  body.materials[faceSlot][0]=face
  const extras=[]
  for(const i of male.styles[look.hair]??male.styles[1])extras.push(part(i,shade(look.color)))
  for(const i of male.facial[look.beard]??[])extras.push(part(i,shade(look.color)))
  for(const i of male.glasses[look.glasses]??[])extras.push(part(i))
  for(const item of [body,...extras]){
    for(const [id] of item.materials){
      if(id>=0&&!textures.has(id))textures.set(id,read(data.textures[id]))
    }
  }
  return {signature,bones:male.bones,textures,body,extras,skin,face}
}

function bind(entry,model,look,slots,casual){
  const paths=new Map(entry.bones.map((row,index)=>[row[1],index]))
  function joint(index){
    const [parent,path,...bind]=model.bones[index]
    if(paths.has(path))return paths.get(path)
    const record=[joint(parent),path,...bind]
    paths.set(path,entry.bones.length)
    return entry.bones.push(record)-1
  }
  function materials(part){
    return part.materials.map(([id,color,uv])=>[slots.get(id)??id,color,uv])
  }
  const base=entry.renderers[0]
  if(casual){
    if(base.materials.length>=3){
      base.materials[1]=[slots.get(model.face),[1,1,1,1],[1,1,0,0]]
      base.materials[2]=[slots.get(model.skin),[1,1,1,1],[1,1,0,0]]
    }
  }else if(base.bones?.length===model.body.bones.length){
    entry.renderers[0]={...model.body,bones:base.bones,materials:materials(model.body)}
    // The chosen uniform already includes this profile's face and skin.
    if(entry.wardrobe?.[1]===0)delete entry.wardrobe
  }
  entry.renderers=entry.renderers.filter(part=>{
    if(part.node==null)return true
    const path=entry.bones[part.node][1]
    if(path.endsWith('/Iris'))part.materials=part.materials.map(([id,,uv])=>[id,shade(look.eyes),uv])
    return !/\/(MaleHair[01]|EightiesSenpaiHair)$/.test(path)
  })
  for(const item of model.extras){
    entry.renderers.push({...item,node:joint(item.node),materials:materials(item)})
  }
}

export async function fitSenpai(world,name,look,get,signal){
  const signature=JSON.stringify(look)
  if(cached?.signature!==signature){
    const response=await get('stage/SenpaiScene',signal)
    const bytes=await response.arrayBuffer()
    if(signal.aborted)return
    cached=select(bytes,look,signature)
  }
  const model=cached
  const slots=new Map()
  const {source}=world
  for(const [id,bytes] of model.textures){
    const bitmap=await createImageBitmap(new Blob([bytes],{type:'image/png'}),{
      imageOrientation:'flipY',premultiplyAlpha:'none'
    })
    if(signal.aborted){bitmap.close();return}
    slots.set(id,source.images.length)
    source.images.push(bitmap)
  }
  const read=source.read
  source.read=(ref,Type=Uint8Array)=>ref instanceof ArrayBuffer?new Type(ref):read(ref,Type)
  const casual=name==='BusStopScene'||name==='VisualNovelScene'
  if(world.data.portrait)bind(world.data.portrait.actor,model,look,slots,false)
  for(const [key,entry] of Object.entries(world.data.cast??{})){
    if(key==='Boy'||key.endsWith('Senpai')&&key!=='FemaleSenpai')bind(entry,model,look,slots,casual)
  }
}
