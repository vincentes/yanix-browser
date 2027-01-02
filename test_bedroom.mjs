import assert from 'node:assert/strict'
import {Camera,Group,Vector3} from './BrowserCheck/wwwroot/vendor/three.module.min.js'

globalThis.window=new EventTarget()
globalThis.document={createElement:()=>({dataset:{},style:{},remove(){}})}
const {bedroom}=await import('./BrowserCheck/wwwroot/bedroom.js')

// Exercise the actual room loop without loading its artwork. Only the game
// controller can start or stop a post, at 30 ticks per second.
for(const seconds of [5,13]){
  const ac=new AbortController()
  let frames=0,posting=false
  const desk={id:3,text:'Computer',meta:{center:[0,0,0],radius:[1,1,1]}}
  function call(method,input){
    if(method==='PanelFor')return []
    if(method!=='Bedroom'||input==='Intro')return {}
    if(input==='Sites')return [desk]
    if(input==='X')posting=true
    if(input.startsWith('Step:')){
      frames+=Number(input.slice(5))
      posting=frames<seconds*30
    }
    return {id:3,tag:'Internet',posting,camera:[0,0,1],focus:[0,0,0]}
  }
  const room=bedroom({
    call,signal:ac.signal,definition:{nodes:[]},camera:new Camera(),
    host:{classList:{add(){},remove(){}},append(){}},model:{root:new Group(),data:{}},
    actor:{group:new Group(),play(){},update(){}},changed(){},notify:assert.fail,
    get:()=>new Promise(()=>{}),
  })
  room.near(new Vector3()).action()
  room.update(.2)
  assert.equal(frames,0)
  room.handle({code:'KeyF',preventDefault(){}})
  room.update(1/60)
  assert.equal(frames,0)
  room.update(1/60)
  assert.equal(frames,1)
  room.update(.1)
  assert.equal(frames,4)
  for(let i=4;i<seconds*30;i++)room.update(1/30)
  assert.equal(frames,seconds*30)
  room.update(.5)
  assert.equal(frames,seconds*30)
  ac.abort()
}
