// CosmeticScript uses different material orders on each male uniform, the
// blazer and the 1980s meshes. Keep a shared template and specialize only
// the atlas bindings, the same way Unity instantiates a renderer material.
export function uniformVariant(proto,base,profile,male){
  if(!profile||!proto.fabrics)return base
  const {fabrics,bodies}=proto
  const key=bodies[profile.mesh]?profile.mesh:base.body
  const body=bodies[key]
  const fill=fabrics[profile.indoor]
  const face=fabrics[profile.face]??-2
  const skin=fabrics['SkinTextures'+profile.skin]
  const overlay=fabrics[profile.overlay]
  const materials=body.materials.map(([index,tint,uv],i)=>{
    if(i===profile.faceID)index=face
    else if(i===profile.skinID&&(male||profile.skin>0)&&skin>=0)index=skin
    else if(fill>=0)index=fill
    return [index,tint,uv]
  })
  const surfaces=body.surfaces?.map((s,i)=>{
    if(!s||male||i===profile.faceID||!(overlay>=0))return s
    return {...s,overlay}
  })
  const uniform={...body,template:body,materials,surfaces}
  const socks=proto.stockings?.[profile.extra]??[]
  const shoeMaps=[fabrics[profile.outside],fabrics[profile.socks],profile.uniformID]
  const variant={...base,body:key,uniform,socks,shoeMaps}
  const choice=profile.senpai
  if(!choice)return variant
  Object.assign(variant,proto.senpai?.[choice.style])
  const hair=proto.renderers[variant.hair]
  const extra=[]
  const eyes=proto.renderers.slice(0,2)
  if(choice.eyes){
    for(const key of ['RightIrisLight','LeftIrisLight'])extra.push({key})
    for(let i=0;i<eyes.length;i++)eyes[i]=tinted(eyes[i],choice.eyes,fabrics.GrayscaleEyeTexture)
  }
  if(choice.beard)extra.push({key:'FacialHair'+choice.beard,color:choice.dye})
  if(choice.glasses)extra.push({key:'Eyewear'+choice.glasses})
  variant.portrait=[...eyes,tinted(hair,choice.dye)]
  variant.details=extra
  return variant
}

function tinted(part,color,map){
  const tint=color?[color.r,color.g,color.b,1]:[1,1,1,1]
  const materials=part.materials.map(([n,,uv])=>[map??n,tint,uv])
  const surfaces=part.surfaces?.map(s=>s&&{...s,saturation:color?0:1})
  return {...part,template:part,materials,surfaces}
}

export function wearAccessories(actor,choices,attach,joint){
  const radians=Math.PI/180
  for(const item of choices??[]){
    if(item.key==='WristWrappings')continue
    for(const i of actor.extras?.[item.variant??item.key]??[]){
      const part=actor.renderers[i]
      const materials=item.offset?part.materials.map(([n,tint,[x,y]])=>[n,tint,[x,y,...item.offset]]):part.materials
      attach(item.color?tinted(part,item.color):item.offset?{...part,template:part,materials}:part)
      if(part.node==null)continue
      const target=joint(part.node)
      if(item.localPosition)target.position.fromArray(item.localPosition)
      if(item.localScale)target.scale.fromArray(item.localScale)
      if(item.localEulerAngles){
        const [x,y,z]=item.localEulerAngles
        target.rotation.set(x*radians,y*radians,z*radians,'YXZ')
      }
    }
  }
}
