import assert from 'node:assert/strict'
import {campusActions,selectCampusOptions} from './BrowserCheck/wwwroot/campus-actions.js'
import {campusProps} from './BrowserCheck/wwwroot/campus-props.js'
import {collisionBoxes} from './BrowserCheck/wwwroot/collision.js'
import {schoolInput} from './BrowserCheck/wwwroot/school-input.js'
import {samePrompt,requiresHold} from './BrowserCheck/wwwroot/touch-actions.js'
import {homeChoiceActions} from './BrowserCheck/wwwroot/touch-menus.js'
import {Group} from './BrowserCheck/wwwroot/vendor/three.module.min.js'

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
console.log('Campus actions, touch choices, moving props and colliders passed')
