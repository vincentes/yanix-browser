// Interpolate Unity float keys with the outgoing and incoming tangents of
// each interval. An infinite tangent encodes a step, stored as JSON null.
export function sampleScalar(keys,t){
  let lo=0,hi=keys.length-1
  if(t<=keys[lo][0])return keys[lo][1]
  if(t>=keys[hi][0])return keys[hi][1]
  while(hi-lo>1){
    const mid=(lo+hi)>>>1
    if(t<keys[mid][0])hi=mid
    else lo=mid
  }
  const [a,start,,out]=keys[lo]
  const [b,end,into]=keys[hi]
  if(into===null||out===null)return start
  const h=b-a,x=(t-a)/h,y=1-x
  return start*y*y*(1+2*x)+end*x*x*(1+2*y)+h*x*y*(out*y-into*x)
}

export function physicalFov([width,height,gate,keys],aspect,time){
  const focal=sampleScalar(keys,time)
  const across=width/aspect
  const sensor=gate===2?across:gate===3?Math.min(height,across):gate===4?Math.max(height,across):height
  return 360*Math.atan(sensor/(2*focal))/Math.PI
}
