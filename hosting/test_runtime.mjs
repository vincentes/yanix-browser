// Run with node hosting/test_runtime.mjs. Synthetic packs, no game files needed.
import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
import { usesMobileBudget } from '../BrowserCheck/wwwroot/device.js'
import { gzipSync } from 'node:zlib'
import { setTimeout as wait } from 'node:timers/promises'
import { loadCatalog, request } from './runtime.js'

assert(usesMobileBudget({ navigator: { platform: 'MacIntel', maxTouchPoints: 5 } }))
assert(usesMobileBudget({ navigator: { userAgent: 'iPhone' } }))
assert(usesMobileBudget({ matchMedia: () => ({ matches: true }) }))
assert(!usesMobileBudget({ navigator: { platform: 'MacIntel', maxTouchPoints: 0 } }))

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
const id = 'assets/' + createHash('sha256').update(expected).digest('hex')
index['/runtime/check'] = ['application/octet-stream', null, expected.length, [[id, 0, expected.length]]]
packs.set('/catalog.bin', gzipSync(JSON.stringify(index)))
await loadCatalog()
const attempts = []
globalThis.fetch = async (url, options) => {
  assert.equal(url, '/' + id + '.bin')
  attempts.push(options.cache)
  if (attempts.length === 1) return new Response(expected.subarray(1))
  if (attempts.length === 2) return new Response(Buffer.alloc(expected.length))
  return new Response(expected)
}
const verified = await request('/runtime/check')
assert.deepEqual(Buffer.from(await verified.arrayBuffer()), expected)
assert.deepEqual(attempts, ['force-cache', 'reload', 'reload'])
console.log('PASS mobile selection, truncated and corrupt pack recovery')
console.log('PASS bounded asset streams, ordered bytes, shared requests, gzip, cancellation and retries')
