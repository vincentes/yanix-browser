// Run with node test_school_input.mjs. Uses no game material or input device.
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
async function scriptUrl(file){
  let src=await readFile(new URL('./BrowserCheck/wwwroot/'+file+'.js',import.meta.url),'utf8')
  if(file==='touch')for(const module of ['controller','touch-actions','touch-layout'])
    src=src.replace('./'+module+'.js',await scriptUrl(module))
  if(file==='touch-actions')src=src.replace('./school-input.js',await scriptUrl('school-input'))
  return 'data:text/javascript;base64,'+Buffer.from(src).toString('base64')
}
async function script(file){
  return import(await scriptUrl(file))
}
const {schoolInput,promptCode,wheelDirection,wheelCursor,schoolZoom,wheelSteps,cameraFov}=await script('school-input')
const {controller,padAxes,touchStick}=await script('controller')
const {stickVector,arcadeDirections}=await script('touch')
assert.deepEqual(arcadeDirections(0,0),[])
assert.deepEqual(arcadeDirections(.08,-.1),[])
const octants=[['Right'],['Right','Up'],['Up'],['Left','Up'],['Left'],['Left','Down'],['Down'],['Right','Down']]
for(let sector=0;sector<8;sector++){
  for(const drift of [-.38,0,.38]){
    const a=sector*Math.PI/4+drift
    assert.deepEqual(arcadeDirections(...stickVector(42*Math.cos(a),-42*Math.sin(a),36)),octants[sector])
  }
}
console.log('PASS arcade stick center, cardinal directions and diagonals')
assert.deepEqual(stickVector(1,-2,36),[0,0])
assert.deepEqual(stickVector(0,-90,36),[0,1])
assert.deepEqual(stickVector(-.67,-46.94,38.72,true),[0,1])
assert.deepEqual(stickVector(46,.22,38.72,true),[1,0])
assert(stickVector(26,-42,38,true)[0]>.5)
const diagonal=stickVector(60, -60, 36)
assert.equal(wheelDirection(...diagonal,6),2)
assert.ok(Math.abs(Math.hypot(...diagonal)-1)<1e-6)
touchStick(...diagonal)
assert.deepEqual(padAxes(),[...diagonal,0,0])
touchStick(0,0)
assert.deepEqual(padAxes(),[0,0,0,0])
const pointer=wheelCursor()
assert.equal(pointer.move(100,4,6),0)
assert.equal(pointer.move(1,0,6),2)
assert.equal(pointer.move(2000,-6,6),3)
assert.equal(pointer.move(-16,-200,6),4)
assert.equal(pointer.move(-300,0,6),5)
assert.equal(pointer.move(0,120,6),6)
pointer.clear()
for(let i=0;i<10;i++)assert.equal(pointer.move(0,10,4),0)
assert.equal(pointer.move(0,10,4),1)
assert.equal(pointer.move(110,-22,4),2)
assert.equal(pointer.move(0,-220,4),0)
pointer.clear()
assert.equal(pointer.move(-110,0,4),4)
const orbit=schoolZoom()
assert.equal(wheelSteps({deltaY:-100,deltaMode:0}),1)
assert.equal(wheelSteps({deltaY:-3,deltaMode:1}),1)
orbit.scroll(1)
assert.ok(Math.abs(orbit.step(.05,0).distance-1.8333335)<1e-6)
assert.ok(Math.abs(orbit.step(.05,0).distance-1.666667)<1e-6)
orbit.scroll(4)
assert.equal(orbit.step(.4,0).focus,.5)
assert.ok(Math.abs(orbit.step(.2,2).distance-1)<.001)
assert.equal(orbit.step(.2,2).height,.5)
orbit.scroll(-10)
assert.equal(orbit.step(.4,0).distance,2)
orbit.scroll(-2)
assert.equal(orbit.step(.05,0,true).distance,5)
assert.equal(orbit.step(.05,0).distance,2)
orbit.restore(1.25)
assert.ok(Math.abs(orbit.step(.2,0).distance-1.25)<.001)
assert.equal(cameraFov(50,.05,new Set(['Tab'])),45)
assert.equal(cameraFov(57,.05,new Set(['ShiftLeft'])),60)
assert.equal(cameraFov(47,.05,new Set(['TouchZoomOut'])),52)
assert.equal(cameraFov(31,.05,new Set(),{buttons:{12:{pressed:true}}}),30)
let stance=0,giggles=0,traces=0,menus=0,hits=0
const input=schoolInput({
  posture:()=>stance,setPosture:s=>stance=s,giggle:()=>giggles++,
  trail:()=>traces++,windowForTrail:()=>menus++
})
const tap=(code,at,ms)=>{
  input.down(code,at)
  input.step(at+ms,true)
  input.up(code,at+ms,true)
}
tap('KeyC',0,90)
assert.equal(stance,1)
tap('KeyC',1000,50)
assert.equal(stance,0)
tap('KeyC',2000,570)
assert.equal(stance,2)
tap('KeyC',3000,80)
assert.equal(stance,1)
tap('KeyC',4000,60)
assert.equal(stance,0)
tap('ControlLeft',4200,99)
assert.equal(giggles,1)
input.down('ControlLeft',4400)
assert.ok(!input.step(4899,true))
assert.ok(input.step(4900,true))
input.up('ControlLeft',4901,true)
assert.equal(giggles,1)
input.down('ControlLeft',5000)
input.step(5010,false)
input.up('ControlLeft',5130,true)
assert.equal(giggles,1)
tap('KeyT',5200,820)
tap('KeyT',7000,1000)
assert.equal(traces,2)
assert.equal(menus,1)
const e=new Set(['KeyE'])
const target={id:11}
const option={label:'Talk',social:target,target:11,action:()=>hits++}
const other={...option,social:{id:12},target:12}
assert.deepEqual(['','B','X','Y'].map(button=>promptCode({button})),['KeyE','KeyQ','KeyF','KeyR'])
assert.ok(!input.progress(option,e,9000))
assert.equal(input.target,target)
assert.ok(!input.progress(option,e,9250))
assert.equal(option.held,.5)
assert.ok(!input.progress(other,e,9500))
assert.ok(!input.progress(other,e,10500))
assert.equal(hits,0)
input.up('KeyE',10700,true)
input.progress(other,e,11000)
assert.ok(input.progress(other,e,11500))
assert.ok(!input.progress(other,e,12000))
assert.equal(hits,1)
input.up('KeyE',12001,true)
input.progress(option,e,12200)
input.progress(null,e,12400)
input.progress(option,e,14000)
assert.equal(hits,1)
input.cancel()
assert.ok(input.progress({button:'X',hold:0,action:()=>hits++},new Set(['KeyF']),15000))
assert.equal(hits,2)
assert.deepEqual([[0,1],[1,1],[1,-1],[0,-1],[-1,-1],[-1,1]].map(([x,y])=>wheelDirection(x,y,6)),[1,2,3,4,5,6])
assert.deepEqual([[0,1],[1,0],[0,-1],[-1,0]].map(([x,y])=>wheelDirection(x,y,4)),[1,2,3,4])
input.cancel()
const extras={label:'Wear',key:'KeyR',action:()=>assert.fail('Primary action triggered'),
  alternates:[{label:'Stash',button:'',action:()=>hits++},{label:'Line',button:'B',action:()=>hits+=10}]}
const q=new Set(['KeyQ'])
assert.ok(!input.progress(extras,q,16000))
assert.ok(!input.progress(extras,q,16250))
assert.equal(extras.alternates[1].held,.5)
assert.ok(input.progress(extras,q,16500))
assert.equal(hits,12)
const log=[]
const pad=controller((code,down,repeat)=>log.push((down?repeat?'~':'+':'-')+code),()=>{})
const device={index:0,axes:[.15,-.7,-.3,.5],buttons:Array.from({length:17},()=>({pressed:false,value:0}))}
pad.update(device,'game',0)
assert.deepEqual(padAxes(),[0,.7,-.3,-.5])
device.axes.fill(0)
const frames=(id,down,mode='game',now=50)=>{
  device.buttons[id].pressed=down
  pad.update(device,mode,now)
}
frames(8,true)
frames(8,true,'exclusive')
frames(1,true,'exclusive')
frames(8,false,'exclusive')
frames(1,true)
frames(1,false)
assert.deepEqual(log.splice(0),['+Space','-Space'])
for(const [i,code] of ['KeyE','KeyQ','KeyF','KeyR','ShiftLeft','ControlLeft','PadAim','PadShoot','Space','Enter','KeyT','KeyC'].entries()){
  frames(i,true)
  frames(i,true)
  frames(i,false)
  assert.deepEqual(log.splice(0),['+'+code,'-'+code])
}
frames(15,true)
frames(15,false)
assert.deepEqual(log,[])
frames(13,true,'menu',800)
frames(13,true,'menu',1200)
frames(13,false,'menu',1300)
assert.deepEqual(log.splice(0),['+ArrowDown','~ArrowDown','-ArrowDown'])
frames(5,true)
pad.update(null,'disabled',1400)
assert.deepEqual(log,['+ControlLeft','-ControlLeft'])
assert.deepEqual(padAxes(),[0,0,0,0])
console.log('PASS school posture, vision, trail, moving targets, prompt timing, gamepad and menu edges')

// The event observer installs its capture listeners before the roaming camera.
// Touch movementX/Y can stay zero, even when actual client coordinates change.
{
  const {touchLook}=await script('touch')
  const {observation}=await script('school-observation')
  const screen=new EventTarget()
  globalThis.window=new EventTarget()
  globalThis.matchMedia=()=>screen
  globalThis.document={documentElement:{classList:{contains:name=>name==='touchEnabled'}}}
  globalThis.WheelEvent=class extends Event {
    constructor(type,opts){super(type,opts);this.deltaY=opts.deltaY}
  }
  const canvas=new EventTarget()
  canvas.setPointerCapture=()=>{}
  const abort=new AbortController(),signal=abort.signal
  const samples=[]
  const spy=observation({canvas,signal,keys:new Set(),clearGuide(){},
    call(...args){samples.push(args);return {phase:2}}})
  spy.update({spot:[0,0,0],distance:2})
  spy.nearest({x:0,y:0,z:0}).action()
  touchLook(canvas,signal,()=>false,spy.turn)
  function finger(type,pointerId,clientX,clientY=100){
    canvas.dispatchEvent(Object.assign(new Event('pointer'+type,{cancelable:true}),{
      pointerType:'touch',pointerId,clientX,clientY,movementX:0,movementY:0,buttons:1
    }))
  }
  finger('down',1,100)
  finger('move',1,110,90)
  spy.tick(.016)
  const near=(a,b)=>assert.ok(Math.abs(a-b)<1e-6)
  near(samples.at(-1)[3],.37)
  near(samples.at(-1)[4],.76)
  finger('down',2,210,90)
  finger('move',1,60,90)
  finger('move',2,260,90)
  spy.tick(.016)
  near(samples.at(-1)[5],.3)
  finger('up',1,60,90)
  finger('move',2,270,90)
  spy.tick(.016)
  near(samples.at(-1)[3],.37)
  screen.dispatchEvent(new Event('change'))
  finger('move',2,800)
  spy.tick(.016)
  assert.deepEqual(samples.at(-1).slice(3),[0,0,0])
  abort.abort()
  console.log('PASS event observation touch pan, pinch, independent lift and rotation')
}

{
  const {touchVerb,samePrompt,requiresHold}=await script('touch-actions')
  const {decodeLayout}=await script('touch-layout')
  const p={key:'KeyE',caption:'Talk',label:'Talk to a student',target:8,at:[1,0,2],social:{}}
  assert.equal(touchVerb(p),'Talk')
  assert.equal(touchVerb({label:'Pick up a broom'}),'Pick up')
  assert.equal(touchVerb({label:'Go to class'}),'Class')
  assert.equal(touchVerb({label:'Open  Door'}),'Open')
  assert.equal(touchVerb({label:'Corkboard'}),'View')
  assert(!samePrompt(p,{...p,hold:1}))
  assert(samePrompt(p,{...p,at:[1,0,3]}))
  assert(!samePrompt(p,{...p,target:9}))
  assert(!samePrompt(p,{...p,locked:true}))
  assert(!samePrompt(p,{...p,caption:'Give Snack'}))
  assert(!samePrompt({...p,social:null},{...p,social:null,at:[2,0,1]}))
  assert(requiresHold({label:'Confront a student',caption:'Attack',hold:0}))
  assert(requiresHold({label:'Dispose of evidence'}))
  assert(!requiresHold(p))
  assert.equal(decodeLayout('{').simple,true)
  assert.deepEqual(decodeLayout('{"portrait":{"Run":[0.4,0.7],"Stick":[2,-1],"test":[]}}').portrait,{Run:[.4,.7]})
  console.log('PASS touch prompt continuity, hold guards and layout validation')
}

{
  const {touchCalendar}=await script('ngui-calendar')
  for(const era of [0,1])for(const [width,height,rail] of [[320,568,54],[390,844,75],[768,1024,60],[568,320,54],[844,390,72]]){
    const fit=touchCalendar({era,confirmSkip:true},width,height,rail)
    const panel={name:'SkipConfirmationWindow'}
    const modal={},at=[]
    assert(fit({name:'ConfirmationBG',parent:panel},modal,at))
    assert.equal(fit({name:'YesButton',parent:panel},{},[]),false)
    assert.equal(fit({name:'ConfirmationYes',parent:panel},{},[]),false)
    assert(at[5]+modal.h/2<height-rail)
    const tile={h:0},t=[1,0,0,1,width/2,height*.625]
    const elements=[]
    elements[12]=-.5+(era?0:1/60)
    fit({name:'Highlight',m:{elements}},tile,t)
    assert(t[5]+tile.h/2<at[5]-modal.h/2)
    if(width<height){
      const day={text:'MONDAY'},pos=[]
      elements[12]=-.5
      fit({name:'DayName',parent:{name:'Day'},m:{elements}},day,pos)
      assert(Math.abs(pos[4]-t[4])<.1)
      assert(day.size>=18)
      assert.equal(day.text,era||width<650?'MON':'MONDAY')
    }
  }
  console.log('PASS touch calendar day alignment and confirmation spacing in both eras')
}
{
  const {titleActions,departureOptions,touchReplacesFooter,schemeActions}=await script('touch-menus')
  const bar=(...hints)=>({querySelectorAll:()=>hints.map(([action,textContent])=>({
    dataset:{action},querySelector:()=>({textContent}),
  }))})
  const next=bar(['A','Select'],['B','Back'],['Up'],['Down'])
  const title={scene:'NewTitleScene',phase:2,difficulty:true}
  assert.equal(titleActions({...title,phase:1},next),'[]')
  assert.equal(titleActions(title,next),'[]')
  assert.equal(titleActions({...title,next:true},next),'')
  assert.equal(titleActions({...title,phase:3},next),'')
  for(const scene of ['NewIntroScene','KokonaTutorialScene']){
    assert.deepEqual(JSON.parse(titleActions({scene},bar(['X','Skip scene']))),[['KeyF','Skip scene']])
  }
  assert.equal(titleActions({scene:'PhoneScene',ready:false},bar(['A','Continue'])),'[]')
  assert.deepEqual(JSON.parse(titleActions({scene:'PhoneScene',ready:true},bar(['A','Continue'],['X','Skip']))),
    [['KeyF','Skip'],['KeyE','Continue']])
  assert(touchReplacesFooter('PhoneScene',{name:'Skip (In Top Right)'}))
  assert(touchReplacesFooter('HomeScene',{name:'SkipPanel',tag:'Scheme'}))
  assert(!touchReplacesFooter('HomeScene',{name:'PromptBar',tag:'Directory'}))
  assert.deepEqual(schemeActions(1),[['KeyF','Skip'],['KeyE','Next']])
  assert.deepEqual(schemeActions(5),[['KeyE','Okay']])
  assert.deepEqual(schemeActions(7).map(([key])=>key),['ArrowLeft','ArrowUp','ArrowDown','ArrowRight','KeyE'])
  const choice=bar(['A','Yes'],['B','No'],['X','Skip scene'])
  assert.equal(titleActions({scene:'KokonaTutorialScene',phase:5},choice),'[]')
  assert(touchReplacesFooter('NewIntroScene',{name:'Button',parent:{name:'SkipPanel'}}))
  assert(touchReplacesFooter('KokonaTutorialScene',{name:'B_Button'}))
  assert(!touchReplacesFooter('KokonaTutorialScene',{name:'YesBG'}))
  const tutorial={scene:'EightiesCutsceneScene',confirmSkip:true}
  assert.equal(titleActions({...tutorial,ready:false,confirmSkip:false},bar(['Y','Skip tutorial'])),'[]')
  assert.deepEqual(JSON.parse(titleActions(tutorial,bar(['A','Confirm'],['B','Back']))),
    [['KeyQ','Keep playing'],['KeyE','Skip tutorial']])
  assert(touchReplacesFooter('SenpaiScene',{name:'Label',parent:{tag:'Gender',name:'Quick Start'}}))
  assert(!touchReplacesFooter('SenpaiScene',{tag:'Finish',name:'Quick Start'}))
  assert(!touchReplacesFooter('CalendarScene',{tag:'Calendar',name:'ResetWeekWindow'}))
  const nodes=['Option1','Option2','Option3','Checkmark','DescLabel'].map(name=>({name,widgets:[{}]}))
  const rows=['Scissors','Box Cutter','Cigarettes','','   A useful   tool '].map((text,i)=>({
    active:true,p:[0,i===3?10:i*10],widgets:[{text,enabled:true,c:[1,1,1,i===2?.5:1]}],
  }))
  const bag=departureOptions(nodes,rows)
  assert.equal(bag.packed.label,'Box Cutter')
  assert.equal(bag.description,'A useful tool')
  assert(bag.options[2].locked)
  rows[3].widgets[0].enabled=false
  assert.equal(departureOptions(nodes,rows).packed,undefined)
  console.log('PASS mobile menu labels, tutorial prompts and packed item state')
}
