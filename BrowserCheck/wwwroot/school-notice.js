// Native PushAwayFromDefaultLayer tests a one-metre sphere. The same oriented
// boxes drive player movement. Only a live group intervention needs these hits.
export function pinContacts(frame,pos,boxes,actor){
  const hip=actor.joint('Hips')?.getWorldPosition(pos.clone())
  if(hip)frame.push(-2,hip.x,hip.y,-hip.z,0)
  for(const box of boxes){
    if(box.disabled||box.layer!==0||Math.abs(pos.y-box.y)>box.dy+1)continue
    const u=pos.x-box.x,v=pos.z-box.z
    if(Math.abs(u)>box.r+1||Math.abs(v)>box.r+1)continue
    const {a,b,w,d}=box
    const cx=Math.max(-w,Math.min(w,u*a+v*b))
    const cz=Math.max(-d,Math.min(d,v*a-u*b))
    const x=box.x+cx*a-cz*b,z=box.z+cx*b+cz*a
    const y=Math.max(box.y-box.dy,Math.min(box.y+box.dy,pos.y))
    if((pos.x-x)**2+(pos.y-y)**2+(pos.z-z)**2<=1)frame.push(-1,x,y,z,0)
  }
}

// A close-up uses the original shoulder camera. A bystander crossing that
// camera's line to the speaker stays active for AI, hearing and collision.
export function drawConfrontation(state,actor,crowd,camera,present){
  // Keep the normal orbit during the approach. The overhead view includes
  // all four witnesses, even those who cross the player's line of sight.
  if(state.group){
    actor.root.rotation.y=state.yaw
    if(state.clip)actor.seek(state.clip,state.age,!state.camera)
    if(!state.camera){present();return}
    const [x,y,z]=state.camera,[u,v,w]=state.focus
    camera.position.set(x,y,-z)
    camera.lookAt(u,v,-w)
    const before=actor.group.visible
    actor.group.visible=true
    try{present()}finally{actor.group.visible=before}
    return
  }
  const {camera:[x,y,z],focus:[u,v,w],target,phase,yaw,clip,age}=state
  actor.root.rotation.y=yaw
  if(clip)actor.seek(clip,age,phase===1)
  camera.position.set(x,y,-z)
  camera.lookAt(u,v,-w)
  const dx=u-x,dy=v-y,dz=w-z
  const len=dx*dx+dy*dy+dz*dz
  const hidden=[]
  function occludes(px,py,pz){
    if(len<.001)return false
    const part=Math.min(1,Math.max(0,((px-x)*dx+(pz-z)*dz)/(dx*dx+dz*dz+.0001)))
    const eye=y+dy*part
    return eye>py-.06&&eye<py+1.94&&Math.hypot(px-x-part*dx,pz-z-part*dz)<.48
  }
  const before=actor.group.visible
  const pos=actor.root.position
  actor.group.visible=phase!==1||!occludes(pos.x,pos.y,pos.z)
  try{
    for(const p of crowd.people){
      const rig=p.rig?.root
      if(p.info.id===target&&phase===1)continue
      if(!rig?.visible||!occludes(p.x,p.y,p.z))continue
      hidden.push(rig)
      rig.visible=false
    }
    present()
  }finally{
    for(const rig of hidden)rig.visible=true
    actor.group.visible=before
  }
}
