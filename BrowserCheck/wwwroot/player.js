import {speechRenderer} from './speech-source.js'
import {installController} from './controller.js'
import {graphicsButton} from './adaptive-quality.js'
import {showTouchBar} from './touch-menus.js'
import {installTouch} from './touch.js'
import {installSound,menuSound,soundGraph,voiceOptions} from './sound.js'
import {installDialogue,scheduleDialogue,localVoices} from './dialogue.js'
import {mobile} from './device.js'
import {closePanel,presentPanel,preloadPanels,loadingPanel,releasePanels} from './ngui.js'
import {loadSkin,paintSkin,theme} from './skin.js'
import {cafe} from './cafe.js'
import {arcade} from './arcade.js'
import {missions} from './missions.js'
import {optionsPanel} from './options.js'
import {installScreen,readScreen,displayKey} from './browser-screen.js'
import {updateStage} from './stages.js'
import {sideInput} from './side-input.js'
import {isStory,story} from './stories.js'
import {setHint} from './menus.js'
import {campusLandmarks} from './school-places.js'
import { enter } from './world.js'
import {profiles} from './profiles.js'
import {clearPortrait,portraitResponse} from './home-props.js'
let leave, resource, files,panels,cameraProfiles,recovery,preloadSchool
const $ = (q) => document.querySelector(q)
const view = $('#view'),
  bar = $('footer'),
  dialog = $('dialog')
const menu = [
  'New Game / Load Game',
  'Content Checklist',
  'Mission Mode',
  'Sponsors',
  'Settings',
  'Credits',
  'Extras',
  'Exit',
]
const options = [
  'Invincible Raibaru',
  'No case',
  'Transparent fence',
  'Strangling required',
  'Mud required',
  'Craft body bags',
  'Breakable weapons',
]
const seal =
  '<svg class="seal" aria-hidden="true" viewBox="0 0 124 78"><rect x="2" y="2" width="120" height="74" rx="5" fill="#fff6f5" stroke="#d398aa"/><path d="M3 74L62 27L121 74" fill="#fce6e7" stroke="#d398aa"/><path d="M3 5L56 45Q62 50 68 45L121 5" fill="#fffafa" stroke="#d398aa" stroke-width="1.3"/><path d="M62 56C30 36 56 25 62 37C69 25 93 36 62 56" fill="#bf285b"/></svg>'
const call = (name, ...args) => {
  const state=JSON.parse(DotNet.invokeMethod('BrowserCheck', name, ...args))
  if(name==='SchoolSnapshot')saveOptions()
  if(name!=='Dialogue')scheduleDialogue()
  return state
}
let bytes, facts, schoolData, landmarks, cafeData, s, stopped, bindings, timer
function node(tag, parent, text, cls) {
  const e = document.createElement(tag)
  if (cls) e.className = cls
  if (text != null) e.textContent = text
  parent.append(e)
  return e
}
function button(parent, text, action, active, cls) {
  const e = node('button', parent, text, cls)
  if (active !== undefined) e.setAttribute('aria-pressed', !!active)
  e.onclick = () => guard(action)
  return e
}
function guard(fn) {
  try {
    fn()
  } catch (e) {
    stopped = true
    clearTimeout(timer)
    bar.replaceChildren()
    view.replaceChildren()
    heading('Controller paused', 'Compatibility error')
    node('pre', view, String(e).slice(0, 800))
    restartButton()
  }
}
let quickStart=false,calendarKey
const reducedMotion=matchMedia('(prefers-reduced-motion: reduce)')
function settleCalendar(){
  if(s.calendarMotion&&!s.next&&(quickStart||reducedMotion.matches))s=call('Tick','',135,1/30)
}
function tick(key = '', n = 1) {
  // Batches begun in other menus stop when the calendar appears. Only its
  // presentation clock should advance the controller during a transition.
  if(!key&&s?.calendarMotion)return
  s = key&&s.scene==='CalendarScene'?call('Tick',key,1,1/60):call('Tick',key,n,1/30)
  settleCalendar()
}
function playCalendar(){
  let frame,last,elapsed=0
  function step(now){
    if(stopped)return
    if(document.hidden||dialog.open||$('#player').classList.contains('guiLoading')){
      last=undefined
    }else{
      elapsed+=Math.min(100,now-(last??now))*60/1000
      last=now
      const steps=Math.floor(elapsed)
      if(steps){
        elapsed-=steps
        s=call('Tick','',steps,1/60)
        settleCalendar()
        if(!s.calendarMotion||s.next){
          const pending=calendarKey
          render()
          if(pending&&s.scene==='CalendarScene'&&!s.next)bindings[pending]?.()
          return
        }
        // Leave the accessible HTML fallback usable if the panel bank failed.
        if($('#player').classList.contains('guiScene'))showOriginal(s)
      }
    }
    frame=requestAnimationFrame(update)
  }
  const update=now=>guard(()=>step(now))
  frame=requestAnimationFrame(update)
  leave=()=>{cancelAnimationFrame(frame);calendarKey=undefined}
}
// Advance controller time in batches during fades. Idle menus sleep between inputs.
function settle() {
  for (let n = 0; n < 5 && !s.next && !s.calendarMotion && !s.voiced && (!s.ready || s.fading); n++) tick('', 32)
}
function saveOptions(){
  if(s&&!stopped&&!files.unavailable(0))files.save(0,call('Options'))
}
function start(startup = false) {
  // Save newly earned checklist progress before replacing the controller.
  saveOptions()
  clearPortrait()
  clearTimeout(timer)
  stopped = false
  s = call('OpenPacked', bytes, facts, startup ? 'ResolutionScene' : 'NewTitleScene',files.snapshot())
  readScreen(call)
  tick('', 120)
  if (!startup) {
    tick('Start', 60)
    settle()
  }
  render()
}
function send(...keys) {
  if(s.calendarMotion&&!s.next){
    // Remember one early tap while the day moves. Never carry a button
    // through the departure fade into the bedroom.
    if(!s.fading&&keys.length===1)calendarKey??=keys[0]
    return
  }
  if(keys.length)menuSound(keys.at(-1))
  for (const k of keys) {
    if (stopped || s.next) break
    if(s.scene==='NewTitleScene' && s.phase===3 && (k==='A'||k==='Y') && files.unavailable(s.prefix+s.slot))return
    const deleting=s.deleting&&k==='A'?s.prefix+s.slot:null
    const ack=s.congratulations&&k==='A'?s.profile:null
    const phase = s.phase,
      scene = s.scene
    tick(k, 2)
    if(ack&&!s.congratulations)files.acknowledgeDemo(ack)
    displayKey(s,k,call)
    if(deleting && !s.deleting && !s.files[deleting%10-1])files.save(deleting,{})
    if (!s.voiced && (phase !== s.phase || s.fading)) tick('', 90)
    if(s.busy&&!s.voiced)tick('',55)
    if(s.scene==='MissionModeScene'&&!s.voiced&&s.phase!==7)tick('',24)
    if(s.scene==='NewTitleScene'&&s.phase===4)tick('',25)
    const savedOptions=scene==='NewTitleScene'&&phase===6&&s.phase!==6||scene==='ResolutionScene'&&scene!==s.scene
    if(savedOptions||scene==='NewTitleScene'&&phase===4&&s.scene!==scene)saveOptions()
    if (!s.voiced && scene !== 'NewTitleScene' && scene !== 'CalendarScene' && k === 'A') tick('', 60)
    if (scene !== s.scene && ['SenpaiScene','MissionModeScene'].includes(s.scene))
      tick('', 120)
    settle()
  }
  render()
}
function move(n, plus = 'Down', minus = 'Up') {
  return Array(Math.abs(n)).fill(n > 0 ? plus : minus)
}
function heading(text, sub) {
  node('div', view, sub, 'overline')
  node('h2', view, text)
}
function restartButton() {
  button(view, 'Return to title', () => start(), undefined, 'primary')
  hint('A', 'Restart', () => start())
}
const keyNames = {
  Up: '↑',
  Down: '↓',
  Left: '←',
  Right: '→',
  A: 'E',
  B: 'Q',
  X: 'F',
  Y: 'R',
  LB: 'Shift',
  Start: 'Enter',
  Portrait: 'P',
}
function hint(key, label, action = () => send(key)) {
  bindings[key] = action
  const b = button(bar, null, action)
  b.dataset.action=key
  node('kbd', b, keyNames[key])
  if (label) node('span', b, label)
  else b.setAttribute('aria-label', key)
  return b
}
function arrows(keys) {
  for (const key of keys.split(' ')) hint(key, '')
}
function stack(names, index, action, secondary = []) {
  const parent = node('div', view, null, 'stack')
  names.forEach((name, i) => {
    const b = button(parent, name, () => action(i), index === i)
    if (secondary[i]) node('small', b, secondary[i])
  })
}
function saveFiles(era) {
  const group = node('section', view, null, 'nativeFiles')
  const title = node('h2', group, theme.saveTitle)
  node('span', title, era)
  for (const [i, file] of s.files.entries()) {
    const slot = i + 1
    const unavailable = files.unavailable(s.prefix + slot)
    const label = unavailable ? 'Unavailable' : file ? 'Week ' + file.week + ', ' + file.day : theme.emptyTitle
    const row = button(group, null, () => send(...move(slot - s.slot), 'A'), slot === s.slot)
    row.setAttribute('aria-label', 'File ' + slot + ' ' + label)
    node('span', row, 'File ' + slot)
    node('span', row, label)
    if (unavailable) row.setAttribute('aria-disabled', 'true')
  }
  arrows('Up Down')
  const file = s.files[s.slot - 1]
  if (files.unavailable(s.prefix + s.slot)) {
    node('p', group, 'This file cannot be loaded. Your save is preserved.')
    hint('B', 'Back')
    return
  }
  hint('A', file ? 'Load game' : 'New game')
  hint('B', 'Back')
  hint('X', file ? 'Delete' : 'Challenges')
  if (!file) {
    hint('Y', 'Week select')
    if (s.era) hint('LB', 'Custom mode')
    return
  }

  const info = node('div', group, null, 'fileDetails')
  info.id = 'saveDetails'
  info.hidden = true
  const line = (...stats) => {
    const row = node('div', info)
    for (const [name, value] of stats) {
      const stat = node('span', row, name + ' ')
      node('b', stat, value)
    }
  }
  line(['Rival', file.rival || '?????'], ['Club', file.club])
  line(['Reputation', Number(file.rep.toFixed(2))], ['Friends', file.friends], ['Mood', file.mood])
  line(['Kills', file.kills], ['Alerts', file.alerts], ['Money', '$' + file.money.toFixed(2)])
  const toggle = hint('Y', 'Details', () => {
    info.hidden = !info.hidden
    toggle.setAttribute('aria-expanded', String(!info.hidden))
  })
  toggle.setAttribute('aria-controls', info.id)
  toggle.setAttribute('aria-expanded', 'false')
}
function boundary(name, info) {
  view.insertAdjacentHTML('beforeend', seal)
  heading(name, 'Yandere Simulator')
  node('p', view, info)
  restartButton()
}
function render(){
  settleCalendar()
  closePanel()
  if(mobile)releasePanels(s.scene)
  renderScene()
  showTouchBar(view,s,bar)
  paintSkin({s,view,bar})
  if(!isStory(s)&&!s.arcade&&!s.side)showOriginal(s)
  if(s.calendarMotion&&!s.next)playCalendar()
  if(s.scene==='SchoolScene'&&!s.arcade&&!s.next)loadingPanel(view,panels?.LoadingScene,call,resource)
  if(mobile)return
  if(s.scene==='HomeScene'&&panels?.LoadingScene)preloadPanels(resource,'LoadingScene')
  if(s.scene==='NewTitleScene'&&s.phase===1&&panels?.NewTitleScene)preloadPanels(resource,'NewTitleScene/Files')
  if(s.scene==='NewTitleScene'&&s.phase===3&&panels?.SenpaiScene)preloadPanels(resource,'SenpaiScene','CalendarScene')
}
function showOriginal(state,commands=send,controls=bindings){
  presentPanel({s:state,view,bar,get:resource,call,bindings:controls,send:commands,guard,definition:panels?.[state.storyPanel??state.scene]})
}
function renderScene() {
  leave?.()
  leave = null
  $('#player').classList.remove('inWorld','cafeWorld')
  view.classList.remove('scope')
  view.tabIndex = -1
  view.focus({ preventScroll: true })
  clearTimeout(timer)
  view.replaceChildren()
  bar.replaceChildren()
  bindings = {}
  $('#player').classList.toggle('vintage', !!s.era)
  view.dataset.scene = s.scene
  view.dataset.phase = s.phase
  view.dataset.next = s.next
  updateStage(s,resource)
  if (s.next) {
    return s.next === 'Exit'
      ? boundary(
          'Session ended',
          'The game requested Exit. You can close this tab.',
        )
      : boundary(
          s.next,
          'The game requested this scene. Browser support currently ends here. No save file was written.',
        )
  }
  if(s.side){
    leave=sideInput({s,view,get:resource,call,guard,dialog,files,showOriginal,advance:state=>{
      s=state
      if(!s.next&&s.scene==='NewTitleScene'){tick('',120);tick('Start',60);settle()}
      if(!s.next&&s.scene==='LoadingScene')tick('',135)
      render()
    }})
    return
  }
  if(s.arcade){
    $('#player').classList.add('inWorld','cafeWorld')
    leave=arcade({s,view,bar,dialog,call,get:resource,panels:panels[s.scene],guard,advance:state=>{
      s=state
      if(s.scene==='NewTitleScene'){tick('',120);tick('Start',60);settle()}
      render()
    }})
    return
  }
  if(['MaidMenuScene','MaidGameScene'].includes(s.scene)){
    $('#player').classList.add('inWorld','cafeWorld')
    leave=cafe({s,view,bar,dialog,call,get:resource,metadata:cafeData,guard,advance:state=>{
      s=state
      render()
    }})
    return
  }
  if(isStory(s)){
    leave=story({s,view,bar,hint,showOriginal,node,call,button,guard,dialog,get:resource,resetKeys:()=>{bindings={}},advance:state=>{
      s=state
      if(!s.next&&s.scene==='NewTitleScene'){tick('',120);tick('Start',60);settle()}
      if(!s.next&&!s.voiced&&['LoadingScene','PhoneScene','EightiesCutsceneScene'].includes(s.scene))tick('',110)
      render()
    }})
    return
  }
  if(s.scene==='DiscordScene'){
    hint('B','Back',()=>send('q'))
    return
  }
  if(s.scene==='MissionModeScene'){
    leave=missions({s,view,heading,stack,move,send,arrows,hint,button,node,call,
      get:resource,showOriginal,guard,dialog,advance:state=>{
        s=state
        if(s.scene==='NewTitleScene')settle()
        render()
      }})
    return
  }
  if (s.scene === 'ResolutionScene') {
    heading('Display settings', 'Startup preview')
    stack(
      ['Resolution', 'Full screen', 'Quality', 'Continue'],
      s.id - 1,
      (i) => send(...move(i + 1 - s.id), i === 3 ? 'A' : 'Right'),
      [s.resolution, s.fullscreen ? 'On' : 'Off', s.quality],
    )
    node('p', view, 'Resolution limits the 3D view to the selected size. Full screen requires browser permission.')
    arrows('Up Down Left Right')
    hint('A', 'Confirm', () => send(...move(4 - s.id), 'A'))
    return
  }
  if (['HomeScene','SchoolScene','StreetScene'].includes(s.scene)) {
    $('#player').classList.add('inWorld')
    const hud = node('aside', view, null, 'hud')
    if (s.scene !== 'SchoolScene') {
      const checkpoint=s.scene==='HomeScene'&&call('Checkpoint')
      if(checkpoint){files.save(checkpoint.id,checkpoint.values);saveOptions()}
      node('strong', hud, s.hour)
      node('div', hud, s.weekday)
      node('div', hud, s.scene==='HomeScene'?'AT HOME':'SHOPPING STREET')
      node('div', hud, s.money)
    } else node('div', hud, 'SCHOOL')
    const help = text => setHint(node('span', bar), text)
    help('WASD    Move')
    help(s.scene==='SchoolScene'?'Mouse    Look, click to lock':'Arrows    Look or drag')
    help('Shift    Run')
    help('V    Switch view')
    if(s.scene!=='StreetScene'){
      help(s.era?'Enter    Notepad':'Enter    Phone')
      help('Esc    Return to title')
    }
    if(s.scene==='SchoolScene'){
      help('Hold E    Talk or interact')
      help('WASD    Choose a direction, E confirm, Q back')
      help('H    Greet    J    Tease    K    Compliment    U    Wave')
      help('Ctrl    Tap to giggle, hold for vision')
      help('C    Crouch, hold to crawl')
      help('Tab    Weapon wheel')
      help('1    Empty hands')
      help('2 3    Equip, hold to drop')
      help('4 5 6    Case, mask and bookbag')
      help('T    Trail, hold for destinations')
      help('Space    Map, F and R change floors')
      help('Hold right mouse to aim, left click to take a photo')
    }
    if (s.scene === 'HomeScene')
      help(s.night?'E    Sleep by the bed':'E    Leave by the door')
    leave = enter({
      host: view,
      scene: s.scene,
      settings: {...schoolData,landmarks:landmarks[s.era?1:0]},
      cameraProfile: cameraProfiles?.[s.scene],
      definition: panels?.[s.scene],
      schoolStore: files.school,photoStore: files.photos,saveProfile:files.save,recovery,preloadSchool,
      prefs: Object.fromEntries(Object.entries(call('Options')).map(([k,v])=>[k.slice(10),v])),
      get: resource,
      call,
      bar,
      dialog,
      night:!!s.night,
      classic:!!s.era,
      uniforms:s.uniforms,customHero:s.customHero,mission:s.mission,shops:s.shops,homeSlot:s.homeSlot,
      transition: (state) => guard(()=>{
        s=state
        if(s.scene==='NewTitleScene'&&!s.next){start();return}
        if(s.scene==='MissionModeScene'&&!s.next){tick('',160);if(s.phase<2)tick('',120);settle()}
        render()
      }),
      retry:()=>guard(render),
      title:()=>guard(()=>start()),
    })
    return
  }
  if (s.scene === 'CalendarScene') {
    const days = [
      'Sunday',
      'Monday',
      'Tuesday',
      'Wednesday',
      'Thursday',
      'Friday',
      'Saturday',
    ]
    if(s.resetError||s.resetConfirmation){
      heading(s.resetError?'Week unavailable':'Reset save?',s.week)
      hint('B','Back')
      if(s.resetConfirmation)hint('A','Confirm')
      return
    }
    if(s.stats||s.reset){
      heading(s.stats?'Stats':'Reset Week',s.week)
      if(s.reset){hint('A','Reset week');hint('X','Reset game')}
      hint('B','Back')
      return
    }
    if(s.won){
      heading('Rival eliminated',s.week)
      node('p',view,'You can skip the remaining school days this week or keep attending class.')
      button(view,'Continue',()=>send('A'),undefined,'primary')
      hint('A','Continue')
      return
    }
    if(s.confirmSkip){
      heading('Skip '+days[s.day]+'?',s.week)
      node('p',view,s.clubWarning?'You could be dismissed from your club if you miss its activities.':s.day>0&&s.day<6?'You’ll receive 10 study points for this school day.':'The calendar will move to the next day.')
      stack(['Skip day','Go back'],0,i=>send(i?'B':'A'))
      hint('A','Skip day')
      hint('B','Back')
      return
    }
    heading(days[s.day], s.week)
    const week = node('div', view, null, 'week')
    s.dates.forEach((day, i) => {
      const cell = node('div', week, null, i === s.day ? 'today' : '')
      node('span', cell, days[i].slice(0, 3))
      node('strong', cell, day)
    })
    button(view, 'Continue', () => send('A'), undefined, 'primary')
    hint('A', 'Continue')
    if(s.skipDay)hint('Y','Skip day')
    hint('X','Stats')
    hint('B','Reset week')
    return
  }
  if (s.scene === 'SenpaiScene') {
    const names = [
      'Skin tone',
      'Hairstyle',
      'Hair color',
      'Eye color',
      'Eyewear',
      'Facial hair',
      'Male uniform',
      'Female uniform',
    ]
    const values = s.custom.map((v, i) =>
      [4, 5].includes(i) && v === 0 ? 'None' : String(v),
    )
    values[2] = s.hair
    values[3] = s.eyes
    if (s.confirm) {
      heading(s.quick ? 'Skip to calendar?' : 'Skip customization?', 'New game')
      stack(['Continue', 'Cancel'], 0, (i) => send(i ? 'B' : 'A'))
      hint('A', 'Continue')
      hint('B', 'Cancel')
    } else if (s.phase === 1) {
      heading('Senpai', 'New game')
      stack(['Customize', 'Skip customization', 'Quick start'], 0, (i) =>
        send(['A', 'X', 'Y'][i]),
      )
      hint('B', 'Female')
      hint('A', 'Customize')
      hint('X', 'Skip')
      hint('Y', 'Quick start')
    } else if (s.phase === 3 || s.phase === 7) {
      const uniforms = s.phase === 7
      heading(uniforms ? 'Uniforms' : 'Appearance', 'Customization')
      const section = (a) => (uniforms ? a.slice(6) : a.slice(0, 6))
      stack(
        section(names),
        s.selected - 1,
        (i) => send(...move(i + 1 - s.selected), 'Right'),
        section(values),
      )
      arrows('Up Down Left Right')
      hint('A', 'Continue')
    } else if (s.phase === 5 || s.phase === 9) {
      heading(
        s.phase === 5 ? 'Confirm appearance?' : 'Confirm uniforms?',
        'Customization',
      )
      stack(['Confirm', 'Change settings', 'Quick start'], 0, (i) =>
        send(['A', 'B', 'Y'][i]),
      )
      hint('A', 'Confirm')
      hint('B', 'Back')
      hint('Y', 'Quick start')
    } else {
      heading('Changing scenes', 'New game')
      timer = setTimeout(
        () =>
          guard(() => {
            tick('', 90)
            render()
          }),
        400,
      )
    }
    return
  }
  if (s.scene !== 'NewTitleScene') {
    const title = {
      DisclaimerScene: 'Disclaimer',
      YouTubeWarningScene: 'Video warning',
      WelcomeScene: 'Welcome',
      SponsorScene: 'Sponsors',
    }
    heading(title[s.scene] || s.scene, 'Startup preview')
    node(
      'p',
      view,
      'The original controller is running. Artwork and audio are unavailable.',
    )
    button(view, 'Continue', () => send('A'), undefined, 'primary')
    hint('A', 'Continue')
    timer = setTimeout(
      () =>
        guard(() => {
          tick('', 90)
          settle()
          render()
        }),
      1400,
    )
    return
  }
  const era = s.era ? '1989' : '2026'
  if (s.phase === 0 || s.phase === 1) {
    if (s.phase === 0) {
      if(s.congratulations){
        const label=s.prompts?.[0]||'Continue'
        button(view,label,()=>send('A'),undefined,'primary')
        hint('A',label)
        return
      }
      button(view, 'Press Enter', () => send('Start'), undefined, 'primary')
      hint('Start', 'Start')
      bindings.A = bindings.Start
      return
    }
    const group = node('div', view, null, 'eras')
    for (let i = 0; i < 2; i++) {
      const active = i === s.era
      const b = button(
        group,
        null,
        () => (active ? send('A') : send(i ? 'Right' : 'Left', 'A')),
        active,
      )
      const name = i ? 'Ryoba Aishi' : 'Ayano Aishi'
      const year = i ? '1989' : '2026'
      b.setAttribute('aria-label', year + ' / ' + name)
      const lead = node('div', b)
      node('i', lead, 'Play as ')
      node('span', lead, name)
      node('i', lead, ' in the year ')
      node('small', lead, year)
      node('i', lead, '.')
      node('div', b, i
        ? 'This mode is complete, and features ten rivals to eliminate.'
        : 'This mode is still in development, and features two rivals to eliminate.', 'modeDescription')
    }
    arrows('Left Right')
    hint('A', 'Confirm')
    return
  }
  if (s.phase === 2) {
    stack(menu, s.selection - 1, (i) => send(...move(i + 1 - s.selection), 'A'))
    arrows('Up Down')
    hint('A', 'Select')
    hint('B', 'Back')
    return
  }
  if (s.phase === 3) {
    if (s.challenge) {
      heading('Challenges', era)
      const grid = node('div', view, null, 'grid')
      s.challengeNames.slice(1, 9).forEach((name, i) => {
        const old = s.challengeId - 1
        button(
          grid,
          (s.checks[i + 1] ? '✓ ' : '') + name,
          () =>
            send(
              ...move((i >> 2) - (old >> 2)),
              ...move((i % 4) - (old % 4), 'Right', 'Left'),
              'A',
            ),
          s.challengeId === i + 1,
        )
      })
      arrows('Up Down Left Right')
      hint('A', 'Toggle')
      hint('B', 'Back')
    } else if(s.deleting){
      heading('Delete file '+s.slot+'?',era)
      node('p',view,'This removes the browser checkpoint for this file.')
      button(view,'Keep file',()=>send('B'),undefined,'primary')
      hint('B','Keep file')
      hint('A','Confirm delete')
    } else if (s.newGame) {
      heading('Start a new game?', era + ' / File ' + s.slot)
      stack(['Use default difficulty', 'Change difficulty'], 0, (i) =>
        send(i ? 'B' : 'A'),
      )
      hint('A', 'Start')
      hint('B', 'Change difficulty')
    } else if (s.difficulty) {
      const limit = Math.max(1, s.limit)
      heading('Difficulty', s.rating)
      stack(
        options.slice(limit - 1),
        s.difficultyId - limit,
        (i) => send(...move(i + limit - s.difficultyId), 'Right'),
        s.toggles.slice(limit).map((x) => (x ? 'On' : 'Off')),
      )
      arrows('Up Down Left Right')
      hint('A', 'Start')
      hint('B', 'Back')
    } else {
      saveFiles(era)
    }
    return
  }
  if(s.phase===6||s.phase===7){
    optionsPanel({s,heading,stack,send,hint,move,arrows,node,view,button})
    return
  }
  if (s.phase === 4) {
    heading('Content Checklist', era)
    node('p', view, s.item + ' / ' + (s.itemNames.length - 1))
    node('h3', view, s.itemNames[s.item] || '—')
    hint('A','View image')
    if(!s.zoom)hint('X','Reset progress')
    arrows('Up Down Left Right')
    hint('B', 'Back')
    return
  }
  if (s.phase === 5) {
    heading('Sponsors', era)
    node(
      'p',
      view,
      'Row ' +
        (s.row + 1) +
        ' of ' +
        s.rows +
        ', column ' +
        (s.column + 1) +
        ' of ' +
        s.columns,
    )
    node('p', view, 'Sponsor media and external links are disabled.')
    arrows('Up Down Left Right')
    hint('B', 'Back')
    return
  }
  boundary(
    menu[s.selection - 1],
    'This panel is not connected to the browser yet.',
  )
}
export async function launch(token,addons={}) {
  installSound(get)
  installController()
  installTouch()
  graphicsButton($('#graphicsMode'))
  resource = get
  installDialogue(get,()=>call('Dialogue'),soundGraph,speechRenderer(token))
  async function get(name, signal) {
    if(name==='portrait/Live/1'){
      const live=portraitResponse()
      if(live)return live
      name='portrait/2026/1'
    }
    if(name.startsWith('portrait/')){
      const photo=files?.portrait(name)
      if(photo)return photo
      name=name.replace('/Custom/','/1989/')
    }
    const r = await fetch('/runtime/' + name, {
      headers: { 'X-Session': token },
      signal,
    })
    if (!r.ok)
      throw new Error('Session unavailable. Reopen Play Browser.command.')
    return r
  }
  const branch = await (await fetch('blossom.svg')).text()
  const garden = $('#garden')
  garden.innerHTML = branch + branch.replaceAll('sakura', 'sakura2')
  for (let i = 1; i <= 34; i++) {
    if (Math.abs(((i * 37) % 100) - 50) < 18) continue
    const petal = node('i', garden)
    petal.style.cssText =
      'left:' +
      ((i * 37) % 100) +
      '%;top:' +
      ((i * i * 17 + 11 * i) % 100) +
      '%;transform:rotate(' +
      i * 101 +
      'deg) scale(' +
      (0.35 + (i % 6) / 8) +
      ')'
  }
  await Promise.all([
    loadSkin(get),
    profiles(token,get).then(f=>files=f),
    get('assembly').then(r=>r.arrayBuffer()).then(b=>bytes=new Uint8Array(b)),
    get('scene').then(r=>r.arrayBuffer()).then(b=>facts=new Uint8Array(b))
  ])
  const metadata=JSON.parse(new TextDecoder().decode(facts))
  schoolData=metadata.school
  for(const [id,prop] of Object.entries(schoolData?.props??{})){
    const record=metadata.data?.SchoolScene?.[id]
    if(record?.type==='WeaponScript')prop.sprite=record.fields.SpriteName
  }
  landmarks=[campusLandmarks(metadata,false),campusLandmarks(metadata,true)]
  cafeData=metadata.cafe
  voiceOptions(metadata.localVoices,localVoices,metadata.cloudVoices,metadata.preparedVoices)
  panels=metadata.panels
  cameraProfiles=metadata.cameraProfiles
  installScreen(call,()=>guard(()=>{
    if(!stopped&&(s?.scene==='ResolutionScene'||s?.scene==='NewTitleScene'&&s.phase===6)){
      tick('',2)
      render()
    }
  }))
  $('#walk').onclick = () =>
    guard(() => {
      quickStart=true
      try{
        start()
        if(s.congratulations)return
        send('A','A')
        if(s.files?.[0]){
          send('A')
          if(s.scene==='CalendarScene')send('A')
        }else send('A','A','Y','A','A')
      }finally{quickStart=false}
    })
  $('#startup').onclick = () => guard(() => start(true))
  const minimap=$('#minimap')
  if(minimap){
    const show=enabled=>{
      minimap.setAttribute('aria-pressed',String(enabled))
      minimap.textContent=enabled?'Minimap on':'Minimap off'
    }
    try{show(localStorage.getItem('preview.minimap')!=='off')}catch{}
    minimap.onclick=()=>{
      const enabled=minimap.getAttribute('aria-pressed')!=='true'
      show(enabled)
      try{localStorage.setItem('preview.minimap',enabled?'on':'off')}catch{}
    }
  }
  preloadSchool=addons.preloadSchool
  recovery=addons.installSaves?.({files,call,scene:()=>s?.scene,refresh:()=>guard(()=>start()),dialog})
  const toggle=$('#tools'),tools=$('#toolmenu')
  if(toggle){
    const menu=open=>{
      tools.hidden=!open
      toggle.setAttribute('aria-expanded',String(open))
    }
    toggle.onclick=()=>menu(tools.hidden)
    document.addEventListener('click',e=>{
      if(toggle.contains(e.target)||e.target.closest?.('#mixer,#volume,#sound,#minimap,#touchToggle,#graphicsMode'))return
      menu(false)
    })
  }
  $('#restart').onclick = () => guard(() => start())
  $('#inspect').onclick = () => {
    const t = call('Trace')
    $('dialog pre').textContent = [
      ...t.route,
      s.next,
      '',
      s.controller,
      '',
      'Executed methods',
      ...Object.entries(t.visits).map(([k, v]) => k + '  × ' + v),
      '',
      'Skipped or isolated calls',
      ...t.skipped,
    ].join('\n')
    dialog.showModal()
  }
  window.addEventListener('keydown', (e) => {
    if (e.code === 'Enter' && e.target.matches('button:focus-visible')) return
    if (dialog.open || e.altKey || e.metaKey || e.ctrlKey&&e.code!=='ControlLeft' || e.repeat) return
    if(e.code==='F1'){
      e.preventDefault()
      $('#player').classList.toggle('showHelp')
      return
    }
    const k = {
      KeyW:'Up',KeyS:'Down',KeyD:'Right',KeyA:'Left',
      ArrowUp: 'Up',
      ArrowDown: 'Down',
      ArrowRight: 'Right',
      ArrowLeft: 'Left',
      KeyE: 'A',
      KeyQ: 'B',
      Escape: 'B',
      KeyF: 'X',
      KeyR: 'Y',
      KeyP: 'Portrait',
      ShiftLeft: 'LB',
      ControlLeft:'RB',KeyC:'RS',Space:'Back',
      Enter: bindings.Start ? 'Start' : 'A',
    }[e.code]
    if (bindings[k]) {
      e.preventDefault()
      guard(bindings[k])
    }
  })
  // Only active wall-clock time counts. Controller ticks can skip entire fades.
  let stamp=performance.now(),played=0
  function account(flush=false){
    const now=performance.now()
    if(!document.hidden&&!stopped&&s)played+=Math.min(30,(now-stamp)/1000)
    stamp=now
    if(s&&!stopped&&played>=(flush?1:60)&&!files.unavailable(0)){
      const seconds=Math.floor(played)
      played-=seconds
      call('Played',seconds)
      saveOptions()
      if(s.scene==='NewTitleScene'&&s.phase===4)render()
    }else if(flush)saveOptions()
  }
  window.setInterval(()=>account(),15000)
  document.addEventListener('visibilitychange',()=>account(true))
  if (new URLSearchParams(location.search).has('play')) $('#walk').click()
  else guard(() => start())
}
