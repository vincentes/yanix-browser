import * as T from './vendor/three.module.min.js'
import {storyStages} from './story-stage.js'
import {awaitingStage} from './stages.js'
import {legacyPanel} from './story-legacy.js'
import {chapterBank,chapterFrames} from './story-chapters.js'
const panels=new Set([...storyStages,'LifeNoteScene','YancordScene','LoadingScene','DisclaimerScene','YouTubeWarningScene','RivalRejectionProgressScene','WeekLimitScene','FunScene','VeryFunScene','FunGameOverScene','NoAnimationWarningScene','EightiesCutsceneScene','CreditsScene'])
export const liveStoryPanel=s=>!!s.storyPanel||s.side||panels.has(s.scene)||(s.phone&&s.scene==='PostAmaiScene')
// These labels are placed on the actual tea tray, which is tilted
// relative to the close-up camera. Project them before the flat UI pass.
function teaPanel(definition,byId,s){
  const panel=byId.get(3035)
  panel.active=Number(!!s.tea&&!!s.choice)
  if(!panel.active)return
  const [p,q,scale]=s.teaBasis
  const basis=(p,q,a)=>new T.Matrix4().compose(new T.Vector3(...p),new T.Quaternion(...q),new T.Vector3(...a))
  const view=new T.Matrix4().makeRotationFromEuler(new T.Euler(...s.angles.map(a=>a*Math.PI/180),'YXZ'))
  view.setPosition(...s.camera).invert().multiply(basis(p,q,scale)).multiply(basis(panel.p,[0,0,0,1],panel.s))
  panel.p=[0,0,1]
  panel.s=[1,1,1]
  for(const row of definition.nodes){
    if(row.parent!==panel.t)continue
    const node=byId.get(row.t)
    const m=basis(node.p,row.r,node.s).premultiply(view).elements
    const z=Math.max(.001,m[14])
    node.p=[m[12]/z,m[13]/z,0]
    node.r=[0,0,0,1]
    node.s=[m[0]/z,(m[5]-node.p[1]*m[6])/z,1]
  }
}

function addRoster(definition,snapshot,byId){
  if(!definition.rows)return definition
  const list=byId.get(definition.list)
  if(!list?.active)return definition
  const nodes=definition.nodes.slice()
  let t=-200
  // The original script instantiates the same two prefabs for all 101
  // records. Only compose rows near the clipped scroll window.
  for(let i=0;i<definition.descriptions.length;i++){
    const y=400-i*100
    if(Math.abs(y+list.p[1])>610)continue
    const map=new Map()
    for(const row of definition.rows){
      const number=row.tag==='NumberBubble'
      const parent=map.get(row.parent)??definition.list
      const p=row.parent?row.p:[number?-925:-700,y,0]
      const text=number?String(i):definition.descriptions[i]
      const widgets=row.widgets.map(w=>w.kind==='UILabel'?{...w,text}:w)
      map.set(row.t,t)
      nodes.push({...row,t,parent,widgets,student:i})
      snapshot.push({t,parent,active:row.active,p,s:row.s,widgets:[]})
      t--
    }
  }
  return {...definition,nodes}
}

function addMessages(definition,snapshot,s){
  if(!definition.messages||!s.bubbles)return definition
  const nodes=definition.nodes.slice()
  let tid=-1
  for(const [name,p,scale,text] of s.bubbles){
    const rows=definition.messages[name]
    if(!rows?.length)continue
    const base=tid
    for(const row of rows){
      const label=row.t!==rows[0].t
      const t=tid--
      const parent=label?base:definition.messageParent
      const widgets=row.widgets.map(w=>{
        if(label)return {...w,text,...(s.rivalChat===1&&name.startsWith('Right')?{c:[1,1,1,1]}:{})}
        if(s.rivalChat&&name.startsWith('Right'))return s.rivalChat===1?{...w,c:[1,.5,0,1]}:{...w,c:[.75,1,.75,1],sprite:'MessageRightGrey'}
        return w
      })
      nodes.push({...row,t,parent,widgets})
      snapshot.push({t,parent,active:1,p:label?row.p:p,s:label?row.s:[scale,scale,1],widgets:[]})
    }
  }
  return {...definition,nodes}
}

function creditBlossoms(nodes,snapshot,tid,s,settings){
  const {center,box,lifetime,rate,size,angle,spin,texture,velocity,fade}=settings
  const first=Math.max(0,Math.ceil((s.musicTimer-lifetime)*rate))
  for(let i=first;i<s.musicTimer*rate;i++){
    // Sample per emission, so seeking or pausing keeps a petal in place.
    let seed=(i+1)*58129
    const random=()=>((seed=(1664525*seed+1013904223)>>>0)/4294967296)
    const range=([a,b])=>a+(b-a)*random()
    const age=s.musicTimer-i/rate
    const [x,y,z]=center.map((v,k)=>v+(random()-.5)*box[k]+range(velocity[k])*age)
    if(z<=0||Math.abs(y/z)>.64||Math.abs(x/z)>1.1)continue
    const half=(range(angle)+age*range(spin))/2
    const width=range(size)/z
    const alpha=Math.min(1,(1-age/lifetime)/(1-fade))
    const c=s.darkCredits?[.5,0,0,alpha]:[1,1,1,alpha]
    const w={kind:'UITexture',texture,c,w:width,h:width,enabled:1,pivot:4,z:-1}
    const t=tid--
    nodes.push({t,parent:0,name:'Blossom',r:[0,0,Math.sin(half),Math.cos(half)],widgets:[w]})
    snapshot.push({t,parent:0,active:1,p:[x/z,y/z,1],s:[1,1,1],widgets:[]})
  }
}
function scrollingLabels(definition,snapshot,s){
  const nodes=definition.nodes.slice()
  const credits=s.scene==='CreditsScene'
  const names=credits?['SmallCreditsLabel','BigCreditsLabel']:['TextObject','YearObject','LongTextObject']
  let tid=-1
  for(const [text,type,p,angle,c] of s.rows){
    const rows=definition.labels[names[type]]
    const root=tid
    for(const row of rows){
      const t=tid--,child=t!==root
      const parent=child?root:credits?16:695
      const widgets=child?row.widgets:row.widgets.map(w=>({...w,text,c:c??w.c}))
      const half=angle*Math.PI/360
      const r=child?row.r:[0,Math.sin(half),0,Math.cos(half)]
      nodes.push({...row,t,parent,r,widgets})
      snapshot.push({t,parent,active:1,p:child?row.p:p,s:row.s,widgets:[]})
    }
  }
  if(credits&&definition.blossoms)creditBlossoms(nodes,snapshot,tid,s,definition.blossoms)
  return {...definition,nodes}
}

// A story panel survives adjacent frames. Its bindings still belong to the
// latest UI prompt, so switching from skip to confirmation changes hit tests.
function updateStoryPanel({record,s,definition,call,bindings,compose,draw,get}){
  record.s=s
  record.bindings=bindings
  if(s.scene==='YancordScene'){
    const sig=[s.id,s.choice,s.question,s.chatting,s.line,s.alpha].join('|')
    if(record.lastChat===sig)return
    record.lastChat=sig
  }
  const snapshot=call('Panel')
  const byId=new Map(snapshot.map(n=>[n.t,n]))
  if(s.side){
    for(const n of definition.nodes){
      const node=byId.get(n.t)
      // Each serialized UI camera defines its own local projection origin.
      if(!n.parent)node.parent=0
      if(s.scene==='SwordScene'&&(n.tag==='First'||n.tag==='Second'))node.active=Number((n.tag==='Second')===s.second&&node.active)
      if(n.tag==='Loss'||n.tag==='LossFade')node.active=Number(!!s.loss&&node.active)
      if(n.tag==='Map')node.active=Number(!!s.map&&node.active)
      if(s.map&&n.tag!=='Map')node.active=0
      if(n.tag==='Pause'||n.name==='PauseScreen')node.active=Number(!!s.paused&&node.active)
      if(n.tag==='Detection'){
        if(!s.detected)node.active=0
        else if(n.parent&&n.name.includes('Marker')){
          const angle=s.bearings?.[n.t]
          if(angle==null)node.active=0
          else node.r=[0,0,Math.sin(angle/2),Math.cos(angle/2)]
        }
      }
      if(n.name==='Subtitle'&&node.widgets.some(w=>/^Test\b/.test(w.text)))node.active=0
      if(n.name==='InstructionLabel'&&n.tag==='Play'){
        node.p[0]+=58
        node.p[1]-=44
      }
      if(n.name==='BagsToBurnLabel'&&n.tag==='Play')node.p[1]-=38
      if(n.name==='PebbleIcon')node.p[0]+=34
      if(s.sight&&n.tag==='Prompt')node.active=0
      if(n.tag==='Prompt'&&n.name==='A_Button'){
        if(s.pickpocket){node.active=0;continue}
        const entry=s.prompt?.find(p=>p.sprite===n.widgets[0]?.id)
        if(!entry){node.active=0;continue}
        const [p,q]=s.view
        const local=new T.Vector3(...entry.at).sub(new T.Vector3(...p)).applyQuaternion(new T.Quaternion(...q).invert())
        if(local.z<=.15){node.active=0;continue}
        node.parent=0
        node.p=[local.x/local.z,local.y/local.z,1]
        node.s=node.s.map(n=>n/Math.max(1.65,local.z))
        node.r=[0,0,0,1]
      }
    }
  }
  switch(s.scene){
    case 'RivalRejectionProgressScene':
      byId.get(55).widgets[0].texture=s.picture
      record.canvas.style.background='#000'
      break
    case 'LoadingScene':
      record.canvas.style.background=s.darkLoading?'#000':'#fff'
      break
    case 'DisclaimerScene':case 'YouTubeWarningScene':case 'WeekLimitScene':
      record.canvas.style.background='#000'
      break
    case 'FunScene':case 'VeryFunScene':case 'FunGameOverScene':
    case 'OsanaJokeScene':case 'NoAnimationWarningScene':
      legacyPanel(record,s,byId)
      break
    case 'GenocideScene':
      for(const id of [9029,9155,11069])if(!s.sequence)byId.get(id).active=0
      for(const id of [9121,11070])if(s.sequence)byId.get(id).active=0
      if(byId.get(9062).active)byId.get(9053).active=0
      if(s.sequence&&!s.era&&definition.sequenceCaption){
        const label=byId.get(9049)
        const {width,y,size,c,font}=definition.sequenceCaption
        const units=2000/(1080*Math.sqrt(3))
        label.p[1]=(y-540)*units
        Object.assign(label.widgets[0],{w:width*units,h:165*units,size:size*units,c,font,text:s.line,effect:3,offset:[2,2]})
      }
      break
    case 'ConfessionScene':{
      // This UI camera and its 3D camera use a 45 degree field of view.
      const factor=Math.tan(Math.PI/6)/Math.tan(Math.PI/8)
      const panel=byId.get(9771)
      panel.s=panel.s.map(v=>v*factor)
      break
    }
    case 'CourtroomScene':{
      const portrait=byId.get(4590).widgets[0].texture
      if(portrait?.startsWith('portrait/')&&!record.bank.images.has(portrait)){
        record.loading??=new Set()
        if(!record.loading.has(portrait)){
          record.loading.add(portrait)
          get(portrait).then(response=>response.blob()).then(createImageBitmap).then(image=>{
            if(record.bank.images.has(portrait))image.close()
            else record.bank.images.set(portrait,image)
            if(record.canvas.isConnected)draw(record)
          }).catch(e=>console.warn('Courtroom portrait',e))
        }
      }
      byId.get(4294).widgets[0].sprite='F_Key'
      byId.get(7072).widgets[0].text='F'
      break
    }
    case 'CreditsScene':
      record.canvas.style.background=s.era?'#0d0d0d':'#000'
      definition=scrollingLabels(definition,snapshot,s)
      break
    case 'TrueEndingScene':
      if(s.controller==='TimelineScript'){
        record.canvas.style.background='#191919'
        byId.get(696).p=s.final
        definition=scrollingLabels(definition,snapshot,s)
      }
      break
    case 'EightiesCutsceneScene':
      record.canvas.style.background='#0000cc'
      if(s.chapterFrames)definition=chapterFrames(definition,snapshot,s.chapterFrames,byId.get(63))
      // The title card lives on the inactive VHS camera's layer.
      byId.get(52).active=0
      break
    case 'WalkToSchoolScene':
      byId.get(3651).active=0
      break
    case 'LivingRoomScene':
      teaPanel(definition,byId,s)
      break
    case 'HomeScene':
      byId.get(28353).active=Number(!!s.phone)
      if(s.phone)byId.get(33125).active=0
      break
    case 'PostAmaiScene':
      for(const id of [1440,1574])byId.get(id).active=Number(!s.phone)
      for(const id of [1464,1466])byId.get(id).active=Number(!!s.phone)
      if(s.phone)record.canvas.style.background='#fff'
      break
    case 'PhoneScene':{
      // The 3D character appears between the rear blocker and front cover.
      byId.get(258).active=0
      const holder=byId.get(254)
      holder.p[0]-=642.5
      holder.active=Number(s.showPortrait??true)
      const key=s.picture
      if(key){
        holder.widgets[0].texture=key
        const {bank}=record
        if(bank&&!bank.images.has(key)&&record.fetching!==key){
          record.fetching=key
          get('art/'+s.scene+'/'+key).then(r=>r.blob()).then(createImageBitmap).then(bitmap=>{
            if(bank.images.has(key))bitmap.close()
            else bank.images.set(key,bitmap)
            if(record.canvas.isConnected)draw(record)
          }).catch(e=>console.warn('Phone portrait',e))
        }
      }
      break
    }
  }
  if(s.scene==='CustomModeScene')definition=addRoster(definition,snapshot,byId)
  if(s.phone)definition=addMessages(definition,snapshot,s)
  record.entries=compose(definition,snapshot,s)
  if(definition.notice&&s.notices&&!s.loss&&!s.paused){
    for(const notice of s.notices){
      const rows=structuredClone(definition.notice)
      rows[0].p=[0,notice.y-.035,0]
      rows[0].widgets[0].c[3]=notice.alpha
      for(const row of rows)if(row.name==='Label')row.widgets[0].text=notice.text
      record.entries.push(...compose({nodes:rows},rows,s))
    }
  }
  record.canvas.dataset.widgets=record.entries.length
  if(record.bank)draw(record)
}

export function attachStoryPanel({s,view,definition,call,get,send,guard,compose,draw,bank,underPointer,closePanel,active}){
  const host=document.querySelector('#player')
  const canvas=document.createElement('canvas')
  canvas.className='gamePanel'
  canvas.dataset.scene=s.scene
  canvas.setAttribute('aria-hidden','true')
  const record={live:true,scene:s.scene,canvas,hits:[],send,update}
  host.classList.add('guiLoading')
  function update(state,bindings){
    record.s=state
    record.bindings=bindings
    if(!record.bank||awaitingStage())return
    if(!canvas.isConnected){
      host.classList.remove('guiLoading')
      host.classList.add('guiScene')
      view.before(canvas)
    }
    updateStoryPanel({record,s:state,bindings,definition,call,compose,draw,get})
  }
  canvas.onpointermove=e=>canvas.style.cursor=underPointer(record,e)||record.s.anyButton&&record.bindings.A?'pointer':'default'
  canvas.onclick=e=>{
    const hit=underPointer(record,e)
    if(hit)guard(hit.action??record.bindings[hit.key])
    else if(record.s.anyButton&&record.bindings.A)guard(record.bindings.A)
  }
  const graphics=bank(get,s.storyPanel??s.scene)
  const references=s.chapterArt??(s.scene==='RivalRejectionProgressScene'&&s.picture?[s.picture]:null)
  const assets=references?chapterBank(graphics,s.scene,get,references):graphics
  assets.then(loaded=>{
    if(!active(record))return
    record.bank=loaded
    update(record.s,record.bindings)
  }).catch(e=>{
    if(active(record)){console.error('Story interface',e);closePanel()}
  })
  return record
}
