import * as T from './vendor/three.module.min.js'

// Framed JSON followed by 4-byte aligned binary sections. Keep vertex buffers
// backed by the response, and release image bitmaps as soon as the scene retires.
export async function packet(bytes) {
  const length = new DataView(bytes).getUint32(0, true)
  const data = JSON.parse(new TextDecoder().decode(new Uint8Array(bytes,4,length)))
  const read = ([offset, size], Type=Uint8Array) =>
    new Type(bytes,4+length+offset,size/Type.BYTES_PER_ELEMENT)
  const images = []
  try {
    for (let i=0;i<data.textures.length;i+=12) {
      const group = data.textures.slice(i,i+12)
      await Promise.all(group.map(async(t,k)=>{
        if(!t)return
        images[i+k]=await createImageBitmap(new Blob([read(t)],{type:'image/png'}), {
          imageOrientation:'flipY',premultiplyAlpha:'none',
        })
      }))
    }
  } catch(e) {
    images.forEach(img=>img.close())
    throw e
  }
  const maps = new Map()
  function texture(index,uv) {
    if(index<0||!images[index]) return null
    const key = [index,...uv].join('/')
    if(!maps.has(key)){
      const map=new T.Texture(images[index])
      map.colorSpace=T.SRGBColorSpace
      map.wrapS=map.wrapT=T.RepeatWrapping
      map.repeat.set(uv[0],uv[1])
      map.offset.set(uv[2],uv[3])
      map.needsUpdate=true
      maps.set(key,map)
    }
    return maps.get(key)
  }
  return {data,read,images,texture}
}

export function attributes(attr) {
  const geometry = new T.BufferGeometry()
  geometry.setAttribute('position',new T.InterleavedBufferAttribute(attr,3,0))
  geometry.setAttribute('normal',new T.InterleavedBufferAttribute(attr,3,3))
  geometry.setAttribute('uv',new T.InterleavedBufferAttribute(attr,2,6))
  return geometry
}
export function release(group) {
  const resources = new Set()
  group.traverse((o) => {
    if (!o.isMesh && !o.isSprite) return
    resources.add(o.geometry)
    for (const material of [o.material].flat()) {
      resources.add(material)
      if(material.map)resources.add(material.map)
      if(material.normalMap)resources.add(material.normalMap)
    }
    if (o.isInstancedMesh) resources.add(o)
    if (o.isSkinnedMesh) resources.add(o.skeleton)
  })
  for (const resource of resources) resource.dispose()
  for (const img of group.userData.images || []) img.close()
}
