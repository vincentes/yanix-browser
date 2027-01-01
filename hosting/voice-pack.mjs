import {createHash} from 'node:crypto'
import {lstatSync,mkdirSync,readFileSync,readdirSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
const digest=data=>createHash('sha256').update(data).digest('hex')

function content(folder,name,limit){
  const path=join(folder,name)
  const stat=lstatSync(path)
  if(!stat.isFile()||stat.size>limit)throw Error('Invalid voice bank file '+name)
  return readFileSync(path)
}

function validate(index){
  if(index.version!==1||index.model!=='eleven_v4'||!index.clips||typeof index.clips!=='object'||
     Object.keys(index).sort().join(',')!=='clips,model,version')throw Error('Unexpected dialogue manifest')
  const files=new Set()
  for(const [id,hash] of Object.entries(index.clips)){
    if(!/^[a-f0-9]{32}$/.test(id)||typeof hash!=='string'||!/^[a-f0-9]{64}$/.test(hash))
      throw Error('Invalid dialogue entry')
    files.add(hash+'.mp3')
  }
  if(files.size===0)throw Error('Empty voice bank')
  return files
}
function audio(folder,name){
  const data=content(folder,name,2*1024*1024)
  if(data.length<1024||digest(data)+'.mp3'!==name||
     !(data.subarray(0,3).toString()==='ID3'||data[0]===255&&data[1]>=224))
    throw Error('Invalid or corrupt voice clip '+name)
  return data
}

// Only explicitly referenced, validated assets are ever copied from the build
// Mac. A private cache, logs or a newer, unapproved take cannot enter a release.
export function copyVoices(source,root){
  if(!source)return ''
  const index=JSON.parse(content(source,'index.json',4*1024*1024))
  const files=validate(index)
  const dest=join(root,'voices')
  mkdirSync(dest)
  for(const name of files)writeFileSync(join(dest,name),audio(source,name))
  const body=JSON.stringify(index)
  const manifest=digest(body)+'.json'
  writeFileSync(join(dest,manifest),body)
  console.log('Prepared',files.size,'ElevenLabs dialogue clips')
  return '/voices/'+manifest
}

export function verifyVoices(root){
  const directory=join(root,'voices')
  const names=readdirSync(directory)
  const json=names.filter(n=>/^[0-9a-f]{64}\.json$/.test(n))
  if(json.length!==1)throw Error('Expected a single voice index')
  const body=content(directory,json[0],4*1024*1024)
  if(digest(body)+'.json'!==json[0])throw Error('Corrupt voice index')
  const files=validate(JSON.parse(body))
  if(names.length!==files.size+1)throw Error('Unexpected file in voices directory')
  for(const name of files)audio(directory,name)
  return files.size
}
