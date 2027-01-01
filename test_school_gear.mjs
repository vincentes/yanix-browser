import assert from 'node:assert/strict'
import {weaponSlots,weaponSector} from './BrowserCheck/wwwroot/school-gear.js'

const bag={
  slots:[null,null,null,null],sprites:[],equipped:0,
  storage:[{name:'Book Bag',worn:true},{name:'Cello Case',worn:true}],
  wear:[{kind:'MaskScript',worn:true},{kind:'GloveScript',worn:true}]
}
const empty=weaponSlots(bag)
assert.deepEqual(empty.map(q=>q.name),['Unarmed','Empty','Empty','Empty'])
assert.deepEqual(empty.map(q=>q.available),[true,false,false,false])
assert.equal(empty[0].sprite,'Hand')
assert.equal(empty[0].used,true)
// Keep the numbers from the keyboard and the directions from the D-pad.
for(const [i,number] of [1,3,4,2].entries()){
  for(const offset of [-44,0,44]){
    const angle=(i*90+offset)*Math.PI/180
    const [x,y]=[Math.sin(angle),-Math.cos(angle)]
    assert.equal(weaponSector(x*.68,y*.68),number)
    assert.equal(weaponSector(x*.41,y*.41),0)
    assert.equal(weaponSector(x*2,y*2),0)
    assert.equal(weaponSector(x*2,y*2,true),number)
  }
}
assert.equal(weaponSector(0,0,true),0)
const full=weaponSlots({...bag,slots:[null,'Box Cutter','Scissors','Bokken'],
  sprites:[null,'BoxCutter','Scissors','Katana'],equipped:2})
assert.deepEqual(full.map(q=>q.name),['Unarmed','Box Cutter','Scissors','Bokken'])
assert.deepEqual(full.map(q=>q.sprite),['Hand','BoxCutter','Scissors','Katana'])
assert.deepEqual(full.map(q=>q.used),[false,false,true,false])
assert.equal(full.every(q=>q.available),true)
console.log('PASS weapon wheel directions, empty slots, HUD sprites and separate clothing shortcuts')
