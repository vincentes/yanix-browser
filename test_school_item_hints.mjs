import assert from 'node:assert/strict'
import {itemHints,itemLines,itemLayout} from './BrowserCheck/wwwroot/school-item-hints.js'
import {hudFrame} from './BrowserCheck/wwwroot/school-hud.js'

const h=itemHints()
const tool={title:'Screwdriver',use:'Sabotage a vending machine',slot:1}
const pins={title:'Hairpins',use:'Craft a lockpick in the Workshop',more:'Find paper clips in the Faculty Room'}
const mop={title:'Mop',use:'Sweep the floor',control:'sweep'}
assert.deepEqual(itemLines(h.current(0)),[])
h.update(tool,null,0)
assert.deepEqual(itemLines(h.current(50)),['SCREWDRIVER',tool.use,'1 to conceal    Hold 2 to drop'])
assert.equal(itemLines({...tool,slot:2})[2],'1 to conceal    Hold 3 to drop')
assert.equal(itemLines({...tool,slot:3})[2],'1 to drop')
assert.equal(itemLines(tool,true)[2],'Select Unarmed to conceal')
assert.equal(itemLines(tool,false,true)[2],'D-pad down to conceal')
assert.equal(itemLines(mop,true)[1],'Hold Sweep to clean')
assert.equal(itemLines(mop,false,true)[1],'Hold A to sweep')
assert.equal(itemLines({...mop,control:'dip'})[1],'E to dip')

assert.deepEqual(itemLines({title:'Bang snaps',use:'Draw attention with noise',control:'throw'},true),
  ['BANG SNAPS','Draw attention with noise','Tap Aim, then Throw'])
assert.equal(itemLines({title:'Smoke bomb',use:'Create a smoke screen',control:'smoke'},true)[2],'Hold Detonate')
assert.equal(itemLines({title:'Smoke bomb',use:'Create a smoke screen',control:'smoke'},false,true)[2],'Hold A to release')

// The clock re-sends a fresh object. It must neither cancel nor renew a
// shelf message, which temporarily takes the place of the held tool.
h.update(tool,pins,100)
assert.equal(h.showDetail(2849),false)
assert.equal(h.showDetail(2850),true)
assert.equal(h.showDetail(5600),false)
for(let t=600;t<5600;t+=500){
  h.update({...tool},null,t)
  assert.deepEqual(itemLines(h.current(t)),['HAIRPINS',pins.use,pins.more])
}
assert.equal(h.current(5600).title,tool.title)
h.collect(pins,6000)
h.update(null,null,6001)
assert.equal(h.current(6002),null)
h.update(null,pins,7000)
h.update(mop,null,7500)
assert.equal(h.current(7501),mop)
h.collect(pins,8000)
h.update({...mop,use:'Add bleach to the water',control:null},null,8100)
assert.equal(h.current(8101).use,'Add bleach to the water')

h.update(tool,pins,8500)
h.reset()
h.update(tool,null,8600)
assert.equal(h.current(8600),tool)

// A short display should keep the actual action visible for held items.
// For timed pickups the second line is shared by the use and location.
const snaps={title:'Bang snaps',use:'Draw attention with noise',control:'throw'}
h.update(snaps,null,9000)
assert.equal(h.showDetail(9000),true)
h.collect(pins,9100)
assert.equal(h.showDetail(9100),false)
assert.equal(h.current(14600),snaps)
assert.equal(h.showDetail(14600),true)
h.update(tool,null,14650)
assert.equal(h.showDetail(14650),false)

for(const [w,height,bottom,map,lines] of [
  [568,320,47.5,91.75,2], [844,390,51,128,3], [390,844,100,455,3], [768,1024,122,554,3]
]){
  const f=hudFrame(w,height,true)
  const r=itemLayout(f,w,height,true,bottom,map,12)
  assert.equal(r.count,lines)
  assert.ok(r.y>=bottom+5&&r.x>=12)
  assert.ok(r.y+(lines===3?130:88)*r.scale<=map-4)
}
const frame=hudFrame(1280,720)
const desktop=itemLayout(frame,1280,720,false)
assert.equal(desktop.x,frame.marginX)
assert.equal(desktop.y,frame.marginY)
console.log('PASS school item hints, input labels, expiry and HUD margins')
