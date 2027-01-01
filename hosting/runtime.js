import { mobile } from '../BrowserCheck/wwwroot/device.js'
import { isSave, checkpoint } from './storage.js'
import { idleTurn, schoolBudget, schoolPacks } from './school-preload.js'

let index, onProgress, active = 0
const pending = new Map(), cached = new Map(), queue = []
const encoder = new TextEncoder()
let cachedBytes = 0
const sizes = new Map()
const slots = mobile ? 4 : 10
let warming, currentWarm
const entrance = typeof __SCHOOL_ARRIVAL__ === 'undefined' ? null : __SCHOOL_ARRIVAL__

async function download(id, background) {
  let bytes
  for (let attempt = 0; ; attempt++) {
    const controller = background?.controller ?? new AbortController()
    const timeout = setTimeout(() => controller.abort(), background ? 8000 : 45000)
    try {
      const r = await fetch('/' + id + '.bin', {
        cache: id === 'catalog' ? 'no-store' : attempt ? 'reload' : 'force-cache',
        credentials: 'omit', signal: controller.signal,
        ...(background ? {priority: 'low'} : {}),
      })
      if (!r.ok || r.status === 206) throw Error('Data download failed (' + r.status + ')')
      bytes = new Uint8Array(await r.arrayBuffer())
      if (sizes.has(id) && sizes.get(id) !== bytes.length) throw Error('Incomplete game data')
      if (id.startsWith('assets/') && globalThis.crypto?.subtle) {
        const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', bytes))
        const hash = Array.from(digest, n => n.toString(16).padStart(2, '0')).join('')
        if (id !== 'assets/' + hash) throw Error('Damaged game data')
      }
      if (controller.signal.aborted) throw controller.signal.reason
      break
    } catch (err) {
      if (background || attempt >= 2) throw err
    } finally {
      clearTimeout(timeout)
    }
    await new Promise(resolve => setTimeout(resolve, (attempt + 1) * 500))
  }
  if (!background || background.claimed) onProgress?.()
  return bytes
}

function inflate(stream) {
  return stream.pipeThrough(new DecompressionStream('gzip'))
}

export async function loadCatalog(progress) {
  onProgress = progress
  const catalog = await download('catalog')
  const decoded = await new Response(inflate(new Blob([catalog]).stream())).json()
  if (!decoded['/runtime/assembly'] || !decoded['/runtime/scene']) throw Error('Invalid game data')
  sizes.clear()
  for (const entry of Object.values(decoded)) {
    for (const [id, start, length] of entry?.[3] || []) {
      if (id.startsWith('assets/')) sizes.set(id, Math.max(sizes.get(id) || 0, start + length))
    }
  }
  index = decoded
}

// Share concurrent requests and keep small packs in memory for nearby reads.
async function loadPack(id, background) {
  if (active >= slots) {
    if (currentWarm && !currentWarm.claimed) currentWarm.controller.abort()
    await new Promise(resolve => queue.push(resolve))
  }
  active++
  try {
    const data = await download(id, background)
    if (data.length <= 512 * 1024 || background) {
      while (cachedBytes + data.length > (mobile ? 4 : 24) * 1024 * 1024) {
        const oldest = cached.keys().next().value
        cachedBytes -= cached.get(oldest).length
        cached.delete(oldest)
      }
      cached.set(id, data)
      cachedBytes += data.length
    }
    return data
  } finally {
    active--
    if (!background) pending.delete(id)
    queue.shift()?.()
  }
}

async function part([id, start, length], signal) {
  signal?.throwIfAborted()
  // Join a speculative read without letting its cancellation or short
  // timeout consume any of the player's normal retry attempts.
  if (currentWarm?.id === id && !cached.has(id)) {
    currentWarm.claimed = true
    await currentWarm.promise
    signal?.throwIfAborted()
  }
  if (!cached.has(id) && !pending.has(id)) pending.set(id, loadPack(id))
  const data = cached.get(id) || await pending.get(id)
  signal?.throwIfAborted()
  if (start + length > data.length) throw Error('Incomplete game data')
  return data.subarray(start, start + length)
}

// A single cast can be over 100 MB. Keep a small window of downloads in
// flight and feed the decoder in order instead of duplicating the whole file.
function streamParts(parts, signal) {
  let next = 0, cancelled = false
  const ahead = []
  return new ReadableStream({
    async pull(controller) {
      signal?.throwIfAborted()
      while (next < parts.length && ahead.length < (mobile ? 2 : 4)) {
        // A later request can fail before the reader reaches it.
        ahead.push(part(parts[next++], signal).then(bytes => ({ bytes }), error => ({ error })))
      }
      const result = await ahead.shift()
      if (cancelled) return
      signal?.throwIfAborted()
      if ('error' in result) throw result.error
      controller.enqueue(result.bytes)
      if (!ahead.length && next === parts.length) controller.close()
    },
    cancel() {
      cancelled = true
      ahead.length = 0
    },
  })
}

function entry(path) {
  if (mobile) {
    const variant = '/runtime/mobile/' + path.replace(/^\/runtime\//, '')
    if (index[variant]) path = variant
  }
  return index[path]
}

async function asset(path, signal) {
  const record = entry(path)
  if (!record) throw Error('Unavailable resource ' + path)
  const [mime, encoding, length, parts] = record
  const data = parts.length > 1
    ? streamParts(parts, signal)
    : new Blob(parts.length ? [await part(parts[0], signal)] : []).stream()
  return new Response(encoding ? inflate(data) : data, {
    headers: { 'Content-Type': mime, 'Content-Length': String(length) },
  })
}

async function warmSchool(classic, signal) {
  if (!schoolBudget(mobile)) return 0
  const catalog = index
  const packs = schoolPacks(entrance, mobile, classic, entry)
  let bytes = 0, count = 0, busy = 0
  for (const id of packs) {
    const size = sizes.get(id)
    if (!size || size > (mobile ? 768 : 1536) * 1024 || cached.has(id) || pending.has(id)) continue
    if (bytes + size > schoolBudget(mobile)) continue
    do {
      if (signal?.aborted || catalog !== index) return bytes
      await idleTurn(!count || active || queue.length, signal)
      if (signal?.aborted || catalog !== index || !schoolBudget(mobile)) return bytes
      if (active || queue.length) {
        if (++busy > 12) return bytes
      }
    } while (active || queue.length)
    if (cached.has(id) || pending.has(id) || bytes + size > schoolBudget(mobile)) continue
    const task = currentWarm = {id, claimed: false, controller: new AbortController()}
    const stop = () => { if (!task.claimed) task.controller.abort() }
    signal?.addEventListener('abort', stop, {once: true})
    try {
      task.promise = loadPack(id, task).catch(() => null)
      if (!await task.promise) return bytes
      bytes += size
      if (++count >= (schoolBudget(mobile) <= 384 * 1024 ? 2 : mobile ? 12 : 24)) break
    } finally {
      signal?.removeEventListener('abort', stop)
      currentWarm = null
    }
  }
  return bytes
}

export function preloadSchool({classic = false, signal} = {}) {
  if (!index || signal?.aborted) return Promise.resolve(0)
  warming ??= warmSchool(classic, signal).catch(() => 0).finally(() => { warming = null })
  return warming
}

// Reassemble exactly the same framed batches as campus.py, in request order.
async function campus(category, ids, signal) {
  if (ids.length > (category === 'cells' ? 12 : 64) || new Set(ids).size !== ids.length) {
    return new Response(null, { status: 400 })
  }
  const chunks = await Promise.all(ids.map(async id => {
    const path = 'campus/' + category + '/' + id
    if (category === 'maps' && index[path] === null) return null
    return (await asset(path, signal)).arrayBuffer()
  }))
  let offset = 0
  const meta = category === 'cells' ? { lengths: chunks.map(b => b.byteLength) } : {
    textures: chunks.map(b => {
      if (!b) return null
      const pos = offset
      offset += b.byteLength
      return [pos, b.byteLength]
    }), ids,
  }
  const json = encoder.encode(JSON.stringify(meta))
  const prefix = new Uint8Array(4 + Math.ceil(json.length / 4) * 4).fill(32)
  new DataView(prefix.buffer).setUint32(0, prefix.byteLength - 4, true)
  prefix.set(json, 4)
  return new Response(new Blob([prefix, ...chunks.filter(Boolean)]))
}

// Imported only by the three modules that use the local Python reader.
export async function request(url, options = {}) {
  if (!url.startsWith('/runtime/')) return fetch(url, options)
  options.signal?.throwIfAborted()
  const path = url.slice('/runtime/'.length)
  if (isSave(path)) return checkpoint(path, options)
  if (options.method === 'POST') return new Response(null, { status: 404 })
  const match = /^campus\/(cells|maps)\/(\d+(?:,\d+)*)$/.exec(path)
  if (match) return campus(match[1], match[2].split(',').map(Number), options.signal)
  return asset(url, options.signal)
}
