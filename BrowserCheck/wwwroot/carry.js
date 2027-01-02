import {connectedPad} from './controller.js'
import {effect} from './sound.js'
import * as T from './vendor/three.module.min.js'
import {action,element} from './menus.js'
import {equipment,propMesh,weaponSilhouette} from './equipment.js'
import {dropRanges,pickupReach} from './school-item-physics.js'
import {weaponCase} from './school-weapon-case.js'
import {storageArt} from './school-storage.js'
import {vendingArt} from './school-snacks.js'
import {wearArt} from './school-wear.js'
import {weightArt} from './school-weight.js'
import {poolSignArt} from './school-pool-sign.js'

// Live reload can pair this script with a WASM build from before wearables.
function inventory(snapshot){
  if(Array.isArray(snapshot.wear)&&snapshot.weight&&snapshot.sign)return snapshot
  return {...snapshot,wear:Array.isArray(snapshot.wear)?snapshot.wear:[],
    sign:snapshot.sign??{active:false,held:false,closed:false},
    weight:snapshot.weight??{active:false,held:false,lifting:false}}
}

export function carry({host,canvas,call,sheet,schoolView,settings,notify,guide,clearGuide,bar,keys,signal,witnesses,hour,geometry}){
  let bag=inventory(call('Carry','List',0)),actor
  let work,elapsed=0
  const models=new Map()
  let terrain,storage,stored,vending,gear,gloves,mask,box,gloveHold,weight,sign
  let display,legacyLid
  let panels=0,heldSlot=0
  const padEdges=new Set()
  function panelState(value,repaint=false){
    const mask=value&3
    // The new wheel owns keyboard feedback. Keep the native controller panel.
    if((mask&1)!==(panels&1)||(mask&1)&&(repaint||value&4))schoolView?.weapons(mask&1)
    panels=mask
  }
  function tickMenu(dt,allowInput){
    display?.tick(dt)
    storage?.tick(dt)
    vending?.tick(dt)
    gear?.tick(dt)
    weight?.tick(dt)
    sign?.tick(dt)
    for(const model of models.values()){
      const impact=model.advance(dt)
      if(impact)effect('drop',impact)
    }
    const pad=connectedPad()
    if(pad){
      // Digital left, right, up, down and A, B, X, Y are the prompt order.
      const buttons=[14,15,12,13,0,1,2,3]
      for(let i=0;i<buttons.length;i++){
        if(!pad.buttons[buttons[i]]?.pressed){padEdges.delete(i);continue}
        if(padEdges.has(i))continue
        padEdges.add(i)
        if(allowInput&&(i<4||panels&1))change('Menu',i+7)
      }
    }else padEdges.clear()
    if(gear&&gloves){
      const down=!!pad?.buttons[13]?.pressed
      const held=(allowInput||bag.degloving)&&(down||keys.has('Digit1'))
      if(held||gloveHold||bag.degloving){
        const next=call('WearFrame',held,down||gloveHold==='pad',dt,gear.duration)
        if(next)apply(next,'Wear')
        gloveHold=held?(down?'pad':'keyboard'):null
      }
    }
    // A tap selects. YandereScript.DropWeapon runs while a number key
    // or corresponding D-pad direction stays down, even after the menu hides.
    const left=allowInput&&bag.slots[1]&&(keys.has('Digit2')||pad?.buttons[14]?.pressed)
    const right=allowInput&&bag.slots[2]&&(keys.has('Digit3')||pad?.buttons[15]?.pressed)
    const slot=left&&(!right||heldSlot!==2)?1:right?2:0
    if(slot||heldSlot){
      const next=input('Hold',slot,dt)
      if(next)apply(next,'Drop',slot)
      heldSlot=slot
    }
    if(panels&&dt>0)panelState(call('WeaponFrame',dt))
  }
  const hotkey=action(bar,'Find an item',()=>open(1))
  hotkey.dataset.quick='Find'
  function bind(root,joints){
    terrain=root
    const scene=geometry?.()
    const cabinet=settings.grid?.weaponCase
    if(cabinet&&bag.weaponCase)display=weaponCase(cabinet,joints,scene,bag.weaponCase)
    // Older local manifests have a panel but no key or latch controller.
    else legacyLid=scene?.boxes.find(b=>b.name==='KatanaCaseDoor')
    for(const item of [...bag.storage,...bag.wear,bag.weight,bag.sign]){
      if(!settings.props[item.id])continue
      const hide={attach(mesh){mesh.visible=false}}
      for(const id of settings.props[item.id].ids)joints.set(id,hide)
    }
    for(const item of bag.props){
      const meta=settings.props[item.id]
      if(meta)models.set(item.id,propMesh(meta,item,joints,root,scene?.boxes))
    }
  }
  let ground=[],returning=[],cast
  let attachedTool=0,boxPose
  const toolOffset=new T.Matrix4().makeRotationX(Math.PI/2).setPosition(0,.24,0)
  const boxTurn=new T.Euler(0,0,0,'YXZ')
  function boxTool(id,frame){
    const prior=attachedTool
    attachedTool=id
    boxPose=frame
    if(!id&&!prior)return
    for(const item of bag.props)if(item.id===id||item.id===prior)syncTool(item)
  }
  function syncTool(item){
    const pose=settings.hands[Number(!!settings.props[item.id]?.left)]
    let hand=item.slot===bag.equipped&&item.slot>0?actor?.joint(pose.joint):null
    if(item.holder){
      const student=cast?.people.find(p=>p.info.id===item.holder)
      const rig=student?.rig
      if(rig)hand=rig.bones[student.proto.bones.findIndex(b=>b[1].endsWith('/RightHand'))]
    }
    const model=models.get(item.id)
    model?.update(item,hand,pose,geometry?.())
    if(model&&item.id===attachedTool&&boxPose){
      const [x,y,z,yaw,visible,pitch,roll]=boxPose
      const {group}=model
      if(group.parent!==terrain)terrain.add(group)
      group.visible=!!visible
      group.matrix.makeRotationFromEuler(boxTurn.set(pitch,yaw,roll)).setPosition(x,y,z).multiply(toolOffset)
      group.matrixWorldNeedsUpdate=true
    }else if(stored?.has(item.id))storage.conceal(stored.get(item.id),model?.group)
  }
  function occupants(){
    ground=bag.props.filter(q=>q.ground)
    returning=bag.props.filter(q=>q.holder)
  }
  function recovered(tools,crowd){
    cast=crowd
    vending?.students(crowd)
    if(tools){
      for(const state of tools){
        const item=bag.props.find(q=>q.id===state.id)
        if(!item)continue
        Object.assign(item,state)
        syncTool(item)
      }
      occupants()
    }else{
      // A student's rig is only allocated on first entering the camera range.
      for(const p of returning)syncTool(p)
    }
  }
  function sync(pickup){
    schoolView?.item?.(bag.hint,pickup)
    canvas.dataset.held=bag.slots[bag.equipped]??bag.purchases.find(row=>row.carried)?.name??bag.wear.find(row=>row.held)?.name??(bag.weight.held?bag.weight.name:bag.sign.held?bag.sign.name:'')
    display?.sync(bag.weaponCase)
    vending?.sync(bag.purchases)
    gear?.sync(bag)
    weight?.sync(bag.weight)
    sign?.sync(bag.sign)
    if(cast&&bag.sign.lunch)for(const {id,place,action} of bag.sign.lunch){
      const meal=cast.people.find(p=>p.info.id===id)?.info.plan[4]
      if(meal){meal[1]=place;meal[2]=action}
    }
    gloves=bag.wear.find(item=>item.worn&&item.kind==='GloveScript')
    mask=bag.wear.find(item=>item.worn&&item.kind==='MaskScript')
    box=bag.wear.find(item=>item.worn&&item.kind==='CardboardBoxScript')
    if(!gloves)gloveHold=null
    canvas.dataset.grip=bag.grip??''
    actor?.grip(bag.grip,bag.reach,bag.reachBag)
    stored=storage?.sync(bag.storage)
    panelState(bag.panels,!!bag.panels)
    occupants()
    for(const item of bag.props)syncTool(item)
  }
  function input(cmd,id,value=0){
    const scene=geometry?.()
    if(scene&&actor&&bag.props[0]?.distance!=null){
      return call('CarryInput',cmd,id,value,dropRanges(scene,actor.root))
    }
    if(cmd==='Hold')return call('WeaponHold',id,value)
    if(cmd==='Store')return call('SchoolStorage',id,value)
    return call('Carry',cmd,id)
  }
  function change(cmd,id=0){
    if(bag.sign.held&&cmd==='Menu')apply(call('PoolSignMenu',id,sign?.point()??[],mask?witnesses():[]),cmd)
    else if(mask&&cmd==='Menu')apply(call('WearableAction',0,id,witnesses()),cmd)
    else apply(input(cmd,id),cmd)
  }
  function wear(item,index){
    clearGuide()
    const seen=item.kind==='MaskScript'&&index===0?witnesses():[]
    apply(call('WearableAction',item.id,index,seen),'Wear')
  }
  function apply(next,cmd,held=bag.equipped){
    const old=held?bag.props.find(q=>q.slot===held):null
    if(cmd==='Drop'&&old&&held!==bag.equipped){
      // Opening the D-pad menu stows both short tools. A long press
      // still releases the selected tool from its actual hand.
      const pose=settings.hands[Number(!!settings.props[old.id]?.left)]
      models.get(old.id)?.update(old,actor.joint(pose.joint),pose)
    }
    bag=inventory(next)
    if((cmd==='Take'||cmd==='Slot'||cmd==='Menu')&&bag.equipped&&(bag.equipped!==held||bag.slots[bag.equipped]!==old?.name))effect('pickup',{name:bag.slots[bag.equipped]})
    const shown=bag.pickup||bag.hint
    if(cmd==='Slot'&&!bag.message&&!shown)notify('Empty hands',1100)
    if(bag.message&&!bag.notified&&!(shown&&cmd==='Take'&&(bag.pickup||bag.message===bag.hint?.title)))notify(bag.message,1600)
    sync(bag.pickup)
  }
  function facility(p){
    if(p.type==='YandereShowerScript'&&bag.stained)return [p.name,0]
    if(p.type==='SinkScript'&&bag.dirty)return ['Wash '+bag.slots[bag.equipped],1]
    if(p.type==='IncineratorScript'&&!p.busy){
      if(bag.evidence||bag.dirty)return ['Deposit '+bag.slots[bag.equipped],3]
      if(p.ready)return ['Activate incinerator',0]
    }
    if(p.type==='VendingMachineScript')return [p.caption,0]
  }
  function use(p,index){
    clearGuide()
    bag=inventory(call('Facility',p.id,index,[]))
    if(bag.message)notify(bag.message)
    sync()
  }
  function job(id,frames=0){
    work=undefined
    const state=call('SchoolWork',id,frames)
    if(state.busy)work=id
    else change('List')
    return state
  }
  function tick(dt){
    if(bag.weight.lifting){
      const next=call('SchoolWeight',false,dt,weight.duration)
      if(!next)return {busy:true,clip:weight.lift,position:actor.root.position.toArray(),yaw:bag.weight.face}
      apply(next,'Lift')
      return
    }
    if(bag.degloving)return {busy:true,clip:'f02_removeGloves_00',position:actor.root.position.toArray(),yaw:actor.root.rotation.y}
    if(!work)return
    elapsed+=dt
    const frames=Math.min(6,Math.floor(elapsed*30))
    if(!frames)return
    elapsed-=frames/30
    return job(work,frames)
  }
  function prompt(index){
    return {key:['KeyE','KeyQ','KeyF','KeyR'][index],button:['','B','X','Y'][index],hold:.5}
  }
  function stow(index,id=0){
    clearGuide()
    apply(input('Store',id,index),'Store')
  }
  function weightEvent(state){
    if(weight?.event(state))change('List')
  }
  function lift(){
    clearGuide()
    apply(call('SchoolWeight',true,0,weight.duration),'Lift')
  }
  function pickupOption(item,index=item.button){
    return {...prompt(index),at:item.at,label:item.prompt||'Pick up '+item.name,action(){clearGuide();change('Take',item.id)}}
  }
  function nearest(pos,look){
    let best,score=2.8
    const scene=geometry?.()
    const options=display?.nearby(pos,scene)
    for(const item of bag.props){
      const meta=settings.props[item.id]
      if(!item.active||item.stocked||item.locked||models.get(item.id)?.falling||!pickupReach(scene,pos,item,meta?.reachIds??meta?.ids,legacyLid))continue
      const [x,,z]=item.at,dx=x-pos.x,dz=z-pos.z
      const dist=Math.hypot(dx,dz)
      const aim=(Math.sin(look)*dx+Math.cos(look)*dz)/(dist||1)
      const d=dist+.46*(1-aim)
      if(d<score){score=d;best=item}
    }
    if(options){
      const [first,...alternates]=options.map(({id,button,at,label})=>({
        ...prompt(button),at,label,caption:label,action(){
          clearGuide()
          change('Case',id)
          if(id===0&&!bag.weaponCase.steal)effect('pickup',{name:label})
          if(id!==0&&bag.weaponCase.open)effect('open',{at})
        }
      }))
      // Two of the office tapes share the key's reach. Taking a tape
      // shouldn't require stealing the key first.
      if(options[0].id===0&&best?.type==='CollectibleScript')alternates.push(pickupOption(best,3))
      return {...first,alternates}
    }
    for(const item of bag.purchases){
      if(item.carried)continue
      const [x,y,z]=item.at,dx=x-pos.x,dz=z-pos.z
      const dist=Math.hypot(dx,dz)
      if(dist>item.distance||Math.abs(y-pos.y)>1)continue
      const d=dist+.46*(1-(Math.sin(look)*dx+Math.cos(look)*dz)/(dist||1))
      if(d<score){score=d;best={...item,at:[x,y+item.offset,z],prompt:item.name}}
    }
    for(const item of [bag.weight,bag.sign]){
      if(!item.active||!settings.props[item.id])continue
      const [x,y,z]=item.at,dx=x-pos.x,dz=z-pos.z
      const dist=Math.hypot(dx,dz)
      const d=dist+.46*(1-(Math.sin(look)*dx+Math.cos(look)*dz)/(dist||1))
      if(dist<=item.distance&&Math.abs(y-pos.y)<1&&d<score){
        score=d
        best=item
      }
    }
    let carrier
    for(const item of [...bag.storage,...bag.wear]){
      if(!item.active||item.worn||item.carrying||!item.buttons.some(Boolean))continue
      const [x,y,z]=item.at,dx=x-pos.x,dz=z-pos.z
      const dist=Math.hypot(dx,dz)
      if(dist>item.distance||y-pos.y>2.14||pos.y-y>.85)continue
      const aim=(Math.sin(look)*dx+Math.cos(look)*dz)/(dist||1)
      const d=dist+.46*(1-aim)
      if(d<score){score=d;carrier=item}
    }
    if(carrier){
      const {id,at,buttons}=carrier
      const options=[]
      for(const button of carrier.height?[0,3]:[3,0,1]){
        const caption=buttons[button]
        if(!caption)continue
        const spot=carrier.height?[at[0],at[1]+carrier.height[button],at[2]]:at
        options.push({...prompt(button),at:spot,caption,label:caption,action:()=>carrier.height?wear(carrier,button):stow(button,id)})
      }
      const [first,...alternates]=options
      return {...first,alternates}
    }
    if(best===bag.weight||best===bag.sign){
      const at=best.at.slice()
      at[1]+=settings.props[best.id].height
      const action=best===bag.weight?lift:()=>{clearGuide();change('Take',best.id)}
      return {...prompt(3),at,caption:best.caption,label:best.caption,action}
    }
    if(best)return pickupOption(best)
    let choice
    for(const p of bag.work){
      const [x,y,z]=p.at,dx=x-pos.x,dz=z-pos.z
      if(y-pos.y>2.1||pos.y-y>.85)continue
      const distance=Math.hypot(dx,dz)
      if(distance>1.6||distance>=score)continue
      score=distance
      choice={...prompt(p.button),at:p.at,label:p.name,action(){
        clearGuide();keys.clear();elapsed=0;job(p.id)
      }}
    }
    for(const p of bag.facilities){
      const [x,y,z]=p.at,dx=x-pos.x,dz=z-pos.z
      if(y-pos.y>2.1||pos.y-y>.85)continue
      const distance=Math.hypot(dx,dz)
      if(distance>p.distance||distance>=score)continue
      const option=facility(p)
      if(!option)continue
      score=distance
      choice={...prompt(option[1]),at:p.at,label:option[0],action:()=>use(p,option[1])}
    }
    return choice
  }
  function key(code){
    if(!actor)return false
    if(code==='ControlLeft'&&box){wear(box,-1);return true}
    if(panels&1){
      const button=({ArrowLeft:7,ArrowRight:8,ArrowUp:9,ArrowDown:10,KeyE:11,KeyQ:12,KeyF:13,KeyR:14})[code]
      if(button){change('Menu',button);return true}
    }
    if(!/^Digit[1-6]$/.test(code))return false
    keys.add(code)
    change('Menu',Number(code.slice(-1)))
    return true
  }
  let page=0
  function open(which=0){
    if(!actor)return
    page=which
    keys.clear()
    const panel=sheet.show('backpack',k=>{
      if(k==='B')sheet.close()
      if(k==='Left'||k==='Right')open((page+(k==='Left'?2:1))%3)
    })
    const top=element(panel,'div','paperHead')
    element(top,'span','eyebrow','School')
    element(top,'strong',null,'$'+bag.money.toFixed(2))
    const tabs=element(panel,'div','inventoryTabs')
    for(const [i,label] of ['Inventory','Find an item','Facilities'].entries())
      action(tabs,label,()=>open(i),page===i?'ink':'')
    if(page===0){
      const list=element(panel,'div','loadout')
      for(const [i,text] of bag.slots.entries()){
        if(i===3&&!text)continue
        const slot=action(list,'',()=>{change('Slot',i);open()})
        slot.disabled=i>0&&!text
        slot.setAttribute('aria-pressed',i===bag.equipped)
        if(i<3)element(slot,'kbd',null,i+1)
        element(slot,'span',null,i===0?'Empty hands':text??'Empty slot')
        element(slot,'small',null,i===bag.equipped?'Selected':i&&text?'Concealed':'')
      }
      const status=element(panel,'div','vitals')
      for(const [label,value] of [['Reputation',Math.round(bag.reputation)],['Sanity',Math.round(bag.sanity)+'%'],['Uniform',bag.stained?'Stained':'Clean'],...Object.entries({...bag.supplies,Snacks:bag.snacks,Drinks:bag.drinks}).filter(([,n])=>n)]){
        const cell=element(status,'div')
        element(cell,'small',null,label)
        element(cell,'strong',null,value)
      }
    }else{
      const grid=element(panel,'div','propFinder')
      const key=bag.weaponCase?.steal&&settings.grid?.weaponCase?.key
      const items=(page===1?[...[...bag.props,bag.weight,bag.sign].filter(p=>p.active),
        ...(key?[{...key,name:key.labels[0].trim()}]:[]),
        ...[...bag.storage,...bag.wear].filter(p=>p.active&&!p.worn&&!p.carrying&&p.buttons.some(Boolean))]:[...bag.work,...bag.facilities]).sort((a,b)=>a.name.localeCompare(b.name,'en',{numeric:true}))
      for(const item of items){
        const row=action(grid,'',()=>{
          sheet.close()
          clearGuide()
          const [x,y,z]=item.at
          guide(new T.Vector3(x,Math.round(y/4)*4,z),item.name)
        })
        row.dataset.item=item.id
        element(row,'span',null,item.name+(item.price?'  $'+item.price:''))
        element(row,'small',null,['Ground floor','Second floor','Third floor','Roof'][Math.round(item.at[1]/4)])
      }
    }
    const buttons=element(panel,'div','paperActions')
    action(buttons,'Q    Back',sheet.close)
    if(page===0&&bag.equipped)element(buttons,'small',null,(bag.equipped===3?'Press 1':'Hold '+(bag.equipped+1))+' to drop '+bag.slots[bag.equipped])
    else if(page)element(buttons,'small',null,'Select a destination to walk there.')
  }
  function init(body,source,classic){
    actor=body
    const build=equipment(source,classic)
    for(const model of models.values())model.install(build)
    weight=weightArt({settings,root:terrain,actor,source,canvas})
    sign=poolSignArt({settings,root:terrain,actor,source,classic})
    gear=wearArt({settings,root:terrain,actor,source,classic,canvas})
    vending=vendingArt({settings,root:terrain,actor,source})
    storage=storageArt({settings,items:bag.storage,root:terrain,actor,source})
    sync()
  }
  function inHand(){
    const held=bag.props.find(item=>item.slot===bag.equipped&&item.slot>0)
    return models.get(held?.id)
  }
  return {bind,recovered,get ground(){return ground},init,refresh:()=>change('List'),nearest,key,open,stow,
    weapons(){
      const sprites=[]
      for(const item of bag.props)if(item.slot>0)sprites[item.slot]=settings.props[item.id]?.sprite
      return {slots:bag.slots,sprites,equipped:bag.equipped}
    },
    weaponSilhouette(slot){
      const item=bag.props.find(p=>p.slot===slot)
      return weaponSilhouette(models.get(item?.id)?.group)
    },
    chooseWeapon(number){
      const id=number-1
      if(!id)change('Menu',1)
      else if(bag.slots[id]&&id!==bag.equipped){
        // The fourth keyboard shortcut handles the case. The fourth
        // sector addresses the actual long weapon and must never drop gear.
        if(id===3)change('Slot',id)
        else change('Menu',number)
      }
    },
    tick,tickMenu,boxTool,weightEvent,weightDrop:frame=>weight?.flight(frame),get wheelOpen(){return !!(panels&1)},get working(){return !!work||bag.degloving||bag.weight.lifting},get boxed(){return !!box},
    snapTool(id,previous){
      if(previous){
        const prior=bag.props.find(item=>item.id===previous)
        if(prior)syncTool(prior)
      }
      const item=bag.props.find(item=>item.id===id)
      if(!item)return
      const pose=settings.hands[0]
      models.get(id)?.update({...item,holder:0},actor.joint(pose.joint),pose,geometry?.())
    },
    get weapon(){return inHand()?.group},
    animateTool(tool,complete){inHand()?.animate(tool,complete)},
    get snack(){return bag.snack},get equipped(){return bag.equipped},get name(){return bag.slots[bag.equipped]},
    dispose(){for(const m of models.values())m.dispose();models.clear();storage?.dispose();vending?.dispose();gear?.dispose();weight?.dispose();sign?.dispose();hotkey.remove()}}
}
