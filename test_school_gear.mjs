import assert from 'node:assert/strict'
import {gearSlots,gearSector} from './BrowserCheck/wwwroot/school-gear.js'

const bag={
  equipped:0,slots:[null,null,null,null],wear:[],storage:[],purchases:[],sign:{},weight:{}
}
const empty=gearSlots(bag)
assert.deepEqual(empty.map(q=>q.name),['Empty hands','Slot 1','Slot 2','Case','Mask','Bookbag'])
assert.deepEqual(empty.map(q=>q.available),[true,false,false,false,false,false])
for(let i=0;i<6;i++){
  for(const offset of [-29,0,29]){
    const angle=(i*60+offset)*Math.PI/180
    const [x,y]=[Math.sin(angle),-Math.cos(angle)]
    assert.equal(gearSector(x*.68,y*.68),i+1)
    assert.equal(gearSector(x*.41,y*.41),0)
    assert.equal(gearSector(x*2,y*2),0)
    assert.equal(gearSector(x*2,y*2,true),i+1)
  }
}
assert.equal(gearSector(0,0,true),0)
const full=gearSlots({...bag,slots:[null,'Scissors','Screwdriver',null],equipped:2})
assert.equal(full[1].icon,'scissors')
assert.equal(full[2].used,true)
assert.equal(full[2].hint,'Equipped')
assert.equal(full[2].icon,'driver')
assert.equal(full[0].used,false)
const mask={kind:'MaskScript',name:'Mask',buttons:['Wear'],height:[0]}
const gloves={kind:'GloveScript',name:'SilkGloves',buttons:['Wear'],height:[0]}
const book={kind:'book',name:'Book Bag',buttons:[null,null,null,'Wear Bookbag']}
const carrier={kind:'bag',name:'WeaponBag',buttons:[null,null,null,'Wear']}
const ready=gearSlots(bag,[book,mask,gloves,carrier])
assert.equal(ready[0].name,'Silk Gloves')
assert.equal(ready[0].button,0)
assert.equal(ready[3].nearby,carrier)
assert.equal(ready[3].button,3)
assert.equal(ready[4].nearby,mask)
assert.equal(ready[5].nearby,book)
assert.equal(ready[5].hint,'Put on')
const blocked=gearSlots(bag,[{...book,buttons:['Insert']},{...mask,buttons:[null,null,null,'Carry']},
  {...carrier,open:true},{...carrier,kind:'foil'}])
assert.deepEqual(blocked,empty)
const used=gearSlots({...bag,wear:[{...gloves,worn:true},{...mask,worn:true}],
  storage:[{...book,worn:true},{...carrier,worn:true}]},[gloves,mask,carrier,book])
assert.equal(used[0].hint,'Hold 1 to remove')
for(const i of [3,4,5]){
  assert.equal(used[i].used,true)
  assert.equal(used[i].hint,'Take off')
  assert.equal(used[i].nearby,undefined)
}
const box={kind:'CardboardBoxScript',name:'WearableCardboardBox',height:[0],buttons:['Wear']}
assert.equal(gearSlots(bag,[box])[3].name,'Cardboard Box')
assert.equal(gearSlots({...bag,wear:[{...box,worn:true}]})[3].button,-1)
console.log('PASS equipment sectors, hands, tool slots, worn gear and nearby actions')
