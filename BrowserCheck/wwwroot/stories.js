import {showTouchBar} from './touch-menus.js'
import {holdStorySpeech,waitingForStorySpeech} from './dialogue.js'
import {sendDurations} from './story-stage.js'
import {updateStage,awaitingStage} from './stages.js'
import {liveStoryPanel} from './story-panel.js'
// Presentation of the running story controllers. All text, choices, timing
// and destination scenes are produced by the local assembly.
const timedScenes=['IntroScene','GenocideScene','BusStopScene','PostCreditsScene','PostAmaiScene','LivingRoomScene','ThanksForPlayingScene']
const scenes=new Set([...timedScenes,'LifeNoteScene','YancordScene','LoadingScene','DisclaimerScene','YouTubeWarningScene','RivalRejectionProgressScene','WeekLimitScene','SuicideScene','OsanaJokeScene','FunScene','VeryFunScene','FunGameOverScene','NoAnimationWarningScene','OsanaWarningScene','CourtroomScene','ConfessionScene','AbductionScene','TrueEndingScene','VisualNovelScene','EightiesCutsceneScene','WalkToSchoolScene','KokonaTutorialScene','PhoneScene','NewIntroScene','WeekSelectScene','CreditsScene'])
export const isStory=s=>scenes.has(s.scene)||s.controller==='SundayRivalCutsceneScript'||s.controller==='EightiesEndCutsceneScript'||s.phone
const plain=value=>String(value??'').replace(/\[(?:[\da-f]{6,8}|[-biu]|\/[biu])\]/gi,'').trim()
export function story({s,view,bar,hint,showOriginal,button,node,call,get,guard,advance,dialog,resetKeys}) {
  let stopped=false, task=0, last=performance.now(), carry=0
  const abort=new AbortController()
  const media=new Map()
  const {scene}=s
  let heldSpeech=false
  function paused(){
    const blocked=dialog.open||document.hidden||awaitingStage()||!!document.querySelector('#player.guiLoading')
    const hold=!!s.voiced&&blocked
    if(hold!==heldSpeech)holdStorySpeech(heldSpeech=hold)
    return blocked||(s.voiced&&waitingForStorySpeech())
  }
  document.addEventListener('visibilitychange',paused,{signal:abort.signal})
  const gallery=scene==='ThanksForPlayingScene'
  if(scene==='SuicideScene')document.querySelector('#player').classList.add('guiScene')
  const pressed=new Set()
  if(gallery||scene==='TrueEndingScene'){
    const signal=abort.signal
    window.addEventListener('keydown',e=>{
      if(dialog.open||e.ctrlKey||e.altKey||e.metaKey)return
      if(!gallery&&s.controller!=='TimelineScript')return
      if(!/^Key[WASD]$|^Arrow|^Shift/.test(e.code))return
      e.preventDefault()
      pressed.add(e.code)
    },{signal})
    window.addEventListener('keyup',e=>pressed.delete(e.code),{signal})
    window.addEventListener('blur',()=>pressed.clear(),{signal})
  }
  function walkGallery(steps){
    const held=(a,b)=>Number(pressed.has(a)||pressed.has(b))
    const h=held('KeyD','ArrowRight')-held('KeyA','ArrowLeft')
    const v=held('KeyW','ArrowUp')-held('KeyS','ArrowDown')
    return call('GalleryInput',h,v,!!held('ShiftLeft','ShiftRight'),steps)
  }
  const instances=scene==='NewIntroScene'?call('StoryInstances'):null
  const frame=node('div',view,null,'story')
  frame.dataset.kind=scene
  const art=node('img',frame,null,'storyImage')
  art.alt=''
  art.hidden=true
  const stage=node('div',frame,null,'storyBody')
  const waiting=node('div',frame,null,'preparing')
  waiting.hidden=!awaitingStage()
  const urls=[]
  function picture(ref){
    if(liveStoryPanel(s))return
    if((art.dataset.ref||'')===(ref||''))return
    art.dataset.ref=ref||''
    if(!ref){ art.hidden=true;return }
    if(!media.has(ref))media.set(ref,get('art/'+scene+'/'+ref,abort.signal)
      .then(res=>res.blob()).then(blob=>{
        if(stopped)return
        const url=URL.createObjectURL(blob)
        urls.push(url)
        return url
      }))
    media.get(ref).then(url=>{
      if(stopped||art.dataset.ref!==ref||!url)return
      art.src=url
      art.hidden=false
    }).catch(e=>{if(!stopped)console.warn(e.message)})
  }
  let signature
  const response=(key,steps=2)=>()=>{
    if(stopped)return
    const hold=key==='X' && !s.phone && (s.controller==='EightiesEndCutsceneScript'||[...timedScenes,'KokonaTutorialScene','NewIntroScene','HomeScene'].includes(scene))
    next(hold?call('Hold',key,70):call('Tick',key,s.voiced?1:steps,1/30),true)
  }
  if(s.anyButton||s.controller==='DisclaimerScript'||scene==='FunScene'||scene==='VeryFunScene'||scene==='OsanaJokeScene'){
    window.addEventListener('keydown',e=>{
      if(dialog.open||e.ctrlKey||e.altKey||e.metaKey||e.repeat||e.defaultPrevented||stopped)return
      if(s.controller==='DisclaimerScript'&&e.code==='Escape'){
        e.preventDefault()
        if(s.ready)response('27')()
        return
      }
      if(s.anyButton||scene==='OsanaJokeScene'){
        if(s.ready)response('A')()
      }else if(e.key===','||e.key==='.')response(e.key)()
    },{signal:abort.signal})
  }
  const action=(key,text,steps)=>hint(key,text,response(key,steps))
  function choice(key,text,active=false){
    button(stage,text,response(key),active,'primary')
  }
  function weekKeys(...keys){
    let state=s
    for(const key of keys)state=call('Tick',key,2,1/30)
    next(state,true)
  }
  function next(state,pressed){
    if(stopped)return
    s=state
    const end=()=>s.scene!==scene||s.next||!isStory(s)
    if(!end()&&pressed&&!s.voiced){
      if(scene==='WeekSelectScene')s=call('Tick','',26,1/30)
      // Step past opaque fades, never past another interactive prompt.
      for(let i=0;i<6&&!end()&&(s.fading||(scene==='EightiesCutsceneScene'&&!s.ready));i++)s=call('Tick','',30,1/30)
    }
    if(end()){
      stopped=true
      advance(s)
      return
    }
    if(instances)s.instances=instances
    updateStage(s,get)
    view.dataset.phase=s.phase
    view.dataset.line=s.id
    view.dataset.chapter=s.chapter??''
    const sig=[s.controller,Array.isArray(s.lines)?s.lines.join():s.lines,s.phase,s.id,s.chapter,s.speech,s.line,s.speaker,s.ready,s.canSkip,s.confirmSkip,s.choice,s.phone,s.messages?.length,s.installing,s.rows?.length,s.logo,s.shadow,s.picture].join('|')
    const changed=pressed||sig!==signature
    if(changed){signature=sig;paint();showTouchBar(view,s,bar)}
    if(changed||liveStoryPanel(s))showOriginal(s,scene==='WeekSelectScene'?weekKeys:undefined)
    waiting.hidden=!awaitingStage()
    paused()
  }
  function paint(){
    resetKeys()
    bar.replaceChildren()
    const caption=(line,source)=>{
      if(source)node('div',stage,plain(source),'speaker')
      node('div',stage,plain(line),'line')
    }
    if(scene!=='CreditsScene')stage.replaceChildren()
    if(scene==='YancordScene'){
      action('A','Continue',2)
      action('B',s.choice?'Reply':'Back',2)
      action('Y','Reply',2)
      action('X','Reply',2)
      return
    }
    if(scene==='LifeNoteScene'){action('A','Continue',2);return}
    if(scene==='SuicideScene'||scene==='LoadingScene')return
    if(scene==='GenocideScene'){
      if(s.ready)action('A','Continue',4)
      if(s.canSkip)action('X','Skip scene')
      return
    }
    if(scene==='IntroScene'){action('X','Skip');return}
    if(scene==='OsanaJokeScene'){
      if(!s.advanced)action('X','Continue')
      if(s.ready)action('A','Return')
      return
    }
    if(['DisclaimerScene','YouTubeWarningScene','RivalRejectionProgressScene','WeekLimitScene','NoAnimationWarningScene','FunScene','VeryFunScene','FunGameOverScene'].includes(scene)){
      if(s.ready)action('A','Continue')
      return
    }
    if(scene==='OsanaWarningScene'){action('A','Continue',36);return}
    if(scene==='VisualNovelScene'&&s.choice)action('B','Choose')
    if(scene==='LivingRoomScene'){
      if(s.choice){
        action('A','Serve normal tea')
        action('B','Serve drugged tea')
      }else if(s.phase===1||s.phase===101)action('A','Continue')
      else if(s.phase>=4&&s.phase<100)action('X','Skip')
      return
    }
    if(scene==='CourtroomScene'){
      const verdict=s.phase>=70
      if(s.phase>=72)picture(s.picture)
      const trial=s.phase===67||s.phase===68
      caption(s.line||'',verdict?(s.innocent?'Not guilty':'Guilty'):trial?'Evidence '+s.id+' of 28':'Courtroom')
      if(trial||verdict){
        const summary=node('div',stage,null,'courtTotals')
        node('span',summary,'Guilt   '+s.guilt)
        node('span',summary,'Innocence   '+s.innocence)
        if(s.phase>=72)node('strong',summary,'Score   '+s.score)
      }
      if(s.ready&&(s.phase<66||[67,69,70,73].includes(s.phase)))action('A','Continue',12)
      if(s.phase<66)action('X','Skip opening statement',36)
      return
    }
    if(s.controller==='TimelineScript'){
      frame.dataset.kind='Timeline'
      action('Down','Faster')
      action('Up','Slower')
      return
    }
    if(scene==='ConfessionScene'){
      frame.dataset.kind='Confession'
      for(const text of s.lines)if(plain(text))caption(text)
      if(s.ready)action('A','Continue',10)
      return
    }
    if(s.controller==='EightiesEndCutsceneScript'||['TrueEndingScene','AbductionScene'].includes(scene)){
      caption(s.line,s.controller==='EightiesEndCutsceneScript'?'Akademi':scene==='AbductionScene'?'Returning to school':null)
      if(scene==='TrueEndingScene')action('A','Continue',5)
      if(s.controller==='EightiesEndCutsceneScript')action('X','Skip scene')
      return
    }
    if(scene==='WeekSelectScene'){
      if(s.confirm){
        caption('Start at week '+s.week+'?',s.era?'1989':'2026')
        choice('A','Start',true)
        choice('B','Go back')
        action('A','Start')
        action('B','Back')
        return
      }
      const editing=s.mode!=='week'
      node('h2',stage,editing?'Week '+s.week:'Choose a starting week')
      if(!editing){
        const tray=node('div',stage,null,'weekPicker')
        for(let i=1;i<=10;i++){
          const disabled=!s.era&&i>2
          const b=button(tray,'Week '+i,()=>{
            if(i===s.week)return response('A')()
            let result=s
            if((i>5)!==(s.week>5))result=call('Tick','Down',2,1/30)
            for(let j=0;j<5&&i!==result.week;j++)result=call('Tick',i>result.week?'Right':'Left',2,1/30)
            next(result,true)
          },i===s.week)
          b.disabled=disabled
          if(disabled)node('small',b,'Unavailable')
        }
      }else{
        const table=node('div',stage,null,'weekHistory')
        s.labels.forEach((text,col)=>{
          const list=node('div',table)
          let entries=plain(text).split(col<2?/\n\n/:/\n/)
          if(col===2)entries=entries.slice(1)
          entries.forEach((e,i)=>{
            const selected=col<2?s.mode==='rivals'&&col*5+i+1===s.rival:s.mode==='details'&&(col-2)*4+i+1===s.detail
            const row=node('div',list,e.replace(/^\.\.\./,''))
            if(selected)row.className='chosen'
          })
        })
        action('B','Back')
        action('X','Previous')
        action('Y','Next')
      }
      for(const k of ['Up','Down','Left','Right'])action(k,'')
      action('A',editing?'Start':'Next')
      return
    }
    if(scene==='CreditsScene'){
      action('X','Skip')
      return
    }
    if(s.phone){
      frame.dataset.kind='PhoneScene'
      picture(s.picture)
      node('div',stage,'Messages','phoneTitle')
      const history=node('div',stage,null,'chat')
      for(const [who,text] of s.messages){
        if(plain(text))node('div',history,plain(text),who===1?'received':'sent')
      }
      if(s.installing)node('div',history,'Installing app…','phoneStatus')
      history.scrollTop=history.scrollHeight
      if(s.ready)action('A','Continue',6)
      if(s.canSkip)action('X','Skip')
      return
    }
    if(scene==='EightiesCutsceneScene'&&s.confirmSkip){
      caption('Skip the tutorial?')
      choice('A','Skip tutorial',true)
      choice('B','Keep playing')
      action('A','Confirm')
      action('B','Back')
      return
    }
    if(scene==='KokonaTutorialScene'&&s.phase===5){
      caption('Play the tutorial?')
      choice('A','Yes',true)
      choice('B','No')
      action('A','Yes')
      action('B','No')
    }else{
      picture(s.shadow||s.picture)
      if(s.logo)node('h2',stage,'Yandere Simulator')
      else caption(s.line,s.speaker)
      if(['EightiesCutsceneScene','WalkToSchoolScene','VisualNovelScene','ThanksForPlayingScene'].includes(scene)){
        action('A','Continue',4)
        if(s.canSkip)action('Y','Skip tutorial')
      }
    }
    action('X','Skip scene')
  }
  function run(t){
    if(stopped)return
    if(waiting.hidden===awaitingStage()&&liveStoryPanel(s))showOriginal(s)
    waiting.hidden=!awaitingStage()
    if(!waiting.hidden&&waiting.textContent==='')waiting.textContent='Preparing scene…'
    const animate=scene!=='WeekSelectScene'
    if(animate&&!paused()){
      carry+=Math.min(.25,(t-last)/1000)
      const frames=Math.floor(carry*30)
      if(frames>0){
        carry-=frames/30
        if(scene==='VisualNovelScene')sendDurations(call)
        const scroll=s.controller==='TimelineScript'&&(pressed.has('ArrowDown')||pressed.has('KeyS')?'Down':pressed.has('ArrowUp')||pressed.has('KeyW')?'Up':'')
        next(gallery?walkGallery(frames):scroll?call('Hold',scroll,frames):call('Tick','',frames,1/30),false)
      }
    }
    last=t
    if(!stopped)task=requestAnimationFrame(animateStory)
  }
  const animateStory=t=>guard(()=>run(t))
  next(s,false)
  task=requestAnimationFrame(animateStory)
  return ()=>{
    stopped=true;abort.abort();cancelAnimationFrame(task)
    if(heldSpeech)holdStorySpeech(false)
    urls.forEach(url=>URL.revokeObjectURL(url))
  }
}
