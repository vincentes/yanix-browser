// Keep the roster's base mips for immediate display. An atlas can be shared by
// several characters and by different UV transforms for eyes, face and hair.
export function actorDetails(source,get,signal){
  if(!source.data.details||!get||signal?.aborted)return
  const handheld=matchMedia('(pointer: coarse)').matches
  const limit=handheld?2:6,parallel=handheld?1:2
  // Some hair atlases double as full-size clothing/accessory maps.
  const registry=Object.fromEntries(Object.entries(source.data.details).filter(([i])=>{
    const base=source.images[i]
    return base&&Math.max(base.width,base.height)<1024
  }))
  const pending=new Map(),loaded=new Map(),failed=new Set()
  let wanted=new Set(),closed=false,elapsed=1,focus=-1,focused=0

  function swap(index,image){
    const previous=source.images[index]
    source.images[index]=image
    // Three allocates immutable texture storage. Release the old dimensions
    // before the next upload while keeping all existing material references.
    for(const material of source.materials?.values()??[]){
      const map=material.map
      if(map?.image!==previous)continue
      map.dispose()
      map.image=image
      map.needsUpdate=true
    }
    return previous
  }
  function restore(index,base){
    swap(index,base).close()
    loaded.delete(index)
  }
  async function load(index){
    const controller=new AbortController()
    pending.set(index,controller)
    try{
      const response=await get('actor-detail/'+registry[index],controller.signal)
      const image=await createImageBitmap(await response.blob(),{
        imageOrientation:'flipY',premultiplyAlpha:'none'
      })
      if(closed||controller.signal.aborted||!wanted.has(index)){
        image.close()
        return
      }
      loaded.set(index,swap(index,image))
    }catch(error){
      // A missing optional mip must not disrupt the active school day.
      if(!controller.signal.aborted)failed.add(index)
    }finally{
      pending.delete(index)
      drain()
    }
  }
  function drain(){
    if(closed)return
    for(const index of wanted){
      if(pending.size>=parallel)return
      if(!loaded.has(index)&&!pending.has(index)&&!failed.has(index))load(index)
    }
  }
  function select(next){
    wanted=next
    for(const [i,base] of loaded)if(!wanted.has(i))restore(i,base)
    for(const [i,controller] of pending)if(!wanted.has(i))controller.abort()
    drain()
  }
  function pin(p){
    const i=p.variant.atlas
    if(closed||p.custom||!registry[i]||failed.has(i))return
    focus=i
    focused=.8
    if(!wanted.has(i))select(new Set([i,...wanted].slice(0,limit)))
  }
  function update(dt,people,pos,look){
    if(closed)return
    focused-=dt
    elapsed+=dt
    if(elapsed<.2)return
    elapsed=0
    const score=new Map()
    if(focused>0&&!failed.has(focus))score.set(focus,-1)
    const vx=Math.sin(look),vz=Math.cos(look)
    for(const p of people){
      const i=p.variant.atlas
      if(p.custom||!registry[i]||failed.has(i)||!p.rig?.root.visible||p.finished)continue
      const x=p.x-pos.x,y=p.y-pos.y,z=p.z-pos.z
      const front=x*vx+z*vz
      const d=x*x+y*y+z*z
      // Keep a nearby atlas across small changes to the view direction.
      const retained=wanted.has(i)
      if(d>(retained?8:6)**2||front< -2||Math.abs(y)>2.8)continue
      const offAxis=x*vz-z*vx
      const value=(d+offAxis*offAxis*.6)*(retained?.7:1)
      score.set(i,Math.min(value,score.get(i)??Infinity))
    }
    select(new Set([...score].sort((a,b)=>a[1]-b[1]).slice(0,limit).map(([i])=>i)))
  }
  function dispose(){
    if(closed)return
    closed=true
    signal?.removeEventListener('abort',dispose)
    select(new Set())
  }
  signal?.addEventListener('abort',dispose,{once:true})
  return {pin,update,dispose}
}
