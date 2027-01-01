import * as T from './vendor/three.module.min.js'
import {makeRig} from './actors.js'
import {packet} from './packet.js'
import {storyEffects} from './story-effects.js'
import {art} from './skin.js'

// Project in the original light's frustum after skinning, so the same
// texture crosses the animated face, hair and clothing without a UV seam.
function projection(material,spec,blade,mask,mode){
  const compile=material.onBeforeCompile,key=material.customProgramCacheKey()
  const view=new T.Matrix4().set(...spec.view)
  material.customProgramCacheKey=()=>key+'-projector-'+Number(blade)
  material.onBeforeCompile=(shader,renderer)=>{
    compile.call(material,shader,renderer)
    Object.assign(shader.uniforms,{
      decalView:{value:view},decalScale:{value:spec.scale},decalClip:{value:spec.clip},
      decalMask:mask,decalMode:mode
    })
    shader.vertexShader='uniform mat4 decalView; varying vec3 decalPos;\n'+
      shader.vertexShader.replace('#include <project_vertex>',`
        #include <project_vertex>
        decalPos=(decalView*${blade?'':'modelMatrix*'}vec4(transformed,1.)).xyz;`)
    shader.fragmentShader=`
      uniform sampler2D decalMask;
      uniform vec2 decalClip,decalScale;
      uniform float decalMode;
      varying vec3 decalPos;
      `+shader.fragmentShader.replace('#include <opaque_fragment>',`
        if(decalMode>0.&&decalPos.z>decalClip.x&&decalPos.z<decalClip.y){
          vec2 point=.5+decalScale*decalPos.xy/decalPos.z;
          if(all(greaterThanEqual(point,vec2(0.)))&&all(lessThanEqual(point,vec2(1.)))){
            vec4 sampleColor=texture2D(decalMask,point);
            // Particles/Multiply in the original projector, Alpha Blended
            // in its alternate flower material.
            vec3 marked=decalMode>1.?sampleColor.rgb:sampleColor.rgb*outgoingLight;
            outgoingLight=mix(outgoingLight,marked,sampleColor.a);
          }
        }
        #include <opaque_fragment>`)
  }
}

function tableau(scene,source,hero,poses,flowers){
  const entry=source.data.model
  const rig=makeRig(source,entry)
  rig.root.userData.images=source.images
  const parent=new T.Group()
  parent.matrix.set(...entry.parent)
  if(source.data.attach){
    const index=poses.findIndex(row=>row[1]===source.data.attach)
    hero.bones[index].add(parent)
  }else{
    parent.matrix.premultiply(new T.Matrix4().makeScale(1,1,-1))
    scene.add(parent)
  }
  parent.matrixAutoUpdate=false
  parent.add(rig.root)
  const effects=storyEffects(scene,{source,data:source.data})
  const surfaces=[]
  entry.renderers.forEach((item,i)=>{
    if(item.flowerSlot===undefined)return
    const mat=rig.meshes[i].material[item.flowerSlot]
    if(mat)surfaces.push([mat,mat.map])
  })
  // The native title runs at twice normal time. The two child Animation
  // components play simultaneously at half speed.
  for(const name in entry.clips)rig.play(name,0)
  for(const clip of rig.actions.values())clip.play()
  let last
  return {
    update(opt,age){
      for(const [mat,map] of surfaces)mat.map=opt.flowers?flowers:map
      rig.style.quality(opt)
      rig.update(age-(last??age))
      last=age
      effects.set({motion:age*2})
    },
    dispose(){
      for(const [mat,map] of surfaces)mat.map=map
      parent.removeFromParent()
      effects.dispose()
      rig.dispose()
    }
  }
}

// A saved outcome is requested in parallel with the courtyard. Fresh
// games never load these actors, and changing eras releases the old rig.
export function titleResources(get,signal){
  let first,pending
  const fetchScene=(id,signal)=>get('title/'+id,signal).then(r=>r.arrayBuffer())
  return {
    preload(id){
      if(id&&!pending){
        first=id
        pending=fetchScene(id,signal).catch(()=>null)
      }
    },
    async read(id,request){
      const earlier=first===id?await pending:null
      pending=null
      request.throwIfAborted()
      return earlier??fetchScene(id,request)
    }
  }
}

export function titleProps(scene,world,rigs,extra){
  const {data,source}=world
  const info=data.title.props
  const masks=info.masks.map(id=>source.texture(id,[1,1,0,0]))
  const mask={value:null},mode={value:0}
  const bound=new Set()
  const heroes=rigs.filter(([key])=>key==='title').map(([,rig])=>rig)
  const hearts=[]
  const stamp=new T.MeshBasicMaterial({
    color:0xff80ff,side:T.DoubleSide,transparent:true,depthWrite:false,
    polygonOffset:true,polygonOffsetFactor:-2,polygonOffsetUnits:-1,
    map:new T.TextureLoader().load(art.atlasHeart)
  })
  const heart=new T.PlaneGeometry(45,45)
  for(const rig of heroes){
    const seal=new T.Mesh(heart,stamp)
    seal.matrix.set(...info.heart)
    // The original panel renders above the paper. Place its plane on
    // the front face in WebGL, still allowing the fingers to occlude it.
    const paper=rig.meshes[info.letter]
    if(!paper.geometry.boundingBox)paper.geometry.computeBoundingBox()
    seal.matrix.elements[13]+=paper.geometry.boundingBox.max.y
    seal.matrixAutoUpdate=false
    paper.add(seal)
    hearts.push(seal)
    rig.meshes.forEach((mesh,i)=>{
      const blade=i===info.knife
      for(const mat of mesh.material){
        if(!mat.visible||bound.has(mat))continue
        projection(mat,blade?info.blade:info.player,blade,mask,mode)
        bound.add(mat)
      }
    })
  }
  let selection=0,request,current
  function clear(){
    request?.abort()
    current?.dispose()
    current=null
  }
  async function load(id,signal){
    const bytes=await extra.read(id,signal)
    const src=await packet(bytes)
    if(signal.aborted){src.images.forEach(img=>img.close());return}
    current=tableau(scene,src,heroes[0],data.cast.title.bones,masks.at(-1))
  }
  return {
    update(s,age){
      const opt=s.titleDisplay
      for(const rig of heroes){
        rig.meshes[info.letter].visible=!!opt.letter
        rig.meshes[info.knife].visible=!!opt.knife
      }
      for(const seal of hearts)seal.visible=!!s.era
      mask.value=masks[opt.projected]??null
      mode.value=mask.value?(opt.flowers?2:1):0
      if(selection!==opt.rival){
        clear()
        selection=opt.rival
        if(selection){
          request=new AbortController()
          load(selection,request.signal).catch(error=>{
            if(error.name!=='AbortError')console.warn('Title scene unavailable',error)
          })
        }
      }
      current?.update(opt,age)
    },
    dispose(){
      clear()
      for(const seal of hearts)seal.removeFromParent()
      stamp.map.dispose()
      stamp.dispose()
      heart.dispose()
      for(const map of new Set(masks))map?.dispose()
    }
  }
}
