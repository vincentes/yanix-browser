import * as T from './vendor/three.module.min.js'

// The moving end of the trail follows the navigation grid. No movement input
// is applied to the player. A tagged student can change floors mid-route.
export function schoolTrail({level,canvas,call,sheet,pos,gate,time,signal,notify}){
  const max=1400
  const strip=new T.BufferGeometry()
  const positions=new T.BufferAttribute(new Float32Array(max*6),3)
  const coords=new T.BufferAttribute(new Float32Array(max*8),4)
  positions.setUsage(T.DynamicDrawUsage)
  coords.setUsage(T.DynamicDrawUsage)
  strip.setAttribute('position',positions)
  strip.setAttribute('trail',coords)
  const faces=[]
  for(let i=0;i<(max-1)*2;i+=2)faces.push(i,i+1,i+2,i+1,i+3,i+2)
  strip.setIndex(faces)
  const material=new T.ShaderMaterial({
    transparent:true,depthWrite:false,side:T.DoubleSide,
    vertexShader:'attribute vec4 trail; varying vec4 v; void main(){v=trail;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}',
    fragmentShader:`varying vec4 v;
      void main(){
        float edge=abs(v.x);
        if(v.z>=0.0){
          float arrow=abs(mod(v.z-.45*edge,3.0)-1.5);
          float field=max(arrow+.037*edge-.089,(edge-.9)*.7);
          float aa=clamp(fwidth(field)*.7,.012,.052);
          float rim=(1.0-smoothstep(.04-aa,.04+aa,field))*v.w;
          float face=(1.0-smoothstep(-aa,aa,field))*v.w;
          float line=1.0-smoothstep(.04,.23,edge);
          vec3 ink=mix(vec3(1.0,.22,.59),vec3(.73,.05,.34),rim);
          gl_FragColor=vec4(mix(ink,vec3(1.0,.95,.98),max(face,line*.74)),
            max(rim,line*.56+.22*(1.0-smoothstep(.10,.35,edge)))*v.y);
          return;
        }
        float core=1.0-smoothstep(.03,.33,edge);
        float light=1.0-smoothstep(.05,1.0,edge);
        gl_FragColor=vec4(mix(vec3(1.0,.17,.58),vec3(1.0,.89,.96),core),
          (.42*light+.56*core)*v.y);
      }`
  })
  const ribbon=new T.Mesh(strip,material)
  ribbon.frustumCulled=false
  ribbon.visible=false
  ribbon.renderOrder=6
  level.add(ribbon)
  let line,age,extent,destination,next,route,pin,pinIndex
  const start=new T.Vector3()
  function clear(){
    pin=route=line=undefined
    ribbon.visible=false
    delete canvas.dataset.trail
  }
  function trace(from=pos()){
    const target=call('SchoolTrail','Route')
    if(target.scheme&&!target.point){clear();notify('Trails Only Valid For Expel Schemes');return}
    let end=!target.scheme&&target.index===1&&!target.id&&time()>=15.5?[gate.x,gate.y,gate.z]:target.point
    if(!end){clear();notify('No destination available.');return}
    if(!target.scheme&&!target.id&&target.index===1&&time()<15.5)end[1]-=1
    const raw=call('Route',from.x,from.y,from.z,...end)
    if(!raw.length){clear();notify('No route here.');return}
    const points=[from.clone(),...raw.map(p=>new T.Vector3(...p))]
    pin=null
    buildLine(points)
    if(line.length<2){clear();return}
    route=points
    destination=target.id
    age=0
    next=1.5
    canvas.dataset.trail=String(target.index)
  }
  function buildLine(points){
    let total=0
    line=points.map((p,i)=>{
      if(i)total+=p.distanceTo(points[i-1])
      return {p,d:total}
    }).filter((entry,i,list)=>i===0||entry.d-list[i-1].d>.001)
    extent=total
  }
  function menu(){
    function change(input){
      if(!['Up','Down','B','Open'].includes(input))return
      const result=call('SchoolTrail',input)
      if(result.close){
        sheet.close()
        trace()
        return
      }
      sheet.show('trail',change,{tags:'Trail,Controls',state:result})
    }
    change('Open')
  }
  // A map pin stays visible until arrival or cancellation. Follow the same
  // walkable segments as the two maps. Never feed a pin into player movement.
  function tick(dt,guide){
    if(dt<=0)return
    if(!route&&guide?.points?.length){
      const here=pos()
      if(pin===guide&&pinIndex===guide.i&&line?.length&&line[0].p.distanceToSquared(here)<.016)return
      pin=guide;pinIndex=guide.i
      const points=[here.clone()]
      let remaining=20
      for(let i=pinIndex;i<guide.points.length&&remaining>0;i++){
        const p=guide.points[i]
        remaining-=points.at(-1).distanceTo(p)
        points.push(new T.Vector3(p.x,p.y,p.z))
      }
      buildLine(points)
      if(line.length<2){clear();return}
      destination=null
      canvas.dataset.trail=guide.place.name
    }else if(pin)clear()
    if(!line)return
    if(!pin)age+=dt
    const head=pin?18:age*6.4,tail=Math.max(0,head-25)
    if(tail>extent){clear();return}
    const end=Math.min(head,extent)
    let j=0,count=0
    for(let dist=tail;count<max;dist+=.17){
      const d=Math.min(end,dist)
      while(j<line.length-2&&line[j+1].d<d)j++
      const a=line[j],b=line[j+1]
      start.lerpVectors(a.p,b.p,(d-a.d)/(b.d-a.d))
      const dx=b.p.x-a.p.x,dz=b.p.z-a.p.z
      const width=(pin ? .66 : .22*(1-.48*Math.min(1,(head-d)/25)))/Math.max(.001,Math.hypot(dx,dz))
      // Measure from the next turn, so the arrows stay fixed on the floor
      // as the player moves. Fade across joints and keep T's moving line.
      const leg=pin?Math.max(0,b.d-d):-1
      const fade=pin?T.MathUtils.smoothstep(Math.min(d-a.d,leg),.2,.85):0
      const alpha=pin?Math.min(.92,d*1.6,(end-d)*.32):
        Math.min(1,Math.max(0,(25-head+d)/12),Math.max(.32,(end-d)*3))
      for(let side=0;side<2;side++){
        const sign=side?1:-1
        positions.setXYZ(count*2+side,start.x+dz*sign*width,start.y+.1,-start.z+dx*sign*width)
        coords.setXYZW(count*2+side,sign,alpha,leg,fade)
      }
      count++
      if(d>=end)break
    }
    strip.setDrawRange(0,Math.max(0,count-1)*6)
    positions.needsUpdate=coords.needsUpdate=true
    ribbon.visible=true
    if(destination&&age>=next&&head>=extent){
      next=age+1.5
      const point=call('SchoolTrail','Route').point
      if(point&&start.distanceTo(new T.Vector3(...point))>2)trace(start)
    }
  }
  signal.addEventListener('abort',()=>{level.remove(ribbon);strip.dispose();material.dispose()},{once:true})
  return {trace,menu,tick,clear,get route(){return route}}
}
