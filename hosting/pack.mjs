// Pack only the exported runtime data. Content-addressed files are safe to cache.
import { createHash } from 'node:crypto'
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { resolve, join, sep } from 'node:path'
import { gzipSync } from 'node:zlib'

const [staging, site] = process.argv.slice(2).map(p => resolve(p))
if (!site || staging === site || staging.startsWith(site + sep) || site.startsWith(staging + sep)) {
  throw Error('Usage: node pack.mjs EXPORT SITE (use separate directories)')
}
const entries = JSON.parse(readFileSync(join(staging, 'index.json')))
const folder = join(site, '.vercel/output/static')
mkdirSync(folder, { recursive: true })
mkdirSync(join(folder, 'assets')) // Do not mix packs from different builds.
const catalog = Object.create(null)
const seen = new Map(), written = new Set()
const partSize = 4 * 1024 * 1024
let total = 0
const digest = data => createHash('sha256').update(data).digest('hex')

function writePack(data) {
  const id = 'assets/' + digest(data)
  if (!written.has(id)) {
    writeFileSync(join(folder, id + '.bin'), data, { flag: 'wx' })
    written.add(id)
    total += data.byteLength
  }
  return id
}

// Group related sprites and audio cues so a burst needs fewer round trips.
// The pack name is known only after its final piece has been appended.
let group, small = [], offset = 0
function flush() {
  if (!offset) return
  const id = writePack(Buffer.concat(small.map(piece => piece.data)))
  for (const { ref } of small) ref[0] = id
  offset = 0
  small = []
}
function split(data, category) {
  if (data.byteLength < 96000) {
    if (group !== category || offset + data.byteLength > 256 * 1024) flush()
    group = category
    const ref = [null, offset, data.byteLength]
    small.push({ data, ref })
    offset += data.byteLength
    return [ref]
  }
  const parts = []
  for (let i = 0; i < data.byteLength; i += partSize) {
    const piece = data.subarray(i, i + partSize)
    parts.push([writePack(piece), 0, piece.byteLength])
  }
  return parts
}

for (const route of Object.keys(entries).sort(new Intl.Collator('en', { numeric: true }).compare)) {
  if (!/^(?:\/runtime\/[\w/-]+|campus\/(?:cells|maps)\/\d+)$/.test(route) ||
      /^\/runtime\/(?:profiles|custom|photos|school|spoken|reload)(?:\/|$)/.test(route)) {
    throw Error('Refusing to package ' + route)
  }
  const item = entries[route]
  if (item.missing && route.startsWith('campus/maps/')) {
    catalog[route] = null
    continue
  }
  if (!/^[a-f0-9]{64}$/.test(item.sha256) || ![null, 'gzip'].includes(item.encoding)) {
    throw Error('Unsupported export format for ' + route)
  }
  if (!seen.has(item.sha256)) {
    const data = readFileSync(join(staging, 'blobs', item.sha256))
    if (data.length !== item.size || digest(data) !== item.sha256) {
      throw Error('Incomplete export for ' + route)
    }
    const category = route.split('/').slice(0, -1).join('/')
    seen.set(item.sha256, split(data, category))
  }
  catalog[route] = [item.mime, item.encoding, item.raw, seen.get(item.sha256)]
}
flush()
writeFileSync(join(folder, 'catalog.bin'), gzipSync(JSON.stringify(catalog)), { flag: 'wx' })
console.log('Packed', Object.keys(catalog).length, 'resources in', written.size, 'files,', total, 'bytes')
