// The game's save API, scoped to the current browser and origin.
let opened
const session = new Map()
function database() {
  if (!opened) opened = new Promise((resolve, reject) => {
    if (!globalThis.indexedDB) return resolve(null)
    // Both previous schemas have the same saves store. Asking for a newer
    // version would block startup while an older tab holds its connection.
    const request = indexedDB.open('yanix-web')
    request.onupgradeneeded = () => request.result.createObjectStore('saves')
    request.onerror = () => reject(request.error)
    request.onsuccess = () => {
      const db = request.result
      db.onversionchange = () => {
        db.close()
        opened = undefined
      }
      if (!db.objectStoreNames.contains('access')) return resolve(db)
      // Clear legacy session data without an exclusive schema upgrade.
      const cleanup = db.transaction('access', 'readwrite')
      cleanup.objectStore('access').clear()
      cleanup.oncomplete = () => resolve(db)
      cleanup.onabort = () => reject(cleanup.error || Error('Storage unavailable'))
    }
  }).catch(error => {
    // Only fall back when the browser denies storage. Other failures must
    // surface so an existing profile never looks like an empty save slot.
    if (['SecurityError', 'NotAllowedError'].includes(error.name)) return null
    throw error
  })
  return opened
}

export async function persistentStorage() {
  return Boolean(await database())
}

// The revision check and write share an IndexedDB transaction across tabs.
function transact(db, mode, run) {
  return new Promise((resolve, reject) => {
    const tx = db.transaction('saves', mode)
    let result
    tx.oncomplete = () => resolve(result)
    tx.onabort = () => reject(tx.error || Error('Storage unavailable'))
    run(tx.objectStore('saves'), value => { result = value })
  })
}

export async function load(keys, project = record => record) {
  const db = await database()
  if (!db) return keys.map(key => project(session.get(key) ?? { revision: '', values: {} }))
  return transact(db, 'readonly', (store, done) => {
    const rows = []
    done(rows)
    for (const key of keys) {
      const request = store.get(key)
      request.onsuccess = () => rows.push(project(request.result ?? { revision: '', values: {} }))
    }
  })
}

// A transfer replaces one playthrough and its dependent records together.
// Read every revision in the write transaction before issuing even one put.
// A stale tab cannot overwrite an import, including an emptied photo slot.
export async function replaceRows(rows) {
  if (!rows.length) return []
  const db = await database()
  const entries = rows.map(row => ({ revision: crypto.randomUUID(), values: row.values }))
  const matches = (row, old) => (old?.revision ?? '') === row.revision
  if (!db) {
    if (!rows.every(row => matches(row, session.get(row.key)))) return null
    rows.forEach((row, i) => { if (!row.checkOnly) session.set(row.key, entries[i]) })
    return entries
  }
  return transact(db, 'readwrite', (store, done) => {
    let pending = rows.length, conflict = false
    for (const row of rows) {
      const request = store.get(row.key)
      request.onsuccess = () => {
        if (!matches(row, request.result)) conflict = true
        if (--pending) return
        if (conflict) return done(null)
        rows.forEach((item, i) => { if (!item.checkOnly) store.put(entries[i], item.key) })
        done(entries)
      }
    }
  })
}

async function read(path) {
  if (path === 'custom') return (await load([path]))[0]
  if (path === 'profiles') {
    const ids = [0, 1, 2, 3, 11, 12, 13]
    const rows = await load(ids.map(id => 'profiles/' + id))
    return { persistent: await persistentStorage(), slots: Object.fromEntries(ids.map((id, i) => [id, rows[i]])) }
  }
  const [kind, , slot] = path.split('/')
  if (slot) {
    const [{ revision, values }] = await load([path])
    return { revision, ...values }
  }
  const count = kind === 'school' ? 10 : 25
  // Drop each full save or photo as soon as its preview is ready. Holding
  // every image and school snapshot at once is costly on mobile browsers.
  const keys = Array.from({ length: count }, (_, i) => path + '/' + (i + 1))
  const rows = await load(keys, ({ revision, values }) => {
    const { image, state, ...preview } = values
    return { revision, ...preview }
  })
  return Object.fromEntries(rows.map((row, i) => [i + 1, row]))
}

export const isSave = path => /^(profiles|custom|school|photos)(\/|$)/.test(path)

export async function checkpoint(path, options) {
  const post = options.method === 'POST'
  const valid = post
    ? /^(custom|profiles\/(0|1?[1-3])|school\/1?[1-3]\/([1-9]|10)|photos\/1?[1-3]\/([1-9]|1\d|2[0-5]))$/
    : /^(custom|profiles|school\/1?[1-3](\/([1-9]|10))?|photos\/1?[1-3](\/([1-9]|1\d|2[0-5]))?)$/
  if (!valid.test(path)) return new Response(null, { status: 404 })
  if (!post) return Response.json(await read(path))
  const { revision, values } = JSON.parse(options.body)
  if (typeof revision !== 'string' || !values || Array.isArray(values) || typeof values !== 'object') {
    return new Response(null, { status: 400 })
  }
  const result = await replaceRows([{ key: path, revision, values }])
  if (!result) return new Response(null, { status: 409 })
  const updated = result[0].revision
  return Response.json({ revision: updated })
}
