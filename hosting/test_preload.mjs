// node hosting/test_preload.mjs
// Optional release measurement: node hosting/test_preload.mjs STATIC_DIR [mobile|cellular|desktop] [classic]
import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
import { gzipSync, gunzipSync } from 'node:zlib'
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { arrivalHints } from './arrival-hints.mjs'
import { schoolBudget, schoolPacks } from './school-preload.js'

const [, , root, mode = 'mobile', era] = process.argv
const mobile = mode !== 'desktop', classic = era === 'classic'
const connection = {type: mode === 'cellular' ? 'cellular' : 'wifi', downlink: 15}
const nav = {connection, onLine: true}
Object.defineProperty(globalThis, 'navigator', {value: nav})
globalThis.matchMedia = () => ({matches: mobile})
globalThis.requestIdleCallback = fn => setImmediate(fn)
globalThis.cancelIdleCallback = clearImmediate
const world = '/runtime/world/SchoolScene'
const route = id => '/' + id + '.bin'

if (root) {
  const hints = globalThis.__SCHOOL_ARRIVAL__ = arrivalHints(root)
  const index = JSON.parse(gunzipSync(readFileSync(join(root, 'catalog.bin'))))
  const {loadCatalog, preloadSchool, request} = await import('./runtime.js')
  const calls = [], warmed = new Set()
  let transferred = 0
  globalThis.fetch = async (path, options) => {
    const data = readFileSync(join(root, path))
    calls.push(path)
    if (options.priority === 'low') {
      assert(!warmed.has(path))
      transferred += data.length
      warmed.add(path)
    }
    return new Response(data)
  }
  await loadCatalog()
  const bytes = await preloadSchool({classic})
  assert.equal(bytes, transferred)
  assert(bytes > 0 && bytes <= schoolBudget(mobile))
  for (const path of ['students', 'mobile/students', 'classic', 'mobile/classic']) {
    for (const [id] of index['/runtime/' + path]?.[3] ?? []) assert(!warmed.has(route(id)))
  }
  await (await request('/runtime/panels/LoadingScene')).arrayBuffer()
  const count = calls.length
  await (await request(world)).arrayBuffer()
  assert.equal(calls.length, count)
  const batch = hints[mobile ? 'mobile' : 'desktop'].cells
  if (mode !== 'cellular') {
    await (await request('/runtime/campus/cells/' + batch.join(','))).arrayBuffer()
    assert.equal(calls.length, count, 'First visible batch required more downloads')
  }
  console.log('PASS', mode, classic ? '1989' : '2026', bytes, 'bytes in', warmed.size, 'verified packs')
} else {
  const files = new Map(), index = {}
  function add(path, length, group) {
    const data = Buffer.alloc(length, files.size + 1)
    const id = 'assets/' + createHash('sha256').update(data).digest('hex')
    files.set(route(id), data)
    const split = group ? length / 2 : length
    index[path] = ['application/octet-stream', null, split, [[id, 0, split]]]
    if (group) index[group] = ['application/octet-stream', null, split, [[id, split, split]]]
    return id
  }
  const entrance = add(world, 240000)
  const map = add('/runtime/school-map', 60000)
  const geometry = add('campus/cells/1', 360000, 'campus/cells/2')
  const cast = add('/runtime/mobile/students', 150000)
  index['campus/cells/3'] = index['/runtime/mobile/students']
  const localMap = add('/runtime/mobile/campus/maps/1', 52000)
  const bigMap = add('campus/maps/1', 800000)
  const altMap = add('campus/maps/2', 62000)
  index['/runtime/assembly'] = index['/runtime/scene'] = index[world]
  const critical = Array.from({length: 4}, (_, i) => '/runtime/critical/' + i)
  critical.forEach(path => add(path, 2048))
  const hints = {cells: [1, 2, 3], modern: [1], classic: [2]}
  globalThis.__SCHOOL_ARRIVAL__ = {world: entrance, mobile: hints, desktop: hints}
  files.set('/catalog.bin', gzipSync(JSON.stringify(index)))
  const entry = key => index[key]
  assert.deepEqual([...schoolPacks(null, false, false, entry)], [entrance, map])
  assert.deepEqual([...schoolPacks({world: 'stale', desktop: hints}, false, false, entry)], [entrance, map])
  assert(schoolBudget(true) < schoolBudget(false))
  assert.equal(schoolBudget(false, {connection: {effectiveType: '2g'}}), 0)
  assert.equal(schoolBudget(false, {onLine: false}), 0)
  assert(schoolBudget(true, {deviceMemory: 1}) < schoolBudget(true))

  let version = 0
  async function run(handler) {
    const calls = []
    globalThis.fetch = async (url, options) => {
      if (url !== '/catalog.bin') {
        calls.push(url)
        const result = await handler?.(url, options)
        if (result) return result
      }
      return new Response(files.get(url))
    }
    const game = await import('./runtime.js?case=' + ++version)
    await game.loadCatalog()
    return {...game, calls}
  }
  const ordinary = await run()
  connection.saveData = true
  assert.equal(await ordinary.preloadSchool(), 0)
  connection.saveData = false
  const controller = new AbortController()
  const cancelled = ordinary.preloadSchool({signal: controller.signal})
  controller.abort()
  assert.equal(await cancelled, 0)
  assert.equal(ordinary.calls.length, 0)
  await Promise.all([ordinary.preloadSchool(), ordinary.preloadSchool()])
  assert.deepEqual(ordinary.calls, [entrance, map, geometry, localMap].map(route))
  assert(!ordinary.calls.includes(route(bigMap)))
  await (await ordinary.request('/runtime/campus/cells/2,1')).arrayBuffer()
  assert.equal(ordinary.calls.length, 4)
  const vintage = await run()
  await vintage.preloadSchool({classic: true})
  assert.deepEqual(vintage.calls, [entrance, map, geometry, altMap].map(route))
  connection.type = 'cellular'
  const restricted = await run()
  assert.equal(await restricted.preloadSchool(), 300000)
  assert.deepEqual(restricted.calls, [entrance, map].map(route))
  connection.type = 'wifi'

  async function blockWarm() {
    let begin, release
    const started = new Promise(resolve => {begin = resolve})
    const game = await run((url, options) => {
      if (options.priority !== 'low') return
      assert.equal(url, route(entrance))
      begin(options.signal)
      return new Promise((resolve, reject) => {
        release = () => resolve(new Response(files.get(url)))
        options.signal.addEventListener('abort', () => reject(options.signal.reason))
      })
    })
    const home = new AbortController()
    const result = game.preloadSchool({signal: home.signal})
    const signal = await started
    return {game, home, result, signal, release}
  }
  const shared = await blockWarm()
  const needed = shared.game.request(world)
  shared.home.abort()
  assert(!shared.signal.aborted, 'Scene change cancelled a demanded pack')
  shared.release()
  assert.equal((await (await needed).arrayBuffer()).byteLength, 240000)
  assert.equal(await shared.result, 240000)
  assert.equal(shared.game.calls.length, 1)

  const burst = await blockWarm()
  await Promise.all(critical.map(async key => (await burst.game.request(key)).arrayBuffer()))
  assert(burst.signal.aborted, 'Background work blocked the critical queue')
  assert.equal(await burst.result, 0)
  let interrupt = true
  const interrupted = await run((path, options) => {
    if (options.priority === 'low') return new Response('corrupt')
    if (path === route(cast) && interrupt) return new Response(null, {status: 503})
  })
  assert.equal(await interrupted.preloadSchool(), 0)
  assert.equal((await (await interrupted.request(world)).arrayBuffer()).byteLength, 240000)
  await assert.rejects(interrupted.request('/runtime/students'), /download failed/)
  assert.equal(interrupted.calls.filter(path => path === route(cast)).length, 3)
  interrupt = false
  assert.equal((await (await interrupted.request('/runtime/students')).arrayBuffer()).byteLength, 150000)
  console.log('PASS school packs, device and era selection, data limits, promotion, cancellation and critical retries')
}
