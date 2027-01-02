import assert from 'node:assert/strict'
import {campusActions,fixtureReach,selectCampusOptions} from './BrowserCheck/wwwroot/campus-actions.js'
import {campusProps} from './BrowserCheck/wwwroot/campus-props.js'
import {collisionBoxes} from './BrowserCheck/wwwroot/collision.js'
import {schoolInput} from './BrowserCheck/wwwroot/school-input.js'
import {samePrompt,requiresHold} from './BrowserCheck/wwwroot/touch-actions.js'
import {homeChoiceActions} from './BrowserCheck/wwwroot/touch-menus.js'
import {studentMotion} from './BrowserCheck/wwwroot/crowd.js'
import {Group,Color} from './BrowserCheck/wwwroot/vendor/three.module.min.js'

const player={x:0,y:0,z:0}
const option=(key,site,at,target=0)=>({key,site,at,target,range:1.6,hold:.65,label:key})
const unlock=option('DisplayUnlock',12,[0,.5,1])
const open=option('DisplayBreak',12,[0,.5,1])
const behind=option('TakeDevice',13,[0,.8,-.6])
const otherFloor=option('TakeDevice',14,[0,4,.1])
const drop=option('DropDevice',18,[0,0,0])
const charge=option('TossBattery',18,[0,0,0])
const free=()=>true
const list=[behind,charge,open,otherFloor,drop,unlock]
assert.deepEqual(selectCampusOptions(list,player,0,free),{site:[open,unlock],hand:[drop,charge]})
assert.deepEqual(selectCampusOptions(list,player,Math.PI,free).site,[behind])
assert.deepEqual(selectCampusOptions(list,player,0,o=>o.site!==12).site,[behind])
assert.deepEqual(selectCampusOptions(list,player,0,()=>false).site,[])

// Match the offsets in the theater and the infirmary. Both targets sit
// inside geometry that should only obstruct a different interaction.
{
  const block=(id,x,y,z,w,h,d)=>['prop',[w,0,0,x,0,h,0,y,0,0,d,z,0,0,0,1],false,0,id]
  const handling={fixtures:{192117:{ids:[86490]},192093:{ids:[86560]},158840:{ids:[52343]}},
    interactions:{278970:{panels:[158840]}}}
  const rope=option('CutRope',275196,[0,1.77,0])
  const rig=block(86560,0,.89,0,.58,1.6,.58)
  const actor={x:1,y:0,z:0}
  const scene={boxes:collisionBoxes([rig])}
  assert.ok(fixtureReach(scene,actor,rope,handling))
  assert.ok(!fixtureReach(scene,{...actor,x:1.9},rope,handling))
  scene.boxes=collisionBoxes([rig,block(51,.5,1,0,.02,2,2)])
  assert.ok(!fixtureReach(scene,actor,rope,handling))
  const door=block(52343,.22,1.06,-.25,.48,2.12,.06)
  const side=block(74526,-.22,1.58,-.225,.48,.93,.06)
  const back=block(31146,0,1,0,1,2,.08)
  scene.boxes=collisionBoxes([door,side,back])
  const front={x:0,y:0,z:-.67}
  for(const key of ['MealLockpick','MealCabinet']){
    const cabinet=option(key,278970,[0,0,0])
    assert.ok(fixtureReach(scene,front,cabinet,handling))
    assert.ok(!fixtureReach(scene,{...front,z:.67},cabinet,handling))
    assert.ok(!fixtureReach(scene,{...front,y:4},cabinet,handling))
    assert.ok(!fixtureReach({...scene,stance:1},front,cabinet,handling))
  }
}

// The carry prompt and the water cooler prompt have different script ids.
// Both should be selectable up close, and only pickup from farther away.
const cooler={...option('SetCoolerTrap',45,[0,0,1]),fixture:44,range:1.25}
const carryCooler=option('TakeDevice',44,[0,0,1])
const otherDevice=option('TakeDevice',46,[0,0,1])
const coolerOptions=[cooler,carryCooler,otherDevice]
assert.deepEqual(selectCampusOptions(coolerOptions,player,0,free).site,[cooler,carryCooler])
assert.deepEqual(selectCampusOptions(coolerOptions,player,0,o=>o!==carryCooler).site,[cooler])
assert.deepEqual(selectCampusOptions(coolerOptions,{...player,z:-.5},0,free).site,[carryCooler])

const takeBox=option('TakeDevice',20,[0,0,.9])
for(const key of ['CloseBox','InsertCutter']){
  const context={...option(key,20,[0,0,.9]),range:1.25}
  assert.deepEqual(selectCampusOptions([takeBox,context],player,0,free).site,[context,takeBox])
  assert.deepEqual(selectCampusOptions([takeBox,context],{x:0,y:0,z:-.5},0,free).site,[takeBox])
}

let robot
let available=[unlock,open,charge,drop],issued=[],transition=0,refreshes=0,style=[],fallen=[]
const campus=campusActions({
  call:(name,key,site,target)=>{
    assert.equal(name,'CampusActions')
    if(key==='Nearby')return {options:available}
    issued.push([key,site,target])
    return {ok:available.some(o=>o.key===key&&o.site===site&&o.target===target)}
  },
  clear:free,invoke(){},notify(){},chooseTarget:()=>transition++,
  refresh:()=>refreshes++,updateRobot:state=>{robot=state},updateProps:s=>style.push(s),fallen:s=>fallen.push(s.id)
})
const prompt=(normal=()=>{})=>campus.nearest(player,0,normal)
const first=prompt()
assert.deepEqual([first,...first.alternates].map(o=>o.key),['KeyE','KeyF','KeyQ','KeyR'])
// The radio uses E and R, and nearby cleaning supplies use R. Neither
// should remove the other equipment nor trigger two actions on one hold.
const keysFor=reserved=>{
  const choice=campus.nearest(player,0,null,reserved)
  return [choice,...choice.alternates].map(row=>[row.label,row.key])
}
assert.deepEqual(keysFor(['KeyE','KeyR']),[['DisplayUnlock','KeyF'],['DisplayBreak','KeyQ']])
assert.deepEqual(keysFor(['KeyR']),[['DisplayUnlock','KeyE'],['DisplayBreak','KeyF'],['DropDevice','KeyQ']])
assert(requiresHold(first))
assert(samePrompt(first,prompt()))
assert(!samePrompt(first,{...first,target:'DisplayUnlock/22/0'}))
const controls=schoolInput({})
const hold=new Set(['KeyF'])
controls.progress(first,hold,0)
controls.progress(first,hold,200)
assert.deepEqual(issued,[])
controls.progress(first,hold,651)
controls.progress(first,hold,1400)
assert.deepEqual(issued,[['DisplayBreak',12,0]])
controls.up('KeyF',1500,true)
controls.progress(first,hold,1600)
controls.progress(null,hold,1750)
controls.progress(first,hold,2800)
assert.equal(issued.length,1,'a held key transferred to a prompt after leaving the area')
controls.up('KeyF',2850,true)
controls.progress(first,hold,2900)
controls.progress({...first,alternates:[{...first.alternates[0],target:'DisplayBreak/99/0'}]},hold,3650)
assert.equal(issued.length,1,'a hold crossed display cases')
campus.apply({revision:1,pose:{clip:'test'},props:{},fallen:[{id:8}]})
assert.equal(prompt(),undefined)
first.action()
assert.equal(issued.length,1)
campus.apply({revision:1,pose:null,fallen:[{id:8}]})
assert.equal(refreshes,1)
assert.deepEqual(fallen,[8])
available=[drop]
const regular={key:'KeyQ',label:'Close'}
const combined=prompt(()=>regular)
assert.equal(combined.label,'Close')
assert.notEqual(combined.alternates[0].key,regular.key)
campus.reset([{id:8}])
campus.apply({revision:1,fallen:[{id:8},{id:9}]})
assert.deepEqual(fallen,[8,9])
available=[option('AssignTarget',0,[0,0,.6],11)]
const assignment=prompt()
available=[]
assignment.action()
assert.equal(transition,0)
available=[option('AssignTarget',0,[0,0,.6],11)]
prompt().action()
assert.equal(transition,1)
assert.equal(issued.at(-1)[2],11)
available=[option('AssignRobot',279483,[0,.7,.65])]
campus.apply({revision:2,robot:{stage:1,at:[0,.7,.65]}})
assert.equal(robot.stage,1)
prompt().action()
assert.equal(transition,2)
assert.equal(issued.at(-1)[0],'AssignRobot')
campus.apply({revision:2,robot:{stage:2,active:false}})
assert.equal(robot.stage,2)
campus.reset()
assert.equal(robot,null)
assert.deepEqual(homeChoiceActions({tag:'Hardware',confirming:true}).map(row=>row[0]),['KeyQ','KeyE'])
assert(!homeChoiceActions({tag:'Prisoner',prompts:['','Back']}).some(([key])=>key==='KeyE'))

// A prop can move before its cell arrives, or while a snapshot is loaded.
const box=[1,0,0,2, 0,1,0,1, 0,0,1,0, 0,0,0,1]
const boxes=collisionBoxes([['display',box,false,0,10]])
const root=new Group(),joints=new Map()
const props=campusProps({19:{ids:[10],at:[2,1,0,0]}},{})
props.bind(joints,boxes,root)
const moved={19:[6,1,0,0,1,0,0]}
props.apply(moved,[],19)
const model=new Group()
model.matrix.set(...box)
joints.get(10).attach(model)
assert.equal(model.matrix.elements[12],6)
assert.equal(boxes[0].x,6)
assert(boxes[0].disabled)
props.apply(moved)
assert(!boxes[0].disabled)
props.apply({19:[6,1,0,0,0,0,0]},[{at:[3,0,1],site:3,kind:'water',radius:1,live:false,yaw:0}])
assert(!model.visible&&boxes[0].disabled)
assert.equal(root.children.length,1)
model.userData.unregister()
props.apply({})
assert.equal(root.children.length,0)
assert(!model.visible)
assert.equal(boxes[0].x,2)
assert(!boxes[0].disabled)
props.dispose()

// Late streaming, harvest and a new day must only change the crop layer.
const plots=campusProps({}, {}, [{id:101},{id:102}])
plots.bind(joints,[],root)
const makeLeaf=()=>Object.assign(new Group(),{material:{color:new Color()}})
const garden=makeLeaf(),lab=makeLeaf()
joints.get(101).attach(garden)
assert(!garden.visible)
plots.apply({},[],0,false,0,{101:1,102:3})
joints.get(102).attach(lab)
assert(garden.visible&&lab.visible)
assert.equal(garden.material.color.getHex(),0xff0000)
assert.equal(lab.material.color.getHex(),0x0000ff)
plots.apply({},[],0,false,0,{102:4})
assert(!garden.visible&&lab.visible)
assert.equal(lab.material.color.getHex(),0x808080)
lab.userData.unregister()
plots.apply({})
assert(lab.visible)
const regrown=makeLeaf()
joints.get(102).attach(regrown)
assert(!regrown.visible)
plots.dispose()

// A scene reset restores the normal stage and unseals the portable prop.
// Test both attachment orders, including a closed mesh streamed in late.
const stage=collisionBoxes([['speaker',box,false,0,31]])
let attached
const concert=campusProps({27:{ids:[31],hidden:true,at:[2,1,0,0]},134766:{ids:[32],alternate:33,at:[0,0,0,0]}},
  {boxTool(...args){attached=args}})
concert.bind(joints,stage,root)
const speaker=new Group(),openBox=new Group(),closedBox=new Group()
joints.get(31).attach(speaker)
joints.get(32).attach(openBox)
assert(!speaker.visible&&stage[0].disabled&&openBox.visible)
const boxAt=[1,2,3,0,1,0,0]
concert.apply({27:[2,1,0,0,1,0,0],134766:boxAt},[],134766,true,45)
joints.get(33).attach(closedBox)
assert(speaker.visible&&!stage[0].disabled&&!openBox.visible&&closedBox.visible)
assert.deepEqual(closedBox.matrix.elements.slice(12,15),[1,2,3])
assert.deepEqual(attached,[45,boxAt])
concert.apply({})
assert(!speaker.visible&&stage[0].disabled&&openBox.visible&&!closedBox.visible)
assert.deepEqual(attached,[0,undefined])
concert.dispose()
// A performer keeps the ordinary standing pose while a named routine
// supplies the motion. Remove attachments as soon as the routine is over.
const band=[
  ['f02_vocalSingA_00',[]],['f02_guitarPlayA_00',['Instruments2']],
  ['f02_guitarPlayB_00',['Instruments3']],['f02_drumsPlay_00',['Drumsticks0','Drumsticks1']],
  ['f02_keysPlay_00',[]]
]
for(const [clip,props] of band){
  let current,items=[]
  const p={info:{id:52},proto:{names:{idle:'idle'},clips:{[clip]:true}},
    rig:{seek(name){current=name},play(name){current=name},setProps(parts){items=parts.map(part=>part.key)}},
    staging:{clip,time:.75,routine:true}}
  studentMotion(p,4,'idle')
  assert.equal(current,clip)
  assert.deepEqual(items,props)
  p.staging=undefined
  studentMotion(p,4,'idle')
  assert.equal(current,'idle')
  assert.deepEqual(items,[])
}
console.log('Campus actions, touch choices, stage motion, moving props and colliders passed')
