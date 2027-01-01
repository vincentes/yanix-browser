// Run with node hosting/test_runtime.mjs. Synthetic packs, no game files needed.
import assert from 'node:assert/strict'
import { gzipSync } from 'node:zlib'
import { setTimeout as wait } from 'node:timers/promises'
import { loadCatalog, request } from './runtime.js'

const packs = new Map(), requests = []
const index = {}
function add(name, raw, gzip = false, count = 12) {
  const bytes = gzip ? gzipSync(raw) : raw
  const parts = []
  for (let i = 0; i < count; i++) {
    const id = name + i
    const payload = bytes.subarray(Math.floor(i * bytes.length / count), Math.floor((i + 1) * bytes.length / count))
    packs.set('/' + id + '.bin', Buffer.concat([Buffer.from('prefix'), payload, Buffer.from('suffix')]))
    parts.push([id, 6, payload.length])
  }
  index['/runtime/' + name] = ['application/octet-stream', gzip ? 'gzip' : '', raw.length, parts]
}

const expected = Buffer.from(Array.from({ length: 2048 }, (_, i) => (i * 31) % 251))
add('assembly', expected)
add('scene', expected, true)
add('single', expected, true, 1)
add('abort', expected)
add('stop', expected)
add('broken', expected)
packs.delete('/broken2.bin')
packs.set('/catalog.bin', gzipSync(JSON.stringify(index)))
globalThis.fetch = async path => {
  requests.push(path)
  if (path.endsWith('0.bin')) await wait(15) // Finish out of order.
  return packs.has(path) ? new Response(packs.get(path)) : new Response(null, { status: 503 })
}
await loadCatalog()

const response = await request('/runtime/assembly')
await wait(40)
assert.equal(requests.filter(p => p.startsWith('/assembly')).length, 4, 'paused reader prefetched beyond the window')
assert.equal(response.headers.get('Content-Length'), String(expected.length))
assert.deepEqual(Buffer.from(await response.arrayBuffer()), expected)
for (const name of ['scene', 'single']) {
  const pair = await Promise.all([request('/runtime/' + name), request('/runtime/' + name)])
  for (const r of pair) assert.deepEqual(Buffer.from(await r.arrayBuffer()), expected)
  assert.equal(requests.filter(path => path === '/' + name + '0.bin').length, 1)
}

const abort = new AbortController()
const waiting = await request('/runtime/abort', { signal: abort.signal })
abort.abort()
await assert.rejects(waiting.arrayBuffer(), { name: 'AbortError' })
const stopped = await request('/runtime/stop')
await stopped.body.cancel()
await wait(40)
assert.ok(requests.filter(p => p.startsWith('/stop')).length <= 4)
const broken = await request('/runtime/broken')
await assert.rejects(broken.arrayBuffer(), /Data download failed/)
assert.equal(requests.filter(p => p === '/broken2.bin').length, 3)
console.log('PASS bounded asset streams, ordered bytes, shared requests, gzip, cancellation and retries')
