// Decoded samples are scoped to the tab and the authenticated installation.
// Cap memory as well as parallel decodes, especially during school arrival.
const cap=36*1024*1024
export function soundLibrary(get){
  const cache=new Map(),tasks=new Map(),queue=[],retry=new Map()
  let bytes=0,busy=0,index
  const ready=get('acoustics').then(r=>r.json()).then(data=>index=data)
    .catch(error=>{console.warn('Sound index unavailable',error);return {}})
  const count=()=>({bytes,busy,queued:queue.length,samples:cache.size})
  function seek(ctx,name,background=false){
    const available=cache.get(name)
    if(available){
      cache.delete(name)
      cache.set(name,available)
      return Promise.resolve(available)
    }
    if(!index)return ready.then(data=>data.clips?seek(ctx,name,background):null)
    const id=index.clips?.[name]?.[0]
    if(!id||retry.get(id)?.at>performance.now())return Promise.resolve(null)
    if(tasks.has(id))return tasks.get(id)
    const task=new Promise(resolve=>{
      const work=async()=>{
        try{
          const response=await get('effect/'+id)
          if(response.ok===false)throw Error('Effect request failed ('+response.status+')')
          const decoded=await ctx.decodeAudioData(await response.arrayBuffer())
          retry.delete(id)
          const sample=analyse(ctx,name,decoded)
          const size=sample.size
          if(size<=cap){
            while(bytes+size>cap&&cache.size){
              const [key,value]=cache.entries().next().value
              bytes-=value.size
              cache.delete(key)
            }
            cache.set(name,sample)
            bytes+=size
          }
          resolve(sample)
        }catch(error){
          // Camera changes and temporary loss of connectivity can interrupt
          // a decode. Cool down frequent sounds without losing them for the tab.
          const wait=Math.min(30000,(retry.get(id)?.wait??400)*2)
          retry.set(id,{at:performance.now()+wait,wait})
          console.warn('Sound effect unavailable',name,error)
          resolve(null)
        }finally{
          tasks.delete(id)
          busy--
          pump()
        }
      }
      if(background)queue.push(work)
      else queue.unshift(work)
    })
    tasks.set(id,task)
    pump()
    return task
  }
  function pump(){
    while(busy<3&&queue.length){busy++;queue.shift()()}
  }
  function resident(name){return cache.get(name)}
  return {ready,seek,count,resident,has:name=>!!index?.clips?.[name]}
}

const looping=/^(FountainDrops|Wind|AirVentDrone|YandereVisionDrone|Birdsong Nature|PoolAmbience|Walla)$/
function analyse(ctx,name,decoded){
  const n=decoded.length,hz=decoded.sampleRate,channels=decoded.numberOfChannels
  const loop=looping.test(name)
  let buffer=decoded
  if(loop){
    // Overlap the ends with equal power, starting a little way into the
    // clip, so a pool or vent can run continuously without a hard seam.
    const overlap=Math.min(Math.floor(.21*hz),Math.floor(n/8))
    buffer=ctx.createBuffer(channels,n-overlap,hz)
    for(let k=0;k<channels;k++){
      const a=decoded.getChannelData(k),b=buffer.getChannelData(k)
      b.set(a.subarray(overlap))
      for(let i=0;i<overlap;i++){
        const u=i/(overlap-1)*Math.PI*.5
        b[b.length-overlap+i]=a[n-overlap+i]*Math.cos(u)+a[i]*Math.sin(u)
      }
    }
  }
  let peak=0,square=0,count=0
  const stride=loop?13:1
  for(let k=0;k<channels;k++){
    const a=buffer.getChannelData(k)
    for(let i=0;i<a.length;i+=stride){
      const v=a[i]
      peak=Math.max(peak,Math.abs(v));square+=v*v;count++
    }
  }
  // Remove leading padding from footsteps only. Never trim speech.
  let start=0
  if(/Walk|Run/.test(name)){
    const a=buffer.getChannelData(0)
    for(let i=0;i<Math.min(a.length,hz*.08);i++){
      if(Math.abs(a[i])>peak*.033){start=Math.max(0,i/hz-.003);break}
    }
  }
  const rms=Math.sqrt(square/Math.max(1,count))
  const trim=Math.min(3.3,.94/Math.max(.001,peak),Math.max(.25,(loop?.115:.13)/Math.max(.001,rms)))
  return {buffer,start,trim,size:buffer.length*channels*4}
}

export function footName(surface,running,variant){
  const gait=running?'Run':'Walk'
  const prefix=surface==='Grass'?'YS_FS_Grass_':surface==='Concrete'||surface==='Bare'?'':surface
  return prefix+gait+(surface==='Bare'?'Bare':surface==='Carpet'?'0':'')+variant
}

// A separate shuffled set for each gait/material. Alternate feet never
// repeat the same recording, including across the shuffle boundary.
export function takeSelector(){
  const bags=new Map()
  return (key,n=8)=>{
    if(!bags.has(key))bags.set(key,{remaining:[]})
    const bag=bags.get(key)
    const a=bag.remaining
    if(!a.length){
      for(let i=1;i<=n;i++)a.push(i)
      for(let i=a.length-1;i>0;i--){
        const j=Math.floor(Math.random()*(i+1)),v=a[i]
        a[i]=a[j];a[j]=v
      }
      if(a[n-1]===bag.last&&n>1){
        const v=a[0];a[0]=bag.last;a[n-1]=v
      }
    }
    return bag.last=a.pop()
  }
}
