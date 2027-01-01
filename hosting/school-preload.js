// Only warm compressed packs. Parsing geometry, decompressing textures and
// uploading GPU resources still belong to the school scene.
const KiB = 1024
export function schoolBudget(mobile, nav = globalThis.navigator) {
  const link = nav?.connection
  if (nav?.onLine === false || link?.saveData || /^(slow-)?2g$/.test(link?.effectiveType) ||
      link?.downlink < 1 || globalThis.document?.hidden) return 0
  if (link?.type === 'cellular' || link?.effectiveType === '3g' || link?.downlink < 3 ||
      nav?.deviceMemory <= 2) return 384 * KiB
  if (!mobile) return 8192 * KiB
  return (link?.type === 'wifi' ? 3584 : 2560) * KiB
}

export function schoolPacks(entrance, mobile, classic, entry) {
  const world = '/runtime/world/SchoolScene'
  const hints = entry(world)?.[3]?.[0]?.[0] === entrance?.world
    ? entrance?.[mobile ? 'mobile' : 'desktop'] : null
  // Start with the world and first cell batch. Loading artwork can
  // download in parallel once the player actually leaves home.
  const paths = [world, '/runtime/school-map']
  for (const id of hints?.cells ?? []) paths.push('campus/cells/' + id)
  paths.push('/runtime/panels/LoadingScene', '/runtime/panels/SchoolScene')
  for (const id of hints?.[classic ? 'classic' : 'modern'] ?? []) paths.push('campus/maps/' + id)

  // The cast streams independently, with its own retry and recovery UI.
  // Exclude even an accidental alias to a cast pack.
  const avoid = new Set()
  for (const path of ['/runtime/students', '/runtime/classic']) {
    for (const [id] of entry(path)?.[3] ?? []) avoid.add(id)
  }
  const packs = new Set()
  for (const path of paths) {
    for (const [id] of entry(path)?.[3] ?? []) {
      if (!avoid.has(id)) packs.add(id)
    }
  }
  return packs
}

// Give the home scene its first frames, then launch one request per idle
// interval. Foreground fetches never enter this scheduler.
export function idleTurn(first, signal) {
  return new Promise(resolve => {
    const idle = !first && typeof globalThis.requestIdleCallback === 'function'
    const handle = idle ? requestIdleCallback(done, {timeout: 1200})
      : setTimeout(done, first ? 450 : 90)
    function done() {
      signal?.removeEventListener('abort', stop)
      resolve()
    }
    function stop() {
      if (idle) cancelIdleCallback(handle)
      else clearTimeout(handle)
      done()
    }
    signal?.addEventListener('abort', stop, {once: true})
  })
}
