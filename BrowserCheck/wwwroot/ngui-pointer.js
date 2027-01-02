// Build pointer regions from the very same projected NGUI widgets used for
// drawing. A control can have several pieces, including a separate text label.
import {pointedWeek} from './stages.js'
const move=(n,positive='Down',negative='Up')=>Array(Math.abs(n)).fill(n>0?positive:negative)
function grid(from,to,columns){
  const row=n=>Math.floor((n-1)/columns)
  const column=n=>(n-1)%columns
  return [...move(row(to)-row(from)),...move(column(to)-column(from),'Right','Left')]
}
function byRow(a,b){
  return Math.abs(a.y-b.y)<Math.min(a.h,b.h)/2?a.x-b.x:a.y-b.y
}
function bounds(t,ox,oy,w,h){
  const [a,b,c,d,x,y]=t
  const cx=ox+w/2,cy=oy+h/2
  return {x:x+cx*a+cy*c,y:y+cx*b+cy*d,w:Math.abs(w*a)+Math.abs(h*c),h:Math.abs(h*d)+Math.abs(w*b)}
}
export function projectedControl(controls,node,w,t,x,y,text,project){
  const box=bounds(t,x,y,w.w,w.h)
  for(let clip=node.clip;clip;clip=clip.outer){
    const [xc,yc,width,height]=clip.range
    const parent=project(clip.node)
    if(!parent)return
    const frame=bounds(parent,xc-width/2,-yc-height/2,width,height)
    if(Math.abs(frame.x-box.x)>frame.w/2||Math.abs(frame.y-box.y)>frame.h/2)return
  }
  const ink=text?bounds(t,x+text.x,y+text.y,text.w,text.h):null
  controls.push({...box,node,wid:w,ink})
}
function union(a,b){
  const left=Math.min(a.x-a.w/2,b.x-b.w/2),right=Math.max(a.x+a.w/2,b.x+b.w/2)
  const top=Math.min(a.y-a.h/2,b.y-b.h/2),bottom=Math.max(a.y+a.h/2,b.y+b.h/2)
  return {x:(left+right)/2,y:(top+bottom)/2,w:right-left,h:bottom-top}
}
function add(record,item,keys,rect=item){
  if(!keys.length||!keys.every(k=>record.bindings[k]))return
  const action=keys.length===1?record.bindings[keys[0]]:()=>record.send(...keys)
  const {x,y,w,h}=rect
  record.hits.push({key:keys.at(-1),x,y,rx:w/2,ry:h/2,node:item.node,action})
}
function prompts(record,controls,keyMap){
  const {s,bindings}=record
  let icons=[]
  for(const item of controls){
    const name=item.wid.sprite
    const key=Object.hasOwn(keyMap,name)?name:Object.keys(keyMap).find(k=>keyMap[k]===name)
    if(key&&bindings[key])icons.push({...item,key,box:item})
  }
  // A calendar dialog leaves the underlying controls visible. Its buttons
  // occupy a higher NGUI depth and are the only ones still taking input.
  if(s.scene==='CalendarScene'&&(s.reset||s.resetConfirmation||s.resetError||s.confirmSkip||s.won)||
     s.scene==='WeekSelectScene'&&s.confirm){
    const depth=Math.max(...icons.map(i=>i.wid.z))
    icons=icons.filter(i=>i.wid.z===depth)
  }
  if(!icons.length)return
  for(const {node,ink} of controls){
    if(!ink)continue
    let target,gap=Infinity
    for(const icon of icons){
      if(node===icon.node.parent||node.parent===icon.node&&ink.w<icon.w*.7)continue
      const dx=Math.abs(ink.x-icon.x),dy=Math.abs(ink.y-icon.y)
      const horizontal=dy<icon.h*.55&&dx>icon.w*.35
      const vertical=dx<icon.w*.5&&dy>icon.h*.35
      if(!horizontal&&!vertical)continue
      const distance=horizontal?dx-(ink.w+icon.w)/2:dy-(ink.h+icon.h)/2
      if(distance<-icon.w*.35||distance>icon.w*1.05||distance>=gap)continue
      if(icon.node.parent!==node.parent&&icon.node.parent?.parent!==node.parent&&node.parent?.parent!==icon.node.parent)continue
      target=icon
      gap=distance
    }
    if(target)target.box=union(target.box,ink)
  }
  for(const icon of icons){
    const box=icon.box
    const padding=Math.min(7,icon.h*.2)
    add(record,icon,[icon.key],{...box,w:Math.max(30,box.w+padding*2),h:Math.max(30,box.h+padding*2)})
  }
}
function teaChoices(record,controls){
  if(!record.s.choice)return
  for(const [name,key] of [['NormalTea','A'],['DruggedTea','B']]){
    const label=controls.find(c=>c.node.name===name)
    if(!label)continue
    const ink=label.ink??label
    add(record,label,[key],{...ink,w:ink.w+12,h:ink.h+12})
    const cup=record.s.cupBounds?.[key]
    if(cup){
      const [x,y,r]=cup
      const size=2*r*innerHeight
      add(record,label,[key],{x:innerWidth/2+x*innerHeight,y:innerHeight/2+y*innerHeight,w:size,h:size})
    }
  }
}
function serviceControls(record,controls){
  const s=record.s
  const dialog=s.menu===2&&(s.confirm||s.result)||s.menu===3&&s.itemConfirm||s.menu===4&&s.ransom
  for(const item of controls){
    const {name,parent}=item.node
    if(dialog){
      if(name==='YesBG'||name==='OKBG')add(record,item,['A'])
      if(name==='NoBG')add(record,item,['B'])
      continue
    }
    const group=parent?.name??''
    const n=Number(group.match(/\((\d+)\)$/)?.[1])
    if(!n)continue
    if(s.menu===1&&name==='Bullet'&&group.startsWith('BulletParent ')){
      add(record,item,[...move(n-s.selected),'A'])
    }else if(s.menu===2&&name==='Polaroid'&&group.startsWith('Polaroid ')){
      add(record,item,grid(s.targetSelected,n,5))
    }else if(s.menu===3&&name==='BG'&&group.startsWith('ItemParent ')){
      const price=controls.find(i=>i.node.parent===parent&&i.node.name==='CostBG')
      add(record,item,move(n-s.itemSelected),price?union(item,price):item)
    }
  }
}
function streetControls(record,controls){
  const {store,streetStory}=record.s
  if(streetStory==='Services')serviceControls(record,controls)
  if(streetStory==='Store'&&store){
    const row=controls.find(x=>x.node.id===12040)
    if(!row)return
    for(const item of controls){
      const n=Number(item.node.name.match(/^Item \((\d+)\)$/)?.[1])
      if(!n||n>store.products.length)continue
      add(record,item,move(n-store.selected),{...row,y:item.y})
    }
  }
  if(streetStory==='Cafe'){
    for(const item of controls){
      if(item.node.id===12588||item.node.name==='EnterBG')add(record,item,['A'])
      if(item.node.id===12967||item.node.name==='LeaveBG')add(record,item,['B'])
    }
  }
}
function arrows(record,controls){
  const {s}=record
  for(const direction of ['Left','Right']){
    const rows=controls.filter(x=>x.node.name.includes(direction+'Arrow')&&x.wid.kind==='UISprite').sort(byRow)
    // The selected appearance row draws a second, highlighted arrow pair.
    let row=0,last
    for(const item of rows){
      if(last&&Math.abs(last.y-item.y)<item.h/3&&Math.abs(last.x-item.x)<item.w/3)continue
      row++
      last=item
      const prepare=s.scene==='SenpaiScene'?move(row-s.selected):[]
      add(record,item,[...prepare,direction],{...item,w:Math.max(32,item.w*1.5),h:Math.max(32,item.h*1.4)})
    }
  }
}
function displaySettings(record,controls){
  const named=name=>controls.find(c=>c.node.name===name)
  for(const [i,name] of ['Resolution','FullScreen','Quality'].entries()){
    const item=named(name),value=named(name+'Label')
    if(!item?.ink||!value?.ink)continue
    add(record,item,[...move(i+1-record.s.id),'Right'],union(item.ink,value.ink))
  }
  const next=named('Continue')
  if(next?.ink)add(record,next,['A'],next.ink)
  for(const item of controls){
    const vertical=item.wid.sprite==='UpDown_Keys'
    if(!vertical&&item.wid.sprite!=='LeftRight_Keys')continue
    const label=named(vertical?'Label_UpDown':'Label_LeftRight')
    if(label?.ink)add(record,label,[vertical?'Down':'Right'],label.ink)
    for(const side of [-1,1]){
      const key=vertical?(side<0?'Up':'Down'):(side<0?'Left':'Right')
      const rect=vertical?{...item,y:item.y+side*item.h/4,h:item.h/2}:{...item,x:item.x+side*item.w/4,w:item.w/2}
      add(record,item,[key],rect)
    }
  }
}
function corkboard(record,controls){
  const {s,entries}=record
  if(s.phase!==7)return
  // The scroller clips most rows. Number the whole grid before matching
  // projected tiles so a tap after scrolling still selects the right item.
  const tiles=entries.filter(({widget,node})=>widget.kind==='UITexture'&&node.parent?.parent?.name==='IconPanel')
    .map(({node})=>node).sort((a,b)=>b.m.elements[13]-a.m.elements[13]||a.m.elements[12]-b.m.elements[12])
  for(const item of controls){
    const index=tiles.indexOf(item.node)+1
    if(index)add(record,item,index===s.selected?['A']:grid(s.selected,index,3))
  }
}
function calendar(record,controls){
  const s=record.s
  if(s.reset||s.resetConfirmation||s.resetError||s.confirmSkip||s.won)return
  // These captions are the controls. Derive hit boxes from the actual
  // text, including the moving Continue label, without an invisible keycap.
  const actions={'Reset Week':'B',Stats:'X',Skip:'Y',Continue:'A'}
  for(const item of controls){
    if(!item.ink)continue
    const {tag,name,parent}=item.node
    const key=s.stats?tag==='Stats'&&name==='BackLabel'&&'B':tag==='Calendar'&&actions[parent?.name]
    if(key)add(record,item,[key],{...item.ink,w:item.ink.w+26,h:Math.max(44,item.ink.h+10)})
  }
  if(s.stats)return
  const dates=controls.filter(c=>c.node.name==='DayNumber'&&c.wid.kind==='UILabel').sort((a,b)=>a.x-b.x)
  const today=dates[s.day]
  if(today){
    const marker=controls.find(c=>c.node.name==='Highlight')
    add(record,today,['A'],marker??today)
  }
}
export function pointedSleeve(record,e){
  const {s}=record
  if(s.scene!=='WeekSelectScene'||s.mode!=='week'||s.confirm)return
  const n=pointedWeek(e)
  if(!n||!s.era&&n>2)return
  return {action:n===s.week?record.bindings.A:()=>record.send(...grid(s.week,n,5))}
}
function startingWeek(record,controls){
  const {s}=record
  if(s.confirm)return
  for(const item of controls){
    const name=item.node.name
    if(name==='SelectLabel'&&item.ink){
      const {x,w,h}=item.ink
      for(const [i,k] of ['Right','Left'].entries())
        add(record,item,[k],{...item.ink,x:x+w/2-h*(i+.5),w:h})
    }
    if(name==='UpArrow'||name==='DownArrow')add(record,item,[name==='UpArrow'?'Up':'Down'])
    if(s.mode==='week')continue
    const group=/^(Rival Status|Details) Set ([12])$/.exec(name)
    if(!group)continue
    // The two columns each contain five rivals (two lines and a blank
    // separator) and four editable statistics below a single header.
    const rivals=group[1]==='Rival Status'
    const column=Number(group[2])-1
    const current=s.mode==='rivals'?s.rival-1:s.detail-1
    const stride=s.mode==='rivals'?5:4
    const currentRow=current%stride+(s.mode==='rivals'?0:5)
    const dy=item.h/(rivals?14:5)
    for(let i=0;i<(rivals?5:4);i++){
      const y=item.y-item.h/2+(rivals?i*3+1:i+1.5)*dy
      const steps=move(column-Math.floor(current/stride),'Right','Left')
      steps.push(...move(i+(rivals?0:5)-currentRow))
      add(record,item,steps,{...item,y,h:(rivals?2.5:1)*dy})
    }
  }
}
function titleFiles(record,controls){
  const {s}=record
  if(s.difficulty){
    for(const suffix of ['Easy','Hard']){
      const hard=suffix==='Hard'
      const rows=controls.filter(x=>x.node.name.endsWith(suffix)&&x.wid.kind==='UILabel').sort(byRow)
      rows.forEach((item,i)=>{
        const n=s.toggles.length-rows.length+i
        if(n<s.limit)return
        const keys=move(n-s.difficultyId)
        if(!!s.toggles[n]!==hard)keys.push(hard?'Right':'Left')
        add(record,item,keys,{...item,w:item.w*1.06,h:item.h*1.38})
      })
    }
  }else if(s.challenge){
    const tiles=controls.filter(x=>x.wid.kind==='UITexture').sort(byRow)
    tiles.forEach((item,i)=>add(record,item,[...grid(s.challengeId,i+1,4),'A']))
  }
}
function titleSettings(record,controls){
  const {s}=record
  const labels=controls.filter(x=>x.wid.kind==='UILabel'&&x.node.name!=='SettingsLabel')
  if(!s.submenu){
    labels.sort(byRow).forEach((item,i)=>add(record,item,[...move(i+1-s.choice),'A']))
    return
  }
  const brackets=labels.filter(x=>/^<\s+>$/.test(x.wid.text)).sort(byRow)
  brackets.forEach((bracket,i)=>{
    const option=labels.find(v=>v.x<bracket.x-v.h&&Math.abs(v.y-bracket.y)<v.h*.35)
    const select=move(i+1-s.choice)
    if(option)add(record,option,[...select,'Right'],option.ink??option)
    const rect=bracket.ink??bracket
    const extension=rect.h*.7
    const span=rect.w/2+extension
    // The side arrows can cycle through more than two values.
    for(const side of [-1,1]){
      const x=rect.x+side*span/2
      add(record,bracket,[...select,side<0?'Left':'Right'],{...rect,x,w:span})
    }
  })
}
function title(record,controls){
  const {s}=record
  if(s.phase===3)titleFiles(record,controls)
  if(s.phase===6)titleSettings(record,controls)
  if(s.phase===4){
    if(controls.some(x=>/ResetLabel|ConfirmBlock/.test(x.node.name)))return
    for(const item of controls){
      const match=/^Icon \((\d+)\)$/.exec(item.node.name)
      if(!match)continue
      const n=Number(match[1])
      if(s.zoom){
        if(n===s.item)add(record,item,['B'])
      }else if(n===s.item)add(record,item,['A'])
      else add(record,item,grid(s.item,n,s.listColumns))
    }
  }
  if(s.phase===5){
    const tiles=controls.filter(x=>x.node.name==='Frame').sort(byRow)
    const selected=s.row*s.columns+s.column+1
    tiles.forEach((item,i)=>add(record,item,grid(selected,i+1,s.columns)))
  }
  if(s.phase===7){
    const tiles=controls.filter(x=>x.node.name==='BG'&&x.wid.sprite===(s.submenu?'Square':'Circle')).sort(byRow)
    for(const [i,item] of tiles.entries()){
      if(!s.submenu)add(record,item,[...move(i+1-s.choice),'A'])
      else if(s.entries?.[i+1])add(record,item,grid(s.entry,i+1,4))
    }
  }
}
function editor(record,controls){
  const {s,bindings}=record
  const names=['FemaleUniform','MaleUniform','Gender','ResetData','LoadData','SaveData','TitleScreen']
  for(const item of controls){
    const {node,wid,x,y,w,h}=item
    if(s.edit.includes('Initializing')){
      if(s.confirm>0)continue
      const option=names.findIndex(name=>node.name===name+'Window'||node.name===name+'Bubble')
      if(option!==-1)add(record,item,[...move(option+1-s.initial),'A'])
    }
    if(s.edit.includes('ViewingStudents')&&node.student!=null)
      add(record,item,s.selected===node.student?['A']:move(node.student-s.selected))
    if(s.edit.includes('EditingStudent')){
      const index=[39780,39840,39598].indexOf(wid.id)
      if(index>=0&&bindings.editLabel)
        record.hits.push({x,y,rx:w/2,ry:h/2,node,action:()=>bindings.editLabel(index,item)})
    }
  }
}
export function collectControls(record,controls,keyMap){
  if(!controls.length)return
  prompts(record,controls,keyMap)
  arrows(record,controls)
  if(record.scene==='CustomModeScene')editor(record,controls)
  if(record.scene==='SchoolScene'&&record.s.loss){
    const choices=[180750,178381,172542,132364]
    for(const item of controls){
      const letter=item.node.parent?.id===129809
      const n=letter?5:choices.indexOf(item.node.id)+1
      if(!n||!item.ink||n>record.s.count)continue
      const box=item.ink
      add(record,item,[...move(n-record.s.selected),'A'],{...box,w:Math.max(letter?32:80,box.w+12),h:Math.max(16,box.h+4)})
    }
  }
  if(record.scene==='StreetScene')streetControls(record,controls)
  if(record.scene==='KokonaTutorialScene'&&record.s.phase===5){
    for(const item of controls){
      const {name}=item.node
      if(name!=='YesBG'&&name!=='NoBG')continue
      add(record,item,[name==='YesBG'?'A':'B'],{...item,w:Math.max(44,item.w),h:Math.max(44,item.h)})
    }
  }
  if(record.scene==='LivingRoomScene')teaChoices(record,controls)
  if(record.scene==='ResolutionScene')displaySettings(record,controls)
  if(record.scene==='HomeScene'&&record.s.tag==='Scheme')corkboard(record,controls)
  if(record.scene==='CalendarScene')calendar(record,controls)
  if(record.scene==='WeekSelectScene')startingWeek(record,controls)
  if(record.scene==='NewTitleScene')title(record,controls)
}
