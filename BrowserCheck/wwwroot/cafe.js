// Sprite canvases are the native dimensions of the two orthographic cameras.
// All placement, sprite rectangles and animation keys come from the installation.
import {setHint,element,action} from './menus.js'

async function loadCafe(get,signal){
  const raw=await (await get('cafe',signal)).arrayBuffer()
  const n=new DataView(raw).getUint32(0,true)
  const {sprites,rooms,clips}=JSON.parse(new TextDecoder().decode(new Uint8Array(raw,4,n)))
  const images=new Map()
  const free=()=>new Set(images.values()).forEach(v=>v.image.close())
  try{
    const ids=Object.keys(sprites)
    for(let i=0;i<ids.length;i+=24){
      signal.throwIfAborted()
      await Promise.all(ids.slice(i,i+24).map(async id=>{
        const [name,dx,dy,index,size,border]=sprites[id]
        const image=await createImageBitmap(new Blob([new Uint8Array(raw,4+n+index,size)],{type:'image/png'}))
        if(signal.aborted){image.close();return}
        const entry={image,dx,dy,border}
        images.set(id,entry)
        images.set(name,entry)
      }))
    }
    signal.throwIfAborted()
    return {images,rooms,clips,free}
  }catch(e){free();throw e}
}

export function cafe({s,view,bar,dialog,call,get,metadata,guard,advance}){
  const cancel=new AbortController(),signal=cancel.signal
  const screen=element(view,'div','cafeStage')
  const canvas=element(screen,'canvas','cafe')
  const surface=canvas.getContext('2d')
  const load=element(screen,'span','worldStatus','Opening café…')
  const controls=element(screen,'div','service')
  const footer=element(bar,'span',null)
  setHint(footer,'E    Select')
  const held=new Set()
  let art,frame=0,state=s,keys='',time=0,last=0,carry=0,signature='',face=-1
  let dest=null,drawList,previousPage=0,flipTime=1,displayTime=0
  const X=x=>canvas.width/2+x*100
  const Y=y=>180-y*100
  const loc=name=>drawList.find(row=>row[0]===name)
  function sprite(key,x,y,flip=false,sx=1,sy=sx){
    const asset=art.images.get(key)
    if(!asset)return
    const {image,dx,dy}=asset
    surface.save()
    surface.translate(Math.round(x),Math.round(y))
    surface.scale(flip?-sx:sx,sy)
    surface.drawImage(image,dx,dy)
    surface.restore()
  }
  // Unity's Sliced draw mode scales the centre without stretching pixel borders.
  function panel(key,x,y,w,h){
    const {image,border:[left,top,right,bottom]}=art.images.get(key)
    const xs=[0,left,image.width-right,image.width],ys=[0,top,image.height-bottom,image.height]
    const tx=[0,left,w-right,w],ty=[0,top,h-bottom,h]
    const x0=Math.round(x-w/2),y0=Math.round(y-h/2)
    for(let i=0;i<3;i++)for(let j=0;j<3;j++){
      const u=xs[i],v=ys[j],width=xs[i+1]-u,height=ys[j+1]-v
      if(width*height>0)surface.drawImage(image,u,v,width,height,x0+tx[i],y0+ty[j],tx[i+1]-tx[i],ty[j+1]-ty[j])
    }
  }
  function render(row,id=row[1]){
    const [,,x,y,,sx,sy,flip,,mode,w,h]=row
    if(mode===1)panel(id,X(x),Y(y),w,h)
    else sprite(id,X(x),Y(y),flip,sx,sy)
  }
  function track(name,t,x,y,flip=false){
    const [duration,frames,events]=art.clips[name]
    const pos=t%duration
    sprite(frames[Math.floor(pos/duration*frames.length)],x,y,flip)
    const event=events.findLast(v=>v[0]<=pos)
    return event?[x+(flip?-event[1]:event[1]),y-event[2]]:[x,y]
  }
  function fill(key,x,y,ratio,scale=1){
    const w=art.images.get(key).image.width*scale
    surface.save()
    surface.beginPath()
    surface.rect(Math.round(x-w/2),0,Math.round(w*Math.min(1,Math.max(0,ratio))),canvas.height)
    surface.clip()
    sprite(key,x,y,false,scale)
    surface.restore()
  }
  function buttonArea(text,x,y,w,h,handler,selected){
    const b=action(controls,'',handler,'tapRegion')
    b.setAttribute('aria-label',text)
    b.setAttribute('aria-current',String(selected))
    Object.assign(b.style,{left:x/canvas.width*100+'%',top:y/canvas.height*100+'%',width:w/canvas.width*100+'%',height:h/canvas.height*100+'%'})
  }
  function menu(){
    const {book,choice}=state
    const pages=['Cover','Main','Difficulty','Controls','Credits']
    const elapsed=displayTime-flipTime
    const order=[]
    for(let i=0;i<pages.length;i++){
      const before=i<previousPage,after=i<book
      const t=before===after?+after:Math.max(0,Math.min(1,elapsed/art.clips['Cover Flip'][0]))
      const index=before===after?6*t:Math.round((before?1-t:t)*6)
      const layer=index<3?10-i:i
      const page=pages[i]
      order.push([layer,page,index])
    }
    render(loc('Menu Table'))
    for(const [,page,index] of order.sort((a,b)=>a[0]-b[0])){
      render(loc(page),page+' '+index)
      if(page==='Cover'&&state.era&&index<3)render(loc('Ryoba'),'Ryoba'+(index+1))
    }
    const rows=book===1?['Start','Controls','Credits','Exit']:book===2?['Easy','Medium','Hard']:[]
    if(rows.length&&elapsed>=.4)render(loc(rows[choice]+' Button'))
    const sig='book'+book+choice
    if(sig!==signature){
      controls.replaceChildren()
      if(rows.length){
        rows.forEach((text,i)=>{
          const [,,x,y,,,,,,,w,h]=loc(text+' Button')
          buttonArea(text,X(x)-w/2,Y(y)-h/2,w,h,()=>{
            for(let n=0;n<rows.length&&state.choice!==i;n++)press(i>state.choice?'Down':'Up')
            press('A')
          },choice===i)
        })
        setHint(footer,'↑ ↓    Choose     E    Select     Q    Back')
      }else{
        buttonArea('Back',0,0,640,360,()=>press('B'),true)
        setHint(footer,'Q    Back')
      }
      signature=sig
    }
    canvas.dataset.page=String(book)
    canvas.dataset.choice=String(choice)
  }
  const food=(i,x,y,small=false)=>{
    if(i>=0)sprite('27/'+metadata.foods[i][small?3:2],x,y)
  }
  function customer(c){
    const walk=c.state===0||c.state===5
    const x=X(c.x),y=Y(-1.14)
    const mood=c.patience>65?'Happy':c.patience>32?'Neutral':'Angry'
    const move=c.state===1?'Sit Menu':c.state===2?'Sit Talking':c.state===4?'Sit Eat':(walk?'Walk ':'Sit ')+mood
    const flip=c.state===5||(!walk&&c.seat%2===1)
    const prefix=c.male?'Male ':'Female '
    const [hx,hy]=track(prefix+move,time,x,y,flip)
    // A one-frame idle holds the preceding talking pose.
    const resting=move==='Sit Happy'
    sprite('27/'+c.hair,hx+(resting?(flip?-4:4):0),hy+(resting?1:0),flip)
    if(move==='Sit Angry')track('Throb Sit',time,x+3,y-8,flip)
    if(c.state===1||c.state===3){
      sprite('Patience Bar BG',x,y-40)
      fill('Patience Bar',x+5,y-42,c.patience/100)
    }
    if(c.order>=0&&!state.shift.menu){
      sprite('Speech Bubble_2',x+30,y-40)
      food(c.order,x+31,y-44)
    }
    if(c.target)sprite('Interaction Indicator',x,y-60)
  }
  const plateX=i=>X(2.812-.214*i)
  function room(a){
    for(const row of drawList){
      if(/^(Maid Cafe |Lamp|Window|Serving Counter|Trash Can|Oven|Door|Left Chair|Right Chair|Left Table|Middle Table|Right Table)/.test(row[0])){
        if(row[0]==='Door'&&a.diners.some(c=>c.x< -3.55))render(row,'Door_0')
        else render(row)
      }
    }
    render(loc('Timer'))
    fill('Timer Sand',X(.35),Y(.926),a.remaining/a.duration)
    track('Cooking',a.cooking<0?0:time,X(3.419),Y(-1.24))
    if(a.cooking>=0){
      render(drawList.find(row=>row[0]==='Cooking Bar'&&row[8]===5))
      fill('Cooking Bar',X(3.469),Y(-.626),a.progress)
    }
    a.ready.forEach((f,i)=>{
      food(f,plateX(i),Y(-1.328),true)
      sprite('Cooling Bar BG',plateX(i),Y(-1.20),false,.35)
      fill('Cooling Bar',plateX(i)+2,Y(-1.19),a.heat[i],.35)
    })
    for(const diner of a.diners)customer(diner)
    const moving=!!keys&&!a.menu
    const pf=(state.era?'80s ':'')+(a.tray>=0?(moving?'Tray':'Tray Blink'):(moving?'Walk':'Blink'))
    const cycle=moving?time:time%3<art.clips[pf][0]?time%3:0
    const [tx,ty]=track(pf,cycle,X(a.player),Y(-1.322),face<0)
    if(a.tray>=0)food(a.tray,tx,ty,true)
    const remaining=a.countdown>0?a.countdown-1:a.remaining
    if(remaining<=3&&!a.done){
      sprite(remaining>0?String(Math.ceil(remaining)):'Start!',X(.166),Y(.455))
    }
  }
  function amount(value,x,y,scale){
    const digits=('$'+value.toFixed(2)).split('')
    digits.forEach((ch,i)=>{
      const suffix=ch==='$'?'Dollar':ch==='.'?'Period':ch
      sprite('Numbers_'+suffix,x+(i-(digits.length-1)/2)*23*scale,y,false,scale)
    })
  }
  function results(a,refresh){
    if(a.failed){
      surface.fillStyle='black'
      surface.fillRect(0,0,820,460)
      render(loc('Game Over Sprite'))
      render(loc('Back Background'))
      render(drawList.find(row=>row[0]==='Back'&&row[8]===98))
    }else{
      render(loc('Tip Page'))
      const labels=['Tips Text','End Buttons','Tips','Wage','Total','Back Button']
      for(const row of drawList)if(labels.includes(row[0])||row[0]==='Back'&&row[8]===16)render(row)
      const slots=drawList.filter(row=>row[0].startsWith('End Card Tip')).sort((a,b)=>b[3]-a[3]||a[2]-b[2])
      a.tips.slice(0,slots.length).forEach((tip,i)=>{
        const row=slots[i]
        render(row)
        amount(tip,X(row[2]),Y(row[3]),.72)
      })
      amount(a.pay,X(2.219),Y(1.127),1)
      amount(a.wages,X(-.737),Y(-2.128),1)
    }
    if(refresh)buttonArea('Continue',0,0,820,460,()=>press('A'),true)
    setHint(footer,'E    Continue')
  }
  function service(a){
    const prompts=['Choose Plate','Grab Plate','Kitchen Menu','Place Order','Take Order','Toss Plate','Give Food']
    render(loc('Interaction Menu'))
    render(loc('Interaction Menu White'))
    if(a.action<7){
      render(loc('E Key'))
      render(loc(prompts[a.action]))
    }
    if(a.back){
      render(loc('Q Key'))
      render(drawList.find(row=>row[0]==='Back'&&row[8]===1))
    }
    for(const name of ['Move','Left Key','Right Key'])render(loc(name))
    setHint(footer,a.menu?'← →    Select     E    Confirm     Q    Back':'A D    Move     E    '+(prompts[a.action]||'Interact'))
  }
  function kitchen(a,refresh){
    const {menu,option,choice,ready}=a
    const index=menu===3?2:menu===4?1:option
    const positions=[[X(2.03),Y(-.73),100],[X(3.2),Y(-1.1),28],[X(3.42),Y(-.44),68]]
    const [x,y,w]=menu===2?[plateX(option),Y(-1.08),17]:positions[index]||positions[2]
    surface.save()
    surface.beginPath()
    surface.rect(0,0,820,460)
    surface.ellipse(x,Math.max(y+28,312),w,menu===2?20:w*.85,0,0,Math.PI*2)
    surface.fillStyle='#000c'
    surface.fill('evenodd')
    surface.restore()
    sprite('Interaction Indicator',x,y)
    const current=menu===3?choice:option
    const rows=menu===1?['Choose plate','Discard','Order']:menu===2?ready:metadata.foods.map((_,i)=>i)
    const slots=drawList.filter(row=>/^Menu Slot/.test(row[0])).sort((a,b)=>a[2]-b[2])
    if(menu===3){
      render(loc('Menu Background'))
      slots.forEach((row,i)=>{
        render(row)
        food(i,X(row[2]),Y(row[3]))
      })
      sprite('Menu Selector',X(a.selector),Y(-.392))
    }
    if(!refresh||menu===4)return
    rows.forEach((v,i)=>{
      if(menu===1&&(i===0&&!ready.length||i===1&&a.tray<0))return
      const text=menu===1?v:metadata.foods[v][0]
      const [cx,cy,width,height]=menu===1?[positions[i][0],315,[156,32,57][i],94]:
        menu===2?[plateX(i),307,21,42]:[X(slots[i][2]),Y(slots[i][3]),52,52]
      buttonArea(text,cx-width/2,cy-height/2,width,height,()=>{
        for(let k=0;k<rows.length&&state.shift.menu===menu&&i!==(menu===3?state.shift.choice:state.shift.option);k++)press('Right')
        if(state.shift.menu===menu&&i===(menu===3?state.shift.choice:state.shift.option))press('A')
      },i===current)
    })
  }
  function play(){
    const a=state.shift
    room(a)
    const sig=[a.menu,a.option,a.choice,a.ready.join(),a.done,a.action,a.back].join('|')
    const refresh=signature!==sig
    if(refresh)controls.replaceChildren()
    signature=sig
    canvas.dataset.mode=String(a.menu)
    canvas.dataset.time=Math.max(0,a.remaining).toFixed(1)
    canvas.dataset.position=a.player.toFixed(2)
    canvas.dataset.status=a.done?'done':a.countdown>0?'countdown':'playing'
    if(a.done){results(a,refresh);return}
    if(a.menu)kitchen(a,refresh)
    else{
      if(a.range)render(loc('Interaction Indicator Kitchen'))
      if(refresh){
        a.stations.forEach((x,i)=>buttonArea('Seat '+(i+1),X(x)-38,140,76,221,()=>dest=x,false))
        buttonArea('Kitchen',510,140,305,221,()=>dest=1.18,false)
      }
    }
    service(a)
    if(refresh){
      if(a.action<7)buttonArea('Interact',540,382,164,21,()=>press('A'),true)
      if(a.back)buttonArea('Back',540,403,164,18,()=>press('B'),false)
    }
  }
  function paint(){
    if(!art||signal.aborted)return
    surface.fillStyle='black'
    surface.fillRect(0,0,canvas.width,canvas.height)
    if(state.book)menu()
    else play()
  }
  function step(key,n){
    const result=call('Cafe',key,n)
    if(result.book&&result.book!==state.book){previousPage=state.book;flipTime=displayTime}
    state=result
    if(result.scene!==s.scene||result.next)advance(result)
    return result
  }
  function press(key){
    if(!art||signal.aborted||dialog.open)return
    guard(()=>{
      if(state.shift?.done&&key!=='A')return
      dest=null;held.clear();keys=''
      step(key,state.book?1:2)
      paint()
    })
  }
  const inputs={KeyW:'Up',KeyS:'Down',ArrowUp:'Up',ArrowDown:'Down',KeyA:'Left',KeyD:'Right',ArrowLeft:'Left',ArrowRight:'Right',KeyE:'A',Enter:'A',KeyQ:'B',Escape:'B'}
  window.addEventListener('keydown',e=>{
    const input=inputs[e.code]
    if(!input||dialog.open||e.metaKey||e.altKey||e.ctrlKey)return
    e.preventDefault()
    if(!state.book&&!state.shift?.menu&&!state.shift?.done&&['Left','Right'].includes(input)){
      dest=null;held.add(input)
    }else if(!e.repeat)press(input)
  },{signal})
  window.addEventListener('keyup',e=>held.delete(inputs[e.code]),{signal})
  window.addEventListener('blur',()=>held.clear(),{signal})
  function loop(t){
    if(signal.aborted)return
    const dt=last?Math.min(.16,(t-last)/1000):0
    last=t
    if(!dialog.open&&!document.hidden)displayTime+=dt
    if(state.book&&displayTime-flipTime<=.8)paint()
    if(!state.book&&!state.shift?.done&&!dialog.open&&!document.hidden){
      if(!state.shift.menu)time+=dt
      carry+=dt
      const n=Math.floor(carry*30)
      if(n){
        carry-=n/30
        if(dest!=null&&Math.abs(dest-state.shift.player)<.07)dest=null
        keys=state.shift.menu?'':dest!=null?(dest>state.shift.player?'Right':'Left'):[...held].at(-1)||''
        if(keys)face=keys==='Right'?1:-1
        step(keys,n)
        paint()
      }
    }
    if(!signal.aborted)frame=requestAnimationFrame(t=>guard(()=>loop(t)))
  }
  loadCafe(get,signal).then(a=>{
    if(signal.aborted){a.free();return}
    art=a;drawList=a.rooms[state.book?26:27];load.remove()
    canvas.width=state.book?640:820
    canvas.height=state.book?360:460
    surface.imageSmoothingEnabled=false
    guard(()=>{paint();loop(0)})
  }).catch(e=>{if(!signal.aborted)guard(()=>{throw e})})
  return ()=>{cancel.abort();cancelAnimationFrame(frame);art?.free()}
}
