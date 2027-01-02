// Assemble the compiled WebAssembly site separately from installed game content.
import { guides } from './guide/build.mjs'
import { build } from 'esbuild'
import { readFileSync, readdirSync, writeFileSync, copyFileSync, existsSync, mkdirSync } from 'node:fs'
import { resolve, join, basename, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'
import { arrivalHints } from './arrival-hints.mjs'
import { copyVoices } from './voice-pack.mjs'

const here = dirname(fileURLToPath(import.meta.url))
const [web, site] = process.argv.slice(2).map(p => resolve(p))
if (!site) throw Error('Usage: node build.mjs PUBLISHED_WWWROOT SITE')
const output = join(site, '.vercel/output')
const folder = join(output, 'static')
const framework = join(web, '_framework')
const read = path => readFileSync(path, 'utf8')

function one(files, pattern) {
  const matches = files.filter(name => pattern.test(name))
  if (matches.length !== 1) throw Error('Publish to a clean directory first: ' + pattern)
  return matches[0]
}

const files = readdirSync(framework)
const blazor = one(files, /^blazor\.webassembly\.\w+\.js$/)
const loader = one(files, /^dotnet\.\w{10}\.js$/)
mkdirSync(join(folder, '_framework'), {recursive: true})
for (const name of files.filter(name => /\.(js|wasm|dat)$/.test(name))) {
  copyFileSync(join(framework, name), join(folder, '_framework', name))
}
copyFileSync(join(framework, loader), join(folder, '_framework/dotnet.js'))
for (const name of ['player.css', 'conversation.css', 'skin.css', 'school-screen.css',
                    'school-cabinets.css', 'school-gear.css', 'touch.css', 'touch-menus.css', 'school-phone-touch.css', 'blossom.svg', 'favicon.svg', 'favicon.ico']) {
  copyFileSync(join(web, name), join(folder, name))
}
copyFileSync(join(web, 'vendor/three-LICENSE.txt'), join(folder, 'three-LICENSE.txt'))
copyFileSync(join(here, 'launch.css'), join(folder, 'launch.css'))

const localVoices=join(here,'voice-audio')
const voices=process.env.YANIX_VOICE_PACK??(existsSync(localVoices)?localVoices:'')
const built = await build({
  absWorkingDir: here,
  define: {
    __SCHOOL_ARRIVAL__: JSON.stringify(arrivalHints(folder)),
    __VOICE_INDEX__: JSON.stringify(copyVoices(voices,folder)),
  },
  entryPoints: ['start.js'],
  entryNames: '[name]-[hash]', chunkNames: '[name]-[hash]',
  outdir: folder, bundle: true, splitting: true, format: 'esm',
  minify: true, target: 'es2022', legalComments: 'inline', metafile: true,
  plugins: [{
    name: 'browser-only',
    setup(plugin) {
      plugin.onResolve({filter: /^\.\/speech-source\.js$/}, () => ({path: join(here, 'voice-bank.js')}))
      plugin.onResolve({filter: /^game-player$/}, () => ({path: join(web, 'player.js')}))
      plugin.onResolve({filter: /^hosted-api$/}, () => ({path: join(here, 'runtime.js')}))
      plugin.onLoad({filter: /\/start\.js$/}, ({path}) => ({
        contents: read(path).replace('__BLAZOR__', blazor),
      }))
      plugin.onLoad({filter: /\/(player|profiles|school-save)\.js$/}, ({path}) => ({
        contents: "import { request as fetch } from 'hosted-api'\n" + read(path)
          .replaceAll('Check the local game server.', 'Check available browser storage.')
          .replaceAll('Session unavailable. Reopen Play Browser.command.', 'Reload the game and try again.'),
      }))
      // Hosted themes are immutable. Avoid the desktop reader's file polling.
      plugin.onLoad({filter: /\/skin\.js$/}, ({path}) => ({
        contents: read(path).replace(/^  setInterval\(.*readTheme\(get\).*$/m, ''),
      }))
    },
  }],
})
const entry = one(Object.keys(built.metafile.outputs).map(p => basename(p)), /^start-.*\.js$/)
const page = read(join(web, 'index.html'))
const cutoff = page.indexOf('<div id="legacy">')
if (cutoff === -1 || !page.includes('id="toolmenu"')) throw Error('Player markup changed')
const splash = read(join(here, 'launch.html'))
const html = page.slice(0, cutoff)
  .replace('<body>', '<link rel="stylesheet" href="/launch.css"><body>')
const guideRoutes = guides(folder, html + splash + '<script type="module" src="/' + entry + '"></script></body></html>')

const headers = {
  'X-Content-Type-Options': 'nosniff',
  'Referrer-Policy': 'no-referrer',
  'X-Frame-Options': 'DENY',
  'Cross-Origin-Resource-Policy': 'same-origin',
  'Content-Security-Policy': [
    "default-src 'self'", "script-src 'self' 'wasm-unsafe-eval'", "style-src 'self' 'unsafe-inline'",
    "img-src 'self' data: blob:", "media-src 'self' blob:", "font-src 'self' blob: data:",
    "worker-src 'self' blob:", "object-src 'none'", "base-uri 'none'", "form-action 'none'", "frame-ancestors 'none'",
  ].join('; '),
}
writeFileSync(join(output, 'config.json'), JSON.stringify({
  version: 3,
  routes: [
    { src: '/(.*)', headers, continue: true },
    { src: '/voices/(.*)', headers: { 'Cache-Control': 'public, max-age=31536000, immutable' }, continue: true },
    { src: '/assets/(.*)', headers: { 'Cache-Control': 'public, max-age=31536000, immutable' }, continue: true },
    { src: '/catalog.bin', headers: { 'Cache-Control': 'no-cache' }, continue: true },
    { src: '/(?:assets|voices|_framework)/(.*)', headers: { 'X-Robots-Tag': 'noindex' }, continue: true },
    ...guideRoutes,
    { handle: 'filesystem' },
  ],
}, null, 2))
console.log('Built', entry, 'with', files.length, 'framework files')
