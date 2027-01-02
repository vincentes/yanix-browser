import {mobile} from './device.js'
import {leftWindow,materialImages,pruneCampus,retainCell} from './campus-window.js'
import * as T from './vendor/three.module.min.js'
import {surface,finishSurface} from './surfaces.js'
import {campusAir} from './campus-air.js'
import {poolWater} from './pool-water.js'
import {fountain} from './fountain.js'
import {packet,attributes,release} from './packet.js'

export function createMaterial([tex,col,uv,glass,effect],texture){
    const params = {
      side: T.DoubleSide,
      color: new T.Color().setRGB(col[0], col[1], col[2], T.SRGBColorSpace),
    }
    if(effect?.fountain)return fountain(effect,texture,uv)
    if(tex>=0) params.map=texture(tex,uv)
    if(glass==='ToonWater')return poolWater(col,params.map,texture(effect.distortion,uv),effect)
    if(typeof glass==='string'){
      // The fountain uses a multipass material in the installed game. Separate
      // the surface and foam from the shadow caster passes for transparent water.
      const shadow=/cast/i.test(glass)
      const foam=/white|highlight|ripple/i.test(glass)
      const water=new T.MeshBasicMaterial({
        side:T.DoubleSide,color:foam?0xdafaff:0x6dd9f7,
        transparent:true, depthWrite:false, opacity:shadow?0:foam?.14:glass==='WaterFountainMain'?.56:.31
      })
      if(tex>=0&&!shadow){
        water.map=params.map
        water.color.set(foam?0xffffff:0x9ceaff)
        water.opacity=foam?.43:glass==='WaterBlue'?.5:.64
        if(foam)water.blending=T.AdditiveBlending
        water.forceSinglePass=true
      }
      water.userData.flow=glass==='WaterWhite'?.25:glass==='WaterBlue'?.19:.062
      water.visible=!shadow
      return water
    }
    if(effect?.shader!==undefined)return surface(params,texture,uv,glass,col[3],effect)
    if (glass || col[3] < 0.98) {
      params.transparent = true
      params.opacity = glass ? Math.min(0.32, col[3]) : col[3]
      params.depthWrite = false
    } else if (tex >= 0) params.alphaTest = 0.35
    return new T.MeshLambertMaterial(params)
  }
function addObjects(root,{data,read},mats,joints){
  const meshes = data.meshes.map(([v, i, ranges, shade]) => {
    const attr = new T.InterleavedBuffer(
      read(v,Float32Array),
      8,
    )
    return {
      attr,
      occlusion:shade?new T.BufferAttribute(read(shade),1,true):null,
      indices: read(i,Uint32Array),
      ranges,
    }
  })
  // Static Unity batches use world-space vertices. Dynamic renderers keep their transforms.
  const batches = new Map()
  for (const [mesh, transform, mat, part,go,variant=0,vision] of data.objects) {
    const attached=joints?.get(go)
    const key = [mesh, mat, transform ? part : -1,attached?go:0,variant,vision].join('/')
    if (!batches.has(key))
      batches.set(key, { mesh, mat, attached, variant, vision, transforms: [], parts: [] })
    const batch = batches.get(key)
    if (transform) batch.transforms.push(transform)
    if (!transform || !batch.parts.length) batch.parts.push(part)
  }
  for (const { mesh, mat, transforms, parts,attached,variant,vision } of batches.values()) {
    const { attr, indices, ranges, occlusion } = meshes[mesh]
    const g=attributes(attr)
    if(occlusion)g.setAttribute('treeOcclusion',occlusion)
    const index = new Uint32Array(parts.reduce((n, k) => n + ranges[k][1], 0))
    let offset = 0
    for (const part of parts) {
      const [start, count] = ranges[part]
      index.set(indices.subarray(start, start + count), offset)
      offset += count
    }
    g.setIndex(new T.BufferAttribute(index, 1))
    const obj =
      transforms.length > 1
        ? new T.InstancedMesh(g, mats[mat], transforms.length)
        : new T.Mesh(g, mats[mat])
    if (obj.isInstancedMesh)
      transforms.forEach((m, i) =>
        obj.setMatrixAt(i, new T.Matrix4().set(...m)),
      )
    else if (transforms.length) {
      obj.matrix.set(...transforms[0])
      obj.matrixAutoUpdate = false
    }
    if(obj.material.userData.shader!==undefined)finishSurface(obj)
    if(variant)obj.userData.era=variant
    if(vision!=null)obj.userData.visionColor=vision
    if(data.title)obj.userData.appearance=data.title.surfaces[mat]
    attached?.attach(obj)
    root.add(obj)
  }
}

export async function scenery(bytes,night=false,classic=false,sale=false,detectors=false){
  const source=await packet(bytes)
  const {data,images,texture,read}=source
  const root=new T.Group()
  root.scale.z=-1
  root.userData.images=images
  if(night&&data.nightPose)data.meshes[data.nightPose[0]][0]=data.nightPose[1]
  if(!data.cells){
    addObjects(root,source,data.materials.map(row=>createMaterial(row,texture)))
    const pedestrians=data.pedestrians?(await import('./street-people.js')).streetPeople(root,source):null
    return {root,data,source,pedestrians,dispose:()=>release(root)}
  }
  const era=classic?2:1
  // Variants 3 and 4 can change on checkpoint load. Retain their nodes
  // so a different saved day can show or hide them without reloading cells.
  const visible=item=>!item[5]||item[5]===era||item[5]===3&&!classic||item[5]===4
  data.boxes=data.boxes.filter(visible)
  const base=read(classic&&data.classicGrid?data.classicGrid:data.grid)
  const samples=base.slice()
  let open=false
  function setSale(value){
    if(classic||open===value)return false
    open=value
    root.traverse(o=>{if(o.userData.era===3)o.visible=open})
    samples.set(base)
    if(open&&data.saleGrid){
      const grid=new Uint16Array(samples.buffer)
      const changes=read(data.saleGrid,Uint32Array)
      for(let i=0;i<changes.length;i+=2)grid[changes[i]]=changes[i+1]
    }
    return true
  }
  function setDetectors(value){
    if(detectors===value)return false
    detectors=value
    root.traverse(o=>{if(o.userData.era===4)o.visible=value})
    return true
  }
  setSale(sale)
  return {root,data,samples,source,era,visible,setSale,get sale(){return open},
    setDetectors,get detectors(){return detectors}}
}

function unload(group){
  group.traverse(o=>{
    o.userData.unregister?.()
    if(o.isMesh)o.geometry.dispose()
    if(o.isInstancedMesh)o.dispose()
  })
  group.removeFromParent()
}

export function stream(campus,fetchBytes,canvas,onError,joints,prefs={}) {
  const {root,data,source}=campus
  const loaded=new Map()
  const mats=[]
  const stored=new Set()
  const permanent=[data.blossom,campus.era===2?data.retro?.noise:-1,...(data.lighting?.sky??[])].filter(id=>id>=0)
  const facade=new Set(data.facades)
  const air=campusAir(campus,canvas,prefs)
  const cells=data.cells.map(([x,y,z,x2,y2,z2],id)=>({id,x,y,z,x2,y2,z2,exterior:facade.has(id)}))
  let center,latest,loading=false,closed=false,retryAt=0,failures=0

  // StudentManager uses a temporary wall to hide the far stairwell from
  // the front of campus. It spans the only passage to a storage room.
  let stairWall
  function showApproach(pos){
    latest=pos
    if(stairWall)stairWall.visible=pos.z< -18
  }
  if(data.stairOccluder)joints.set(data.stairOccluder,{attach(o){
    stairWall=o
    showApproach(latest)
    o.userData.unregister=()=>{if(stairWall===o)stairWall=null}
  }})

  async function textures(chunks){
    const need=new Set(),materials=new Set()
    for(const id of permanent)if(!stored.has(id))need.add(id)
    for(const chunk of chunks)for(const record of chunk.data.objects){
      const id=record[2]
      if(mats[id]||materials.has(id))continue
      for(const image of materialImages(data.materials[id]))if(!stored.has(image))need.add(image)
      materials.add(id)
    }
    const list=[...need]
    const batch=mobile?16:48
    for(let k=0;k<list.length;k+=batch){
      const ids=list.slice(k,k+batch)
      const byteData=await fetchBytes('campus/maps/'+ids.join(','))
      if(closed)return
      const result=await packet(byteData)
      if(closed){result.images.forEach(img=>img?.close());return}
      for(let j=0;j<ids.length;j++){
        source.images[ids[j]]=result.images[j]
        stored.add(ids[j])
      }
    }
    for(const id of materials){
      const info=data.materials[id]
      const [map]=info
      mats[id]=createMaterial(map>=0&&!source.images[map]?[-1,...info.slice(1)]:info,source.texture)
    }
  }
  async function add(ids){
    const bytes=await fetchBytes('campus/cells/'+ids.join(','))
    if(closed)return
    const length=new DataView(bytes).getUint32(0,true)
    const {lengths}=JSON.parse(new TextDecoder().decode(new Uint8Array(bytes,4,length)))
    let start=4+length
    const chunks=await Promise.all(lengths.map(size=>{
      const offset=start
      start+=size
      return packet(bytes.slice(offset,start))
    }))
    for(const chunk of chunks)chunk.data.objects=chunk.data.objects.filter(campus.visible)
    await textures(chunks)
    if(closed)return
    for(let k=0;k<ids.length;k++){
      const group=new T.Group()
      if(mobile)group.userData.materials=new Set(chunks[k].data.objects.map(row=>row[2]))
      addObjects(group,chunks[k],mats,joints)
      for(const child of group.children){
        if(child.userData.era===3)child.visible=campus.sale
        if(child.userData.era===4)child.visible=campus.detectors
      }
      air.add(group)
      root.add(group)
      loaded.set(ids[k],group)
    }
    canvas.dataset.cells=loaded.size
    canvas.dataset.maps=stored.size
  }
  async function refresh(position) {
    if(closed||loading)return
    loading=true
    showApproach(position)
    center=position.clone()
    const {x,y,z}=position
    const needed=[]
    const before=loaded.size
    for(const c of cells){
      const d=Math.hypot(Math.max(0,c.x-x,x-c.x2),Math.max(0,c.z-z,z-c.z2))
      const h=Math.max(0,c.y-y,y-c.y2)
      const old=loaded.get(c.id)
      const keep=c.id===data.portableCell||retainCell(c.exterior,d,h,!!old,mobile)
      if(old&&!keep){
        air.remove(old)
        unload(old)
        loaded.delete(c.id)
      }else if(!old&&keep)needed.push([c.exterior?d*.74:d+h*2,c.id])
    }
    if(loaded.size!==before){
      if(mobile)pruneCampus(loaded,mats,data.materials,stored,permanent,source)
      canvas.dataset.cells=loaded.size
      canvas.dataset.maps=stored.size
    }
    needed.sort((a,b)=>a[0]-b[0])
    try {
      // Keep full batches on the loading screen. During play, draw the
      // closest rooms before waiting for a whole wing's worth of textures.
      const batch=before?(mobile?3:4):(mobile?8:10)
      for(let i=0;i<needed.length&&!closed;i+=batch){
        if(i&&leftWindow(center,latest)){
          center=null
          return
        }
        await add(needed.slice(i,i+batch).map(entry=>entry[1]))
      }
      retryAt=failures=0
      if(!closed)canvas.dataset.region=[Math.round(x),Math.round(z)].join(',')
    } catch(e){
      center=null
      retryAt=performance.now()+Math.min(30000,2000*2**failures++)
      if(!closed)throw e
    } finally {loading=false}
  }
  function tick(pos){
    showApproach(pos)
    if(!loading&&performance.now()>=retryAt&&leftWindow(center,pos)){
      refresh(pos).catch(e=>{if(failures===1)onError(e)})
    }
  }
  function dispose(){
    closed=true
    air.dispose()
    for(const group of loaded.values())unload(group)
    loaded.clear()
    const maps=new Set()
    for(const m of mats)if(m){
      if(m.map)maps.add(m.map)
      if(m.normalMap)maps.add(m.normalMap)
      m.userData.stroke?.material?.dispose()
      m.dispose()
    }
    for(const map of maps)map.dispose()
    source.images.forEach(img=>img?.close())
  }
  return {refresh,tick,dispose,air:air.update}
}
