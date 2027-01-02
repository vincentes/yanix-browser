import {createMixer,defaults} from './audio-mix.js'
import {soundLibrary} from './audio-library.js'
import {createEnvironment} from './audio-environment.js'
import {deviceReader,bundledVoices} from './speech-source.js'

// Voices, room returns, menu sounds and Foley all share one device and mute.
let ctx,master,noise,mixer,bank,catalog,scene,night,layout,stage,latest,reader,removeVoiceOptions
const levels={...defaults}
function speechVolume(){reader?.adjust(muted?0:volume*levels.dialogue/10000)}
export function voiceOptions({localVoices,cloudVoices:cloud,preparedVoices,deviceVoices},changed){
  const packed=bundledVoices||preparedVoices
  const available=packed||localVoices
  removeVoiceOptions?.()
  const mix=document.querySelector('#soundMix')
  if(!mix){changed(false);return}
  // A saved "all" preference only applies if this build supplies extra voices.
  reader=!available&&deviceVoices?deviceReader():undefined
  if(!available&&!reader){changed(false);return}
  speechVolume()
  const label=document.createElement('label'),select=document.createElement('select')
  label.className='voiceMode'
  select.setAttribute('aria-label','Student voices')
  select.add(new Option(packed?'Original + ElevenLabs':reader?'Use device for gaps':cloud?'Original and generated voices':'Original and local voices','all'))
  select.add(new Option('Original recordings only','original'))
  try{if(localStorage.getItem('preview.studentVoices')==='original')select.value='original'}catch{}
  select.onkeydown=e=>e.stopPropagation()
  select.onchange=()=>{
    changed(select.value==='all',reader)
    try{localStorage.setItem('preview.studentVoices',select.value)}catch{}
  }
  label.append('Students',select)
  label.title=packed?'Original recordings play first. Additional lines use prerecorded ElevenLabs voices.':
    reader?'Hear original recordings first. For missing lines, use English voices installed on this device.':
    cloud?'Missing recordings can use ElevenLabs. Those lines are sent to ElevenLabs when a key is configured.':'Missing recordings use speech generated on this device.'
  function refresh(){
    const ready=available||reader?.refresh()
    if(!ready)label.remove()
    else if(!label.isConnected)mix.insertBefore(label,mix.querySelector('button'))
    changed(!!ready&&select.value==='all',reader)
  }
  const detach=reader?.onChange(refresh)
  refresh()
  // On some phones the voice list is populated on first interaction
  // without a voiceschanged event.
  if(reader&&!label.isConnected){
    window.addEventListener('pointerup',refresh,{once:true})
    window.addEventListener('keydown',refresh,{once:true})
  }
  removeVoiceOptions=()=>{
    window.removeEventListener('pointerup',refresh)
    window.removeEventListener('keydown',refresh)
    detach?.()
    reader?.cancel()
    reader=removeVoiceOptions=undefined
    label.remove()
  }
}

export function soundGraph(){return ctx?{ctx,master,mixer,bank,stage,controller}:null}
function controller(shots){
  if(!master||muted||document.hidden||!stage)return
  const now=ctx.currentTime
  for(const sound of shots){
    // A keypress can also run a menu handler. Play one click for the
    // selection, but keep any physical sounds the button triggered.
    if(sound.name.startsWith('UI_')){
      if(now-lastMenu<.07)continue
      lastMenu=now
    }
    stage.controller(sound)
  }
}
function activate(){
  if(!scene||!ctx||!catalog||!layout||stage)return
  stage=createEnvironment(scene,night,catalog.worlds?.[scene],layout,soundGraph(),bank)
  if(latest)stage.frame(...latest)
}
export function environment(next,afterDark,geometry){
  reader?.cancel()
  stage?.dispose()
  latest=stage=null
  scene=next
  night=afterDark
  layout=geometry
  activate()
}
export function listen(...state){
  latest=state
  stage?.frame(...state)
}
export function landing(foot,wet){
  if(!muted)stage?.step(foot,wet)
}
export function schoolBell(index){stage?.bell(index)}
let volume = 65, muted = false
const random = (low, high) => low + Math.random() * (high - low)

function unlock() {
  if (document.hidden || !window.AudioContext) return
  if (!ctx) {
    try {
      ctx = new AudioContext({ latencyHint: 'interactive' })
      master = ctx.createGain()
      master.gain.value = muted ? 0 : volume / 100
      master.connect(ctx.destination)
      noise = ctx.createBuffer(1, ctx.sampleRate * 3, ctx.sampleRate)
      const data = noise.getChannelData(0)
      for (let i = 0; i < data.length; i++) data[i] = random(-1, 1)
      mixer=createMixer(ctx,master,levels)
      activate()
      for(const name of ['UI_Paper','UI_PageBack','UI_PageForward'])bank.seek(ctx,name,true)
    } catch (error) {
      console.warn('Audio unavailable', error)
      return
    }
  }
  if (ctx.state !== 'running') ctx.resume().catch(() => {})
}

export function installSound(get) {
  bank=soundLibrary(get)
  bank.ready.then(data=>{catalog=data;activate()})
  const toggle = document.querySelector('#sound')
  const slider = document.querySelector('#volume')
  try {
    const saved = JSON.parse(localStorage.getItem('preview.sound'))
    if (saved && saved.volume >= 0 && saved.volume <= 100) {
      volume = Number(saved.volume)
      muted = !!saved.muted
      for(const key of Object.keys(levels)){
        const n=saved.mix?.[key]
        if(key==='headphones'?typeof n==='boolean':Number.isFinite(n)&&n>=0&&n<=100)levels[key]=n
      }
    }
  } catch {} // Storage can be disabled in private windows.
  function update() {
    if (master) master.gain.setTargetAtTime(muted ? 0 : volume / 100, ctx.currentTime, .01)
    toggle.textContent = muted ? 'Sound off' : 'Sound on'
    toggle.setAttribute('aria-pressed', String(!muted))
    slider.value = muted ? 0 : volume
    mixer?.adjust(levels)
    speechVolume()
    try { localStorage.setItem('preview.sound', JSON.stringify({volume,muted,mix:levels})) } catch {}
  }
  const mix=document.querySelector('#soundMix')
  if(mix){
    for(const [key,label] of Object.entries({dialogue:'Dialogue',footsteps:'Footsteps',effects:'Effects',ambience:'Ambience'})){
      const row=document.createElement('label')
      const knob=document.createElement('input'),number=document.createElement('output')
      knob.type='range';knob.min=0;knob.max=100;knob.step=1
      knob.setAttribute('aria-label',label+' volume')
      knob.value=levels[key];number.textContent=knob.value
      knob.oninput=()=>{levels[key]=Number(knob.value);number.textContent=knob.value;update()}
      row.append(label,knob,number)
      mix.append(row)
    }
    const mode=document.createElement('button')
    const updateMode=()=>{
      mode.textContent=levels.headphones?'Headphones':'Speakers'
      mode.setAttribute('aria-label','Audio output, '+mode.textContent)
    }
    mode.onclick=()=>{levels.headphones=!levels.headphones;updateMode();update()}
    updateMode()
    mix.append(mode)
    const reset=document.createElement('button')
    reset.textContent='Reset mix'
    reset.onclick=()=>{
      Object.assign(levels,defaults)
      for(const [i,key] of ['dialogue','footsteps','effects','ambience'].entries()){
        const input=mix.querySelectorAll('input')[i]
        input.value=levels[key]
        input.nextSibling.textContent=input.value
      }
      update();updateMode()
    }
    mix.append(reset)
  }
  function flip() {
    muted = !muted
    if (!volume) volume = 65
    update()
    if (!muted) menuSound('A')
  }
  update()
  toggle.onclick = flip
  slider.oninput = () => {
    volume = Number(slider.value)
    muted = volume === 0
    update()
  }
  slider.onchange = () => menuSound('Right')
  window.addEventListener('pointerdown', unlock, true)
  // Some touch browsers grant audio playback on release.
  window.addEventListener('pointerup', unlock, true)
  window.addEventListener('touchend', unlock, {capture:true,passive:true})
  window.addEventListener('keydown', e => {
    if ((e.ctrlKey && e.code !== 'ControlLeft') || e.altKey || e.metaKey) return
    unlock()
    if (e.code === 'F2') {
      e.preventDefault()
      e.stopImmediatePropagation()
      if (!e.repeat) flip()
    } else if ((e.target===slider||mix?.contains(e.target)) && !e.code.startsWith('Tab')) {
      e.stopImmediatePropagation()
    }
  }, true)
  document.addEventListener('visibilitychange', () => {
    if(document.hidden)reader?.cancel()
    if (!ctx) return
    if (document.hidden) ctx.suspend().catch(() => {})
    else unlock()
  })
  window.addEventListener('pagehide',()=>reader?.cancel())
}

// A short filtered noise burst gives each impact texture. A pitch sweep adds
// the resonance of the surface. Schedule both against the audio clock.
function envelope(source, output, time, duration, level, attack = .003, bus = mixer?.effects??master) {
  const gain = ctx.createGain()
  gain.gain.setValueAtTime(0, time)
  gain.gain.linearRampToValueAtTime(level, time + attack)
  gain.gain.exponentialRampToValueAtTime(.0001, time + duration)
  output.connect(gain).connect(bus)
  source.start(time)
  source.stop(time + duration)
}
function tone(time, from, to, duration, level, bus) {
  const osc = ctx.createOscillator()
  osc.frequency.setValueAtTime(from, time)
  osc.frequency.exponentialRampToValueAtTime(to, time + duration)
  envelope(osc, osc, time, duration, level, .004, bus)
}
function filteredNoise(frequency, type = 'bandpass') {
  const source = ctx.createBufferSource()
  source.buffer = noise
  source.loop = true
  source.playbackRate.value = random(.92, 1.08)
  const filter = ctx.createBiquadFilter()
  filter.type = type
  filter.frequency.value = frequency
  filter.Q.value = .85
  source.connect(filter)
  return {source, filter}
}
function burst(time, frequency, duration, level) {
  const {source, filter} = filteredNoise(frequency)
  envelope(source, filter, time, duration, level)
}

let lastMenu = -1
export function menuSound(key) {
  if (!master || muted || document.hidden) return
  const time = ctx.currentTime
  // A single shortcut can advance several controllers synchronously.
  if (time - lastMenu < .04) return
  lastMenu = time
  const clip=bank?.resident(key==='B'?'UI_PageBack':key==='A'||key==='Start'?'UI_PageForward':'UI_Paper')
  if(clip){
    const source=ctx.createBufferSource(),trim=ctx.createGain()
    source.buffer=clip.buffer
    trim.gain.value=.29*clip.trim
    source.connect(trim).connect(mixer.effects)
    source.onended=()=>{source.disconnect();trim.disconnect()}
    source.start(time)
    return
  }
  if (key === 'B') tone(time, 650, 275, .15, .105)
  else if (key === 'A' || key === 'Start') tone(time, 540, 1050, .16, .115)
  else tone(time, 870, 690, .065, .07)
  burst(time, 3400, .045, .09)
}

export function effect(name,detail) {
  // A sustained source must still receive its release edge while silent.
  if((name==='vision'||name==='sweepMop')&&!detail?.active&&(muted||document.hidden)){
    stage?.effect(name,{...detail,quiet:true})
    return
  }
  if (!master || muted || document.hidden) return
  if(stage?.effect(name,detail))return
  if(name==='door')name=detail.opened?'open':'close'
  const t = ctx.currentTime
  switch (name) {
    case 'open':
    case 'close': {
      const closing = name === 'close'
      const latch = closing ? t + .19 : t
      burst(t, 480, .38, .19)
      burst(latch, 2650, .085, .34)
      burst(latch + .035, 1180, .11, .35)
      tone(latch + .04, closing ? 128 : 195, 65, closing ? .32 : .18, closing ? .32 : .18)
      break
    }
    case 'impact':
      burst(t, 720, .19, .45)
      tone(t, 155, 42, .23, .32)
      break
    case 'shutter':
      burst(t, 4200, .06, .43)
      burst(t + .075, 2100, .12, .45)
      tone(t + .078, 320, 120, .085, .15)
      break
    case 'pickup':
      burst(t, 1400, .22, .24)
      tone(t + .025, 460, 900, .085, .1)
      break
    case 'drop':
      burst(t, 940, .16, .38)
      tone(t, 180, 64, .2, .23)
      burst(t + .105, 1570, .09, .15)
      break
  }
}
