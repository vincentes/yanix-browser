import {subtitleActive} from './dialogue.js'
import {action,element} from './menus.js'
import {menuSound} from './sound.js'

function expression(p,mood){
  const clips=p.info.male?{
    happy:'moodyEyes_00',shy:'sadFace_00',upset:'angryFace_00',doubt:'toughFace_00'
  }:{happy:'f02_smile_00',shy:'f02_shy_00',upset:'f02_angryFace_00',doubt:'f02_faceCouncilStrict_00'}
  const clip=clips[mood]
  return clip?{layers:[{clip,weight:mood==='shy'?.44:mood==='happy'&&p.info.male?.15:.64}]}:p.expression
}

export function exchanges({person,sheet,call,signal,back,classic,finish}){
  let beat,selected=0,opening=true
  const rig=person.rig
  const stop=()=>{
    person.chat=null
    rig.expression(person.expression)
  }
  function choose(i){
    if(signal.aborted)return
    if(!beat.options.length){stop();finish();return}
    if(i<0||i>=beat.options.length)return
    opening=false
    paint(i+1,beat.options[i])
  }
  function input(key){
    if(key==='B'){stop();back();return}
    if(key==='X'&&opening){stop();classic();return}
    if(key==='A'||key==='Space'){choose(selected);return}
    if(/^(Digit|Numpad)[1-4]$/.test(key)&&beat.options.length){
      menuSound('A')
      choose(Number(key.slice(-1))-1)
    }else if(['Up','Down','Left','Right'].includes(key)&&beat.options.length){
      const n=beat.options.length
      highlight((selected+(['Up','Left'].includes(key)?-1:1)+n)%n)
    }
  }
  let rows=[]
  function highlight(i){
    selected=i
    rows.forEach((row,j)=>row.setAttribute('aria-current',String(i===j)))
    rows[i]?.scrollIntoView({block:'nearest'})
  }
  function paint(pick,previous){
    beat=call('Conversation',person.info.id,pick)
    person.chat={age:0,duration:Math.min(5,beat.line.length*.046+.4),mood:beat.mood}
    const names=person.proto.names
    rig.expression(expression(person,beat.mood))
    rig.play((beat.mood==='doubt'?names.Gossip:names.Socialize)||names.idle,.21)
    const pane=sheet.show('exchange',input)
    pane.dataset.mode='Dialogue'
    pane.dataset.student=person.info.id
    pane.setAttribute('aria-label','Conversation with '+person.info.name)
    const speech=element(pane,'section','speech')
    speech.setAttribute('aria-live','polite')
    if(previous)element(speech,'div','lastLine','“'+previous+'”')
    element(speech,'div','speakerName',person.info.name)
    element(speech,'p','spoken',beat.line)
    const answers=element(pane,'div','answers')
    rows=beat.options.map((text,i)=>{
      const row=action(answers,'',()=>choose(i),'sentence')
      element(row,'kbd',null,i+1)
      element(row,'span',null,text)
      row.onpointermove=row.onfocus=()=>{if(i!==selected)highlight(i)}
      return row
    })
    const controls=element(answers,'div','chatKeys')
    if(opening)action(controls,'F    Classic menu',()=>input('X'))
    if(beat.options.length){
      action(controls,'Q    Back',()=>input('B'))
      action(controls,'E    Say it',()=>input('A'))
    }else action(controls,'E    Finish',()=>choose(0),'endTalk')
    highlight(0)
  }
  paint(0)
}

// Short remarks use the normal roaming camera and never take over movement.
const remarks={
  KeyH:['hello','Greet','Hey, good to see you.'],
  KeyJ:['tease','Tease','Slow down! Training for a race?'],
  KeyK:['praise','Compliment','You made that look easy.'],
  KeyU:['wave','Wave','']
}
export function passingTalk(host,call,signal){
  const strip=element(host,'aside','passing')
  const prompt=element(strip,'div','passingKeys')
  const subtitle=element(strip,'div','passingReply')
  subtitle.setAttribute('aria-live','polite')
  strip.hidden=subtitle.hidden=true
  const name=element(prompt,'strong')
  let near,current,voice,until=0,waveAt=-Infinity
  for(const [code,[,label]] of Object.entries(remarks)){
    action(prompt,code.slice(-1)+'    '+label,()=>key(code))
  }
  function key(code){
    if(!near||!remarks[code]||strip.hidden)return false
    if(current)return true
    const [kind,,line]=remarks[code]
    const result=call('PassingLine',near.info.id,kind)
    if(result.blocked)return true
    if(kind==='wave'||kind==='hello')waveAt=performance.now()
    current=near
    voice=result.voice
    until=performance.now()+2700
    subtitle.replaceChildren()
    if(line)element(subtitle,'small',null,line)
    element(subtitle,'strong',null,result.name+'  ')
    subtitle.append(result.line)
    current.passingFace=expression(current,result.mood)
    subtitle.hidden=false
    prompt.hidden=true
    return true
  }
  function tick(target){
    near=target
    if(current&&(performance.now()>=until&&!subtitleActive(voice)||current.alarmed||current.finished)){
      current.passingFace=null
      current=null
    }
    if(near&&name.textContent!==near.info.name)name.textContent=near.info.name
    strip.hidden=!current&&!near
    prompt.hidden=!!current
    subtitle.hidden=!current
  }
  signal.addEventListener('abort',()=>strip.remove(),{once:true})
  function gesture(face){
    const age=(performance.now()-waveAt)/1000
    if(age>=1.25)return face
    const weight=Math.min(1,age*7,(1.25-age)*4)
    return {...face,layers:[...(face?.layers??[]),{clip:'f02_greet_00',weight,time:age}]}
  }
  return {key,tick,gesture}
}
