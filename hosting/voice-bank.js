// Hosted games have no text-to-speech endpoint. Only known script turns can
// fetch an audio file. A missing or interrupted take leaves captions intact.
const indexUrl=typeof __VOICE_INDEX__==='string'?__VOICE_INDEX__:''
export const bundledVoices=!!indexUrl
export function deviceReader(){return undefined}

// These two functions mirror casting and script_text in the offline exporter.
export function voiceKey({person,male,classic,text}){
  let actor
  if(!person)actor=classic?'classic':'player'
  else if(person>=90)actor=male?'chris':'matilda'
  else actor=(male?['liam','will']:['laura','jessica'])[(person+Number(!!classic))%2]
  const script=text.normalize('NFKC').replace(/[’‘]/g,"'").replace(/[“”]/g,'"').replace(/[–—]/g,'-')
    .replace(/\[(?:[\da-fA-F]{6,8}|-|\/?[bius])\]|<[^<>]{1,70}>/g,' ')
    .replace(/[\[\]{}<>*^|#\\/\x00-\x1f]/g,' ').trim().replace(/\s+/gu,' ').replace(/\s+([,.!?])/g,'$1')
  return actor+'\n'+script
}

export async function cueId(key){
  const digest=await crypto.subtle.digest('SHA-256',new TextEncoder().encode(key))
  return [...new Uint8Array(digest,0,16)].map(x=>x.toString(16).padStart(2,'0')).join('')
}

async function file(url){
  // Restrict both the original URL and redirects to this site's static files.
  const ctl=new AbortController()
  const timeout=setTimeout(()=>ctl.abort(),4500)
  try{
    const result=await fetch(url,{mode:'same-origin',redirect:'error',signal:ctl.signal})
    if(!result.ok)throw Object.assign(Error('Dialogue download failed ('+result.status+')'),{status:result.status})
    return await result.arrayBuffer()
  }finally{clearTimeout(timeout)}
}

export function voiceBank(url,read=file){
  if(!url)return undefined
  let pending
  const index=()=>pending??=(async()=>{
    const data=JSON.parse(new TextDecoder().decode(await read(url)))
    if(data.model!=='eleven_v4'||data.version!==1||!data.clips)throw Error('Invalid voice index')
    return data.clips
  })().catch(error=>{pending=undefined;throw error})
  async function render(line){
    const [clips,id]=await Promise.all([index(),cueId(voiceKey(line))])
    const hash=clips[id]
    if(typeof hash!=='string'||!/^[0-9a-f]{64}$/.test(hash))return null
    const data=await read('/voices/'+hash+'.mp3')
    return {ok:true,arrayBuffer:()=>data}
  }
  render.prerecorded=true
  render.key=voiceKey
  render.warm=()=>{index().catch(()=>{})}
  return render
}

export function speechRenderer(){
  return voiceBank(indexUrl)
}
