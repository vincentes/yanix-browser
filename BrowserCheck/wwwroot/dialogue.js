// The game can have a conversation in the background while a nearby
// student speaks. Keep one source per native channel and track the audio
// cursor independently of label changes. Recordings stay in this tab.
const voices = new Map()
const cache = new Map()
const pending = new Map()
const calibration = new WeakMap()
const maxBytes = 28 * 1024 * 1024
let bytes=0,player,scheduled=false,listener,holdStory=false,readCaptions=false

// Changing this never replaces a live recording or starts a previously
// skipped caption halfway through a conversation.
export function localVoices(enabled){
  readCaptions=!!enabled
  if(!readCaptions)for(const item of voices.values())if(item.cue.fill){
    stop(item)
    item.finished=true
  }
}

export function holdStorySpeech(on){
  holdStory=on
  if(on)for(const item of voices.values())stop(item)
  scheduleDialogue()
}

export function hearAt(position,yaw,paused=false,eventsPaused=false){
  const changed=paused!==!!listener?.paused||eventsPaused!==!!listener?.eventsPaused
  listener=position?{position,yaw,paused,eventsPaused}:null
  // A menu can stop calls into the runtime altogether. Respond on the
  // transition itself, even when no further frame comes in from the game.
  if(changed)for(const item of voices.values())sync(item)
}

export function subtitleActive(serial){
  const item=serial&&voices.get('subtitle')
  return !!item&&item.cue.serial===serial&&!item.finished&&
    !!(item.source||item.loading||item.heldAt)&&player?.graph()?.ctx.state==='running'
}

export function waitingForStorySpeech(){
  if(player?.graph()?.ctx.state!=='running')return false
  for(const item of voices.values()){
    if(!item.cue.point&&item.loading&&!item.finished&&!item.buffer)return true
  }
  return false
}

export function installDialogue(get,poll,graph,render){
  player={get,poll,graph,render}
}

export function scheduleDialogue(){
  if(!player||scheduled)return
  scheduled=true
  requestAnimationFrame(()=>{
    scheduled=false
    const frame=player.poll()
    const list=frame?.shots?frame.lines:frame
    if(frame?.shots?.length)player.graph()?.controller?.(frame.shots)
    if(list!==null){
      const keep=new Set()
      for(const cue of list){
        keep.add(cue.channel)
        let item=voices.get(cue.channel)
        if(!item||item.cue.serial!==cue.serial){
          if(item)stop(item)
          item={cue,received:performance.now(),cursor:cue.time,leading:!!cue.fill?.lead,
            finished:!!cue.fill&&(!readCaptions||!player.render)}
          voices.set(cue.channel,item)
        }
        if(item.cue.time!==cue.time)item.received=performance.now()
        item.cue=cue
      }
      for(const [channel,item] of voices){
        if(!keep.has(channel)){stop(item);voices.delete(channel)}
      }
    }
    for(const item of voices.values())sync(item)
  })
}

async function recording(ctx,id,fill){
  if(cache.has(id)){
    const hit=cache.get(id)
    cache.delete(id);cache.set(id,hit)
    return hit
  }
  if(!pending.has(id)){
    const promise=fetchVoice(ctx,id,fill).finally(()=>pending.delete(id))
    pending.set(id,promise)
  }
  return pending.get(id)
}

function speechBuffer(ctx,request,leading){
  const {person,text,male,classic,mood,lead,cue,before,timed}=request
  const line=leading?{person:0,text:lead,male:false,classic,mood:'normal',cue:'PlayerTurn'}:{person,text,male,classic,mood,cue,before,timed}
  return recording(ctx,JSON.stringify(line),line)
}

async function fetchVoice(ctx,id,fill){
  const response=await (fill?player.render(fill):player.get('voice/'+id))
  const buffer=await ctx.decodeAudioData(await response.arrayBuffer())
  calibration.set(buffer,speechTrim(buffer))
  const amount=buffer.length*buffer.numberOfChannels*4
  if(amount<=maxBytes&&!cache.has(id)){
    while(bytes+amount>maxBytes&&cache.size){
      const [key,value]=cache.entries().next().value
      bytes-=value.length*value.numberOfChannels*4
      cache.delete(key)
    }
    cache.set(id,buffer)
    bytes+=amount
  }
  return buffer
}

// One gain for an entire recording. Ignore silent gaps and use a robust
// speech level, preserving breaths, emphasis and relative speaker levels.
function speechTrim(buffer){
  const a=buffer.getChannelData(0),n=Math.round(.08*buffer.sampleRate)
  const windows=[]
  let peak=0
  for(let i=0;i<a.length;i+=n){
    let sum=0,count=0
    for(let j=i,end=Math.min(a.length,i+n);j<end;j+=4){
      peak=Math.max(peak,Math.abs(a[j]))
      sum+=a[j]*a[j]
      count++
    }
    const rms=Math.sqrt(sum/Math.max(1,count))
    if(rms>.006)windows.push(rms)
  }
  if(!windows.length)return 1
  windows.sort((a,b)=>a-b)
  const reading=windows[Math.floor(windows.length*.6)]
  return Math.max(.71,Math.min(1.78,.96/peak,.085/reading))
}

function attenuation(cue){
  if(!listener||!cue.point)return [cue.gain,cue.pan]
  const {position:p,yaw}=listener
  const [x,y,z]=cue.point
  const dx=x-p.x,dz=z-p.z
  if(p.y<y-2)return [0,0]
  const dist=Math.hypot(dx,y-p.y-1.5,dz)
  const far=cue.reach??cue.far
  const gain=cue.gain*Math.min(1,Math.max(0,(far-dist)/Math.max(.01,far-cue.near)))
  return [gain,.68*(dx*Math.cos(yaw)-dz*Math.sin(yaw))/Math.max(1,dist)]
}

function cursor(item){
  const {source,at,rate}=item
  return source?item.cursor+Math.max(0,source.context.currentTime-at)*rate:item.cursor
}

// Sample short power windows once per decoded take. A faster opening than
// closing follows syllables without flickering at the pitch of the voice.
// The weak cache shares lifetime with the original AudioBuffer.
const mouths=new WeakMap()
function envelope(buffer){
  if(mouths.has(buffer))return mouths.get(buffer)
  const samples=buffer.getChannelData(0)
  const stride=Math.max(1,Math.round(buffer.sampleRate/100))
  const curve=new Float32Array(Math.ceil(samples.length/stride)+1)
  const trim=calibration.get(buffer)??1
  let open=0
  for(let i=0,k=0;i<samples.length;i+=stride,k++){
    let sum=0,n=0
    for(let j=i,end=Math.min(samples.length,i+stride);j<end;j+=2){
      sum+=samples[j]*samples[j]
      n++
    }
    const pressure=Math.sqrt(sum/n)*trim
    const goal=Math.sqrt(Math.min(1,Math.max(0,(pressure-.005)/.14)))
    open+=(goal-open)*(goal>open?.46:.19)
    curve[k]=open
  }
  const env={curve,hz:buffer.sampleRate/stride}
  mouths.set(buffer,env)
  return env
}

export function speechMotion(speaker){
  let amount=0
  for(const item of voices.values()){
    if(!item.source||item.cue.effect||item.finished||!item.buffer)continue
    const owner=item.leading?0:item.cue.speaker??item.cue.channel
    if(owner!==speaker)continue
    const ctx=item.source.context
    if(ctx.state!=='running'||ctx.currentTime<item.at)continue
    const {curve,hz}=envelope(item.buffer)
    const t=(cursor(item)+.026)*hz,idx=Math.floor(t)
    if(idx<0||idx>=curve.length-1)continue
    amount=Math.max(amount,curve[idx]+(curve[idx+1]-curve[idx])*(t-idx))
  }
  return amount
}

function stop(item){
  const {source,level,pan,route,mixer}=item
  if(!source)return
  const now=source.context.currentTime
  item.cursor=cursor(item)
  item.source=null
  level.gain.cancelScheduledValues(now)
  const decay=item.cue.channel==='laugh'?.085:.006
  level.gain.setTargetAtTime(0,now,decay)
  mixer?.speaking(source,false)
  item.route=null
  source.onended=()=>{source.disconnect();level.disconnect();pan.disconnect();route?.dispose()}
  source.stop(now+decay*5.5)
}

function sync(item){
  if(item.finished||holdStory)return
  const cue=item.leading?{...item.cue,point:null,speaker:0}:item.cue
  const graph=player.graph()
  if(!graph||graph.ctx.state!=='running')return
  const {ctx,master,mixer}=graph
  let [gain,balance]=attenuation(cue)
  const spatial=!!(cue.point&&mixer?.ready)
  const point=spatial?{x:cue.point[0],y:cue.point[1],z:cue.point[2],facing:cue.facing}:null
  const held=listener?.paused||listener?.eventsPaused&&cue.clock&&!!cue.point
  if(held||cue.pitch<=0||cue.clock&&gain<=.001){
    if(held&&!item.heldAt)item.heldAt=performance.now()
    stop(item)
    return
  }
  if(item.heldAt){
    item.received+=performance.now()-item.heldAt
    item.heldAt=0
  }
  // A cold local voice can take part of a second to arrive. Reserve that
  // offset once, only for listeners here at the start of a timed caption.
  // Late arrivals and live recordings still follow the actor's own clock.
  if(cue.clock&&cue.fill&&item.buffer&&!item.started&&item.delay==null){
    const late=cue.time-(item.requestTime??0)
    item.delay=item.requestTime<.12&&late>=0&&late<.78&&late<cue.duration*.35?cue.time:0
    const remaining=cue.duration-item.delay
    item.fit=remaining>0?Math.min(1.07,Math.max(1,item.buffer.duration/remaining)):1
  }
  const start=cue.clock?Math.max(0,cue.time-(item.delay??0))*(item.fit??1):cursor(item)
  // Live, short answers should start with the first consonant even on a
  // cold decode. Only seek when the controller owns the playback clock.
  if(!cue.fill&&start>=cue.duration+.05){
    stop(item)
    item.finished=true
    return
  }
  // Off-screen speech follows its controller even when it is out of earshot.
  // Fetch a line on first entry into range, then seek to the current syllable.
  if(!item.buffer){
    if(item.loading||item.retry)return
    if(gain<=.001){
      if(!cue.clock&&performance.now()-item.received>800)item.finished=true
      return
    }
    item.loading=true
    item.requestTime=cue.time
    const request=cue.fill?speechBuffer(ctx,cue.fill,item.leading):cue.effect?graph.bank.seek(ctx,cue.effect).then(sample=>{
      if(!sample)throw Error('Missing effect '+cue.effect)
      item.trim=sample.trim*.34
      return sample.buffer
    }):recording(ctx,cue.id)
    // Render the response while the chosen question plays. Only the active
    // serial can start a source, even when a slow result arrives after Back.
    if(item.leading)speechBuffer(ctx,cue.fill,false).catch(()=>{})
    request.then(buffer=>{
      item.loading=false
      if(item.finished||voices.get(cue.channel)!==item)return
      item.buffer=buffer
      item.retries=0
      sync(item)
      // Warm the following caption only after an audible turn has started.
      // Moving away, changing branches or pausing can never start it early.
      if(item.source&&readCaptions&&cue.fill&&cue.upcoming)
        speechBuffer(ctx,cue.upcoming,false).catch(()=>{})
    }).catch(error=>{
      item.loading=false
      if(item.finished||voices.get(cue.channel)!==item)return
      if(error?.busy&&cue.fill&&(item.retries??0)<4){
        item.retries=(item.retries??0)+1
        item.retry=setTimeout(()=>{
          item.retry=null
          if(voices.get(cue.channel)===item&&!item.finished&&readCaptions)sync(item)
        },70*2**(item.retries-1))
      }else if(item.leading){
        item.retries=0
        item.leading=false
        sync(item)
      }else{
        item.finished=true
        console.warn('Dialogue unavailable',cue.id,error)
      }
    })
    return
  }
  const rate=Math.max(.1,Math.min(4,cue.pitch*(item.fit??1)))
  if(item.source){
    // The audio thread can briefly stop rendering during a heavy scene
    // load. Do not repeatedly replace a source that has not even begun
    // rendering yet. Confirm a persistent drift before seeking.
    const error=cue.clock?Math.abs(cursor(item)-start):0
    if(error>.23)item.driftSince??=ctx.currentTime
    else item.driftSince=null
    const live=ctx.currentTime-item.at
    const correction=error>.23&&live>.12&&(error>1||ctx.currentTime-item.driftSince>.16)
    if(spatial!==!!item.route||correction)stop(item)
  }
  if(!item.source){
    if(start>=item.buffer.duration){item.finished=true;return}
    const source=ctx.createBufferSource()
    const pan=ctx.createStereoPanner(),level=ctx.createGain()
    source.buffer=item.buffer
    const bus=cue.effect?'effects':'dialogue'
    const route=spatial?mixer.emitter(bus,point,{
      near:cue.near||1,far:cue.reach||cue.far||15,send:cue.effect?.35:.73,priority:!cue.effect,
    }):null
    source.connect(pan).connect(level).connect(route?.input??mixer?.[bus]??master)
    source.playbackRate.value=rate
    pan.pan.value=spatial?0:balance
    level.gain.value=0
    const at=ctx.currentTime+(route?.travel??0)
    Object.assign(item,{source,level,pan,route,mixer,at,cursor:start,rate,started:true,driftSince:null})
    source.onended=()=>{
      source.disconnect();level.disconnect();pan.disconnect()
      mixer?.speaking(source,false)
      route?.dispose()
      if(item.source!==source)return
      item.source=null
      item.buffer=null
      item.route=null
      if(item.leading){
        item.leading=item.started=false
        item.cursor=0
        sync(item)
      }else item.finished=true
    }
    source.start(at,Math.max(0,start))
  }
  if(rate!==item.rate){
    item.cursor=cursor(item)
    item.at=ctx.currentTime
    item.source.playbackRate.value=rate
    item.rate=rate
  }
  if(item.route){
    item.route.move(point)
    balance=0
    // Use one distance law. The listener range above serves only to
    // suppress inaudible downloads and keep the event clock synchronized.
    gain=gain>0?cue.gain:0
  }
  item.mixer?.speaking(item.source,!cue.effect&&gain>0&&(!item.route||item.route.trace?.volume>.1))
  item.pan.pan.setTargetAtTime(Math.max(-1,Math.min(1,balance)),ctx.currentTime,.045)
  const trim=item.trim??calibration.get(item.buffer)??1
  item.level.gain.setTargetAtTime(Math.min(1.25,Math.max(0,gain))*trim,ctx.currentTime,.018)
}

