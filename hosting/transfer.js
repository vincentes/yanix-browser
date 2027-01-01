import {load,replaceRows} from './storage.js'

const mb=1024*1024, limit=96*mb
const header='YANIX1\n'
const text=new TextDecoder('utf-8',{fatal:true})
export const profiles=[1,2,3,11,12,13]
export const recoveryKey=id=>'recovery/'+id
const object=value=>!!value&&typeof value==='object'&&!Array.isArray(value)
const nonempty=value=>object(value)&&Object.keys(value).length>0
const shape=(v,fields)=>object(v)&&Object.keys(v).length===fields.length&&fields.every(k=>Object.hasOwn(v,k))
function check(value){
  if(!value)throw Error('This file is damaged or belongs to a different game version.')
}
function keys(id){
  check(profiles.includes(id))
  const range=(prefix,n)=>Array.from({length:n},(_,i)=>prefix+'/'+id+'/'+(i+1))
  return ['profiles/'+id,recoveryKey(id),...range('school',10),...range('photos',25)]
}
function binary(value,n,prefix){
  return typeof value==='string'&&value.length<=n&&value.startsWith(prefix)&&
    value.length%4===0&&/^[A-Za-z0-9+/]+={0,2}$/.test(value)
}
export function dayOf(id,v){
  const prefix='Profile_'+id+'_'
  return [v[prefix+'Week']??1,v[prefix+'Weekday']??1,v[prefix+'Night']??0].join('/')
}
export const ownerOf=(id,v)=>v['Profile_'+id+'_PlaythroughID']??0

// Only import the save fields understood by this browser build. Browser
// preferences and the shared custom-mode editor belong to the destination.
export function validateTransfer(id,records){
  const paths=keys(id)
  check(object(records)&&Object.keys(records).every(k=>paths.includes(k)))
  const profile=records[paths[0]]
  check(nonempty(profile)&&Object.keys(profile).length<=35000)
  for(const [key,value] of Object.entries(profile)){
    check(key.startsWith('Profile_'+id+'_')&&key.length<=1024&&
      (typeof value==='string'&&value.length<=mb||Number.isFinite(value)&&Math.abs(value)<1e30))
  }
  const owner=ownerOf(id,profile)
  check(Number.isInteger(owner))
  let slots=0,photos=0
  for(const key of paths.slice(1)){
    const row=records[key]
    if(row===undefined)continue
    check(object(row)&&row.owner===owner)
    if(key.startsWith('photos/')){
      check(shape(row,['owner','flags','image'])&&Array.isArray(row.flags)&&row.flags.length===6&&
        row.flags.every(Number.isInteger)&&binary(row.image,8*mb,'/9j/'))
      photos++
    }else{
      const auto=key===paths[1]
      check(binary(row.state,6*mb,'H4sI')&&typeof row.label==='string'&&row.label.length<=512)
      if(auto)check(shape(row,['owner','label','state','day'])&&row.day===dayOf(id,profile))
      else{
        check(shape(row,['owner','label','state','thumbnail'])&&binary(row.thumbnail,mb,'/9j/'))
        slots++
      }
    }
  }
  return {id,slots,photos,recovery:!!records[paths[1]],day:dayOf(id,profile)}
}
async function checksum(bytes){
  const hash=await crypto.subtle.digest('SHA-256',bytes)
  return Array.from(new Uint8Array(hash),b=>b.toString(16).padStart(2,'0')).join('')
}
export async function exportFile(id){
  const paths=keys(id)
  const data=await load(paths,row=>row.values)
  if(!nonempty(data[0]))throw Error('This file is empty.')
  const owner=ownerOf(id,data[0])
  const records={}
  paths.forEach((key,i)=>{
    const row=data[i]
    if(i&&row.owner!==owner)return
    if(i===1&&row.day!==dayOf(id,data[0]))return
    if(nonempty(row))records[key]=row
  })
  const info=validateTransfer(id,records)
  const raw=new TextEncoder().encode(JSON.stringify({id,records}))
  if(raw.length+header.length+65>limit)throw Error('This file is too large to transfer.')
  const file=new Blob([header,await checksum(raw),'\n',raw],{type:'application/octet-stream'})
  return {file,info}
}

export async function prepareImport(file,verify){
  check(file.size<=limit&&file.size>header.length+65)
  const bytes=new Uint8Array(await file.arrayBuffer())
  const offset=header.length+65
  const raw=bytes.subarray(offset)
  check(text.decode(bytes.subarray(0,offset))===header+await checksum(raw)+'\n')
  const {id,records}=JSON.parse(text.decode(raw))
  const info=validateTransfer(id,records)
  const paths=keys(id)
  for(const path of paths.slice(1,12)){
    const save=records[path]
    if(!save)continue
    // Validate each managed graph without applying it to the current game.
    const slot=path===recoveryKey(id)?1:Number(path.split('/')[2])
    check(verify(id,save.owner,slot,save.state))
    await new Promise(resolve=>setTimeout(resolve,0))
  }
  const previous=await load(paths,({revision,values})=>({revision,used:nonempty(values)}))
  return {...info,replacing:previous.some(r=>r.used),async commit(){
    const rows=paths.map((key,i)=>({key,revision:previous[i].revision,values:records[key]??{}}))
    const result=await replaceRows(rows)
    if(!result)throw Error('Another tab changed this file. Choose the backup again.')
    return result[0]
  }}
}
