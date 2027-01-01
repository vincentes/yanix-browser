import {load,replaceRows} from './storage.js'
import {dayOf,ownerOf,profiles,recoveryKey} from './transfer.js'

export function automatic(on){
  if(on!==undefined){
    try{localStorage.setItem('yanix.recovery',on?'on':'off')}catch{}
    return on
  }
  try{return localStorage.getItem('yanix.recovery')!=='off'}catch{return true}
}

// Slot 1 is the format tag expected by the native snapshot reader. Checkpoints
// have their own IndexedDB key and never go through a numbered save operation.
export async function connectRecovery({files,call,home,host,signal,resume,ready,pose,label,notify}){
  const {profile:id,owner}=call('SchoolFiles','')
  if(!profiles.includes(id))return
  const entry=await files.ready(id)
  if(signal.aborted||!entry||ownerOf(id,entry.values)!==owner||!Object.keys(entry.values).length)return
  const key=recoveryKey(id)
  const day=dayOf(id,entry.values)
  const [row]=await load([key],({revision,values})=>({
    revision,label:values.owner===owner&&values.day===day&&values.state?values.label:null,
  }))
  if(signal.aborted)return
  if(home){
    if(!row.label)return
    const prompt=document.createElement('div')
    prompt.className='resumeSchool'
    const action=document.createElement('button')
    action.type='button'
    action.textContent='Resume school at '+row.label
    const hide=document.createElement('button')
    hide.type='button'
    hide.setAttribute('aria-label','Stay home')
    hide.textContent='×'
    prompt.append(action,hide)
    host.append(prompt)
    hide.onclick=()=>prompt.remove()
    action.onclick=async()=>{
      if(!ready())return
      action.disabled=true
      try{
        const [latest,profile]=await load([key,'profiles/'+id])
        if(signal.aborted)return
        if(!ready()||profile.revision!==entry.revision||latest.revision!==row.revision||
          !call('VerifySchoolFile',id,owner,1,latest.values.state)){
          throw Error('This checkpoint changed or is unavailable. Your manual saves are untouched.')
        }
        resume({slot:1,data:latest.values.state,recovery:true})
      }catch(e){
        if(!signal.aborted){notify(e.message);action.disabled=false}
      }
    }
    signal.addEventListener('abort',()=>prompt.remove(),{once:true})
    return
  }

  // Leave room for the opening crowd and scene assets. Avoid an allocation
  // spike whenever a room, conversation or animation is still loading.
  let pending=false,failed=false,next=performance.now()+20000
  const protect=e=>{e.preventDefault();e.returnValue=true}
  async function save(){
    if(pending||failed||signal.aborted||performance.now()<next||!automatic()||!ready())return
    pending=true
    try{
      if(!call('SchoolRecoveryReady'))return
      const state=call('SchoolSnapshot',1,JSON.stringify(pose()))
      const values={owner,day,state,label:label()}
      window.addEventListener('beforeunload',protect)
      const result=await replaceRows([{key,revision:row.revision,values},
        {key:'profiles/'+id,revision:entry.revision,checkOnly:true}])
      if(signal.aborted)return
      if(!result)throw Error('A newer save is open in another tab.')
      row.revision=result[0].revision
      host.dataset.recoveredAt=values.label
      next=performance.now()+120000
    }catch(e){
      failed=true
      if(!signal.aborted)notify('Automatic checkpoints paused. '+(e.name==='QuotaExceededError'?'Storage is full.':e.message))
    }finally{
      window.removeEventListener('beforeunload',protect)
      pending=false
    }
  }
  const timer=setInterval(save,2500)
  signal.addEventListener('abort',()=>{
    clearInterval(timer)
    delete host.dataset.recoveredAt
  },{once:true})
}
