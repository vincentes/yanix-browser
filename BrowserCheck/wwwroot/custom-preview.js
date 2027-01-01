import * as T from './vendor/three.module.min.js'
import {packet} from './packet.js'
import {makeRig} from './actors.js'

const colors={Default:[1,1,1],White:[1,1,1],Black:[.5,.5,.5],SolidBlack:[.0001,.0001,.0001],
  Red:[1,0,0],Yellow:[1,1,0],Green:[0,1,0],Cyan:[0,1,1],Blue:[0,0,1],
  Purple:[1,0,1],Orange:[1,.5,0],Brown:[.5,.25,0]}
const tint=(key,custom)=>key==='Custom'?custom.map(v=>Math.max(0,Math.min(255,v))/255):colors[key]??colors.Default
const actors={male:35341,female:35340,protagonist:35387}
export function appearance(source,view){
  const p=source.data.preview
  const {renderers,bodies,choices,palettes}=p
  const teacher=view.role==='female'&&view.id>=90
  const occupation=teacher?({101:'coach',102:'nurse'}[view.club]??'teacher'):String(view.uniform)
  const body=bodies[occupation]??bodies['1']
  const hairOptions=teacher?choices.teacher:choices.hair
  const hair=hairOptions[view.hair]??hairOptions[1]??[]
  const decorations=(teacher?choices.teacherExtra:choices.extra)?.[view.extra]
  const glasses=choices.glasses?.[view.glasses]
  const texture=hair.map(i=>renderers[i].materials[0]?.[0]).find(n=>n>=0)??p.face
  const skin=palettes.FaceTextures?.[view.skin]
  const face=view.skin>0&&skin>=0?skin:texture
  function part(info,atlas,shade){
    return {...info,template:info,materials:info.materials.map(([n,c,uv])=>[n===-2?atlas:n,
      shade?[...shade,c[3]]:c,uv])}
  }
  const eye=tint(view.eyes,view.eyeColor), dye=tint(view.color,view.hairColor)
  const parts=[part(body,face),part(renderers[0],face,eye),part(renderers[1],face,eye)]
  for(const i of hair)parts.push(part(renderers[i],face,dye))
  if(view.extra&&decorations)for(const i of decorations)parts.push(renderers[i])
  if(view.glasses&&glasses)for(const i of glasses)parts.push(renderers[i])
  return {source,parts,invert:view.invert?hair.length:0,initial:p.idles?.[view.animation]??p.default}
}

function dress(source,view){
  const {parts,invert}=appearance(source,view)
  const rig=makeRig(source,{...source.data.preview,renderers:parts})
  for(let i=3;i<3+invert;i++){
    const mesh=rig.meshes[i]
    mesh.scale.x*=-1
  }
  return rig
}

// StudentChan and StudentKun are shared previews. Load their appearance
// libraries once per visit, with no detached rig left after switching screens.
export function turntable(scene,canvas,get,studio=false){
  const reflection=new T.Group(), mount=new T.Group()
  reflection.scale.z=-1
  reflection.add(mount)
  scene.add(reflection)
  const abort=new AbortController(),waiting=new Set(),sources=new Map()
  let active,key,last
  async function request(role){
    if(waiting.has(role)||sources.has(role))return
    waiting.add(role)
    try{
      const response=await get('editor/'+role,abort.signal)
      const source=await packet(await response.arrayBuffer())
      if(abort.signal.aborted){
        source.images.forEach(i=>i.close())
        return
      }
      sources.set(role,source)
      if(role==='protagonist'&&!studio){
        request('female')
        request('male')
      }
      if(last?.student?.role===role)set(last)
    }catch(e){
      if(!abort.signal.aborted){
        sources.set(role,null)
        if(last?.student?.role===role)canvas.dataset.preview='failed'
        console.error('Character preview',e)
      }
    }
  }
  function set(s){
    last=s
    const current=s.student
    if(!current||!s.turntable){
      mount.visible=false
      delete canvas.dataset.preview
      return
    }
    const source=sources.get(current.role)
    const [position,q,scale]=s.turntable
    mount.position.fromArray(position)
    mount.quaternion.fromArray(q)
    mount.scale.fromArray(scale)
    mount.visible=!!source
    if(!source){
      canvas.dataset.preview=sources.has(current.role)?'failed':'loading'
      request(current.role)
      return
    }
    const signature=JSON.stringify(current)
    if(key!==signature){
      active?.dispose()
      mount.clear()
      active=dress(source,current)
      mount.add(active.root)
      key=signature
      canvas.dataset.preview=current.id+'-'+current.hair
    }
    const pose=s.cast?.[actors[current.role]]
    const preview=source.data.preview
    const clip=preview.clips[current.clip]?current.clip:preview.clips[current.idle]?current.idle:preview.default
    active.seek(clip,studio?1/30:pose?.[1]??0,!studio&&!s.edit?.includes('EditingPortrait'))
  }
  if(studio){request('male');request('female')}
  else request('protagonist')
  return {set,dispose(){
    abort.abort()
    active?.dispose()
    reflection.removeFromParent()
    for(const source of sources.values())source.images.forEach(i=>i.close())
    sources.clear()
    last=null
  }}
}
