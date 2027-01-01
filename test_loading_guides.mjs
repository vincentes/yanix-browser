// An enumerated controller must not replace keyboard or touch instructions.
import assert from 'node:assert/strict'
import {installController} from './BrowserCheck/wwwroot/controller.js'
import {loadingGuide,selectGuide,loadingFrame} from './BrowserCheck/wwwroot/story-loading.js'

let touch=false,poll
const pad={id:'Xbox',index:0,mapping:'standard',connected:true,axes:[0,0,0,0],buttons:[]}
navigator.getGamepads=()=>[pad]
globalThis.document={hasFocus:()=>true,documentElement:{classList:{contains:()=>touch},dataset:{}}}
globalThis.window=new EventTarget()
globalThis.requestAnimationFrame=f=>poll=f
installController()
function check(expected){
  poll(0)
  const actual=loadingGuide()
  assert.equal(actual,expected)
  const nodes=['Keyboard','GamepadXbox','GamepadSony','LightAnimation'].map(name=>({name}))
  const saved=nodes.map(({name})=>({active:Number(name!=='Keyboard')}))
  selectGuide(nodes,saved,actual)
  assert.deepEqual(nodes.filter((_,i)=>saved[i].active).map(n=>n.name),
    expected==='Touch'?['LightAnimation']:[expected,'LightAnimation'])
}
check('Keyboard')
touch=true
check('Touch')
pad.axes[2]=.7
check('GamepadXbox')
pad.id='Wireless Controller (Vendor: 054c)'
check('GamepadSony')
pad.axes[2]=0
window.dispatchEvent(new Event('pointerdown'))
check('Touch')
touch=false
check('Keyboard')
for(const [w,h] of [[390,844],[844,390],[1024,768],[768,1024],[320,568],[1024,1024]]){
  const {sy,y,k,narrow}=loadingFrame('Touch',w,h)
  assert.ok(y+(417-160)*sy>(narrow?267:157)*k)
  assert.ok(y+(418+160)*sy<h/2)
}
console.log('PASS keyboard, idle and active pads, touch and runner clearance')
