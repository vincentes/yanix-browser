import assert from 'node:assert/strict'
import {createHash} from 'node:crypto'
import {mkdtempSync,mkdirSync,writeFileSync,readFileSync,readdirSync,rmSync} from 'node:fs'
import {join} from 'node:path'
import {tmpdir} from 'node:os'
import {bundledVoices,voiceBank,voiceKey,cueId,deviceReader} from './voice-bank.js'
import {copyVoices,verifyVoices} from './voice-pack.mjs'

assert.equal(bundledVoices,false)
assert.equal(deviceReader(),undefined)
assert.equal(voiceBank(''),undefined)
const line={person:3,classic:false,male:false,text:"[b]Morning![/b]"}
const id=await cueId(voiceKey(line))
assert.equal(id,'0c89fc641e74b7d4fa5c4ddee4622118')
assert.equal(voiceKey({...line,text:'  <em> I’m   here …</em> '}),"jessica\nI'm here...")
assert.equal(voiceKey({...line,person:5,mood:'shy'}),voiceKey(line))
for(const variant of [{person:0},{person:2},{classic:true},{male:true}])
  assert.notEqual(voiceKey({...line,...variant}),voiceKey(line))

const root=mkdtempSync(join(tmpdir(),'voice-pack-test-'))
try{
  const input=join(root,'private'), output=join(root,'public')
  mkdirSync(input)
  mkdirSync(output)
  const sound=Buffer.concat([Buffer.from('ID3'),Buffer.alloc(2048)])
  const hash=createHash('sha256').update(sound).digest('hex')
  const manifest={version:1,model:'eleven_v4',clips:{[id]:hash}}
  const write=data=>writeFileSync(join(input,'index.json'),JSON.stringify(data))
  write({...manifest,unexpected:'redact'})
  assert.throws(()=>copyVoices(input,output))
  write({...manifest,model:'other'})
  assert.throws(()=>copyVoices(input,output))
  write({...manifest,clips:{[id]:'../private'}})
  assert.throws(()=>copyVoices(input,output))
  write(manifest)
  writeFileSync(join(input,hash+'.mp3'),sound)
  writeFileSync(join(input,'private.log'),'not public')
  const url=copyVoices(input,output)
  assert.equal(verifyVoices(output),1)
  assert.equal(readdirSync(join(output,'voices')).length,2)
  let hits=[],interrupt=true
  const play=voiceBank(url,async path=>{
    hits.push(path)
    if(interrupt){interrupt=false;throw Error('interrupted')}
    return readFileSync(join(output,path))
  })
  assert.equal(play.prerecorded,true)
  await assert.rejects(play(line),/interrupted/)
  const [audio,missing]=await Promise.all([play(line),play({...line,text:'unknown'})])
  assert.equal(missing,null)
  assert.deepEqual(await audio.arrayBuffer(),sound)
  assert.equal(await play({...line,male:true}),null)
  assert.deepEqual(hits,[url,url,'/voices/'+hash+'.mp3'])
  writeFileSync(join(output,'voices',hash+'.mp3'),Buffer.from('bad'))
  assert.throws(()=>verifyVoices(output),/corrupt/)
}finally{
  rmSync(root,{recursive:true,force:true})
}
console.log('PASS stock casting, content integrity, build isolation, partial coverage and retry')
