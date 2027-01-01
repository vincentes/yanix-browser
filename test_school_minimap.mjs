// Standalone geometry checks, no game installation required.
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
const source=name=>readFile(new URL('./BrowserCheck/wwwroot/'+name+'.js',import.meta.url),'utf8')
const url=s=>'data:text/javascript;base64,'+Buffer.from(s).toString('base64')
const hud=url(await source('school-hud'))
const {hudFrame,positionHud}=await import(hud)
for(const [w,h] of [[320,568],[390,844],[768,1024]]){
  const frame=hudFrame(w,h,true)
  const landscape=hudFrame(h,w,true)
  assert.equal(frame.sx,frame.sy)
  assert.equal(frame.sy,landscape.sy)
  assert.ok(frame.marginX>=20&&frame.marginY>=14)
  equal([frame.right*frame.sx+frame.marginX,frame.top*frame.sy+frame.marginY],[w/2,h/2])
}
const {floorAt,mapOffset,edge}=await import(url((await source('school-minimap')).replace('./school-hud.js',hud)))
for(const [width,height] of [[1366,768],[1024,768],[1680,780],[2560,1440]]){
  const f=hudFrame(width,height)
  function placed(id,x,y,parent=0){
    const v={p:[x,y,0]}
    positionHud({t:id,parent},v,{},f,0,'')
    return [width/2+f.sx*v.p[0],height/2-f.sy*v.p[1]]
  }
  const [right,day]=placed(172895,1020,455,143649)
  const [rep]=placed(125699,-15,0)
  const [sanity]=placed(129843,827,-540)
  const [dateX,dateY]=placed(141476,0,-564)
  assert.ok(day>f.marginY)
  assert.ok(Math.abs(width-right-f.marginX)<.01)
  assert.ok(Math.abs(sanity-right)<.01)
  assert.ok(Math.abs(rep-980*f.sx-f.marginX)<.01)
  assert.ok(Math.abs(f.mapWidth-f.sx*300)<.01)
  assert.equal(dateX,width/2)
  assert.ok(Math.abs(height-dateY-9*f.sy-f.marginY)<.01)
}
const floors=[0,4,8,12].map(y=>({center:[0,y,22]}))
for(const [y,level] of [[-1,0],[0,0],[3.5,1],[8,2],[10.1,3],[18,3]])
  assert.equal(floorAt(floors,y),level)
for(let i=0;i<3;i++){
  const middle=i*4+2
  assert.equal(floorAt(floors,middle+.05,i),i)
  assert.equal(floorAt(floors,middle-.05,i+1),i+1)
  assert.equal(floorAt(floors,middle+.25,i),i+1)
  assert.equal(floorAt(floors,middle-.25,i+1),i)
}
function equal([x,y],[u,v]){
  assert.ok(Math.abs(x-u)<1e-6&&Math.abs(y-v)<1e-6,[x,y,u,v].join(' '))
}
equal(mapOffset(0,5,0,2),[0,-10])
equal(mapOffset(5,0,Math.PI/2,2),[0,-10])
equal(mapOffset(0,5,Math.PI/2,2),[-10,0])
equal(mapOffset(-5,0,-Math.PI/2,2),[0,-10])
const [cx,cy]=edge(0,0)
equal(edge(11,-5),[cx+11,cy-5])
for(let i=0;i<=360;i++){
  const a=i*Math.PI/180
  const [u,v]=mapOffset(0,800,a,2)
  const [x,y]=edge(u,v)
  assert.ok(x>=11.999&&x<=204.001&&y>=11.999&&y<=122.001)
  assert.ok(Math.abs((x-cx)*v-(y-cy)*u)<1e-6)
  assert.ok(u*(x-cx)+v*(y-cy)>0)
}
console.log('PASS  Floor changes, stair landings, camera bearings and clipped destinations')
