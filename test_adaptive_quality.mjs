import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'

const source=async file=>(await readFile(new URL('./BrowserCheck/wwwroot/'+file+'.js',import.meta.url),'utf8'))
const moduleFor=source=>'data:text/javascript;base64,'+Buffer.from(source).toString('base64')
const {adaptiveQuality}=await import(moduleFor(await source('adaptive-quality')))

function frames(q,count,ms,cap=0,playing=true){
  let changed=0
  for(let i=0;i<count;i++)changed+=q.sample(ms,cap,playing)?1:0
  return changed
}
for(const handheld of [false,true]){
  const q=adaptiveQuality({handheld})
  assert.equal(q.scale,1)
  assert.equal(frames(q,280,1000/30,30),0)
  assert.equal(frames(q,400,120,0,false),0)
  assert.equal(frames(q,25,4000),0)
  assert.equal(frames(q,20,50),0)
  assert.equal(frames(q,500,16.67),0)
  for(let i=0;i<30;i++){
    frames(q,15,16.67)
    q.sample(170)
  }
  assert.equal(q.level,0,'isolated long frames should not reduce quality')
  q.reset()
  assert.equal(frames(q,80,52),1)
  assert.equal(q.reduced,true)
  assert.equal(frames(q,180,52),1)
  assert.equal(q.level,2)
  assert.equal(frames(q,250,16.67),0)
  assert.equal(frames(q,720,16.67),1)
  assert.equal(frames(q,1320,16.67),1)
  assert.equal(q.level,0)
  q.recover()
  assert.equal(q.level,2)
  q.setMode('full')
  assert.equal(frames(q,900,72),0)
  assert.equal(q.scale,1)
  q.setMode('light')
  assert.equal(frames(q,1500,16.67),0)
  assert(q.scale<1)
}
const limited=adaptiveQuality({limited:true})
assert.equal(limited.level,1)
frames(limited,2000,16)
assert.equal(limited.level,1)

const device=moduleFor(await source('device'))
const {sizeScreen,readScreen}=await import(moduleFor((await source('browser-screen')).replace('./device.js',device)))
globalThis.devicePixelRatio=3
globalThis.document={}
let dims
const renderer={capabilities:{maxTextureSize:4096},setDrawingBufferSize:(...v)=>{dims=v}}
sizeScreen(renderer,1440,900,1.5,.8)
assert(Math.abs(dims[2]-1.2)<1e-6)
sizeScreen(renderer,730,320,1.5,.8)
assert.equal(dims[2],1.5)
readScreen(()=>({width:1280,height:720,selected:true}))
sizeScreen(renderer,1920,1080,1.5,.8)
assert.deepEqual(dims,[1280,720,1])
console.log('PASS stable caps, recovery, quality lock, frame spikes, headroom and explicit screen resolution')
