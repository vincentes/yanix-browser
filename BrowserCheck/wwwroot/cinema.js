import * as T from './vendor/three.module.min.js'
import {packet} from './packet.js'
import {element} from './menus.js'
import {makeRig} from './actors.js'
import {blossom} from './title-effects.js'
import {scenePanel} from './ngui.js'
import {holdStorySpeech,waitingForStorySpeech} from './dialogue.js'

const rad=Math.PI/180
function placeCamera(camera,[x,y,z,pitch,yaw,roll]) {
  camera.position.set(x,y,-z)
  camera.rotation.set(-pitch*rad,-yaw*rad,roll*rad,'YXZ')
}

function effects(source,crowd,head){
  const {canopy,drops}=source.data
  const tree=makeRig(source,canopy),face=makeRig(source,drops)
  const petals=blossom(source,source.data.petals)
  tree.bones[0].add(petals)
  crowd.group.add(tree.root)
  const joint=face.bones[drops.head]
  const children=[...joint.children]
  for(const bone of face.bones)bone.name=`drop-${bone.name}`
  for(const child of children)head.add(child)
  const amounts=face.meshes.map(mesh=>{
    const reveal={value:0}
    mesh.geometry.computeBoundingBox()
    const {min,max}=mesh.geometry.boundingBox
    const extent=new T.Vector2(max.y,1/Math.max(.001,max.y-min.y))
    mesh.renderOrder=10
    mesh.material=mesh.material.map(base=>{
      const mat=new T.MeshBasicMaterial({map:base.map,transparent:true,depthWrite:false})
      mat.onBeforeCompile=shader=>{
        shader.uniforms.reveal=reveal
        shader.uniforms.extent={value:extent}
        shader.vertexShader='uniform vec2 extent; varying float trail;\n'+shader.vertexShader.replace(
          '#include <begin_vertex>','#include <begin_vertex>\ntrail=(extent.x-position.y)*extent.y;')
        shader.fragmentShader='uniform float reveal; varying float trail;\n'+shader.fragmentShader.replace(
          '#include <map_fragment>','#include <map_fragment>\ndiffuseColor.a*=smoothstep(trail-.07,trail+.04,reveal);')
      }
      return mat
    })
    return reveal
  })
  return {
    draw(time,values){
      petals.material.uniforms.clock.value=time
      petals.material.uniforms.height.value=innerHeight*Math.min(1.5,devicePixelRatio)
      face.meshes.forEach((mesh,i)=>{
        amounts[i].value=values[i]
        mesh.visible=values[i]>0
      })
    },
    dispose(){
      for(const child of children)joint.add(child)
      tree.root.removeFromParent()
      petals.geometry.dispose()
      petals.material.uniforms.map.value?.dispose()
      petals.material.dispose()
      face.dispose()
      tree.dispose()
      source.images.forEach(i=>i?.close())
    },
  }
}

export function friday({s,bar,canvas,actor,crowd,camera,sun,lighting,active,fetchBytes,call,error,signal,finish,definition,get,classic}){
  let loading=true,disposed=false,skip=false,carry=0,held=false
  const at=new T.Vector3(...s.parts[0][2])
  const host=canvas.parentNode
  const veil=element(host,'div','veil')
  const screen=element(host,'canvas','fridayPanel')
  Object.assign(screen.style,{position:'fixed',inset:'0',width:'100%',height:'100%',zIndex:'2'})
  const hidden=bar.hidden
  bar.hidden=true
  const original={near:camera.near,far:camera.far,fov:camera.fov}
  const direction=sun.position.clone(),target=sun.target.position.clone(),tint=sun.color.clone()
  const cast=[]
  let panel,uiScale,lastPanel='',stage,age=0
  const priorHour=call('Clock',0)[4]
  const view={nodes:definition.nodes.filter(n=>n.tag==='Friday')}
  const buttons={A:advance}
  function pause(on){
    if(held!==on){held=on;holdStorySpeech(on)}
  }
  function advance(){if(!loading&&s.ready)skip=true}
  function dispose(){
    if(disposed)return
    disposed=true
    signal.removeEventListener('abort',dispose)
    pause(false)
    stage?.dispose()
    if(stage&&!signal.aborted)lighting.update(priorHour,new T.Vector3(target.x,target.y,-target.z),actor,crowd)
    screen.remove()
    veil.remove()
    bar.hidden=hidden
    Object.assign(camera,original)
    delete camera.userData.friday
    camera.updateProjectionMatrix()
    sun.position.copy(direction)
    sun.target.position.copy(target)
    sun.color.copy(tint)
  }
  async function load(){
    pause(true)
    const [clips,ui]=await Promise.all([
      fetchBytes('scene/Friday'+s.week).then(packet),
      scenePanel(get,'SchoolScene',view,screen,advance),
      active.refresh(at),
    ])
    if(disposed||signal.aborted){clips.images.forEach(i=>i?.close());return}
    panel=ui
    active.tick(at)
    crowd.group.children.forEach(child=>child.visible=false)
    for(const id of [s.rival,1]){
      const p=crowd.people.find(p=>p.info.id===id)
      const rig=crowd.show(p)
      const male=id===s.rival&&p.info.male&&clips.data.rivalMale
      rig.extend(clips,male||clips.data.student)
      rig.setProps()
      cast.push(rig)
    }
    actor.extend(clips,clips.data.lead)
    actor.setProps()
    cast.push(actor)
    const {fov,near,far,uiFov}=clips.data.lens
    Object.assign(camera,{fov,near,far})
    camera.userData.friday=true
    camera.updateProjectionMatrix()
    // This UIPanel uses its own perspective camera. The shared NGUI
    // projector uses a 60-degree vertical lens.
    uiScale=Math.tan(30*rad)/Math.tan(uiFov*rad*.5)
    stage=effects(clips,crowd,crowd.people.find(p=>p.info.id===s.rival).head)
    lighting.update(18,at,actor,crowd)
    screen.onpointermove=e=>screen.style.cursor=s.ready&&panel.hit(e)?'pointer':'default'
    screen.onclick=e=>panel.hit(e)?.action?.()
    loading=false
    paint()
    veil.remove()
    pause(document.hidden)
  }
  function paint(){
    placeCamera(camera,s.camera)
    stage.draw(age,s.tears)
    canvas.dataset.cutscene='confession'
    canvas.dataset.shot=s.stage
    canvas.dataset.speech=s.sub
    const key=[s.line,s.dark,s.button,innerWidth,innerHeight].join('|')
    if(key!==lastPanel){
      const rows=call('PanelFor','Friday')
      for(const row of rows){
        const scale=definition.rootScale[row.t]
        if(!scale)continue
        if(row.t===162390){
          // The original keycap extends just beyond both camera edges.
          const half=1/(Math.sqrt(3)*scale[1]*uiScale)
          row.p[0]=Math.min(row.p[0],half*16/9-42)
          row.p[1]=Math.min(row.p[1],half-42)
        }
        row.s=row.s.map((v,i)=>v*scale[i]*uiScale)
        row.p=row.p.map((v,i)=>v*scale[i]*uiScale)
      }
      panel.paint({scene:'SchoolScene',era:classic?1:0},rows,buttons)
      lastPanel=key
    }
    cast[1].root.visible=s.stage<2||s.stage>=5
    actor.group.visible=s.stage>=5
    for(let i=0;i<cast.length;i++){
      const [name,time,position,yaw,scale]=s.parts[i]
      const rig=cast[i]
      rig.root.position.fromArray(position)
      rig.root.rotation.y=yaw*rad
      if(scale>0)rig.root.scale.setScalar(scale)
      rig.seek(name,time)
    }
  }
  function draw(dt){
    if(loading||disposed)return
    pause(document.hidden||!dt)
    if(held||waitingForStorySpeech())return
    carry+=dt*30
    const frames=Math.floor(carry)
    if(frames<1)return
    carry-=frames
    age+=frames/30
    s=call('Confession',skip?'A':'',frames)
    skip=false
    if(!s.confession){
      dispose()
      finish(s)
      return
    }
    paint()
  }
  signal.addEventListener('abort',dispose,{once:true})
  load().catch(e=>{if(!disposed){dispose();error(e)}})
  return {advance,draw,dispose}
}
