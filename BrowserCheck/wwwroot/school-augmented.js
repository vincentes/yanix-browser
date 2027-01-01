import * as T from './vendor/three.module.min.js'
import {packet,attributes,release} from './packet.js'
import {color,sample,particleSystems} from './arcade-particles.js'

function model(source,index){
  const {read,data}=source
  const {vertices,indices,groups,materials,local}=data.models[index]
  const mesh=attributes(new T.InterleavedBuffer(read(vertices,Float32Array),8))
  mesh.setIndex(new T.BufferAttribute(read(indices,Uint32Array),1))
  groups.forEach(([start,count],i)=>mesh.addGroup(start,count,i))
  const body=new T.Mesh(mesh,materials.map(n=>{
    const [image,tint,uv]=data.materials[n]
    return new T.MeshBasicMaterial({map:source.texture(image,uv),side:T.DoubleSide,alphaTest:.25,
      color:new T.Color().setRGB(...tint.slice(0,3),T.SRGBColorSpace)})
  }))
  const group=new T.Group()
  if(local){
    body.position.fromArray(local[1]);body.quaternion.fromArray(local[2]);body.scale.fromArray(local[3])
  }
  group.add(body)
  return group
}

// A straight projectile sweeps a ribbon behind it. Its width, gradient,
// lifetime and texture belong to the trail renderer on the installed prefab.
function trailPool(source,root){
  const t=source.data.trail
  if(!t)return ()=>{}
  const count=12
  const ids=[]
  for(let n=0;n<count;n++){
    const k=2*n
    ids.push(k,k+1,k+2,k+2,k+1,k+3)
  }
  const material=new T.MeshBasicMaterial({map:source.texture(t.map,[1,1,0,0]),
    side:T.DoubleSide,transparent:true,vertexColors:true,depthWrite:false,
    blending:t.add?T.AdditiveBlending:T.NormalBlending})
  const pool=[]
  const eye=new T.Vector3(),velocity=new T.Vector3(),p=new T.Vector3(),across=new T.Vector3()
  const q=new T.Quaternion()
  function allocate(){
    const mesh=new T.BufferGeometry()
    mesh.setIndex(ids)
    for(const [name,size] of [['position',3],['color',4],['uv',2]])
      mesh.setAttribute(name,new T.BufferAttribute(new Float32Array(size*2*(count+1)),size))
    const item=new T.Mesh(mesh,material)
    item.frustumCulled=false
    root.add(item)
    pool.push(item)
    return item
  }
  return (effects,camera)=>{
    eye.copy(camera.position);eye.z*=-1
    let index=0
    for(const shot of effects){
      if(shot.type!=='bullet')continue
      const item=pool[index]??allocate()
      index++
      item.visible=true
      const {position,uv,color:shade}=item.geometry.attributes
      q.fromArray(shot.p,3)
      velocity.fromArray(t.speed).applyQuaternion(q)
      p.fromArray(shot.p)
      across.copy(eye).sub(p).cross(velocity).normalize()
      for(let i=0;i<=count;i++){
        const u=i/count
        const age=Math.min(shot.age,t.duration)*u
        p.fromArray(shot.p).addScaledVector(velocity,-age)
        const r=sample(t.width,u)*.5
        const rgba=t.tint.map((v,k)=>v*color(t.colors,u,k))
        for(let side=0;side<2;side++){
          const k=i*2+side,w=side?r:-r
          position.setXYZ(k,p.x+w*across.x,p.y+w*across.y,p.z+w*across.z)
          uv.setXY(k,u,side);shade.setXYZW(k,...rgba)
        }
      }
      position.needsUpdate=uv.needsUpdate=shade.needsUpdate=true
    }
    for(let n=index;n<pool.length;n++)pool[n].visible=false
  }
}

function assemble(source,level,camera){
  const root=new T.Group()
  root.scale.z=-1
  root.userData.images=source.images
  const [hero,monster,eye]=[0,1,2].map(i=>model(source,i))
  root.add(hero,monster,eye)
  const particles=particleSystems({root,source,data:source.data})
  const trail=trailPool(source,root)
  const party=[]
  level.add(root)
  function pose(mesh,p){
    mesh.position.fromArray(p)
    mesh.quaternion.fromArray(p,3)
    mesh.scale.fromArray(p,7)
  }
  function draw(state){
    pose(hero,state.hero)
    monster.visible=eye.visible=state.active
    pose(monster,state.body);pose(eye,state.eye)
    for(const member of party)member.visible=false
    for(const [i,p] of state.others.entries()){
      if(!party[i]){
        party[i]=hero.clone()
        root.add(party[i])
      }
      party[i].visible=true
      pose(party[i],p)
    }
    const emitters=source.data.emitters
    particles({particles:state.effects.flatMap(({type,p,serial,age})=>
      emitters[type].map(id=>({id,p,serial:serial*65536+id,age})))})
    trail(state.effects,camera)
  }
  return {root,draw,dispose(){root.removeFromParent();release(root)}}
}

export function cameraArcade({get,call,level,camera,canvas,error,signal}){
  let loading,game,active=false,fire=false
  async function load(){
    const source=await packet(await (await get('arcade/SchoolAugmented',signal)).arrayBuffer())
    if(signal.aborted){source.images.forEach(i=>i?.close());return}
    game=assemble(source,level,camera)
    game.root.visible=active
  }
  function show(value){
    active=!!value
    fire=false
    if(game)game.root.visible=active
    if(!active){delete canvas.dataset.augmented;return}
    canvas.dataset.augmented='loading'
    loading??=load().catch(err=>{loading=null;if(!signal.aborted)error(err)})
  }
  function draw(){
    if(!active||!game)return
    const p=camera.position,q=camera.quaternion
    const view=JSON.stringify([p.x,p.y,-p.z,-q.x,-q.y,q.z,q.w])
    const state=call('SchoolAugmented',view,fire)
    fire=false
    if(!state){show(false);return}
    canvas.dataset.augmented=state.active?'playing':'respawning'
    game.draw(state)
  }
  signal.addEventListener('abort',()=>game?.dispose(),{once:true})
  return {show,draw,fire(){fire=true}}
}
