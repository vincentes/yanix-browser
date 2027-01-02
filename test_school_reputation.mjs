import assert from 'node:assert/strict'
import {reputationPosition,reputationMeter} from './BrowserCheck/wwwroot/school-reputation.js'

// The scene controller travels 1.5 HUD units per point, clamped at +/-150.
for(const [units,expected] of [[0,0],[50,64],[150,164],[175,164]]){
  assert.equal(reputationPosition(units).x,expected)
  assert.equal(reputationPosition(-units).x,-expected)
}
for(let units=-150;units<=150;units+=.25){
  const {x,stem}=reputationPosition(units)
  assert.ok(Math.abs(x)+25<=190,'chevron left the bar')
  assert.ok(stem>=9&&stem<=30)
  if(Math.abs(Math.abs(x)-128)<44)assert.equal(stem,9,'stem crosses an expression')
  if(units<150)assert.ok(reputationPosition(units+.25).x>x)
}
// A hidden/incomplete graph must not generate an overlay on another panel.
const hidden=[{node:{id:134290}},{node:{id:124579}}]
assert.equal(reputationMeter(hidden,{}),hidden)
console.log('PASS  Reputation thresholds, cap positions, expression clearance and hidden HUD')
