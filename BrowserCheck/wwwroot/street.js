import {action,element} from './menus.js'
import {streetStories} from './street-stories.js'

// The scene's shop scripts own selection, inventory, prices, and shopkeeper lines.
export function street({shops,get,call,bar,sheet,signal,notify,walk,transition,hud,scope}){
  const stories=streetStories({get,call,sheet,signal,notify})
  function visit(place,command){
    const act=key=>call('Shop',place.id,key)
    function finish(state){
      sheet.close()
      if(state.scene!=='StreetScene'||state.next){
        transition(state)
        return
      }
      hud.lastElementChild.textContent=state.money
      if(state.scope)scope(state,()=>visit(place,'B'))
      else if(command==='Open'&&place.scope)notify('You need $0.25 for the binoculars.')
    }
    const state=act(command==='Open'?'Enter':command)
    if(state.streetStory)stories(state,act,finish)
    else finish(state)
  }
  const ordered=shops.slice().sort((a,b)=>a.at[0]-b.at[0])
  function directory(){
    let selected=0
    const choose=place=>{sheet.close();walk(place)}
    const panel=sheet.show('directory',key=>{
      if(key==='B'||key==='KeyG'){sheet.close();return}
      if(key==='A'){choose(ordered[selected]);return}
      if(key==='Down'||key==='Up'){
        selected=(selected+(key==='Down'?1:-1)+ordered.length)%ordered.length
        render()
      }
    })
    element(panel,'h2',null,'Shopping street')
    const list=element(panel,'div','stock')
    const rows=ordered.map(place=>{
      const row=action(list,place.name,()=>choose(place))
      row.dataset.shop=place.id
      return row
    })
    function render(){
      rows.forEach((row,i)=>row.setAttribute('aria-current',String(i===selected)))
      rows[selected].scrollIntoView({block:'nearest'})
    }
    const actions=element(panel,'div','paperActions')
    action(actions,'Q    Back',()=>sheet.close())
    action(actions,'E    Walk there',()=>choose(ordered[selected]),'ink')
    render()
  }
  function nearest(pos){
    const place=shops.find(({at})=>Math.hypot(pos.x-at[0],pos.z-at[2])<.995)
    if(place)return {label:place.scope?'Binoculars    $0.25':place.name,action:()=>visit(place,'Open')}
  }
  return {directory,nearest}
}
