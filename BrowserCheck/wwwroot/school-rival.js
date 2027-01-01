export function kitchenAttire(p,source){
  const {rig,apron,proto}=p
  if(apron==null&&!p.kitchen)return
  if(p.kitchen?.pattern!==apron){
    if(p.kitchen)for(const mesh of p.kitchen.meshes)mesh.visible=false
    p.kitchen=null
    if(apron==null)return
    p.aprons??=new Map()
    let meshes=p.aprons.get(apron)
    if(!meshes){
      let model=apron===-1?proto.extras.TaroApron:proto.extras.CookingApron
      if(!model)return
      const texture=proto.extras.ApronPatterns[apron]
      if(texture!=null){
        model={...model,renderers:model.renderers.map(part=>({
          ...part,template:part,materials:part.materials.map(([id,color,uv],i)=>[i?id:texture,color,uv])
        }))}
      }
      const count=rig.meshes.length
      rig.accessory(source,model)
      p.aprons.set(apron,meshes=rig.meshes.slice(count))
    }
    p.kitchen={pattern:apron,meshes}
  }
  if(p.kitchen)for(const mesh of p.kitchen.meshes)mesh.visible=true
}

export function carryRivalProps(p){
  const {parts,offset,angles}=p.episode
  const name=parts.join('/')
  if(p.holding!==name){
    p.rig.setProps(parts.map(key=>({key})))
    p.holding=name
  }
  const prop=p.proto.props[parts[0]]
  if(prop?.node==null||!offset)return
  const joint=p.rig.bones[prop.node]
  joint.position.fromArray(offset)
  if(angles){
    const [x,y,z]=angles,r=Math.PI/180
    joint.rotation.set(x*r,y*r,z*r,'YXZ')
  }
}

const map={E:'A',Q:'B',F:'X',R:'Y'}

export function schoolRival({view,call,spots,keys,launch}){
  let active,current,latch
  function tick(button,dt){
    const {pos,actor,witnesses}=view()
    const seen=!!button&&!!active&&witnesses().length>0
    current=call('SchoolRival',button,dt,pos.x,pos.y,pos.z,actor.root.rotation.y,seen)
    return current
  }
  function inspect(dt,allowed){
    const {schoolView,camera,bag,pos,blocked}=view()
    if(latch&&!keys.has(latch)&&!schoolView.holding)latch=null
    const near=spots.some(([x,y,z])=>Math.abs(y-pos.y)<2&&Math.hypot(x-pos.x,z-pos.z)<4)
    if(!near&&!active&&!current?.fading)return false
    const prior=active
    const button=allowed&&prior&&!latch&&(keys.has('Key'+prior)||schoolView.holding)?map[prior]:''
    const state=tick(button,dt)
    if(button&&!state?.available){
      latch='Key'+prior
      bag.refresh()
    }
    active=null
    if(state?.active){
      schoolView.holdPrompt()
      launch()
      return true
    }
    if(allowed&&state?.available){
      const [x,,z]=state.at
      const dx=x-pos.x,dz=z-pos.z
      // PromptScript accepts a linecast that reaches the target collider.
      // Stop at its front face so the curtain itself doesn't hide the prompt.
      if(!blocked(dx,dz,Math.max(0,Math.hypot(dx,dz)-.25))){
        active=state.key
        schoolView.holdPrompt({...state,button:active==='E'?'':map[active]},camera)
      }
    }
    if(prior&&!active&&allowed)schoolView.holdPrompt()
    return !!active
  }
  return {inspect,tick,key:code=>active&&code==='Key'+active,ready:()=>!!active}
}
