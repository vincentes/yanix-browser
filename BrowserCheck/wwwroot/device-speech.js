// A static build has no caption renderer. Only use a voice the browser
// explicitly identifies as local. Never leave utterance.voice at its default.
const knownWomen=/\b(Alexa|Allison|Ava|Emma|Fiona|Jenny|Karen|Kate|Martha|Moira|Nicky|Samantha|Serena|Stephanie|Susan|Tessa|Victoria|Zira|Zoe)\b/i
const knownMen=/\b(Aaron|Alex|Arthur|Daniel|David|Eddy|Evan|Fred|George|Guy|Lee|Mark|Nathan|Oliver|Reed|Ryan|Tom)\b/i
const unusual=/\b(Albert|Bad News|Bahh|Bells|Boing|Bubbles|Cellos|Good News|Hysterical|Jester|Organ|Trinoids|Whisper|Wobble|Zarvox)\b/i

export function deviceReader(platform=globalThis){
  let synth,Utterance
  try{synth=platform.speechSynthesis;Utterance=platform.SpeechSynthesisUtterance}catch{return}
  if(!synth?.getVoices||!Utterance)return
  let men=[],women=[],active,volume=1,handingOff=false
  function refresh(){
    let voices=[]
    try{voices=synth.getVoices().filter(v=>v.localService===true&&/^en(?:[-_]|$)/i.test(v.lang)&&!unusual.test(v.name))}
    catch{}
    const pick=pattern=>{
      const named=voices.filter(v=>pattern.test(v.name))
      const pool=named.length?named:voices
      return pool.sort((a,b)=>Number(b.default)-Number(a.default)||a.name.localeCompare(b.name))
    }
    men=pick(knownMen)
    women=pick(knownWomen)
    if(!voices.length)active?.cancel()
    return voices.length>0
  }
  function adjust(level){
    volume=Math.max(0,Math.min(1,level))
    // Web Speech sits outside Web Audio. Apply mute immediately even when
    // the browser only reads the volume at the beginning of a sentence.
    if(!volume)active?.cancel()
  }
  function speak(line,gain,priority,onStart,onFinish){
    if(!volume||!(gain>.01))return
    const pool=line.male?men:women
    const seed=line.person*19+(line.classic?7:0)
    const voice=pool[seed%pool.length]
    if(!voice||voice.localService!==true)return
    const text=line.text.replace(/<[^>]*>|\[(?:[-]|[0-9a-f]{6,8})\]/gi,'').replace(/\s+/g,' ').trim()
    if(!text||text.length>480||!/[a-z]/i.test(text))return
    // System speech has one output. A direct reply can replace a distant
    // conversation, but never queue old lines behind a live one.
    if(active){
      if(!priority||active.priority)return
      active.cancel()
    }else if(synth.pending||synth.speaking&&!handingOff)return
    let phrase
    try{
      phrase=new Utterance(text)
      phrase.voice=voice
      if(phrase.voice?.localService!==true)return
      phrase.lang=voice.lang
      phrase.volume=Math.min(1,volume*gain)
      const tense=line.mood==='alert'||line.mood==='upset'
      phrase.rate=(line.mood==='shy'?.94:tense?1.1:1.02)+((seed%5)-2)*.014
      phrase.pitch=(line.mood==='happy'?1.06:line.mood==='doubt'?.96:1)+((seed%7)-3)*.026
    }catch{return}
    let started=false,held=false,timer,wordAt=0
    function finish(ok,interrupt=false){
      if(active!==token)return
      clearTimeout(timer)
      active=null
      phrase.onstart=phrase.onend=phrase.onerror=phrase.onboundary=null
      if(interrupt)try{synth.cancel()}catch{}
      if(held)try{synth.resume()}catch{}
      // Some engines clear speaking only after the end callback returns.
      // Let the matching answer start during that handoff.
      handingOff=ok
      try{onFinish(ok)}finally{handingOff=false}
    }
    function watchdog(){
      clearTimeout(timer)
      timer=setTimeout(()=>finish(false,true),started?Math.min(41000,2400+text.length*127):3000)
    }
    const token={
      priority,
      get playing(){return started&&!held&&active===token},
      cancel(){finish(false,true)},
      hold(paused){
        if(held===paused||active!==token)return
        held=paused
        try{
          if(held){clearTimeout(timer);synth.pause()}
          else{synth.resume();watchdog()}
        }catch{finish(false,true)}
      },
      // The browser does not expose samples of device speech. Animate only
      // during actual playback, using word boundaries when they are available.
      motion(){
        if(!started||held||active!==token)return 0
        const elapsed=(performance.now()-wordAt)*.001*phrase.rate
        return .31+.22*Math.sin(elapsed*29)+.075*Math.sin(elapsed*48)
      }
    }
    active=token
    phrase.onstart=()=>{
      if(active!==token)return
      started=true
      wordAt=performance.now()
      if(!held)watchdog()
      onStart()
    }
    phrase.onboundary=()=>{wordAt=performance.now()}
    phrase.onend=()=>finish(true)
    phrase.onerror=()=>finish(false)
    watchdog()
    try{synth.speak(phrase)}catch{finish(false)}
    return active===token?token:undefined
  }
  function onChange(fn){
    synth.addEventListener?.('voiceschanged',fn)
    return ()=>synth.removeEventListener?.('voiceschanged',fn)
  }
  return {speak,refresh,adjust,onChange,cancel(){active?.cancel()}}
}
