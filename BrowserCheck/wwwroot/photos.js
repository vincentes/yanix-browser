// The scene scripts keep the subject flags. Only the authenticated launcher
// stores full images. The gallery, bedroom board and PC share this index.
export function photoAlbum({store,call,signal,display,notify}){
  const {profile,owner}=call('PhotoSummary','')
  if(![1,2,3,11,12,13].includes(profile)||!store)return
  let summary,writing
  const pictures=new Map()
  const sameOwner=row=>row?.owner===owner&&row.flags?.[0]
  function sync(){
    const tags={}
    for(const [slot,row] of Object.entries(summary)){
      if(sameOwner(row))tags[slot]=row.flags
    }
    call('PhotoSummary',JSON.stringify(tags))
  }
  function clear(slot){
    if(pictures.delete(slot))display(slot,null)
  }
  async function refresh(){
    const rows=await store.read(profile,null,signal)
    if(signal.aborted)return
    summary=rows
    for(const [slot,entry] of pictures)if(rows[slot]?.revision!==entry.revision)clear(slot)
    sync()
  }
  async function load(slot){
    slot=String(slot)
    const row=summary?.[slot]
    if(!sameOwner(row))return
    if(pictures.has(slot))return pictures.get(slot).reading
    const entry={revision:row.revision}
    pictures.set(slot,entry)
    entry.reading=(async()=>{
      const full=await store.read(profile,slot,signal)
      if(!sameOwner(full)||full.revision!==entry.revision||!full.image)
        throw new Error('The photo album changed in another tab.')
      const bytes=Uint8Array.from(atob(full.image),c=>c.charCodeAt(0))
      const picture=await createImageBitmap(new Blob([bytes],{type:'image/jpeg'}))
      if(signal.aborted||pictures.get(slot)!==entry){picture.close();return}
      display(slot,picture)
    })().catch(e=>{
      if(pictures.get(slot)===entry)pictures.delete(slot)
      if(!signal.aborted)console.warn('Photograph unavailable',slot,e)
    })
    return entry.reading
  }
  async function show(only){
    if(!summary)return
    const slots=only?[...new Set(only)]:Object.keys(summary)
    async function worker(){while(slots.length&&!signal.aborted)await load(slots.shift())}
    await Promise.all([worker(),worker(),worker()])
  }
  const before=e=>{e.preventDefault();e.returnValue=true}
  async function write(slot,flags,image){
    if(writing)return
    writing=true
    window.addEventListener('beforeunload',before)
    try{
      if(!summary)throw new Error('The photo album is unavailable.')
      const row=summary[slot]
      if(!row||row.error||(!flags&&!sameOwner(row))||(flags&&sameOwner(row)))
        throw new Error('This slot cannot be changed.')
      const values=flags?{owner,flags,image}:{}
      const revision=await store.write(profile,slot,row.revision,values)
      if(signal.aborted)return
      summary[slot]=flags?{revision,owner,flags}:{revision}
      clear(String(slot))
      sync()
    }catch(e){
      if(!signal.aborted){
        if(summary)sync()
        await refresh().catch(()=>{})
      }
      throw e
    }finally{
      writing=false
      window.removeEventListener('beforeunload',before)
    }
  }
  const ready=refresh().catch(()=>{if(!signal.aborted)notify?.('Photo album unavailable.')})
  return {show,write,ready,refresh,get available(){return !!summary}}
}

export function photograph(canvas){
  const shot=document.createElement('canvas')
  shot.width=960;shot.height=540
  const scale=Math.max(shot.width/canvas.width,shot.height/canvas.height)
  const w=canvas.width*scale,h=canvas.height*scale
  shot.getContext('2d').drawImage(canvas,(shot.width-w)/2,(shot.height-h)/2,w,h)
  return shot.toDataURL('image/jpeg',.92).split(',')[1]
}
