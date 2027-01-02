import {schoolNotes} from './school-notes.js'
import {observation} from './school-observation.js'
import {rivalBagMenu} from './schoolbag.js'
import {saleDecor} from './school-sale.js'

// Keep the original desk objects attached to their streamed campus cells.
// Static wrapping meshes also carry their own instance IDs in the event area.
export function schoolEvents({settings,call,view,refresh,witnesses,...options}){
  const notes=schoolNotes({call,refresh,...options})
  const spy=observation({call,...options})
  const bag=rivalBagMenu({settings,call,witnesses,refresh,view,...options})
  const props=new Map()
  const decor=saleDecor(settings.sale)
  let remaining=0,availability='',book,desk,pool
  function nearest(pos){
    const look=spy.nearest(pos)
    if(look)return look
    if(spy.active)return
    const locker=notes.nearest(pos)
    if(locker)return locker
    if(desk?.spot){
      const [x,y,z]=desk.spot
      if(Math.hypot(x-pos.x,y-pos.y,z-pos.z)<=desk.distance)return {
        at:desk.at,label:desk.caption,action(){
          options.keys.clear()
          options.clearGuide()
          desk=call('EditConversation')
          remaining=0
        }
      }
    }
    const inspect=bag.nearest(pos)
    if(inspect)return inspect
    const prompt=pool?.prompt??book?.prompt
    if(!prompt)return
    const {at,spot:[x,y,z],caption,distance}=prompt
    if(Math.hypot(x-pos.x,y-pos.y,z-pos.z)>distance)return
    return {at,label:caption,action(){
      options.keys.clear()
      options.clearGuide()
      if(pool?.prompt)pool=call('StartPool')
      else book=call('PushBook',witnesses())
      remaining=0
    }}
  }
  function bind(joints){
    decor.bind(joints)
    for(const [key,spec] of Object.entries(settings.events.props)){
      const nodes=new Map()
      const at=[spec.pivot[3],spec.pivot[7],spec.pivot[11]]
      let active=false,position=at
      function place(obj,base){
        obj.visible=active
        for(let i=0;i<3;i++)obj.matrix.elements[12+i]=base[i]+position[i]-at[i]
        obj.matrixWorldNeedsUpdate=true
      }
      const link={attach(obj){
        const base=obj.matrix.elements.slice(12,15)
        nodes.set(obj,base)
        obj.userData.unregister=()=>nodes.delete(obj)
        place(obj,base)
      }}
      for(const id of spec.ids)joints.set(id,link)
      props.set(key,state=>{
        if(active===state.active&&position.every((n,i)=>n===state.at[i]))return
        active=state.active
        position=state.at
        nodes.forEach((base,obj)=>place(obj,base))
      })
    }
  }
  function tick(dt,crowd,action=false){
    if(!action&&(remaining-=dt)>0)return
    const event=call('SchoolEvents')
    notes.update(event.locker,event.help)
    crowd.displayLocker(event.locker)
    desk=event.desk
    pool=event.pool
    options.weightEvent?.(pool?.weight??null)
    remaining=event.help||event.cast.length||desk?.action||event.locker?.mark ? 0 : .3
    for(const state of event.props)props.get(state.id)?.(state)
    const key=event.props.filter(p=>p.active&&p.enabled).map(p=>p.id).join('/')
    if(key!==availability){availability=key;refresh()}
    spy.update(event.spy)
    book=event.book
    crowd.displayBook(book)
    crowd.sale?.update(event.sale)
    decor.update(event.sale,crowd.sale?.posters)
    bag.update(event.schoolbag,crowd)
    view?.eventCaption(event.line,event.scale,event.spy?.phase===2,event.office)
    for(const p of crowd.people){
      p.apron=event.kitchen.find(actor=>actor.id===p.info.id)?.pattern
      p.episode=event.heldProps.find(actor=>actor.id===p.info.id)
      p.tray=event.trays.find(tray=>tray.id===p.info.id)
      if(p.info.id===11&&event.routine)p.info.plan[2][2]=event.routine
      p.carryBag=p.info.id===event.bag
      p.staging=event.cast.find(actor=>actor.id===p.info.id)
    }
    crowd.displayPool(pool)
    crowd.displayDesk(event.graffiti)
  }
  return {bind,tick,spy,nearest,get active(){return !!notes.action||spy.active||!!pool?.action||!!book?.action||!!desk?.action},
    gameAction(dt){return notes.motion()??spy.tick(dt)??pool?.action??book?.action??desk?.action},
    refresh(crowd){remaining=0;tick(0,crowd)}}
}
