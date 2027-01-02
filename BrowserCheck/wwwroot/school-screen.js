import {hudFrame,positionHud,paintNotices} from './school-hud.js'
import {itemHints,itemLines,paintItemHint} from './school-item-hints.js'
import {reputationMeter} from './school-reputation.js'
import {menuSound} from './sound.js'
import {padMode} from './controller.js'
import {promptCode} from './school-input.js'
// Scene HUD, world-space prompts and modal panels. The original scripts update
// the same widget instances that are rendered by the other NGUI scenes.
import * as T from './vendor/three.module.min.js'
import {bank,compose,draw,label,sprite} from './ngui.js'
import {element} from './menus.js'

const state={scene:'SchoolScene'}
const touch=()=>document.documentElement.classList.contains('touchEnabled')
function axis(height,width,prompt=false){
  if(prompt&&touch()){
    const {sx,sy}=hudFrame(width,height,true)
    return [sx*1000,sy*1000]
  }
  const sx=Math.min(height,width*9/16)*Math.sqrt(3)/2
  return [sx,touch()&&width<height?sx:height*Math.sqrt(3)/2]
}
const promptKeys={A:'A',B:'B',X:'X',Y:'Y',UpDown:'Down',LeftRight:'Right',LB:'LB'}
function bounds({node,widget}){
  const [sx,sy]=axis(innerHeight,innerWidth)
  const [a,b,,,c,d]=node.m.elements
  const cx=(1-widget.pivot%3)*widget.w/2
  const cy=(Math.floor(widget.pivot/3)-1)*widget.h/2
  return {
    x:innerWidth/2+sx*(node.m.elements[12]+a*cx+c*cy),
    y:innerHeight/2-sy*(node.m.elements[13]+b*cx+d*cy),
    rx:sx*(Math.abs(a*widget.w)+Math.abs(c*widget.h))/2,
    ry:sy*(Math.abs(b*widget.w)+Math.abs(d*widget.h))/2,
  }
}
function studyHit(entry,ui){
  let name=entry.node.name
  if(name==='SubjectLabel'||/^(Bar|BG)[0-9]/.test(name))name=entry.node.parent?.name
  const subject=ui.state.subjects.findIndex(s=>name===s+'Icon'||name===s+'Bars')
  if(subject<0||ui.state.rank||ui.state.warning)return
  return e=>ui.choose(subject,e.shiftKey?'Left':'Right')
}

export function schoolScreen({host,definition,sheet,call,get,signal,prefs,mission,context,error}){
  const hud=element(host,'canvas','campusHud')
  hud.setAttribute('aria-hidden','true')
  const hints=itemHints()
  const itemStatus=element(host,'span','itemStatus')
  itemStatus.setAttribute('role','status')
  const touchLine=element(host,'div','roamingLine')
  const simpleTouch=()=>document.documentElement.classList.contains('simpleTouch')
  const aux=element(host,'canvas','campusHeldPrompt')
  const other=element(host,'canvas','campusHeldPrompt')
  aux.hidden=other.hidden=true
  let pressed=false,secondaryHolding=false
  other.onpointerdown=e=>{other.setPointerCapture(e.pointerId);secondaryHolding=true}
  other.onpointerup=other.onlostpointercapture=()=>secondaryHolding=false
  aux.onpointerdown=e=>{aux.setPointerCapture(e.pointerId);pressed=true}
  aux.onpointerup=aux.onlostpointercapture=()=>pressed=false
  const panel=host.querySelector('dialog.sheet')
  const screen=element(panel,'canvas','campusPanel')
  screen.setAttribute('aria-hidden','true')
  const views=new Map()
  const source=new Map(definition.nodes.map(row=>[row.t,row]))
  const groups=new Map(),loading=new Map()
  for(const [group,ids] of Object.entries(definition.groups)){
    for(const id of ids)if(!groups.has(id))groups.set(id,group)
  }
  let art,modal,viewfinder,notices=[],location='',lastClock,spoken,stageLine='',stageScale=0,office=false,watching=false
  const front=host.querySelector('.hud')
  const show=sheet.show,close=sheet.close
  function clear(){
    modal=null
    panel.classList.remove('campusMenu')
    delete panel.dataset.panel
    hud.hidden=false
    screen.hidden=true
  }
  sheet.show=(type,input,ui)=>{
    clear()
    aux.hidden=other.hidden=true;pressed=secondaryHolding=false
    context.hidden=true
    const pane=show(type,input)
    if(ui){
      modal={...ui,input}
      paintPanel()
    }
    return pane
  }
  sheet.close=()=>{clear();close()}
  sheet.repaint=paintPanel
  const ready=bank(get,state.scene).then(value=>{
    if(signal.aborted)return
    art={...value,images:new Map(value.images),tint:new Map()}
    host.classList.add('campusGui')
    if(modal)paintPanel()
  }).catch(e=>console.warn('School panels unavailable',e))
  async function load(name){
    if(name.startsWith('portrait/')){
      const face=await createImageBitmap(await (await get(name)).blob())
      if(art.images.has(name))face.close()
      else art.images.set(name,face)
      return
    }
    const group=await bank(get,state.scene+'/'+name)
    for(const [id,image] of group.images)art.images.set(id,image)
  }
  async function texture(id){
    if(!id||!art||signal.aborted)return
    const name=groups.get(id)
    if(!art.images.has(id)&&name){
      if(!loading.has(name))loading.set(name,load(name))
      await loading.get(name)
    }
    return art.images.get(id)
  }
  function drawLabel(ctx,node,widget){
    if(!art||!node||signal.aborted)return
    label(ctx,{...node,...widget},art)
  }
  const noticeFont=source.get(134290).widgets[0].font
  function record(canvas,entries,overlay,frame){
    const record={canvas,entries,bank:art,scene:state.scene,s:state,bindings:{},hudFrame:frame}
    canvas.panel=record
    const resources=new Set()
    for(const {widget} of entries){
      const id=widget.texture
      if(!id||widget.atlas||art.images.has(id))continue
      const name=id.startsWith('portrait/')?id:groups.get(id)
      if(!name)continue
      if(!loading.has(name))loading.set(name,load(name).catch(e=>console.warn('School resource unavailable',name,e)))
      resources.add(loading.get(name))
    }
    const render=()=>{draw(record);overlay?.()}
    render()
    canvas.dataset.widgets=entries.length
    canvas.dataset.loaded=String(!resources.size)
    if(resources.size)Promise.all(resources).then(()=>{
      if(signal.aborted||canvas.panel!==record)return
      render()
      canvas.dataset.loaded='true'
    })
    return record
  }
  function widgets(tags,adjust,expand){
    if(!views.has(tags)){
      const names=new Set(tags.split(','))
      views.set(tags,{nodes:definition.nodes.filter(r=>names.has(r.tag))})
    }
    const view=views.get(tags)
    const snapshot=call('PanelFor',tags)
    for(let i=0;i<snapshot.length;i++){
      const row=view.nodes[i],v=snapshot[i]
      adjust?.(row,v,v.widgets[0])
      const scale=definition.rootScale[row.t]
      if(scale){
        v.s=v.s.map((n,j)=>n*scale[j])
        v.p=v.p.map((n,j)=>n*scale[j])
      }
    }
    if(expand){
      const nodes=view.nodes.slice()
      expand(nodes,snapshot,definition.prefabs,art,definition)
      return compose({nodes},snapshot,state)
    }
    return compose(view,snapshot,state)
  }
  function paintPanel(){
    if(!modal||!art)return
    const ui=modal
    const direct=ui.waiting||ui.tags==='Capture,Controls'&&ui.state?.prompt?.some(Boolean)
    const tags=direct&&simpleTouch()?ui.tags.replace(',Controls',''):ui.tags
    const entries=widgets(tags,ui.adjust,ui.expand)
    if(!entries.length&&!ui.keepEmpty)return
    panel.classList.add('campusMenu')
    panel.dataset.panel=ui.tags
    hud.hidden=ui.hideHud!==false
    screen.hidden=false
    const hits=[]
    for(const entry of entries){
      const {node}=entry
      if(node.tag==='Evidence'&&['A_Button','B_Button'].includes(node.name)){
        // The warning has a prompt at each end of its bottom row. Include
        // the label beside the button, whose UILabel covers the entire panel.
        const {x,y,rx,ry}=bounds(entry)
        const accept=node.name==='A_Button'
        hits.push({x:x+(accept?-3:3)*rx,y,rx:4*rx,ry,click:()=>ui.input(accept?'A':'B')})
        continue
      }
      const key=promptKeys[/^(?:Button|Label)_(\w+)$/.exec(node.name)?.[1]]
      const click=key?()=>ui.input(key):ui.hit?.(entry,ui,source.get(node.id))??(node.tag==='Class'?studyHit(entry,ui):undefined)
      if(click)hits.push({...bounds(entry),click})
    }
    const pointer=ui.pointer?.(entries,bounds,ui)
    const at=e=>hits.find(t=>Math.abs(e.clientX-t.x)<Math.max(15,t.rx)&&Math.abs(e.clientY-t.y)<Math.max(15,t.ry))
    screen.onpointermove=e=>{
      try{screen.style.cursor=pointer?.(e,false)||at(e)||ui.advance?'pointer':'default'}
      catch(ex){sheet.close();error(ex)}
    }
    screen.onclick=e=>{
      try{
        const hit=at(e)
        if(hit){menuSound('A');hit.click(e)}
        else if(!pointer?.(e,true)&&ui.advance)ui.input('A')
      }catch(ex){sheet.close();error(ex)}
    }
    // The handset uses the live sprites and labels. Repaint it after the
    // same streamed images finish, including when a touch scheme changes.
    const handset=ui.touchPanel&&simpleTouch()?()=>{
      if(modal===ui)ui.touchPanel(panel.querySelector('.paper'),entries,art,bounds)
    }:null
    record(screen,entries,handset)
  }
  let closeup=false,chaseInset=0,interrupted=false
  function cinematic(value,chase=false,blocked=false){
    // Preserve the right margin inside the playable viewport while the
    // reporter's camera occupies the right edge of the screen.
    const inset=chase?2048*definition.reaction.chase.rect.w:0
    if(closeup===value&&inset===chaseInset&&interrupted===blocked)return
    interrupted=blocked
    closeup=value
    chaseInset=inset
    paintHud()
  }
  let spikeRotation=0,hidingHud=false,weaponPanels=0
  function weapons(mask){weaponPanels=mask;paintHud()}
  let visionAlpha=0,visionText='',storageHints
  function vision(alpha,text,state){
    alpha=Math.round(alpha*20)/20
    const changed=state&&(state.stashWeapon!==storageHints?.stashWeapon||state.stashItem!==storageHints?.stashItem||
      state.weaponHint!==storageHints?.weaponHint||state.itemHint!==storageHints?.itemHint)
    if(visionAlpha===alpha&&visionText===text&&!changed)return
    if(state)storageHints=state
    visionAlpha=alpha;visionText=text
    paintHud()
  }
  function struggle(degrees=0,counter=false){
    spikeRotation=degrees*Math.PI/360
    hidingHud=counter
    paintHud()
  }
  let policeCalled=false
  function pickup(value){
    hints.collect(value,performance.now())
    paintHud()
  }
  function item(hint,pickup){
    const now=performance.now()
    const old=hints.current(now)
    hints.update(hint,pickup,now)
    const next=hints.current(now)
    if(old?.title!==next?.title||old?.use!==next?.use||old?.more!==next?.more||old?.slot!==next?.slot)paintHud()
  }
  function paintHud(){
    if(!art||!lastClock||signal.aborted)return
    const simple=simpleTouch()
    const nativeSpeech=spoken&&!simple
    const liveCaption=simple&&!viewfinder&&(spoken||!closeup&&stageScale>0&&stageLine)||''
    if(touchLine.textContent!==liveCaption)touchLine.textContent=liveCaption
    if(closeup||viewfinder)itemStatus.textContent=''
    if(closeup){
      record(hud,nativeSpeech?widgets('Subtitle'):[])
      hud.hidden=front.hidden||!!modal
      return
    }
    if(viewfinder){
      const {guide,classic}=viewfinder
      const entries=widgets('Viewfinder',(n,row)=>{
        if(n.name.endsWith('_LB'))row.active=false
        if(n.name.endsWith('_A')||n.name.endsWith('_B'))row.active=!classic&&!simple
        if(n.name==='BG'&&(classic||simple))row.active=false
      },(nodes,rows)=>{
        if(guide){
          const item={name:'SelfieGuide',t:-1,active:1,parent:167800,p:[0,-530,0],s:[1,1,1],r:[0,0,0,1],
            widgets:[{kind:'UITexture',texture:'4-2431',w:100,h:100,pivot:4,c:[1,1,1,1],enabled:1,z:1}]}
          nodes.push(item);rows.push(item)
        }
      })
      record(hud,entries)
      hud.hidden=!!modal
      return
    }
    const frame=hudFrame(innerWidth,innerHeight,touch())
    let entries=widgets('Hud,SchemeHud',(row,v,w)=>{
      positionHud(row,v,w,frame,chaseInset,location)
      if(hidingHud&&!row.parent)v.active=false
      if(row.t===125951)v.r=[0,0,Math.sin(spikeRotation),Math.cos(spikeRotation)]
      if(row.t===136872)policeCalled=!!v.active
      if(row.name==='FPSBG')v.active=!!prefs.DisplayFPS
      if(row.name==='FPS Label'){
        v.active=!!prefs.DisplayFPS
        w.text=host.querySelector('.frameRate')?.textContent||''
      }
      if(row.name==='TimeLabel'&&row.parent===143649){
        if(!lastClock[0])w.text='7:00 AM'
        // OSP-DIN's capital ascent reaches beyond the font's body in Chrome.
        v.p[1]-=5
      }
    })
    // Mission Mode uses a separate, one-sided caution scale.
    if(!mission)entries=reputationMeter(entries,art)
    if(!hidingHud&&(weaponPanels&1))entries.push(...widgets('Weapons',(row,v,w)=>{
      if(row.t===114798&&w)w.sprite='B'
      if(row.t===166365)v.active=false
      if(w?.sprite)w.gamepad=true
    }))
    if(!hidingHud&&(weaponPanels&2))entries.push(...widgets('Keyboard'))
    if(!hidingHud&&visionAlpha>0)entries.push(...widgets('Vision',(row,v,w)=>{
      if(row.t===209414)w.c[3]=visionAlpha
      if(row.t===209407)w.text=visionText
      if(row.t===157193||row.t===181058){
        const weapon=row.t===157193
        const label=weapon?storageHints?.weaponHint:storageHints?.itemHint
        if(label)w.text=label
        w.c[3]=(weapon?storageHints?.stashWeapon:storageHints?.stashItem)?1:.5
      }
    }))
    if(watching)entries.push(...widgets('Controls'))
    if(!simple&&stageLine&&stageScale>0)entries.push(...widgets(office?'Office':'Event'))
    if(nativeSpeech)entries.push(...widgets('Subtitle'))
    // Only reserve extra space if the original update banner is visible.
    hud.classList.toggle('repPending',entries.some(e=>e.node.id===173582&&e.widget.text&&e.node.alpha>.01))
    // The 1989 controller changes the clock's font after the scene loads.
    const clockFont=entries.find(e=>e.node.id===134290)?.widget.font||noticeFont
    const face=art.fonts.get(clockFont)
    const retro=clockFont!==noticeFont
    const now=performance.now()
    const hint=!modal&&!interrupted&&!hidingHud&&!watching&&!policeCalled&&!weaponPanels&&!visionAlpha&&!chaseInset&&hints.current(now)
    const lines=itemLines(hint,touch(),padMode())
    const message=lines.join('\n')
    if(itemStatus.textContent!==message)itemStatus.textContent=message
    record(hud,entries,()=>{
      paintItemHint(hud,lines,frame,face,mission||retro,retro,touch(),hints.showDetail(now))
      paintNotices(hud,notices,frame,face,chaseInset,mission,retro)
    },frame)
    hud.hidden=front.hidden||!!(modal&&modal.hideHud!==false)
  }
  function clock(clock){
    lastClock=clock
    if(clock.length>11)hints.update(clock[11],null,performance.now())
    notices=clock[7]||[]
    paintHud()
  }
  function notify(text){
    if(!art)return false
    notices=call('SchoolNotice',text)
    paintHud()
    return true
  }
  function paintPrompt(text,locked,surface,choice){
    // PromptScript instantiates these three independent widget prefabs and
    // parents the letter, label and hold indicator under the button.
    const {Circle,Caption}=definition.prefabs
    const prefab=definition.prefabs['Prompt'+(choice?.button||'')]
    const button=prefab[0].widgets[0],letter=prefab[1]
    const w=Caption[0].widgets[0]
    surface.width=w.w+button.w
    surface.height=button.h
    const ctx=surface.getContext('2d')
    ctx.save()
    if(!locked){
      const fill=choice?.held??1
      ctx.save()
      sprite(ctx,{...Circle[0].widgets[0],fill,c:fill<1?[1,1,1,1]:[.5,.5,.5,1]},art)
      ctx.restore()
      const original=art.images.has(button.atlas+'/'+button.sprite)
      const symbol=choice?.button||'A'
      const touch=(surface===aux||surface===other)&&simpleTouch()
      const pad=!touch&&padMode()&&art.images.has(button.atlas+'/'+symbol)
      sprite(ctx,pad?{...button,sprite:symbol,gamepad:true}:{...button,original},art)
      if(touch){
        ctx.strokeStyle='#ffc4ee'
        ctx.lineWidth=button.w*.052
        ctx.beginPath()
        ctx.arc(button.w/2,button.h/2,button.w*.15,0,Math.PI*2)
        ctx.fillStyle='#080609'
        ctx.fill()
        ctx.stroke()
      }else if(original&&!pad){
        const key=letter.widgets[0]
        ctx.translate((button.w-key.w)/2+letter.p[0],(button.h-key.h)/2-letter.p[1])
        label(ctx,choice?{...key,text:choice.key}:key,art)
      }
    }
    ctx.restore()
    ctx.translate(button.w/2,(button.h-w.h)/2)
    const caption=(locked?'':'     ')+text
    label(ctx,{...w,text:caption,gradient:[[1,1,1,1],[1,.75,1,1]],c:[1,1,1,1]},art)
    surface.dataset.label=text
    const width=ctx.measureText(caption).width+button.w/2
    return width
  }
  const point=new T.Vector3()
  function holdPrompt(choice,camera){
    placePrompt(aux,choice,camera)
    placePrompt(other,choice?.secondary,camera)
    if(aux.hidden)pressed=false
    if(other.hidden)secondaryHolding=false
  }
  function placePrompt(aux,choice,camera){
    if(!art||!choice||modal){aux.hidden=true;return}
    const [x,y,z]=choice.at
    point.set(x,y,-z).project(camera)
    if(point.z>1||point.z< -1){aux.hidden=true;return}
    const scale=axis(innerHeight,innerWidth,true).map(n=>n*.001)
    if(simpleTouch()&&aux.height*scale[1]<42&&aux.height>0){
      const factor=42/(aux.height*scale[1])
      scale[0]*=factor;scale[1]*=factor
    }
    const caption=simpleTouch()?'Hold '+choice.label:choice.key+'    '+choice.label
    if(aux.getAttribute('aria-label')!==caption||aux.amount!==choice.held){
      aux.span=paintPrompt(choice.label,false,aux,choice)
      aux.amount=choice.held
      aux.style.clipPath='inset(0 '+Math.max(0,100-aux.span*100/aux.width)+'% 0 0)'
      aux.setAttribute('aria-label',caption)
    }
    aux.hidden=false
    const [sx,sy]=scale
    aux.style.left=Math.max(0,Math.min(innerWidth-aux.span*sx,(point.x+1)*innerWidth/2-aux.height*sx/2))+'px'
    aux.style.top=Math.max(0,Math.min(innerHeight-aux.height*sy,(1-point.y)*innerHeight/2-aux.height*sy/2))+'px'
    aux.style.width=aux.width*sx+'px'
    aux.style.height=aux.height*sy+'px'
  }
  const altButtons=[]
  function option(choice,camera){
    if(!art)return
    const room=choice?.room||''
    if(room!==location){location=room;paintHud()}
    const alternatives=choice?.alternates??[]
    for(let i=alternatives.length;i<altButtons.length;i++)altButtons[i].hidden=true
    if(!choice)return
    // Preserve the same order and button IDs throughout the hold. Some
    // objects present up to four different actions at one anchor.
    const size=axis(innerHeight,innerWidth,true)[1]*.067
    const rows=alternatives.length+1
    const rowY=drawChoice(context,choice,camera,undefined,size*rows)
    for(let i=0;i<alternatives.length;i++){
      const alt=alternatives[i]
      const el=altButtons[i]??=element(host,'button','context alternate')
      el.dataset.alternate=String(i)
      el.hidden=false
      el.disabled=!!alt.locked
      const caption=(alt.locked?'':promptCode(alt).slice(-1)+' ')+alt.label
      if(el.getAttribute('aria-label')!==caption)el.setAttribute('aria-label',caption)
      drawChoice(el,alt,camera,rowY+(i+1)*size,size)
    }
  }
  function drawChoice(context,choice,camera,rowY,total){
    let promptArt=context.art
    if(!promptArt){
      promptArt=context.art=document.createElement('canvas')
      promptArt.className='contextArt'
      promptArt.setAttribute('aria-hidden','true')
    }
    let x=innerWidth/2,y=innerHeight*.72
    if(choice.at){
      const [px,py,pz]=choice.at
      point.set(px,py,-pz).project(camera)
      if(point.z<1){
        x=(point.x+1)*innerWidth/2
        y=(1-point.y)*innerHeight/2
      }
    }
    const key=promptCode(choice).slice(-1)
    const button=choice.button??({Q:'B',F:'X',R:'Y'}[key]??'')
    const text=choice.caption??choice.label
    const fraction=choice.held??1
    if(promptArt.parentNode!==context)context.append(promptArt)
    if(promptArt.gamepad!==padMode()||promptArt.dataset.label!==text||promptArt.amount!==fraction||promptArt.key!==key||promptArt.locked!==!!choice.locked){
      promptArt.span=paintPrompt(text,!!choice.locked,promptArt,{key,button,held:fraction})
      promptArt.gamepad=padMode()
      promptArt.amount=fraction
      promptArt.key=key
      promptArt.locked=!!choice.locked
    }
    const [sx,sy]=axis(innerHeight,innerWidth,true)
    const w=Math.min(innerWidth-12,promptArt.span*sx/1000)
    const h=promptArt.height*sy/1000
    promptArt.style.width=promptArt.width*sx/1000+'px'
    promptArt.style.height=h+'px'
    context.style.width=w+'px'
    context.style.height=h+'px'
    context.style.left=Math.max(6,Math.min(innerWidth-w-6,x-h/2))+'px'
    const top=rowY??Math.max(6,Math.min(innerHeight-total-6,y-total/2))
    context.style.top=top+'px'
    return top
  }
  clear()
  for(const event of ['resize','controlschemechange'])window.addEventListener(event,()=>{paintHud();paintPanel()},{signal})
  signal.addEventListener('abort',()=>{host.classList.remove('campusGui');hud.remove();itemStatus.remove();touchLine.remove();screen.remove();aux.remove();other.remove();for(const b of altButtons)b.remove()},{once:true})
  function insert(id,image,page){
    if(!art){image?.close();return}
    art.images.get(id)?.close()
    if(image)art.images.set(id,image)
    else art.images.delete(id)
    for(const key of art.tint.keys())if(key.startsWith(id))art.tint.delete(key)
    if(modal?.state?.page===page)paintPanel()
  }
  const thumbnail=(slot,image)=>insert('school-thumb/'+slot,image,'SaveLoad')
  const photograph=(slot,image)=>insert('photo/'+slot,image,'Gallery')
  function aim(state){viewfinder=state;paintHud()}
  function speech(text){
    spoken=text
    paintHud()
  }
  function eventCaption(line,scale,observe,atDesk=false){
    if(office===atDesk&&watching===observe&&line===stageLine&&Math.abs(scale-stageScale)<.025&&!!scale===!!stageScale)return
    watching=observe
    office=atDesk
    stageLine=line
    stageScale=scale
    paintHud()
  }
  function drawSprite(ctx,w){if(art)sprite(ctx,w,art)}
  signal.addEventListener('abort',()=>{
    if(art)for(const [id,image] of art.images)if(id.startsWith('school-thumb/')||id.startsWith('photo/'))image.close()
  },{once:true})
  return {get investigation(){return policeCalled||modal?.tags==='Evidence'},
    get visionTag(){return source.get(118353)?.widgets[0]},vision,
    weaponSprite(name){
      const atlas=source.get(126084)?.widgets[0]?.atlas // KeyboardWeaponMenu / Weapon1
      return name&&art?.images.get(atlas+'/'+name)
    },
    resetItems(){hints.reset();itemStatus.textContent=''},
    ready,clock,notify,item,pickup,option,cinematic,struggle,weapons,holdPrompt,get holding(){return pressed},get secondaryHolding(){return secondaryHolding},thumbnail,photograph,aim,texture,drawLabel,drawSprite,speech,eventCaption,get lesson(){return modal?.state?.view},
    get navigation(){return !hud.hidden&&!interrupted&&!viewfinder&&!closeup&&!hidingHud&&!watching&&!weaponPanels},
    hide(){hud.hidden=true}}

}
