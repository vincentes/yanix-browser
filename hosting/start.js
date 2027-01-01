import { loadCatalog, preloadSchool } from './runtime.js'
import { persistentStorage } from './storage.js'
import {installSaves} from './save-tools.js'

const el = id => document.getElementById(id)
if (location.hash) history.replaceState(null, '', location.pathname + location.search)

function failed(message, error) {
  if (error) console.error(message, error.name)
  el('wait').hidden = true
  el('issue').textContent = message
  el('issue').hidden = false
  el('retry').hidden = false
}

async function prepareStorage() {
  const timer = setTimeout(() => {
    el('issue').textContent = 'Waiting for browser saves. Close older game tabs if this message stays on screen.'
    el('issue').hidden = false
  }, 6000)
  try {
    return await persistentStorage()
  } finally {
    clearTimeout(timer)
    if (el('retry').hidden) el('issue').hidden = true
  }
}

async function start() {
  if (!window.WebAssembly || !window.DecompressionStream) {
    return failed('Please update your browser to play.')
  }
  // Check before fetching the game or starting the .NET runtime.
  const gl = document.createElement('canvas').getContext('webgl2')
  if (!gl) return failed('WebGL 2 is unavailable. Enable graphics acceleration in your browser, restart it, then reload the game.')
  gl.getExtension('WEBGL_lose_context')?.loseContext()

  let sceneError
  const onError = event => { sceneError = event.detail }
  document.addEventListener('sceneerror', onError)
  try {
    const loader = document.createElement('script')
    loader.src = '/_framework/__BLAZOR__'
    loader.setAttribute('autostart', 'false')
    const framework = new Promise((resolve, reject) => {
      loader.onload = resolve
      loader.onerror = () => reject(Error('Game loader unavailable'))
    })
    document.head.append(loader)
    let lastProgress = performance.now()
    const [game, persistent] = await Promise.all([
      import('game-player'),
      prepareStorage(),
      framework.then(() => Blazor.start()),
      loadCatalog(() => { lastProgress = performance.now() }),
    ])
    if (!persistent) el('player').querySelector('dialog p').textContent = el('temporarySaves').querySelector('span').textContent
    el('player').hidden = false
    await game.launch('browser',{installSaves,preloadSchool})
    // The renderer starts asynchronously. A failed scene must leave the
    // player with a retry action, even if the menu behind it is interactive.
    while (!document.querySelector('canvas[data-triangles]')) {
      if (sceneError) throw sceneError
      if (el('view').querySelector('pre')) break
      if (performance.now() - lastProgress > 120000) {
        return failed('Loading stalled. Check your internet connection and reload the game.')
      }
      await new Promise(resolve => setTimeout(resolve, 100))
    }
    el('splash').hidden = true
    el('temporarySaves').hidden = persistent
    el('view').focus({ preventScroll: true })
  } catch (error) {
    failed('The game could not load. Check your connection and try again.', error)
  } finally {
    document.removeEventListener('sceneerror', onError)
  }
}

el('retry').onclick = () => location.reload()
el('dismissNotice').onclick = () => { el('temporarySaves').hidden = true }
start()
