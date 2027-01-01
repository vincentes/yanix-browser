import assert from 'node:assert/strict'
import {materialImages,pruneCampus,retainCell} from './BrowserCheck/wwwroot/campus-window.js'
import {packet} from './BrowserCheck/wwwroot/packet.js'

// Crossing a load threshold and immediately turning around should never
// evict the cell. Exterior silhouettes use the same range on both devices.
for(const mobile of [true,false]){
  for(const loaded of [true,false]){
    assert.equal(retainCell(true,75,25,loaded,mobile),true)
    assert.equal(retainCell(true,85,25,loaded,mobile),loaded)
    assert.equal(retainCell(true,94,0,loaded,mobile),false)
    assert.equal(retainCell(false,10,4,loaded,mobile),true)
    assert.equal(retainCell(false,29,1,loaded,mobile),!mobile||loaded)
    assert.equal(retainCell(false,38,1,loaded,mobile),!mobile)
    assert.equal(retainCell(false,20,6,loaded,mobile),!mobile||loaded)
    assert.equal(retainCell(false,20,7,loaded,mobile),!mobile&&loaded)
  }
}

// Construct a texture bank without a browser or game files.
const data=new TextEncoder().encode('{"textures":[]}')
const bytes=new ArrayBuffer(4+data.length)
new DataView(bytes).setUint32(0,data.length,true)
new Uint8Array(bytes,4).set(data)
const source=await packet(bytes)
const closed=[],disposed=[]
function install(id){source.images[id]={close(){closed.push(id)}}}
const stored=new Set([0,1,2,3,4,5,6])
stored.forEach(install)
const uv=[1,1,0,0],other=[1,1,.5,.25]
const first=source.texture(0,uv)
const second=source.texture(0,other)
assert.notEqual(first,second)
first.addEventListener('dispose',()=>disposed.push('a'))
second.addEventListener('dispose',()=>disposed.push('b'))
const fx={normal:3,distortion:4,maps:{wind:5,noise:-1}}
const records=[[0],[0],[1],[2,null,null,null,fx]]
assert.deepEqual(materialImages(records[3]),[2,4,3,5])
const freed=[]
const materials=records.map((_,id)=>({userData:{},dispose(){freed.push(id)}}))
const loaded=new Map([[1,{userData:{materials:new Set([1])}}]])
function prune(){pruneCampus(loaded,materials,records,stored,[6],source)}
prune()
assert.deepEqual(freed,[0,2])
assert.deepEqual(closed,[1])
assert.equal(source.texture(0,uv),first,'visible room still uses this map')
loaded.clear()
prune()
prune()
assert.deepEqual(freed,[0,2,1])
assert.deepEqual(closed,[1,0])
assert.deepEqual(disposed,['a','b'])
assert.deepEqual([...stored],[2,3,4,5,6])
assert.equal(source.texture(0,uv),null)
install(0)
assert.notEqual(source.texture(0,uv),first)
assert.notEqual(source.texture(0,other),second)
assert.equal(source.texture(0,uv).image,source.images[0])
console.log('PASS mobile room streaming, shared textures, UV variants, re-entry and permanent effects')
