import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'

// Match the local ScreenshotTestScript camera pass. Keep its texture on
// the GPU and let the picture frame own the render target for its lifetime.
export function renderPortrait(renderer,source,info){
  const {actor,size}=info
  const rig=makeRig(source,actor)
  const scene=new T.Scene()
  const flip=new T.Matrix4().makeScale(1,1,-1)
  const parent=new T.Group()
  parent.matrix.set(...actor.parent).premultiply(flip)
  parent.matrixAutoUpdate=false
  parent.add(rig.root)
  scene.add(parent)
  rig.seek(actor.default,0)
  const ambient=new T.HemisphereLight(0xffffff,0xded0e5,2.35)
  const key=new T.DirectionalLight(0xfff8f0,1.8)
  key.position.set(.6,.85,-1)
  scene.add(ambient,key)
  const camera=new T.OrthographicCamera(-size,size,size,-size,.001,11)
  camera.matrix.set(...info.camera).premultiply(flip).multiply(flip)
  camera.matrix.decompose(camera.position,camera.quaternion,camera.scale)
  scene.add(camera)
  scene.background=source.texture(info.background,[1,1,0,0])
  const [id,tint,uv]=info.petals
  const petals=new T.Mesh(new T.PlaneGeometry(...info.spread),new T.MeshBasicMaterial({
    map:source.texture(id,uv),transparent:true,opacity:tint[3],depthWrite:false
  }))
  camera.add(petals)
  petals.position.z=-1
  const target=new T.WebGLRenderTarget(512,512,{samples:4,colorSpace:T.SRGBColorSpace})
  const previous=renderer.getRenderTarget()
  try{
    renderer.setRenderTarget(target)
    renderer.render(scene,camera)
    return target
  }catch(error){
    target.dispose()
    throw error
  }finally{
    renderer.setRenderTarget(previous)
    petals.geometry.dispose()
    petals.material.dispose()
    rig.dispose()
  }
}

export function framedPortrait(world,rigs,render){
  const info=world.data.portrait
  if(!info?.frame)return {render}
  const [key,index]=info.frame
  const picture=rigs.find(([id])=>id===key)[1].meshes[index]
  const material=picture.material[0]
  let target
  return {
    render(renderer,s){
      if(!target){
        target=renderPortrait(renderer,world.source,info)
        picture.material[0]=new T.MeshBasicMaterial({map:target.texture,side:T.DoubleSide})
      }
      return render?.(renderer,s)
    },
    snapshot(renderer){
      if(!target)return
      const {width,height}=target
      const raw=new Uint8Array(width*height*4)
      renderer.readRenderTargetPixels(target,0,0,width,height,raw)
      const surface=document.createElement('canvas')
      surface.width=width
      surface.height=height
      const ctx=surface.getContext('2d')
      const frame=ctx.createImageData(width,height)
      const stride=4*width
      for(let y=0;y<height;y++){
        frame.data.set(raw.subarray(y*stride,(y+1)*stride),(height-y-1)*stride)
      }
      ctx.putImageData(frame,0,0)
      return surface
    },
    dispose(){
      if(!target)return
      picture.material[0].dispose()
      picture.material[0]=material
      target.dispose()
    }
  }
}
