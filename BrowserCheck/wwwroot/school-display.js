import * as T from './vendor/three.module.min.js'

// The music room and the opposing haunted mirrors use fixed camera feeds.
// Persona washroom mirrors have their own ordinary materials.
export function schoolDisplay(model,prefs,canvas){
  const {mirrors=[],nashville=0}=model.data.display??{}
  const feeds=new Map(),windows=new Set()
  const clip=new T.Matrix4(),frustum=new T.Frustum(),offset=new T.Vector3()
  const color=new T.Color().setRGB(.85,.85,.85,T.SRGBColorSpace)
  let opaque
  function pane(material){
    material.color.copy(color)
    material.opacity=opaque?1:.5
    material.transparent=!opaque
    material.depthWrite=opaque
    material.alphaTest=0
    material.needsUpdate=true
  }
  function add(mesh){
    const m=mesh.material
    if(m?.userData.schoolWindow&&!windows.has(m)){
      windows.add(m)
      pane(m)
    }
    if(!m?.userData.schoolMirror)return
    const source=mirrors.find(item=>item.name===m.name&&(!item.era||item.era===model.era))
    if(!source)return
    const {at,up,forward,width,height,fov,near,far}=source
    const view=new T.PerspectiveCamera(fov,width/height,near,far)
    view.position.set(at[0],at[1],-at[2])
    view.up.set(up[0],up[1],-up[2])
    const axis=new T.Vector3(forward[0],forward[1],-forward[2])
    view.lookAt(offset.copy(view.position).add(axis))
    view.updateMatrixWorld()
    feeds.set(mesh,{mesh,source,axis,view,blocker:m.map,last:-Infinity})
    mesh.visible=false
  }
  function remove(mesh){
    const entry=feeds.get(mesh)
    if(!entry)return
    mesh.material.map=entry.blocker
    entry.target?.dispose()
    feeds.delete(mesh)
  }
  function update(pos){
    if(opaque!==!!prefs.OpaqueWindows){
      opaque=!!prefs.OpaqueWindows
      for(const m of windows)pane(m)
      canvas.dataset.glass=opaque?'opaque':'transparent'
    }
    for(const feed of feeds.values()){
      const {at}=feed.source
      const d2=(pos.x-at[0])**2+(pos.y-at[1])**2+(pos.z-at[2])**2
      // CameraDistanceDisableScript switches back to a serialized glass
      // blocker if mirrors are disabled, regardless of player distance.
      feed.distance=d2
      feed.active=!prefs.DisableMirrors&&d2<=15*15
      feed.mesh.visible=feed.active||!!prefs.DisableMirrors
      if(!feed.active)feed.mesh.material.map=feed.blocker
    }
  }
  function render(renderer,scene,camera){
    const count=feeds.size
    if(!count||prefs.DisableMirrors){
      if(canvas.dataset.reflections!=='0')canvas.dataset.reflections='0'
      return
    }
    camera.updateMatrixWorld()
    frustum.setFromProjectionMatrix(clip.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse))
    let total=0
    for(const feed of feeds.values()){
      if(!feed.active)continue
      feed.mesh.updateWorldMatrix(true,false)
      if(!feed.clipped){
        // Unity omits back-facing wall triangles. The streamed shell is
        // two-sided, so advance the clip plane through the glass itself.
        const g=feed.mesh.geometry
        if(!g.boundingSphere)g.computeBoundingSphere()
        const depth=offset.copy(g.boundingSphere.center).applyMatrix4(feed.mesh.matrixWorld)
          .sub(feed.view.position).dot(feed.axis)
        feed.view.near=Math.max(feed.view.near,depth+.002)
        feed.view.updateProjectionMatrix()
        feed.clipped=true
      }
      feed.needed=offset.subVectors(camera.position,feed.view.position).dot(feed.axis)>0&&
        frustum.intersectsObject(feed.mesh)
      if(feed.needed)total++
    }
    if(canvas.dataset.reflections!==String(total))canvas.dataset.reflections=total
    if(!total)return
    const saved=renderer.getRenderTarget(),now=performance.now()
    const heroVisible=model.display.hero?.visible
    try{
      if(model.display.hero)model.display.hero.visible=true
      // Opposite mirrors can see each other's previous frame. Omit the
      // current screen to avoid sampling its own attached color buffer.
      for(const feed of feeds.values()){
        const {mesh,source,view}=feed
        if(!feed.active)continue
        if(!feed.needed&&!source.name.startsWith('InfiniteMirror'))continue
        if(feed.distance>16&&now-feed.last<32&&feed.target){
          mesh.material.map=feed.target.texture
          continue
        }
        feed.target??=new T.WebGLRenderTarget(source.width,source.height)
        renderer.setRenderTarget(feed.target)
        mesh.visible=false
        try{renderer.render(scene,view)}
        finally{mesh.visible=true}
        mesh.material.map=feed.target.texture
        feed.last=now
      }
    }finally{
      if(model.display.hero)model.display.hero.visible=heroVisible
      renderer.setRenderTarget(saved)
    }
  }
  function dispose(){
    for(const mesh of feeds.keys())remove(mesh)
    windows.clear()
  }
  return {add,remove,update,render,dispose,nashville}
}
