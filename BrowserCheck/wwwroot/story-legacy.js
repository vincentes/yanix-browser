import * as T from './vendor/three.module.min.js'

// Unlit overlays on the same three quads as the original ScrollingTexture.
function hearts(world,sets){
  const materials=[]
  for(const {mesh,id} of sets){
    const {map,color}=mesh.material
    const [offset,speed]=world.data.scroll[id]
    mesh.material=new T.MeshBasicMaterial({
      side:T.DoubleSide,map,color,transparent:true,depthWrite:false,
    })
    materials.push({mesh,map,offset,speed})
  }
  return {
    set(s){
      for(const {map,offset,speed} of materials){
        const v=offset+speed*(s.timer+1)
        if(map)map.offset.set(v,v)
      }
    },
    dispose(){for(const {mesh} of materials)mesh.material.dispose()}
  }
}

export function legacyStage(name,world,sets,rigs,camera,canvas){
  if(name==='IntroScene')return hearts(world,sets)
  if(name==='OsanaJokeScene'){
    const rig=rigs[0][1]
    const {rotation,bones}=world.data.cast.Joke
    const base=rotation.map(i=>new T.Quaternion().fromArray(bones[i][3]))
    return {set(s){
      rig.root.visible=!s.advanced
      if(!rig.root.visible)return
      for(const [i,index] of rotation.entries()){
        const q=rig.bones[index].quaternion.random()
        if(bones[index][1].endsWith('Leg'))q.slerp(base[i],.92)
      }
    }}
  }
  if(name!=='SuicideScene')return
  const door=sets.find(entry=>entry.id===1850)
  const mother=rigs.find(([key])=>key==='Mother')?.[1]
  // Place the first performance in the opening. The recorded root sits
  // on the hinge, obscured by the door from this camera angle.
  const origin=mother?.bones[0]
  if(origin&&door){
    const bounds=new T.Box3().setFromBufferAttribute(door.mesh.geometry.attributes.position)
    origin.position.x=door.origin.elements[12]+bounds.max.x+.02
    origin.position.z=door.origin.elements[14]-bounds.max.x
    origin.rotation.y=-Math.PI/5
    origin.scale.y=origin.scale.x
  }
  return {set(s){
    const fov=s.second?world.data.altFov:world.data.picture.fov
    if(camera.fov!==fov){camera.fov=fov;camera.updateProjectionMatrix()}
    canvas.style.filter='brightness('+(s.second?.35+.65*s.light:s.light)+')'
    if(door?.mesh.visible){
      const pivot=new T.Vector3().setFromMatrixPosition(door.origin)
      // Open inward so the reaction is visible during the controller's
      // last second of light. Keep the recorded hinge and easing curve.
      const angle=-(s.door??0)/45*81
      const spin=new T.Matrix4().makeRotationY(angle*Math.PI/180)
      door.mesh.matrix.copy(spin).setPosition(pivot)
      door.mesh.matrixWorldNeedsUpdate=true
    }
  }}
}

function noise(p){
  const i=Math.floor(p),f=p-i
  const smooth=f*f*(3-2*f)
  const sample=j=>Math.sin(j*12.9)*.45
  return (1-smooth)*sample(i)+smooth*sample(i+1)
}
export function legacyPanel(record,s,byId){
  if(s.scene==='OsanaJokeScene'){
    byId.get(588).widgets[0].sprite='F_Key'
    byId.get(592).widgets[0].text='F'
    return
  }
  record.canvas.style.background=s.scene==='NoAnimationWarningScene'?'#314d79':'#000'
  if(s.wobble){
    const [amount,speed]=s.wobble
    const picture=byId.get(17)
    const factor=1/(1+noise(5+speed[2]*s.timer)*amount[2])
    for(const k of [0,1]){
      picture.p[k]+=noise(10*k+s.timer*speed[k])*amount[k]*1000
      picture.s[k]*=factor
    }
  }
  if(s.scene==='FunGameOverScene'){
    // This figure follows a path in depth. NGUI is composed in screen space.
    const picture=byId.get(18),factor=1/(1+picture.p[2]*.001)
    picture.p[0]=(picture.p[0]-385)*factor+385
    picture.s[0]*=factor
    picture.s[1]*=factor
  }
}
