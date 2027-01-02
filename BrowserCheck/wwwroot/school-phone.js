// The game decides which application opens, the initial selection, what is
// available and how each app handles its controls. Pointer input takes the
// same path as pressing the corresponding buttons.
import {action,element} from './menus.js'
import {touchPhone} from './school-phone-touch.js'
import {menuSound} from './sound.js'
import {displayKey,watchWindow} from './browser-screen.js'

const arrows=['Up','Right','Down','Left']
const aliases={ShiftLeft:'LB',ControlLeft:'RB',KeyP:'B'}
function chooseIcon(from,to,move){
  const horiz=(to-1)%3-(from-1)%3
  const vert=Math.floor((to-1)/3)-Math.floor((from-1)/3)
  if(horiz)move((horiz+3)%3===1?'Right':'Left')
  for(let i=0;i<Math.abs(vert);i++)move(vert>0?'Down':'Up')
}
// RadarChart is painted with GL in the first-pass assembly, outside the
// NGUI renderer. Place its texture on the original chart transform.
export function chart({fields,era}){
  return (nodes,rows,prefabs,art,definition)=>{
    const options=definition.chart
    if(!options)return
    const parent=nodes.find(n=>n.name==='ReputationChart')
    const canvas=document.createElement('canvas')
    const k=170,size=4
    canvas.width=canvas.height=size*k
    const g=canvas.getContext('2d')
    g.translate(canvas.width/2,canvas.height/2)
    const color=([r,g,b,a])=>'rgba('+[r*255,g*255,b*255,a].join(',')+')'
    const [ring,fill,stroke,score]=options.colors[era].map(color)
    const radius=options.radarSize*k
    const circle=(x,y,r,body,line,thickness)=>{
      g.beginPath();g.arc(x,y,r,0,2*Math.PI)
      if(body){g.fillStyle=body;g.fill()}
      g.strokeStyle=line;g.lineWidth=thickness*k;g.stroke()
    }
    for(let i=3;i>0;i--)circle(0,0,radius*i/3,i===3?fill:null,ring,options.radarCirclesThickness)
    const {x:lo,y:hi}=options.radarRange
    const pts=fields.map(({value,name},i)=>{
      const a=2*Math.PI*(i/fields.length+options.rotationOffset/360)
      const x=Math.cos(a),y=-Math.sin(a)
      const r=(value-lo)/(hi-lo)*radius
      g.beginPath();g.moveTo(0,0);g.lineTo(x*radius,y*radius)
      g.strokeStyle=ring;g.lineWidth=k*options.radarLinesThickness;g.stroke()
      return {x,y,r,value,name}
    })
    g.beginPath()
    for(const {x,y,r} of pts)g.lineTo(x*r,y*r)
    g.closePath()
    g.fillStyle=score;g.strokeStyle=stroke;g.lineWidth=k*options.radarScoreLineThickness
    g.fill();g.stroke()
    g.textAlign='center';g.textBaseline='middle'
    const sh=options.scoreFontShadow,off=options.scoreFontShadowOffset
    function text(str,x,y,size){
      g.font=k*size+'px "'+(art.fonts.get(options.font)||'Arial')+'"'
      g.fillStyle=era?'black':color([sh.r,sh.g,sh.b,sh.a])
      g.fillText(str,x+off.x*k,y-off.y*k)
      g.fillStyle='white'
      g.fillText(str,x,y)
    }
    for(const {x,y,r,value,name} of pts){
      circle(x*r,y*r,.03*k,stroke,stroke,.01)
      const at=Math.min(radius-k*options.minFromRingDist,r+k*options.scoreFontLength)
      text(Math.round(value),x*at,y*at,options.scoreFontSize)
      text(name,x*(radius+options.fieldFontOffset*k),y*(radius+options.fieldFontOffset*k),options.fieldFontSize*.74)
    }
    const texture='reputation-chart'
    art.images.set(texture,canvas)
    const item={name:'Radar',tag:'Student',t:-1,active:1,parent:parent.t,p:[0,0,0],s:[1,1,1],r:[0,0,0,1],
      widgets:[{kind:'UITexture',texture,w:size,h:size,pivot:4,c:[1,1,1,1],enabled:1,z:50}]}
    nodes.push(item)
    rows.push(item)
  }
}
export function serviceReply(message){
  return (nodes,rows,prefabs)=>{
    const panel=nodes.find(n=>n.name==='TextMessage')
    if(!panel)return
    for(const source of prefabs.ServiceMessage??[]){
      const item={...source,tag:'TextMessage',t:-source.t,parent:source.parent?-source.parent:panel.t}
      if(!source.parent)item.p=message.at
      item.widgets=source.widgets.map(w=>w.kind==='UILabel'?{...w,text:message.text,h:message.height-36}:{...w,h:message.height})
      nodes.push(item)
      rows.push(item)
    }
  }
}

export function portraits(s){
  return (nodes,rows,prefabs)=>{
    const grid=rows[nodes.findIndex(r=>r.name==='PortraitGrid')]
    if(!grid)return
    const visibility={Friend:'friend',Darkness:'darkness',PrisonBars:'bars',FuneralFrame:'frame'}
    for(const [index,student] of s.portraits.entries()){
      if(Math.abs(grid.p[1]+student.p[1])>159)continue
      const clone=id=>-(100000*(index+1)+id)
      for(const source of prefabs.Portrait){
        if(source.name==='Panties')continue
        const item={...source,t:clone(source.t),parent:source.parent?clone(source.parent):grid.t}
        if(!source.parent){
          item.name='StudentPortrait'
          item.p=student.p
          item.r=[0,0,0,1]
          item.s=[1,1,1]
        }
        if(item.name==='Portrait')item.widgets=[{...source.widgets[0],texture:student.texture}]
        if(visibility[item.name])item.active=student[visibility[item.name]]
        nodes.push(item)
        rows.push(item)
      }
    }
  }
}
export function phoneAdjust(s){
  return (row,v,w)=>{
    if(row.name==='BusyLabel')v.active=false
    if(row.name==='PauseScreen'&&s.sideways)v.r=[0,0,Math.SQRT1_2,Math.SQRT1_2]
  }
}
// The arrow glyphs are children of the value labels. Their local Y is
// zero on every row, so hit-test the projected rows after all transforms.
function settingsPointer(entries,bounds,{state,choose}){
  const labels=entries.filter(({node,widget})=>node.tag==='Settings'&&node.name!=='SettingsLabel'&&widget.kind==='UILabel')
  const rows=labels.filter(({widget})=>!state.menu||/^<\s+>$/.test(widget.text)).map(bounds).sort((a,b)=>a.y-b.y)
  const left=Math.min(...labels.map(bounds).map(r=>r.x-r.rx))
  return (e,click)=>{
    const i=rows.findIndex(r=>Math.abs(r.y-e.clientY)<=r.ry)
    if(i<0||e.clientX<left)return false
    const {x,rx,ry}=rows[i]
    const span=state.menu?Math.min(rx,5.5*ry):rx
    if(e.clientX>x+span)return false
    if(click){
      const back=e.shiftKey||(e.clientX>=x-span&&e.clientX<x-ry)
      const key=state.menu?(back?'Left':'Right'):'A'
      menuSound(key)
      choose(i+1,false,key)
    }
    return true
  }
}
export function pauseHit({node},{state:s,input,select,student,choose}){
  if(s.files?.warning||s.files?.confirm){
    if(node.name.startsWith('Yes'))return ()=>input('A')
    if(node.name.startsWith('No'))return ()=>input('B')
    return
  }
  if(s.files&&node.parent?.name.startsWith('SaveSlot (')){
    const n=Number(node.parent.name.match(/\d+/)?.[0])
    if(n>=1&&n<=10)return ()=>choose(n)
  }
  if(s.album?.viewing&&node.tag==='Gallery')return ()=>input('B')
  if(s.rows){
    const i=s.rows.indexOf(node.id)
    if(i>0)return ()=>choose(i)
  }
  if(s.page==='Favor'&&node.tag==='Favor'){
    const i=['Schemes','Services','Drops','Bounty'].indexOf(node.name)
    if(i!==-1)return ()=>choose(i+1,true,'A')
    if(node.name==='HowToEarnPoints')return ()=>input('X')
  }
  if(s.page==='SchemeCategories'&&node.tag===s.page){
    const i=/\((\d)\)$/.exec(node.name)
    if(i)return ()=>choose(+i[1],true,'A')
  }
  if(s.page==='Students'){
    for(let n=node;n;n=n.parent){
      if(n.name==='StudentPortrait')return ()=>student(Math.floor(-n.id/100000))
    }
  }
  if(s.page==='Phone'){
    for(let n=node;n;n=n.parent){
      const index=s.icons.indexOf(n.id)
      if(index!==-1)return ()=>select(index+1)
    }
  }
  if(s.page==='Time'&&node.tag==='Time'){
    if(['Up','Down'].includes(node.name))return ()=>input(node.name)
    if(node.name==='TimeDisplay')return ()=>input('Right')
  }
  if(s.page==='Quit'){
    if(['YesLabel','YesButton'].includes(node.name))return ()=>input('A')
    if(['NoLabel','NoButton'].includes(node.name))return ()=>input('B')
    if(['HomeButton','HomeLabel'].includes(node.name))return ()=>input('X')
  }
}

export function schoolPhone({call,sheet,cabinets,signal,transition,finished,error,shortcut,refreshSettings,files,notify,photos,fromCamera,openMap,findItem}){
  let s,frame,unwatch,busy=false
  const step=key=>call('SchoolPhone',key)
  function skip(key){
    const state=call('PassTime',key)
    if(!state.active||state.ended){
      cancelAnimationFrame(frame)
      sheet.close()
      finished(state)
      return
    }
    const input=k=>{if(k==='B')skip('B')}
    const paper=sheet.show('waiting',input,{tags:'Hud,Controls',waiting:true})
    const caption=element(paper,'h2',null,state.current)
    caption.dataset.touchBar=JSON.stringify([['KeyQ','Stop waiting']])
    action(paper,'Q    Stop',()=>input('B'))
    frame=requestAnimationFrame(()=>{
      if(signal.aborted)return
      try{skip('Tick')}catch(e){sheet.close();error(e)}
    })
  }
  function select(id){
    chooseIcon(s.selected,id,step)
    change('A')
  }
  function category(from,to){
    const direction=from<to?'Right':'Left'
    for(let i=0;i<Math.abs(from-to);i++)step(direction)
    change('Refresh')
  }
  function leave(next){
    // Let the phone finish each native Back action before replacing it
    // with a map or guide. No extra key events or stale pause state.
    if(s.page==='Inventory')change('B')
    if(s.page==='Phone'&&s.show)change('B')
    if(!s.show&&!sheet.open)next()
  }
  function choose(index,horizontal=false,button){
    if(busy)return
    const grid=s.page==='Gallery'||s.page==='SaveLoad'
    const dx=grid?(index-1)%5-(s.index-1)%5:horizontal?index-s.index:0
    const dy=grid?Math.floor((index-1)/5)-Math.floor((s.index-1)/5):horizontal?0:index-s.index
    for(let i=0;i<Math.abs(dx);i++)step(dx>0?'Right':'Left')
    for(let i=0;i<Math.abs(dy);i++)step(dy>0?'Down':'Up')
    change(button??(index===s.index?'A':'Refresh'))
  }
  function student(id){
    const horizontal=(id-1)%5-(s.student-1)%5
    const vertical=Math.floor((id-1)/5)-Math.floor((s.student-1)/5)
    for(let i=0;i<Math.abs(horizontal);i++)step(horizontal>0?'Right':'Left')
    for(let i=0;i<Math.abs(vertical);i++)step(vertical>0?'Down':'Up')
    change('A')
  }
  async function saveOrLoad(action){
    busy=true
    try{
      if(!files)throw new Error('These slots are unavailable here.')
      const loaded=await files.execute(action)
      if(signal.aborted)return
      busy=false
      if(loaded){sheet.close();finished(loaded)}
      else change('Refresh')
    }catch(e){
      if(signal.aborted)return
      busy=false
      console.warn('School slot unavailable',e)
      const state=step('Close')
      sheet.close()
      finished(state)
      notify(e.message?.includes('slot')?e.message:'Unable to open this school file.')
    }
  }
  async function erase(slot){
    busy=true
    try{await photos.write(slot)}
    catch(e){if(!signal.aborted)notify(e.message)}
    finally{
      busy=false
      if(!signal.aborted)change('Refresh')
    }
  }
  function change(key){
    if(busy)return
    key=aliases[key]??key
    if(key==='KeyT'&&s?.page==='Time')key='B'
    if(![...arrows,'A','B','X','Y','LB','RB','Space','Open','Refresh'].includes(key))return
    if(fromCamera&&key==='B'){sheet.close();finished(s);return}
    const settings=s?.page==='Settings'
    s=step(key==='Refresh'?'':key==='Open'&&shortcut==='Quit'?'Quit':key)
    if(settings){
      displayKey(s,key,call)
      refreshSettings(s.page!=='Settings')
    }
    if(s.page==='Settings'){
      unwatch??=watchWindow(()=>change('Refresh'),signal)
    }else if(unwatch){
      unwatch()
      unwatch=null
    }
    if(s.album?.removed){erase(s.album.removed);return}
    if(s.album)photos?.show()
    if(s.files?.action){saveOrLoad(s.files);return}
    if(s.scene){sheet.close();transition(s);return}
    if(!s.show){
      if(s.skip&&cabinets)cabinets.wait(finished)
      else if(s.skip)skip('Tick')
      else{sheet.close();finished(s)}
      return
    }
    if(key==='Open'&&typeof shortcut==='number'&&s.page==='Phone'){select(shortcut);return}
    const current=s
    const touchPanel=!fromCamera&&['Phone','Inventory','SaveLoad','Time'].includes(s.page)?
      touchPhone(s,{
        select,category,back:()=>change('B'),
        map:openMap&&(()=>leave(openMap)),find:findItem&&(()=>leave(findItem)),
        chooseSlot:id=>{if(current===s)choose(id,false,'Refresh')},
        adjustTime:(digit,dir)=>{
          if(current!==s||busy)return
          if(s.index!==digit)step(s.index%3===digit-1?'Right':'Left')
          change(dir)
        },
        input:key=>{if(current===s)change(key)},
      }):null
    const paper=sheet.show('phone',change,{
      touchPanel,tags:s.page==='Tutorial'?'Tutorial':'Pause,'+s.page+',Controls',state:s,hit:pauseHit,select,choose,student,adjust:phoneAdjust(s),
      advance:s.page==='Tutorial',pointer:s.page==='Settings'?settingsPointer:null,
      expand:s.portraits?portraits(s):s.chart?chart(s.chart):s.message?serviceReply(s.message):null,
    })
    element(paper,'h2',null,s.description||s.page)
    if(s.message)element(paper,'p',null,s.message.text)
    for(let i=0;i<s.prompt.length;i++){
      const step=['A','B','X','Y','Down','Right','LB'][i]
      if(s.prompt[i])action(paper,s.prompt[i],()=>change(step))
    }
  }
  change('Open')
}
