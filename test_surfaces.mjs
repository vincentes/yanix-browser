// Mobile unlit meshes can have zero normals. Keep them out of lighting calculations.
import assert from 'node:assert/strict'
import {registerHooks} from 'node:module'
registerHooks({load(url,context,next){
  return next(url,url.endsWith('.js')?{...context,format:'module'}:context)
}})
const {surface}=await import('./BrowserCheck/wwwroot/surfaces.js')
const {Texture,AdditiveBlending}=await import('./BrowserCheck/wwwroot/vendor/three.module.min.js')
const map=new Texture()
for(const shader of ['Mobile/Unlit (Supports Lightmap)','Unlit/Color','Toon/Basic']){
  const face=surface({map},null,null,false,1,{name:'ClockFaceUnlit',shader})
  assert.equal(face.isMeshBasicMaterial,true,shader)
  assert.equal(face.map,map)
  assert.equal(face.userData.cast,false)
  face.dispose()
}
const hologram=surface({map},null,null,false,1,{
  name:'SC_Holder_Hologram_Transparent 1',shader:'Legacy Shaders/Particles/Additive'
})
assert.equal(hologram.isMeshBasicMaterial,true)
assert.equal(hologram.transparent,true)
assert.equal(hologram.depthWrite,false)
assert.equal(hologram.blending,AdditiveBlending)
assert.equal(hologram.userData.cast,false)
hologram.dispose()
const lit=surface({map},null,null,false,1,{name:'Wall',shader:'Mobile/Diffuse'})
assert.equal(lit.isMeshLambertMaterial,true)
assert.equal(lit.userData.cast,true)
lit.dispose()
map.dispose()
console.log('PASS unlit surfaces bypass lighting and shadows while mobile diffuse surfaces stay lit')
