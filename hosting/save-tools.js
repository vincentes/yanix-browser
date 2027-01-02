import {exportFile,prepareImport,profiles} from './transfer.js'
import {automatic,connectRecovery} from './recovery.js'
import {load} from './storage.js'

const nameOf=id=>(id>10?'1989':'2026')+' / File '+id%10
const days=['Sunday','Monday','Tuesday','Wednesday','Thursday','Friday','Saturday']
function dateOf(day){
  const [week,d]=day.split('/')
  return 'Week '+week+', '+(days[d]??'Day '+d)
}
function describe(info){
  const contents=[info.slots&&info.slots+' school '+(info.slots===1?'save':'saves'),
    info.photos&&info.photos+' '+(info.photos===1?'photo':'photos'),info.recovery&&'a checkpoint'].filter(Boolean)
  return dateOf(info.day)+(contents.length?' with '+contents.join(', '):'')
}
export function installSaves({files,call,scene,refresh,dialog}){
  const open=document.createElement('button')
  open.id='saveTools'
  open.textContent='Saves'
  document.getElementById('inspect').before(open)
  const pane=document.createElement('section')
  pane.className='saveDesk'
  pane.hidden=true
  pane.innerHTML=`
    <h2>Save files</h2>
    <p class="saveHint">Download a file to continue on another device. It includes school saves, photos and the latest checkpoint. Custom editor settings stay here.</p>
    <div class="savePicker"><label>Playthrough<select aria-label="Playthrough"></select></label>
      <button type="button" class="saveExport">Download</button></div>
    <button type="button" class="saveResume" hidden></button>
    <label class="saveOption"><input type="checkbox"> Automatic school checkpoints</label>
    <button type="button" class="saveImport">Import a save file</button>
    <input type="file" hidden accept=".yanix,application/octet-stream">
    <div class="saveConfirm" hidden><h3></h3><p></p><div>
      <button type="button" class="keep">Cancel</button><button type="button" class="replace"></button>
    </div></div>
    <output role="status" aria-live="polite"></output>`
  dialog.append(pane)
  const q=s=>pane.querySelector(s)
  const output=q('output'),picker=q('select'),download=q('.saveExport')
  const browse=q('.saveImport'),input=q('[type=file]'),confirm=q('.saveConfirm')
  const auto=q('[type=checkbox]'),accept=q('.replace')
  const title=()=>scene()==='NewTitleScene'
  const resume=q('.saveResume')
  let choice,loading=false,cycle=0,home,checkpoint
  picker.onchange=update
  function update(){
    resume.hidden=!checkpoint||Number(picker.value)!==checkpoint.id
    resume.disabled=loading
    download.disabled=loading||!picker.value
    browse.disabled=loading||!title()
    accept.disabled=loading
    picker.disabled=loading||!!choice||!picker.value
    q('.keep').disabled=loading
    auto.disabled=!files.persistent
  }
  function clear(){
    choice=null
    checkpoint=null
    confirm.hidden=true
    pane.classList.remove('review','hasBackup')
    update()
    output.textContent=''
  }
  function busy(value){
    loading=value
    update()
  }
  function failed(e){
    console.warn('Save transfer failed',e.name)
    output.textContent=e.name==='QuotaExceededError'?'Storage is full. The original file is unchanged.':
      e.name==='Error'?e.message:'This file could not be read. The original file is unchanged.'
  }
  auto.onchange=()=>automatic(auto.checked)
  open.onclick=async()=>{
    const token=++cycle
    // Opening the dialog pauses the scene. Check eligibility before that happens.
    const room=home?.ready()?home:null
    clear()
    dialog.classList.add('transferring')
    pane.hidden=false
    dialog.showModal()
    auto.checked=files.persistent&&automatic()
    picker.replaceChildren()
    busy(true)
    try{
      await Promise.all(profiles.map(id=>files.ready(id).catch(()=>null)))
      const data=await load(profiles.map(id=>'profiles/'+id))
      if(token!==cycle)return
      for(const [i,{values}] of data.entries()){
        if(!Object.keys(values).length)continue
        const id=profiles[i],prefix='Profile_'+id+'_'
        picker.add(new Option(nameOf(id)+' / '+dateOf((values[prefix+'Week']??1)+'/'+(values[prefix+'Weekday']??1)),id))
      }
      if(room){
        const saved=await room.checkpoint
        if(token!==cycle)return
        if(saved&&room===home){
          checkpoint=saved
          picker.value=String(saved.id)
          const time=document.createElement('time')
          time.textContent=saved.label
          resume.replaceChildren('Resume school',time)
        }
      }
      if(!picker.length)picker.add(new Option('No saved files',''))
      const last=document.getElementById('view').dataset.recoveredAt
      output.textContent=[last?'Checkpoint at '+last+'.':'',!title()?'Return to the title to import.':'',
        !files.persistent?'Storage is temporary. Download before closing this tab.':''].filter(Boolean).join(' ')
    }catch(e){failed(e)}
    finally{if(token===cycle)busy(false)}
  }
  dialog.addEventListener('close',()=>{
    if(pane.hidden)return
    ++cycle
    clear()
    pane.hidden=true
    dialog.classList.remove('transferring')
  })
  resume.onclick=async()=>{
    const token=cycle,room=home
    if(loading||!room||!checkpoint||Number(picker.value)!==checkpoint.id)return
    busy(true)
    try{
      const saved=await checkpoint.read()
      if(token!==cycle||!dialog.open||!saved||home!==room)return
      dialog.close()
      if(room.ready())room.resume(saved)
      else room.notify('Close the current activity before resuming school.')
    }catch(e){
      if(token===cycle&&dialog.open)failed(e)
      else if(!room.signal.aborted)room.notify(e.message)
    }finally{if(token===cycle)busy(false)}
  }
  download.onclick=async()=>{
    const token=cycle,id=Number(picker.value)
    busy(true)
    output.textContent='Preparing download…'
    try{
      await files.ready(id)
      const {file,info}=await exportFile(id)
      if(token!==cycle)return
      const link=document.createElement('a')
      link.href=URL.createObjectURL(file)
      link.download='Yanix-'+(id>10?'1989':'2026')+'-File-'+id%10+'-'+new Date().toISOString().slice(0,10)+'.yanix'
      document.body.append(link)
      link.click()
      link.remove()
      setTimeout(()=>URL.revokeObjectURL(link.href),60000)
      output.textContent=describe(info)+'.'
    }catch(e){failed(e)}
    finally{if(token===cycle)busy(false)}
  }
  browse.onclick=()=>{clear();input.value='';input.click()}
  input.onchange=async()=>{
    const file=input.files?.[0],token=cycle
    if(!file||!title())return
    busy(true)
    output.textContent='Checking file…'
    try{
      const preview=await prepareImport(file,(...args)=>call('VerifySchoolFile',...args))
      if(token!==cycle)return
      choice=preview
      confirm.hidden=false
      q('h3').textContent=nameOf(choice.id)
      q('.saveConfirm p').textContent=describe(choice)+'. '+(choice.replacing?
        'This replaces the existing file, including its photos and school saves. Download it first if you want a copy.':'')
      accept.textContent=choice.replacing?'Replace file '+choice.id%10:'Import file '+choice.id%10
      pane.classList.add('review')
      if(choice.replacing&&[...picker.options].some(o=>o.value===String(choice.id))){
        picker.value=String(choice.id)
        pane.classList.add('hasBackup')
      }
      dialog.scrollTop=0
      output.textContent=''
    }catch(e){failed(e)}
    finally{if(token===cycle)busy(false)}
  }
  q('.keep').onclick=clear
  accept.onclick=async()=>{
    if(!choice||!title()||loading)return
    const target=choice
    busy(true)
    try{
      const entry=await target.commit()
      files.imported(target.id,entry)
      dialog.close()
      refresh()
    }catch(e){clear();failed(e)}
    finally{busy(false)}
  }
  return args=>{
    if(!files.persistent)return
    const pending=connectRecovery({files,call,...args}).catch(error=>{
      if(!args.signal.aborted)console.warn('Recovery checkpoint unavailable',error.name)
    })
    if(!args.home)return
    const room={...args,checkpoint:pending}
    home=room
    args.signal.addEventListener('abort',()=>{if(room===home)home=null},{once:true})
  }
}
