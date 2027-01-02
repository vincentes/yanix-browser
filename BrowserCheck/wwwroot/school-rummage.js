import {model,place} from './school-props.js'

export function schoolRummage({view,call,keys,spots,classic}){
  let ready=false,current,papers
  function mount(source,root,actor){
    actor.extend(source,source.data.motion)
    function paper(row,parent){
      const body=model(source,parent,row)
      for(const child of row.children)paper(child,body)
      return body
    }
    papers=source.data.papers.map(row=>paper(row,root))
    for(const item of papers)item.visible=false
  }
  function run(button,dt){
    const {pos,actor}=view()
    current=call('SchoolRummage',button,dt,pos.x,pos.y,pos.z,actor.root.rotation.y)
    if(current?.pickup)view().schoolView.pickup(current.pickup)
    return current
  }
  function inspect(dt,allowed){
    if(!papers)return false
    const {pos,schoolView,camera,blocked}=view()
    const prior=ready
    ready=false
    const target=spots.find(([x,y,z],index)=>!(index&&classic)&&
      Math.abs(y-pos.y)<2&&Math.hypot(x-pos.x,z-pos.z)<4)
    if(!current?.active&&(target||prior||current?.waiting)){
      const button=allowed&&prior&&(schoolView.holding||keys.has('KeyE'))?'A':''
      const state=run(button,dt)
      if(state?.available&&allowed){
        const [x,,z]=state.at
        const dx=x-pos.x,dz=z-pos.z
        if(!blocked(dx,dz,Math.hypot(dx,dz))){
          ready=true
          schoolView.holdPrompt({...state,key:'E'},camera)
        }
      }
    }
    if(current)current.papers.forEach(({visible,pose},index)=>{
      papers[index].visible=!!target&&visible&&!classic
      if(visible)place(papers[index],pose)
    })
    if(!ready&&prior&&allowed)schoolView.holdPrompt()
    return ready||current?.active
  }
  function gameAction(dt){
    if(!current?.active)return
    const state=run('',dt)
    if(!state?.position)return
    return {position:state.position,yaw:state.position[3],clip:state.active?state.clip:null,time:state.time,busy:state.active}
  }
  return {mount,inspect,gameAction,ready:()=>ready||current?.active}
}
