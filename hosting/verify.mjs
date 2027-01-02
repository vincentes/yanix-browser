// Check every deployed byte range against the export before publishing the site.
import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
import { readFileSync, readdirSync } from 'node:fs'
import { join } from 'node:path'
import { gunzipSync } from 'node:zlib'
import { unpack } from '../BrowserCheck/wwwroot/packet.js'
import { verifyVoices } from './voice-pack.mjs'

const [staging, site] = process.argv.slice(2)
if (!site) throw Error('Usage: node verify.mjs EXPORT SITE')
const root = join(site, '.vercel/output/static')
const staticFiles=readdirSync(root)
const code=staticFiles.filter(n=>n.endsWith('.js')).map(n=>readFileSync(join(root,n),'utf8')).join('\n')
assert.doesNotMatch(code,/speechSynthesis|SpeechSynthesisUtterance|xi-api-key|api\.elevenlabs\.io|\/runtime\/spoken/)
if(process.env.YANIX_VOICE_PACK){
  assert(staticFiles.includes('voices'),'Missing voice pack')
  const count=verifyVoices(root)
  const index=readdirSync(join(root,'voices')).find(n=>n.endsWith('.json'))
  assert(code.includes('/voices/'+index),'Voice bank is unreachable')
  console.log('PASS',count,'prerecorded ElevenLabs clips, offline speech only')
}else{
  assert(!staticFiles.includes('voices'),'Unexpected voice pack in original-only build')
  assert.doesNotMatch(code,/\/voices\/[0-9a-f]{64}\.json/)
  console.log('PASS original dialogue only, no additional voice pack')
}
const table = JSON.parse(readFileSync(join(staging, 'index.json')))
const catalog = JSON.parse(gunzipSync(readFileSync(join(root, 'catalog.bin'))))
const used = new Set()
const digest = data => createHash('sha256').update(data).digest('hex')

function part([id, offset, length]) {
  assert.match(id, /^assets\/[a-f0-9]{64}$/)
  const body = readFileSync(join(root, id + '.bin'))
  const hash = id.split('/')[1]
  if (!used.has(hash)) assert.equal(digest(body), hash)
  used.add(hash)
  assert(offset >= 0 && length > 0 && offset + length <= body.length)
  return body.subarray(offset, offset + length)
}

function header(body) {
  return JSON.parse(body.subarray(4, 4 + body.readUInt32LE()))
}

function checkMip(bytes, limit) {
  const png = Buffer.from(bytes.buffer, bytes.byteOffset, bytes.byteLength)
  assert.equal(png.subarray(1, 4).toString(), 'PNG')
  assert.equal(png.subarray(-8, -4).toString(), 'IEND')
  assert(Math.max(png.readUInt32BE(16), png.readUInt32BE(20)) <= limit)
}

// Exercise the player’s real offset translation. Everything outside texture
// spans, including all collision data, rigging and animation, must be identical.
function checkMobile(name, body) {
  const route = name.slice('/runtime/mobile/'.length)
  if (route.startsWith('campus/maps/')) {
    assert(table[route])
    return checkMip(body, 256)
  }
  const source = table['/runtime/' + route]
  const pack = readFileSync(join(staging, 'blobs', source.sha256))
  const base = source.encoding ? gunzipSync(pack) : pack
  const { data, read } = unpack(body.buffer.slice(body.byteOffset, body.byteOffset + body.length))
  const original = header(base)
  const raw = base.subarray(4 + base.readUInt32LE())
  const spans = new Map()
  assert(data.textureSkips?.length)
  assert.equal(data.textures.length, original.textures.length)
  for (const [i, ref] of original.textures.entries()) {
    if (!ref) continue
    assert.equal(data.textures[i][0], ref[0])
    checkMip(read(data.textures[i]), route === 'actor' ? 512 : 256)
    spans.set(ref[0], ref[1])
    data.textures[i][1] = ref[1]
  }
  delete data.textureSkips
  assert.deepEqual(data, original, name)
  let tail = 0
  for (const [offset, size] of [...spans].sort(([a], [b]) => a - b)) {
    assert(raw.subarray(tail, offset).equals(read([tail, offset - tail])), name)
    tail = (offset + size + 3) & ~3
  }
  assert(raw.subarray(tail).equals(read([tail, raw.length - tail])), name)
}

assert.deepEqual(Object.keys(catalog).sort(), Object.keys(table).sort())
let total = 0
for (const [name, meta] of Object.entries(catalog)) {
  const source = table[name]
  assert(!/^\/runtime\/(?:profiles|custom|photos|school|spoken|reload)(?:\/|$)/.test(name))
  if (!meta) {
    assert(source.missing && name.startsWith('campus/maps/'))
    continue
  }
  const [mime, encoding, length, parts] = meta
  const bytes = Buffer.concat(parts.map(part))
  assert.equal(digest(bytes), source.sha256, name)
  assert.deepEqual([mime, encoding, length], [source.mime, source.encoding, source.raw], name)
  const body = encoding ? gunzipSync(bytes) : bytes
  assert.equal(body.length, length, name)
  if (name.startsWith('/runtime/mobile/')) checkMobile(name, body)
  if (name === '/runtime/scene') {
    const scene = JSON.parse(body)
    assert(!scene.cloudVoices && !scene.localVoices && !scene.preparedVoices && !scene.deviceVoices && !scene.recordings && !scene.effects)
    // Catch an old export paired with a new player before it reaches school.
    assert(scene.school.grid.weaponCase.key)
    assert(scene.school.doors.some(door => door.opener))
    assert.equal(scene.school.templates.length, 2)
    for (const student of scene.school.templates) {
      assert.equal(student.handling.skeleton.parts.length, 11)
    }
  }
  if (name === '/runtime/students' || name === '/runtime/classic') {
    const { students } = header(body)
    assert.equal(students.length, 2, name)
    for (const student of students) {
      assert.equal(student.photoBoxes.face.length, 16, name)
      assert.equal(student.photoBoxes.back.length, 16, name)
    }
  }
  if (name === '/runtime/stage/HomeScene') {
    const { cast } = header(body)
    assert(cast.Shrine && cast.Ayano && cast.Camera && cast.Phone && cast.StaticPhone)
  }
  if (name === '/runtime/panels/YancordScene') assert(header(body).images['4-48/ProfileBG'])
  if (mime === 'audio/ogg') assert.equal(body.subarray(0, 4).toString(), 'OggS')
  if (mime === 'image/png') assert.equal(body.subarray(1, 4).toString(), 'PNG')
  total += length
}
assert.deepEqual(readdirSync(join(root, 'assets')).sort(), [...used].map(x => x + '.bin').sort())
console.log('PASS', Object.keys(catalog).length, 'resources,', used.size, 'packs,', total, 'decoded bytes')
