import * as T from './vendor/three.module.min.js'
import {blossom} from './title-effects.js'
import {schoolDisplay} from './school-display.js'
import {meadow} from './grass.js'
import {schoolWeather} from './school-weather.js'
import {windowLight} from './window-light.js'

// The school scene is mirrored on Z. Keep positions here in the original
// local space, including the pivot of the player-following cloud sphere.
export function campusAir(campus,canvas,prefs){
  const {data,source,root}=campus
  const weather=campus.weather=schoolWeather(data.boxes,prefs)
  const dress=windowLight(weather)
  const clouds=new Map(),petals=[],grass=meadow(source,prefs,weather.wind)
  const display=campus.display=schoolDisplay(campus,prefs,canvas)
  let time=0
  const spin=new T.Matrix4(),offset=new T.Matrix4()
  const [cx,cy,cz]=data.cloudOrigin??[0,0,-75]
  const uncenter=new T.Matrix4().makeTranslation(-cx,-cy,-cz)
  function add(group){
    if(!petals.length&&data.blossom>=0&&source.images[data.blossom]){
      for(const settings of data.petals){
        const mesh=blossom(source,settings,weather.wind)
        const n=mesh.geometry.attributes.position.count
        const [x,y,z]=settings.origin
        const radius=Math.hypot(...settings.box)*.5+settings.duration[1]*1.3
        mesh.name=settings.name
        mesh.geometry.boundingSphere=new T.Sphere(new T.Vector3(x,y,z),radius)
        mesh.frustumCulled=true
        petals.push({mesh,x,z,radius,n})
        root.add(mesh)
      }
    }
    for(const mesh of group.children){
      dress(mesh.material)
      display.add(mesh)
      if(mesh.material?.userData.sky){
        if(mesh.matrixAutoUpdate)mesh.updateMatrix()
        mesh.matrixAutoUpdate=false
        mesh.frustumCulled=false
        clouds.set(mesh,uncenter.clone().multiply(mesh.matrix))
      }
      if(mesh.material?.userData.grass)grass.add(mesh)
    }
  }
  function remove(group){
    for(const obj of group.children){
      display.remove(obj)
      clouds.delete(obj)
      if(obj.material?.userData.grass)grass.remove(obj)
    }
  }
  function update(position,dt,cinema){
    time+=dt
    weather.advance(dt)
    display.update(position)
    const {x,z}=position
    const distance=prefs.DrawDistance||350
    offset.makeTranslation(x,cy,z)
    spin.makeRotationY(time*Math.PI/180)
    for(const [mesh,bind] of clouds){
      mesh.visible=distance>=250
      if(!mesh.visible)continue
      mesh.matrix.multiplyMatrices(offset,spin).multiply(bind)
      mesh.matrixWorldNeedsUpdate=true
    }
    const quality=prefs.ParticleCount||3
    let total=0
    for(const p of petals){
      const {mesh,n}=p
      mesh.visible=!cinema&&quality>1&&Math.hypot(x-p.x,z-p.z)<p.radius+Math.min(48,distance)
      if(!mesh.visible)continue
      const count=quality===2?Math.round(n*.1):n
      mesh.geometry.setDrawRange(0,count)
      mesh.material.uniforms.clock.value=time
      mesh.material.uniforms.height.value=canvas.height
      total+=count
    }
    if(canvas.dataset.petals!==String(total))canvas.dataset.petals=total
    const blades=grass.update(position,time)
    if(canvas.dataset.blades!==String(blades))canvas.dataset.blades=blades
  }
  function dispose(){
    const map=petals[0]?.mesh.material.uniforms.map.value
    for(const {mesh} of petals){
      mesh.removeFromParent()
      mesh.geometry.dispose()
      mesh.material.dispose()
    }
    map?.dispose()
    petals.length=0
    clouds.clear()
    grass.dispose()
    display.dispose()
    weather.dispose()
  }
  return {add,remove,update,dispose}
}

