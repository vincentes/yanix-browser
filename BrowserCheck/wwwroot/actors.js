import * as T from './vendor/three.module.min.js'
import {packet,attributes,release} from './packet.js'
import {actorMaterial,characterStyle} from './actor-materials.js'
import {wearAccessories} from './student-wardrobe.js'
import {gripLayer} from './actor-grip.js'
import {facialMotion} from './actor-faces.js'
import {actorDynamics} from './actor-dynamics.js'

function clip(read,name,[duration,tracks]) {
  const result = tracks.map(([bone,channel,times,values])=>{
    const Track = channel==='quaternion'?T.QuaternionKeyframeTrack:T.VectorKeyframeTrack
    return new Track('joint'+bone+'.'+channel,read(times,Float32Array),read(values,Float32Array))
  })
  return new T.AnimationClip(name,duration,result)
}

// Geometry, inverse bind matrices, textures and keyframes can be shared across
// instances. A skeleton, pose, current action and expression belong to one rig.
function meshData(source,part){
  part=part.template??part
  const {read}=source
  source.meshes ??= new Map()
  if(!source.meshes.has(part)){
    const geometry=attributes(new T.InterleavedBuffer(read(part.vertices,Float32Array),8))
    geometry.setIndex(new T.BufferAttribute(read(part.index,Uint32Array),1))
    part.groups.forEach(([start,count],i)=>geometry.addGroup(start,count,i))
    let matrices
    if(part.bones){
      geometry.setAttribute('skinIndex',new T.BufferAttribute(read(part.joints,Uint16Array),4))
      geometry.setAttribute('skinWeight',new T.BufferAttribute(read(part.weights,Float32Array),4))
      const inverse = read(part.inverse,Float32Array)
      matrices=part.bones.map((_,n)=>new T.Matrix4().fromArray(inverse,n*16).transpose())
    }
    source.meshes.set(part,{geometry,matrices})
  }
  return source.meshes.get(part)
}

function material(source,[index,tint,uv],atlas,opaque=false,surface){
  index=index===-2?atlas:index
  const key=[index,...tint,...uv,+opaque,surface?JSON.stringify(surface):''].join('/')
  source.materials??=new Map()
  if(!source.materials.has(key)) {
    const translucent=!opaque&&tint[3]>0&&tint[3]<.999
    const m=new T.MeshLambertMaterial({
      side:translucent?T.FrontSide:T.DoubleSide,
      transparent:translucent,opacity:translucent?tint[3]:1,
      depthWrite:!translucent,forceSinglePass:translucent,
      color:new T.Color().setRGB(tint[0],tint[1],tint[2],T.SRGBColorSpace),
      map:source.texture(index,uv),
      alphaTest:opaque?0:translucent?.01:.35,
    })
    actorMaterial(m,surface,source)
    source.materials.set(key,m)
  }
  return source.materials.get(key)
}
function shadow(source) {
  if(!source.shadow){
    const geo=new T.PlaneGeometry(1.04,0.62)
    geo.rotateX(-Math.PI/2)
    const mat=new T.ShaderMaterial({
      transparent:true,depthWrite:false,side:T.DoubleSide,
      vertexShader:'varying vec2 spot; void main(){ spot = uv * 2.0 - 1.0; gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0); }',
      fragmentShader:'varying vec2 spot; void main(){ float a = max(0.0,1.0-dot(spot,spot)); gl_FragColor=vec4(0.083,0.063,0.102,0.34*a*a); }'
    })
    source.shadow=new T.Mesh(geo,mat)
    source.shadow.position.y=.012
  }
  return source.shadow.clone()
}
export function makeRig(source,actor,variant,custom,identity,speaker){
  const style=characterStyle(identity)
  const root=new T.Group()
  const bones=[]
  function addJoint(i){
    if(bones[i])return bones[i]
    const [parent,,p,q,s]=actor.bones[i]
    const node=new T.Bone()
    node.name='joint'+i
    node.position.fromArray(p)
    node.quaternion.fromArray(q)
    node.scale.fromArray(s)
    bones[i]=node
    ;(parent<0?root:addJoint(parent)).add(node)
    return node
  }
  for(let i=0;i<(actor.base??actor.bones.length);i++) addJoint(i)
  const parts=custom?[]:variant?[variant.uniform??actor.bodies[variant.body],
    ...(variant.portrait??[actor.renderers[0],actor.renderers[1],actor.renderers[variant.hair]])]:actor.renderers
  const meshes=[]
  // DynamicBone.Start leaves the appearance editor's preview still.
  const motionSources=[[actor.choices?null:actor.dynamics,i=>bones[i],addJoint]]
  function attach(part,model=source,indices=part.bones,joint=addJoint) {
    const {geometry,matrices}=meshData(model,part)
    const materials=part.materials.map((m,k)=>material(model,m,variant?.atlas,part.opaque,part.surfaces?.[k]))
    if (!part.bones) {
      const mesh=new T.Mesh(geometry,materials)
      meshes.push(mesh)
      joint(part.node).add(mesh)
      style.bind(model,part,mesh)
      return mesh
    }
    const skeleton = new T.Skeleton(indices.map(joint),matrices)
    const mesh = new T.SkinnedMesh(geometry,materials)
    mesh.frustumCulled=false
    mesh.bind(skeleton,new T.Matrix4())
    style.bind(model,part,mesh)
    meshes.push(mesh)
    root.add(mesh)
    return mesh
  }
  for(const part of parts)attach(part)
  const legwear=variant?.socks?.map(i=>attach(actor.renderers[i]))??[]
  if(variant?.extras)wearAccessories(actor,variant.extras,attach,addJoint)
  if(variant?.details)wearAccessories(actor,variant.details,attach,addJoint)
  if(custom){
    // Share the active model's animated bones, including eyes and fingers.
    // Secondary hair joints exist only on the selected style. Build those
    // under their nearest shared parent with the donor's bind transforms.
    const donor=custom.source.data.preview
    const byPath=new Map(actor.bones.map((b,i)=>[b[1],i]))
    const mapped=new Map()
    function joint(id){
      if(mapped.has(id))return mapped.get(id)
      const [parent,path,p,q,s]=donor.bones[id]
      let bone
      if(byPath.has(path))bone=addJoint(byPath.get(path))
      else{
        bone=new T.Bone()
        bone.position.fromArray(p)
        bone.quaternion.fromArray(q)
        bone.scale.fromArray(s)
        ;(parent<0?root:joint(parent)).add(bone)
      }
      mapped.set(id,bone)
      return bone
    }
    motionSources.unshift([donor.dynamics,i=>mapped.get(i),joint])
    for(const [i,part] of custom.parts.entries()){
      const mesh=i===0&&custom.keepBody?attach(actor.renderers[0]):attach(part,custom.source,part.bones,joint)
      if(i>=3&&i<3+custom.invert)mesh.scale.x*=-1
    }
  }
  function accessory(model,definition){
    if(!definition)return
    // Match RiggedAccessoryAttacher.FindChildByName. Prefer the complete
    // path when more than one animated node has the same final name.
    const paths=new Map(),names=new Map()
    for(const [index,[,path]] of actor.bones.entries()){
      const name=path.split('/').pop()
      paths.set(path,index)
      if(!names.has(name))names.set(name,index)
    }
    const ids=definition.bones.map(([,path])=>paths.get(path)??names.get(path.split('/').pop()))
    for(let i=1;i<ids.length;i++)ids[i]??=ids[definition.bones[i][0]]
    for(const part of definition.renderers)if(part.bones)attach(part,model,part.bones.map(i=>ids[i]))
  }
  if(variant?.extras?.some(v=>v.key==='WristWrappings'))accessory(source,actor.extras?.WristWrappings)
  const props=new Map(),outfits=new Map()
  function setProps(items=[]){
    for(const mesh of props.values())mesh.visible=false
    const rad=Math.PI/180
    for(const {key,spine,offset,angles} of items){
      const part=actor.props?.[key]
      if(!part)continue
      if(!props.has(key))props.set(key,attach(part))
      const mesh=props.get(key)
      mesh.visible=true
      if(part.world){
        // A world-space object enabled with this actor stays at its scene
        // transform even when the actor moves into the seated pose.
        root.add(mesh)
        root.updateMatrix()
        mesh.matrixAutoUpdate=false
        mesh.matrix.copy(root.matrix).invert().multiply(new T.Matrix4().fromArray(part.world).transpose())
        mesh.matrixWorldNeedsUpdate=true
      }else if(part.initial){
        const [position,rotation,scale]=part.initial
        const bone=part.hand??(spine?actor.spine:part.node)
        addJoint(bone).add(mesh)
        mesh.position.fromArray(offset??position)
        mesh.scale.fromArray(scale)
        if(angles)mesh.rotation.set(angles[0]*rad,angles[1]*rad,angles[2]*rad,'YXZ')
        else mesh.quaternion.fromArray(rotation)
      }
    }
  }
  function costume(name){
    for(const mesh of outfits.values())mesh.visible=false
    const definition=variant?actor.bodies[name]:actor.costumes?.[name]
    meshes[0].visible=!definition
    for(const mesh of legwear)mesh.visible=!definition
    if(!style.styled&&meshes[0].userData.edge)meshes[0].userData.edge.visible=!definition
    if(!definition)return
    if(!outfits.has(name))outfits.set(name,attach(definition))
    outfits.get(name).visible=true
  }
  if(!actor.noShadow)root.add(shadow(source))
  const mixer=new T.AnimationMixer(root)
  const expression=facialMotion(source,actor,bones,identity,speaker)
  const secondary=actorDynamics(root,meshes,motionSources)
  let hands
  function grip(name,reach,bag){
    if((name||reach||bag)&&!hands)hands=gripLayer(root,actor.animations)
    hands?.select(name,reach,bag)
  }
  function visionPose(weight){
    if(weight&&!hands)hands=gripLayer(root,actor.animations)
    hands?.visionPose(weight)
  }
  function resetPose(){
    secondary?.before()
    expression.before()
    hands?.before()
  }
  function update(dt,elapsed=dt){
    resetPose()
    mixer.update(dt)
    hands?.after(dt)
    expression.after(dt,elapsed)
    secondary?.after(elapsed,style.motion)
  }
  actor.animations??=new Map()
  const actions=new Map()
  let current,blending=false
  function settle(action){
    // A seek can interrupt a cross-fade. Zero-time samples never advance
    // that fade, so explicitly release the outgoing pose before seeking.
    for(const other of actions.values())if(other!==action&&other.isRunning())other.stop()
    action.setEffectiveWeight(1)
    blending=false
  }
  function play(name,seconds=0.2,offset=0) {
    if(!actor.clips[name])return
    if(!actions.has(name)){
      if(!actor.animations.has(name)) actor.animations.set(name,clip(source.read,name,actor.clips[name]))
      actions.set(name,mixer.clipAction(actor.animations.get(name)))
    }
    const action=actions.get(name)
    const playing=action===current&&action.isRunning()
    if(playing&&(seconds>0||!blending))return
    resetPose()
    if(playing){settle(action);return}
    action.reset().play()
    action.time=offset%action.getClip().duration
    if(current&&current!==action){
      if(seconds>0){action.crossFadeFrom(current,seconds,false);blending=true}
      else settle(action)
    }
    current=action
  }
  function seated(base,gesture){
    if(!actor.clips[gesture]||!actor.clips[base]||!actor.spine)return base
    const key=base+'+'+gesture
    if(actor.clips[key])return key
    const upper=actor.bones[actor.spine][1]
    const layer=actor.clips[gesture][1].filter(([bone])=>actor.bones[bone][1].startsWith(upper))
    const animated=new Set(layer.map(([bone,channel])=>bone+'/'+channel))
    const lower=actor.clips[base][1].filter(([bone,channel])=>!animated.has(bone+'/'+channel))
    actor.clips[key]=[actor.clips[gesture][0],lower.concat(layer)]
    return key
  }
  function extend(source,tracks) {
    const lookup=new Map(actor.bones.map((b,i)=>[b[1],i]))
    const ids=tracks.paths.map(path=>lookup.get(path))
    for(const [name,[duration,keys]] of Object.entries(tracks.clips)){
      if(actor.animations.has(name))continue
      const matched=keys.filter(([i])=>bones[ids[i]]).map(([i,...values])=>[ids[i],...values])
      if(!matched.length)continue
      actor.clips[name]=[duration,[]]
      actor.animations.set(name,clip(source.read,name,[duration,matched]))
    }
  }
  function seek(name,time,loop=false) {
    if(!name)return
    play(name,0)
    if(!current||!actions.has(name))return
    const limit=current.getClip().duration
    const previous=current.time
    current.time=loop?time%limit:Math.max(0,Math.min(limit-0.0001,time))
    const elapsed=current.time-previous
    update(0,elapsed>=0?elapsed:loop?elapsed+limit:1)
  }
  return {root, style, face:style.face, expression:expression.set, bones, meshes, actions, play, mixer, extend, seek, grip, visionPose, setProps, costume, accessory, seated, update, dispose(){
    mixer.stopAllAction()
    mixer.uncacheRoot(root)
    if(!variant)release(root)
  }}
}

export async function playerModel(bytes,night=false,classic=false,style=1,custom,school=false) {
  const source=await packet(bytes)
  source.school=school
  const data=source.data.actor
  const selected=classic?(night?data.classicNight:data.classicDay):(night?data.night:(data.uniforms?.[style]??data.day))
  // RiggedAccessoryAttacher creates an unposed renderer. On the next frame
  // HomeYandereScript assigns the same facial profile as the daytime model.
  const profile=night&&data.renderers[(classic?data.classicDay:data.day)[0]].faceChannels
  const identity=profile?{shapes:Object.fromEntries(profile.map(([id,value])=>[id,value]))}:null
  data.renderers=selected.map(i=>data.renderers[i])
  if(school&&data.schoolDynamics)data.dynamics=data.schoolDynamics
  const rig=makeRig(source,data,null,custom?{...custom,keepBody:night}:null,identity,school?0:null)
  rig.root.userData.images=custom?[...source.images,...custom.source.images]:source.images
  const group=new T.Group()
  group.scale.z=-1
  group.add(rig.root)
  const joint=name=>rig.bones[data.bones.findIndex(b=>b[1].split('/').pop()===name)]
  return {...rig,group,joint}
}
