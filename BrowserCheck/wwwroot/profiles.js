import {schoolStore} from './school-save.js'

// One write queue per game file. Keep native saves and web checkpoints separate.
export async function profiles(token,get){
  const [{slots,persistent},custom]=await Promise.all(['profiles','custom'].map(async name=>(await get(name)).json()))
  slots.custom=custom
  const queues=new Map()
  const status=document.createElement('output')
  status.className='saveStatus'
  status.hidden=true
  document.getElementById('player').append(status)
  let hide
  function report(message,failed=false){
    clearTimeout(hide)
    status.textContent=message
    status.hidden=false
    status.classList.toggle('failed',failed)
    if(!failed)hide=setTimeout(()=>status.hidden=true,2400)
  }
  function snapshot(){
    return JSON.stringify(Object.fromEntries(Object.entries(slots).filter(([,v])=>!v.error).map(([k,v])=>{
      if(k!=='custom')return [k,v.values]
      const {portraits,...bundle}=v.values
      return [k,bundle]
    })))
  }
  // The title screen changes only this flag. Preserve the rest of the
  // checkpoint, including fields the browser does not currently use.
  function acknowledgeDemo(id){
    const slot=slots[id]
    if(!slot||slot.error||!Object.keys(slot.values).length)return
    save(id,{...slot.values,['Profile_'+id+'_PlayerHasBeatenDemo']:1})
  }
  function save(id,values){
    const entry=slots[id]
    if(!entry||entry.error){
      report('Save unavailable. The existing file was left untouched.',true)
      return
    }
    const json=JSON.stringify(values)
    if(json===JSON.stringify(entry.values))return
    entry.values=values
    const task=(queues.get(id)??Promise.resolve()).then(async()=>{
      if(entry.error)return
      const r=await fetch(id==='custom'?'/runtime/custom':'/runtime/profiles/'+id,{
        method:'POST',
        headers:{'Content-Type':'application/json','X-Session':token},
        body:JSON.stringify({revision:entry.revision,values})
      })
      if(r.status===409)throw new Error('Newer save in another tab. Reload to use it.')
      if(!r.ok)throw new Error('Save failed. Check the local game server.')
      entry.revision=(await r.json()).revision
      if(id==='custom')report(persistent?'Custom Mode saved':'Custom Mode saved for this session')
      else if(id!==0)report(Object.keys(values).length?
        (persistent?'Saved to file ':'Session file ')+(id%10):'File '+(id%10)+' deleted')
    }).catch(error=>{
      entry.error=true
      console.error(error)
      report(error.message,true)
    }).finally(()=>{if(queues.get(id)===task)queues.delete(id)})
    queues.set(id,task)
  }
  window.addEventListener('beforeunload',e=>{
    if(queues.size){e.preventDefault();e.returnValue=true}
  })
  function savePortraits(photos){
    if(photos?.length!==97||!Array.from(photos).every(Boolean)){
      report('Some portraits could not be saved. Your roster was kept.',true)
      return
    }
    save('custom',{...slots.custom.values,portraits:photos})
  }
  // Reuse finished exposures for the current session only. Escape may
  // interrupt the sequence at any frame. Never touch the installed files.
  const studio=new Map()
  function finishStudio(era,shots){
    shots?.forEach((jpeg,i)=>{if(jpeg)studio.set('portrait/'+(era?'1989':'2026')+'/'+(i+1),jpeg)})
  }
  function portrait(path){
    const jpeg=path.startsWith('portrait/Custom/')?
      slots.custom.values.portraits?.[Number(path.split('/').at(-1))-1]:studio.get(path)
    if(!jpeg)return null
    return new Response(Uint8Array.from(atob(jpeg),c=>c.charCodeAt(0)),{headers:{'Content-Type':'image/jpeg'}})
  }
  async function ready(id){
    while(queues.has(id))await queues.get(id)
    if(slots[id]?.error)throw Error('This file changed in another tab. Reload and try again.')
    return slots[id]
  }
  return {ready,imported(id,record){slots[id]=record},portrait,savePortraits,finishStudio,acknowledgeDemo,school:schoolStore(token,get),photos:schoolStore(token,get,'photos'),save,snapshot,persistent,unavailable:id=>!!slots[id]?.error}
}
