import {decodeImages} from './bitmaps.js'
import * as T from './vendor/three.module.min.js'

// Framed JSON followed by 4-byte aligned binary sections. Keep vertex buffers
// backed by the response, and release image bitmaps as soon as the scene retires.
export function unpack(bytes) {
  const length = new DataView(bytes).getUint32(0, true)
  const data = JSON.parse(new TextDecoder().decode(new Uint8Array(bytes,4,length)))
  const skips=data.textureSkips
  const read = ([offset, size], Type=Uint8Array) => {
    // Mobile packs shorten interleaved images, preserving all other buffers.
    if(skips){
      let lo=0,hi=skips.length
      while(lo<hi){
        const mid=(lo+hi)>>>1
        if(skips[mid][0]<=offset)lo=mid+1
        else hi=mid
      }
      if(lo)offset-=skips[lo-1][1]
    }
    return new Type(bytes,4+length+offset,size/Type.BYTES_PER_ELEMENT)
  }
  return {data,read}
}

export async function packet(bytes) {
  const {data,read}=unpack(bytes)
  const images=await decodeImages(data.textures,read,{
    imageOrientation:'flipY',premultiplyAlpha:'none',
  })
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
  // A campus image may have several UV transforms in the texture cache.
  // Release all of them before closing the bitmap so a later visit recreates
  // each texture with the newly decoded source, including after GPU loss.
  function releaseImages(ids){
    for(const [key,map] of maps)if(ids.has(parseInt(key,10))){
      map.dispose()
      maps.delete(key)
    }
    for(const id of ids){
      images[id]?.close()
      delete images[id]
    }
  }
  return {data,read,images,texture,releaseImages}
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
