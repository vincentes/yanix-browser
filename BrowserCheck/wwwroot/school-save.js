// Save files stay on the launcher side of the existing authenticated session.
// Keep the full scene graph out of the menu and the weekly profile snapshot.
export function schoolStore(token,get,endpoint='school'){
  return {
    async read(profile,slot,signal){
      const path=endpoint+'/'+profile+(slot?'/'+slot:'')
      return (await get(path,signal)).json()
    },
    async write(profile,slot,revision,values){
      const response=await fetch('/runtime/'+endpoint+'/'+profile+'/'+slot,{
        method:'POST',headers:{'Content-Type':'application/json','X-Session':token},
        body:JSON.stringify({revision,values}),
      })
      if(response.status===409)throw new Error('This slot has changed in another tab. Reopen the menu.')
      if(!response.ok)throw new Error('Cannot write this slot. Check the local game server.')
      return (await response.json()).revision
    },
  }
}

export function preview(canvas,subject=.5){
  const shot=document.createElement('canvas')
  shot.width=320;shot.height=180
  const size=Math.max(shot.width/canvas.width,shot.height/canvas.height)
  const w=canvas.width*size,h=canvas.height*size
  const y=Math.max(shot.height-h,Math.min(0,shot.height/2-subject*h))
  shot.getContext('2d').drawImage(canvas,(shot.width-w)/2,y,w,h)
  return shot.toDataURL('image/jpeg',.82).split(',')[1]
}

async function image(data){
  const bytes=Uint8Array.from(atob(data),c=>c.charCodeAt(0))
  return createImageBitmap(new Blob([bytes],{type:'image/jpeg'}),{resizeWidth:320,resizeHeight:180})
}

export function schoolFiles({store,call,signal,thumb,capture,restore,notify,fromHome}){
  const {owner,profile}=call('SchoolFiles','')
  if(![1,2,3,11,12,13].includes(profile)||!store)return
  let summary,pending
  function updateLabels(){
    const metadata={}
    for(const [id,row] of Object.entries(summary)){
      if(row.label)metadata[id]={owner:row.owner,label:row.label}
    }
    call('SchoolFiles',JSON.stringify(metadata))
  }
  async function display(id,row){
    const picture=row.thumbnail?await image(row.thumbnail).catch(()=>null):null
    if(signal.aborted){picture?.close();return}
    thumb(id,picture)
  }
  async function read(){
    const rows=await store.read(profile,null,signal)
    if(signal.aborted)return
    summary=rows
    updateLabels()
    await Promise.all(Object.entries(rows).map(([id,row])=>display(id,row)))
  }
  async function apply({action,slot,label}){
    if(!summary)await read()
    const row=summary[slot]
    if(!row||row.error)throw new Error('Unreadable school file. This slot has been left untouched.')
    if(action==='load'){
      const record=await store.read(profile,slot,signal)
      if(signal.aborted)return
      if(record.owner!==owner||record.revision!==row.revision||!record.state)
        throw new Error('This slot has changed or belongs to another playthrough.')
      if(fromHome)return fromHome(slot,record.state)
      const restored=call('SchoolResume',slot,record.state)
      await restore(restored)
      return restored
    }
    if(!['save','delete'].includes(action))throw new Error('Invalid school file operation.')
    const values={}
    if(action==='save'){
      const {view,thumbnail}=capture()
      values.owner=owner
      values.label=label
      values.thumbnail=thumbnail
      values.state=call('SchoolSnapshot',slot,JSON.stringify(view))
    }
    const revision=await store.write(profile,slot,row.revision,values)
    if(signal.aborted)return
    const {state,...metadata}=values
    summary[slot]={revision,...metadata}
    updateLabels()
    await display(slot,metadata)
  }
  const before=e=>{e.preventDefault();e.returnValue=true}
  async function execute(change){
    if(pending)return
    pending=true
    window.addEventListener('beforeunload',before)
    try{
      return await apply(change)
    }catch(e){
      if(!signal.aborted){
        if(summary)updateLabels()
        await read().catch(()=>{})
      }
      throw e
    }finally{
      window.removeEventListener('beforeunload',before)
      pending=false
    }
  }
  return {execute,ready:read().catch(()=>{if(!signal.aborted)notify('School save slots unavailable.')})}
}
