// Build the entrance hints once from the same indexed packs as the game.
// A phone never needs to unpack the school metadata in the home scene.
import { existsSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { gunzipSync } from 'node:zlib'
import { materialImages, retainCell } from '../BrowserCheck/wwwroot/campus-window.js'

export function arrivalHints(folder) {
  if (!existsSync(join(folder, 'catalog.bin'))) return null
  const index = JSON.parse(gunzipSync(readFileSync(join(folder, 'catalog.bin'))))
  const route = '/runtime/world/SchoolScene'
  if (!index[route]?.[3]?.length) return null
  function packet(key) {
    const [, encoding, , parts] = index[key]
    const packed = Buffer.concat(parts.map(([id, start, length]) => {
      if (!/^assets\/[a-f0-9]{64}$/.test(id)) throw Error('Invalid school asset id')
      const bytes = readFileSync(join(folder, id + '.bin'))
      return bytes.subarray(start, start + length)
    }))
    const raw = encoding ? gunzipSync(packed) : packed
    return JSON.parse(raw.subarray(4, 4 + raw.readUInt32LE(0)))
  }

  const school = packet(route)
  const spawn = new Map(school.markers).get('YandereChan')
  if (!spawn || !school.cells) return null
  const x = spawn[3], y = spawn[7], z = spawn[11]
  const facades = new Set(school.facades)
  const batch = mobile => {
    // Match scenery.stream.refresh at first entry, before applying any
    // saved position. A later save can still use the campus shells.
    const ranked = []
    for (const [id, [x1, y1, z1, x2, y2, z2]] of school.cells.entries()) {
      const distance = Math.hypot(Math.max(0, x1 - x, x - x2), Math.max(0, z1 - z, z - z2))
      const height = Math.max(0, y1 - y, y - y2)
      const outside = facades.has(id)
      if (retainCell(outside, distance, height, false, mobile)) {
        ranked.push([outside ? distance * .74 : distance + height * 2, id])
      }
    }
    const cells = ranked.sort((a, b) => a[0] - b[0]).slice(0, mobile ? 8 : 10).map(row => row[1])
    const groups = cells.map(id => packet('campus/cells/' + id).objects)
    function textures(era) {
      const need = new Set([school.blossom, era === 2 ? school.retro?.noise : -1,
        ...(school.lighting?.sky ?? [])])
      for (const objects of groups) {
        for (const item of objects) {
          if (item[5] && item[5] !== era && !(item[5] === 3 && era === 1)) continue
          for (const id of materialImages(school.materials[item[2]])) need.add(id)
        }
      }
      return [...need].filter(id => Number.isInteger(id) && id >= 0)
    }
    return {cells, modern: textures(1), classic: textures(2)}
  }
  return {world: index[route][3][0][0], mobile: batch(true), desktop: batch(false)}
}
