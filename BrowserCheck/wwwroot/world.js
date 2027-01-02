import {schoolVision} from './school-vision.js'
import {schoolGear} from './school-gear.js'
import {schoolMap} from './school-map.js'
import {padAxes,padOwner,connectedPad} from './controller.js'
import {touchLook} from './touch.js'
import {bindTouchActions,samePrompt} from './touch-actions.js'
import {schoolInput,promptCode,schoolZoom,wheelSteps,cameraFov} from './school-input.js'
import {schoolTrail} from './school-trail.js'
import {schoolAftermath} from './school-aftermath.js'
import {drawConfrontation,pinContacts} from './school-notice.js'
import {visibility} from './visibility.js'
import {schoolLoss} from './school-loss.js'
import {schoolMecha,vehicleShape} from './school-mecha.js'
import {reactionUI} from './reaction-ui.js'
import {schoolStruggle} from './school-struggle.js'
import {schoolHandling} from './school-handling.js'
import {schoolActions} from './school-actions.js'
import {hearAt} from './dialogue.js'
import {effect,environment,landing,listen,menuSound,schoolBell} from './sound.js'
import {footContacts} from './foot-contact.js'
import * as T from './vendor/three.module.min.js'

import {scenery,stream} from './scenery.js'
import {worldOptics} from './world-optics.js'
import {worldLighting} from './world-light.js'
import {mobile} from './device.js'
import {schoolCamera as schoolOrbit} from './school-orbit.js'
import {adaptiveQuality,qualityMode} from './adaptive-quality.js'
import {sizeScreen,watchResolution} from './browser-screen.js'
import {monitor,celEdges,roomLight} from './room.js'
import {playerModel} from './actors.js'
import {appearance} from './custom-preview.js'
import {packet} from './packet.js'
import {cast} from './crowd.js'
import {schoolScreen} from './school-screen.js'
import {schoolPhone} from './school-phone.js'
import {bedroom} from './bedroom.js'
import {photoAlbum} from './photos.js'
import {schoolCamera} from './school-camera.js'
import {schoolFiles,preview} from './school-save.js'
import {passingTalk} from './conversation.js'
import {nearbyStudent,talk} from './social.js'
import {clubScene} from './club-scene.js'
import {schoolComputer} from './school-computer.js'
import {schoolFollowers} from './school-followers.js'
import {schoolEvents} from './school-events.js'
import {campusActions,fixtureReach,portableOption} from './campus-actions.js'
import {campusProps} from './campus-props.js'
import {schoolOffice} from './school-office.js'
import {friday} from './cinema.js'
import {passTime} from './clock.js'
import {schoolCabinets} from './school-cabinets.js'
import {carry} from './carry.js'
import {objectives} from './objectives.js'
import {ground} from './ground.js'
import {collisionBoxes,distanceToWall,slide,canOccupy,schoolShapes,followPath} from './collision.js'
import {street} from './street.js'
import {doors} from './doors.js'
import {overlay,study,action,element,setHint} from './menus.js'

const vector = (m) => new T.Vector3(m[3], m[7], m[11])
let practiceView
export function enter({ host, scene, settings,cameraProfile,definition,schoolStore,photoStore,saveProfile,homeSlot,recovery:checkpoint,preloadSchool,prefs={},mission,shops,get, call, transition, retry, title, night, classic, uniforms, customHero, bar, dialog }) {
  const school = scene === 'SchoolScene'
  const town = scene === 'StreetScene'
  const home = scene === 'HomeScene'
  let nearSenpai=false,slabs=[],heartLevel=0,bpm=60,barefoot=false,vision,campusMap,kit,clockRate=1
  const contacts=footContacts(foot=>{
    const pools=actions?.pools
    const wet=(!foot.person?pools?.footfall?.(foot,actor.root.rotation.y):undefined)??pools?.touching?.(foot)
    if(!foot.person)foot.barefoot=barefoot
    landing(foot,wet)
  })
  let lookX=prefs.InvertAxisX?-1:1
  let lookY=prefs.InvertAxisY?-1:1
  let sensitivity=(prefs.Sensitivity||3)*.004/3
  let rate=[0,30,60,120][prefs.FPSIndex]||0
  const fps=document.createElement('output')
  fps.className='frameRate'
  if(prefs.DisplayFPS)host.append(fps)
  let running=false,sampleStart=0,sampleFrames=0
  const canvas = document.createElement('canvas')
  canvas.className = 'world'
  canvas.tabIndex = 0
  const status = document.createElement('output')
  status.className = 'worldStatus'
  host.append(canvas, status)
  let showing,classItems
  let done = false,
    active, actor, crowd,height,doorSet,tree,
    boxes,
    bedroomMenu,
    frame,
    last = 0
  const abort = new AbortController()
  const on = (target, event, cb) =>
    target.addEventListener(event, cb, { signal: abort.signal })
  // Keep touch input and HUD at CSS coordinates. Limit only the 3D buffer
  // and its multisample attachments on devices with a primary touch screen.
  const handheld=mobile
  const quality=adaptiveQuality({handheld,limited:navigator.deviceMemory>0&&navigator.deviceMemory<4,mode:qualityMode()})
  prefs.reducedEffects=quality.reduced
  let renderer,started=false,loaded=false,graphicsLost=false,restoreTimer
  function recovery(message,reason,again){
    const box=element(host,'section','sceneRecovery')
    box.setAttribute('role','alert')
    element(box,'h2',null,message)
    element(box,'p',null,reason)
    if(again)action(box,'Retry loading',again,'sceneRetry')
    action(box,'Return to title',title,'sceneTitle')
    box.querySelector('button').focus({preventScroll:true})
    return box
  }
  function failedToLoad(error){
    host.dispatchEvent(new CustomEvent('sceneerror',{bubbles:true,detail:error}))
    console.error(error)
    recovery('Couldn’t load '+(school?'school':town?'the shopping street':'home'),
      'Check your connection and try again. Your saves are unchanged.',retry)
  }
  try{
    renderer=new T.WebGLRenderer({
      canvas,
      antialias: !handheld&&!prefs.DisablePostAliasing,
      powerPreference: 'high-performance',
    })
  }catch(e){
    contacts.dispose()
    status.remove()
    canvas.remove()
    failedToLoad(e)
    return
  }
  const normalFov=town?54:60
  const camera = new T.PerspectiveCamera(normalFov, 1, school?.1:home?.01:.035, home?192:190)
  const focus=new T.Vector3()
  const arm=new T.Vector3()
  // HomeCameraScript follows a room-space rail, looking across the bed
  // toward the player. Only the freely rotated camera needs an orbit sweep.
  const roomRail=home?call('Bedroom','View'):null
  const roomFocus=new T.Vector3(),roomEye=new T.Vector3()
  let railReady=false
  const onRail=()=>home&&third&&look===Math.PI&&pitch===-.204&&distance===2.47
  function followRoom(dt){
    arm.set(-pos.x,roomRail.eye[1],-roomRail.eye[2])
    focus.set(pos.x,pos.y+roomRail.focus[1],-pos.z)
    const t=railReady?Math.min(1,dt*10):1
    railReady=true
    roomEye.lerp(arm,t)
    roomFocus.lerp(focus,t)
    camera.position.copy(roomEye)
    camera.lookAt(roomFocus)
    behind=roomFocus.distanceTo(roomEye)
    actor.group.visible=true
  }
  let third=true, distance=school?2:2.47, behind=distance, moving, idleFacing=town?Math.PI/2:0
  const level = new T.Scene()
  level.background = new T.Color(night?0x191736:school||town ? 0xb3dcfc : 0xe9e1df)
  function refreshSettings(persist=false){
    const options=call('Options')
    if(persist===true)saveProfile?.(0,options)
    for(const [k,v] of Object.entries(options))prefs[k.slice(10)]=v
    lookX=prefs.InvertAxisX?-1:1
    lookY=prefs.InvertAxisY?-1:1
    sensitivity=(prefs.Sensitivity||3)*.004/3
    rate=[0,30,60,120][prefs.FPSIndex]||0
    prefs.reducedEffects=quality.reduced
    quality.reset(1800)
    if(prefs.DisplayFPS&&!fps.isConnected)host.append(fps)
    else if(!prefs.DisplayFPS)fps.remove()
    lighting.settings()
    crowd?.quality(prefs)
    actor?.style.quality(prefs)
    actor?.root.traverse(mesh=>{
      if(mesh.userData.edge)mesh.userData.edge.visible=!prefs.DisableOutlines
    })
    if(!prefs.ToggleRun)running=false
    dirty=true
  }
  const lighting=worldLighting(level,camera,renderer,prefs,{home,town,school,night})
  const {sun}=lighting
  const optics=worldOptics(renderer,level,camera,prefs,cameraProfile,{home,town,school,night,handheld})
  const orbit=school?schoolZoom():null
  const present=()=>optics.draw(orbit&&third?Math.max(.4,Math.min(behind,orbit.view.focus)):Math.max(home?.8:.85,behind),lighting.mood)
  const resize = () => {
    camera.aspect = innerWidth / innerHeight
    camera.updateProjectionMatrix()
    const cap=handheld?Math.min(1.5,Math.sqrt(921600/(innerWidth*innerHeight))):1.5
    sizeScreen(renderer,innerWidth,innerHeight,cap,quality.scale)
    canvas.dataset.quality=['full','balanced','light'][quality.level]
  }
  function applyQuality(){
    prefs.reducedEffects=quality.reduced
    resize()
    dirty=true
  }
  on(window,'graphicsmode',e=>{
    quality.setMode(e.detail)
    applyQuality()
  })
  watchResolution(resize,abort.signal)
  on(window, 'resize', resize)
  resize()
  const sheet=overlay(host,dialog,abort.signal,error)
  let actions,encounter,laugh,stance=0
  const spawnBody=school?{...schoolShapes[0],radius:settings.restricted.radius,
    top:settings.restricted.center+settings.restricted.height/2}:null
  const localBody=home?{radius:.445,bottom:0,top:1.65,step:.3}:{radius:.3,bottom:0,top:1.5,step:.3}
  let standingBody=spawnBody,mecha
  function bodyShape(){
    if(mecha?.riding)return vehicleShape
    return school?(stance?schoolShapes[stance]:standingBody):localBody
  }
  function changeStance(next){
    if(next===stance)return true
    if(next<stance&&!canOccupy(pos,boxes,schoolShapes[next],height))return false
    standingBody=schoolShapes[0]
    stance=next
    moving=undefined
    dirty=true
    return true
  }
  const paused=()=>graphicsLost||dialog.open||sheet.open||document.hidden||!!encounter||!!loss?.active||!!campusMap?.active||!!kit?.active
  let hour=7
  const keys = new Set()
  let elapsed = 0,
    clockLast = 0,
    clockText = ''
  const hud = host.querySelector('.hud')
  function updateClock(time) {
    if (!school) return
    if (clockLast && !paused()&&!confrontation)
      // Do not let a loading hitch advance the schedule beyond the actors.
      elapsed += Math.max(0,Math.min(.1,(time-clockLast)/1000))*clockRate
    clockLast = time
    if (clockText && elapsed < 0.5) return
    const frames = Math.floor(elapsed * 30)
    elapsed -= frames / 30
    const clock=call('Clock',frames)
    schoolView?.clock(clock)
    hour=clock[4]
    lighting.mood=clock[8]
    lighting.day=clock[1]
    schoolBell(clock[9])
    camera.userData.sanity=clock[10]
    challenge?.update(clock[5])
    if(!mission&&clock[6]&&!paused()){shutter?.close();endDay('Results');return}
    const lines = clock.slice(0,3)
    if (lines.join('|') !== clockText) {
      clockText = lines.join('|')
      hud.replaceChildren(
        ...lines.map((v, i) => {
          const el = document.createElement(i ? 'div' : 'strong')
          el.textContent = v
          return el
        }),
      )
    }
  }
  let pos,
    look = town?Math.PI/2:school ? 0 : Math.PI,
    pitch = school ? -Math.PI/12 : -0.204,
    drag = false,
    dirty = true
  const context=document.createElement('button')
  context.className='context'
  context.hidden=true
  host.append(context)
  const schoolView=school&&definition?schoolScreen({host,definition,sheet,call,get,signal:abort.signal,prefs,mission,context,error}):null
  const aftermath=school&&!mission?schoolAftermath({host,get,signal:abort.signal,renderer,camera,actor:()=>actor,crowd:()=>crowd,
    level,fetchBytes:name=>fetchBytes(name),call,notify,sheet,schoolView,classic}):null
  const loss=schoolView&&schoolLoss({host,canvas,camera,renderer,level,schoolView,definition,sheet,call,get,signal:abort.signal,notify,transition,title,schoolStore,files:()=>files,actor:()=>actor,
    crowd:()=>crowd,stream:()=>active,bag:()=>bag,doors:()=>doorSet})
  const reactions=school&&definition?.reaction?reactionUI({host,canvas,camera,level,call,get,signal:abort.signal,definition,schoolView}):null
  const struggle=school?schoolStruggle({canvas,camera,call,schoolView,level}):null
  let groundEvidence=[]
  let sight,followCamera,contact,lastPlayer,confrontation,advanceNotice=false
  function react(dt){
    const aim=!!shutter?.active&&!shutter.selfie
    const subject=aim?shutter.subject(crowd,pos,blocked):0
    const moved=lastPlayer?Math.hypot(pos.x-lastPlayer.x,pos.z-lastPlayer.z):0
    const speed=dt>0?Math.min(9,moved/dt):0
    lastPlayer??=pos.clone()
    lastPlayer.copy(pos)
    const player=[pos.x,pos.y,pos.z,actor.root.rotation.y,speed,stance,Number(aim),subject,Number(speed>3)]
    player.push(0,camera.position.x,camera.position.y,-camera.position.z,Number(advanceNotice))
    if(confrontation?.group)pinContacts(player,pos,boxes,actor)
    advanceNotice=false
    const pools=actions?.pools
    const groundItems=pools?.items.length||groundEvidence.length
      ?[...(bag?.ground??[]),...(pools?.items??[]),...groundEvidence]:bag?.ground
    const obstructed=sight.blindSpots(pos,stance,crowd.people,player,groundItems)
    const result=call('ReactionFrame',dt,player,obstructed)
    activity?.apply(result.campus)
    pools?.update(result.pools)
    office?.(result.office,dt,pos)
    nearSenpai=!!result.nearSenpai
    heartLevel=result.heartLevel??0
    bpm=result.bpm??60
    barefoot=!!result.barefoot
    bag?.recovered(result.tools,crowd)
    actor.expression(passing.gesture(result.faces?.find(f=>f.id===0)))
    if(result.contact?.struggle||contact?.struggle)struggle.update(result,crowd,bag)
    contact=result.contact
    if(activity?.pose&&!contact?.freeze){
      contact={...activity.pose,freeze:true,stopAiming:true,scripted:true}
    }
    confrontation=result.notice
    const interrupted=!!result.loss||!!(contact?.freeze&&!contact.scripted)
    schoolView?.cinematic(!!confrontation,!!result.ui?.chase,interrupted)
    if(confrontation){
      if(!canvas.dataset.confrontation){
        bag.refresh()
        if(shutter?.active)shutter.close()
        stance=0
        laugh=null
      }
      canvas.dataset.confrontation=(confrontation.group?'group':confrontation.target)+','+confrontation.phase
      if(confrontation.end)endDay('Results')
      if(confrontation.counselor){
        canvas.dataset.counselor='true'
        cabinets?.counselor?.(result=>{
          contact=confrontation=null
          delete canvas.dataset.counselor
          if(result.expelled||result.suspended)endDay('Results')
          else{bag.refresh();dirty=true}
        })
      }
    }else if(canvas.dataset.confrontation)delete canvas.dataset.confrontation
    if(contact?.stopAiming&&shutter?.active)shutter.close()
    if(contact?.position&&!encounter&&!events?.active&&!computer?.active&&!bag?.working){
      const [x,y,z]=contact.position
      if(!contact.scripted&&Math.abs(y-pos.y)<.3&&Math.hypot(x-pos.x,z-pos.z)<1)
        slide(pos,boxes,x-pos.x,z-pos.z,height,bodyShape())
      else pos.set(x,y,z)
      actor.root.position.copy(pos)
      actor.root.rotation.y=idleFacing=contact.yaw
      lastPlayer.copy(pos)
      dirty=true
    }
    if(contact?.clip){
      actor.seek(contact.clip,contact.time,contact.loop)
      canvas.dataset.clip=contact.clip
      moving=undefined
    }
    if(contact?.freeze){clearGuide();keys.clear()}
    const darkness=confrontation?.darkness??contact?.darkness
    if(darkness||canvas.style.filter)canvas.style.filter=darkness?'brightness('+Math.max(0,1-darkness)+')':''
    canvas.dataset.seen=result.seen.join(',')
    canvas.dataset.alarmed=result.alarmed.join(',')
    canvas.dataset.reacting=result.motions.map(m=>m.id+'='+m.clip).join(',')
    if(result.loss){
      canvas.dataset.loss=result.loss
      clearGuide()
      keys.clear()
      aftermath?.show()
      loss?.open()
    }else if(canvas.dataset.loss)delete canvas.dataset.loss
    reactions?.draw(result.ui,crowd,dt)
    return result
  }
  let guidance,noticeTime
  const notice=element(host,'output','notice')
  notice.hidden=true
  function notify(text,duration=3500){
    if(schoolView?.notify(text))return
    notice.textContent=text;notice.hidden=false
    clearTimeout(noticeTime)
    noticeTime=setTimeout(()=>notice.hidden=true,duration)
  }
  const desk=school?new T.Vector3(...settings.points[settings.anchors.PortalScript].slice(0,3)):null
  if(desk)desk.y-=1
  const gate=new T.Vector3(0,0,-75)
  let files,photos,computer,followers,shutter,cameraView,holdCamera=false
  function aim(){
    if(laugh||!shutter||shutter.active||!pos||!crowd||bag?.working||computer?.active||bag?.equipped||paused()||!shutter.open())return
    clearGuide()
    for(const key of keys)if(!/^Key[WASD]$/.test(key))keys.delete(key)
    cameraView={third,pitch,fov:camera.fov}
    pitch=0;third=false;dirty=true
    camera.fov=60
    camera.updateProjectionMatrix()
  }
  function preparePhoto(open){
    if(open)return {crowd,pos,blocked,render:()=>present()}
    for(const key of keys)if(!/^Key[WASD]$/.test(key))keys.delete(key)
    holdCamera=false
    third=cameraView.third;pitch=cameraView.pitch
    camera.fov=cameraView.fov
    camera.updateProjectionMatrix()
    moving=undefined;dirty=true
    actor.root.rotation.y=idleFacing
    bag.refresh()
  }
  const currentView=()=>[pos.x,pos.y,pos.z,look,pitch,distance,idleFacing,+third]
  function capture(){
    present()
    // In a tall viewport a centred 16:9 crop can show only the torso.
    // Frame the same upper-body point that the interaction ray uses.
    let subject
    if(third&&canvas.height>canvas.width){
      const y=pos.y+(stance===2?.43:stance===1?.96:1.38)
      const point=new T.Vector3(pos.x,y,-pos.z).project(camera)
      if(Math.abs(point.z)<=1&&Math.abs(point.y)<=1)subject=(1-point.y)/2
    }
    return {view:currentView(),thumbnail:preview(canvas,subject)}
  }
  let campus,robotState,weekday=0
  function schoolCollisions(){
    for(const box of boxes){
      if(box.sale)box.disabled=!campus.sale
      if(box.detector)box.disabled=!campus.detectors
    }
  }
  async function restoreDay(){
    const day=call('SchoolWeekday')
    const saleChanged=campus.setSale(call('SchoolSale'))
    const securityChanged=campus.setDetectors(call('SchoolDetectors'))
    if(saleChanged||securityChanged)schoolCollisions()
    if(saleChanged){
      height=ground(settings.grid,campus.samples)
      canvas.dataset.connected=call('RefreshSchoolGrid',campus.samples)
    }
    if(day===weekday)return
    const motion=day?await fetchBytes('weekday/'+day):undefined
    if(done)return
    await crowd.attachWeekday(motion)
    weekday=day
  }
  async function restore(state){
    clearGuide()
    keys.clear()
    const [x,y,z,yaw,tilt,zoom,facing,follow]=state.view
    pos.set(x,y,z)
    orbit?.restore(zoom)
    followCamera?.reset()
    look=yaw;pitch=tilt;distance=behind=zoom;idleFacing=facing;third=!!follow
    camera.fov=third?normalFov:74
    camera.updateProjectionMatrix()
    stance=state.stance??0
    standingBody=stance||state.standingHeight<1.6?schoolShapes[0]:spawnBody
    moving=undefined;running=false;dirty=true
    hour=state.hour;elapsed=0;clockText=''
    doorSet.restore(state.doors)
    contact=confrontation=undefined
    schoolView?.resetItems()
    schoolView?.cinematic(false)
    delete canvas.dataset.confrontation
    crowd.reset(call('Students'))
    activity?.reset(state.fallen)
    actions?.restore(state.fallen)
    handling?.restore(pos)
    followers?.refresh()
    events?.refresh(crowd)
    canvas.dataset.students=crowd.people.length
    bag.refresh()
    await Promise.all([restoreDay(),active.refresh(pos),photos?.refresh(),computer?.refresh()])
  }
  function pauseSchool(shortcut){
    if(!schoolView||!pos||!crowd||paused()||events?.active||bag?.working||computer?.active||shutter?.active)return
    keys.clear()
    menuSound('A')
    schoolPhone({call,sheet,cabinets,shortcut,files,photos,notify,signal:abort.signal,error,transition,refreshSettings,
      findItem:()=>{if(!paused()&&!done)bag.open(1)},
      openMap:campusMap?()=>{if(paused()||done||!available())return;keys.clear();context.hidden=true;campusMap.open(pos,false)}:null,
      finished:s=>{
        clockText='';hour=s.hour??(s.minute/60);bag.refresh();dirty=true
        if(s.minute!==undefined)clearGuide()
        if(s.ended)endDay('Results')
      }
    })
  }
  if(schoolView)action(bar,classic?'Enter    Notepad':'Enter    Phone',()=>pauseSchool())
  function wait(){
    if(!pos||!crowd||mission||paused())return
    if(schoolView)return pauseSchool(3)
    clearGuide();keys.clear()
    passTime({call,sheet,cabinets,signal:abort.signal,notify,finished:s=>{
      clockText='';hour=s.minute/60;bag.refresh();clearGuide();dirty=true
      if(s.ended)endDay('Results')
    }})
  }
  const office=school?schoolOffice({level,fetchBytes:name=>fetchBytes(name),signal:abort.signal,classic,actor:()=>actor,error}):null
  const events=school?schoolEvents({settings,call,canvas,camera,openFinder:()=>pauseSchool(),weightEvent:state=>bag?.weightEvent?.(state),actor:()=>actor,sheet,notify,keys,clearGuide,signal:abort.signal,view:schoolView,witnesses:()=>witnesses(),refresh:()=>bag.refresh()}):null
  const geometry=()=>({boxes,slabs,height,stance,blocked,photoRange:sight?.photoRange})
  const bag=school?carry({host,canvas,call,geometry,sheet,schoolView,settings,notify,guide,clearGuide,bar,keys,signal:abort.signal,witnesses:()=>witnesses(),hour:()=>hour}):null
  if(school)kit=schoolGear({
    host,signal:abort.signal,sound:menuSound,
    read:()=>bag.weapons(),
    sprite(name,number){
      // Large weapons often share a generic katana sprite in the HUD.
      const original=schoolView?.weaponSprite(name)
      return number===4?bag.weaponSilhouette(3)??original:original??(number>1?bag.weaponSilhouette(number-1):null)
    },
    choose(slot){bag.chooseWeapon(slot);dirty=true},
    shortcut(code){dirty=true;return bag.key(code)}
  })
  if(school&&!mission)action(bar,'Pass time',wait).dataset.quick='Wait'
  const pathfinder=school?schoolTrail({level,canvas,call,sheet,pos:()=>pos,gate,time:()=>hour,signal:abort.signal,notify}):null
  const controls=school?schoolInput({
    posture:()=>stance,
    setPosture(next){
      clearGuide()
      changeStance(next)
    },
    giggle(){
      if(!actions||laugh||showing||speaker||clubShot||shutter?.active||schoolView?.lesson)return
      clearGuide()
      keys.clear()
      laugh=actions.laugh(pos)
    },
    trail:()=>pathfinder.trace(),
    windowForTrail(){
      keys.clear()
      pathfinder.menu()
    }
  }):null
  const handling=school?schoolHandling({settings,classic,bag,call,canvas,clearGuide,notify,geometry}):null
  const fixtures=school?campusProps(settings.handling?.fixtures,bag,settings.grid?.gardenPlots):null
  if(school&&!classic&&!mission&&settings.handling?.mecha){
    mecha=schoolMecha({canvas,call,level,notify,geometry,handling:settings.handling,apply:frame=>activity.apply(frame),
      joint:id=>doorSet.joints.get(id),
      dismount(){
        followCamera?.reset()
        moving=undefined
        dirty=true
      },
      mount(state){
        clearGuide()
        controls?.cancel()
        followCamera?.reset()
        pos.fromArray(state.at)
        if(lastPlayer)lastPlayer.copy(pos)
        actor.root.position.copy(pos)
        actor.root.rotation.y=idleFacing=state.yaw
        stance=0
        moving=undefined
        dirty=true
      }})
    abort.signal.addEventListener('abort',mecha.dispose,{once:true})
  }
  const activity=school?campusActions({
    call,notify,pickup:hint=>schoolView?.pickup(hint),
    clear(o){
      if(!pos)return false
      if(portableOption(o))return true
      if(o.key==='CutRope'||o.key==='MealCabinet'||o.key==='MealLockpick')return fixtureReach(geometry(),pos,o,settings.handling)
      if(mecha&&(o.key==='MechaTarp'||o.key==='MechaRide'))return mecha.reach(pos,o)
      const dx=o.at[0]-pos.x,dz=o.at[2]-pos.z,d=Math.hypot(dx,dz)
      if(Math.abs(o.at[1]-pos.y)>=2.25||d>o.range)return false
      // Aim for the front of the interactive object, not through its own
      // collider. Closed doors and room walls still intercept this check.
      if(d<=.24)return true
      const k=(d-.24)/d
      return !blocked(dx*k,dz*k,d-.24)
    },
    invoke(){
      clearGuide()
      for(const key of ['KeyE','KeyF','KeyR','KeyQ'])keys.delete(key)
      witnesses()
      dirty=true
    },
    refresh(){
      bag.refresh()
      if(crowd&&pos)handling?.refresh(pos)
      clockText=''
      dirty=true
    },
    chooseTarget:()=>pauseSchool(),
    updateProps:fixtures?.apply,
    updateRobot:state=>{robotState=state},
    updateMecha:mecha?.update,
    updateParts(rows){
      groundEvidence=rows.filter(row=>!row.held).map(row=>({id:row.sight,at:row.at}))
      actions?.parts(rows)
    },
    updateRoofShoes:rows=>actions?.roofShoes(rows),
    fallen(row){
      const person=crowd?.people.find(p=>p.info.id===row.id)
      if(person&&!person.fallen)actions?.restore([row])
    }
  }):null
  const available=()=>!!pos&&!!actions&&!mecha?.riding&&!activity?.busy&&!handling?.busy&&!paused()&&!contact?.freeze&&!bag?.working&&!bag?.wheelOpen&&
    !computer?.active&&!showing&&!speaker&&!clubShot&&!shutter?.active&&!laugh&&!events?.active
  const radialOpen=()=>sheet.open&&speaker&&host.querySelector('dialog.sheet[open] [data-mode="Wheel"]')
  padOwner(()=>{
    if(campusMap?.active||contact?.struggle||bag?.wheelOpen)return 'exclusive'
    if(!pos||dialog.open||kit?.active)return 'disabled'
    if(loss?.interactive)return 'game'
    if(radialOpen())return 'wheel'
    if(sheet.open||bedroomMenu?.active||speaker||loss?.active)return 'menu'
    return 'game'
  },abort.signal)
  const challenge=mission?objectives({mission,host,bar,canvas,call,sheet,keys,notify,transition,clearGuide,goTo:id=>{clearGuide();guideTarget(id)}}):null
  function goal(){return mission||hour>=15.5?gate:desk}
  function destination(){return mission||hour>=15.5?'School gate':'Class 2-1'}
  function hintText(){return challenge&&!challenge.atGate?'G    Locate target':mission||hour>=15.5?'G    Walk to gate':'G    Walk to class'}
  let scopeExit
  function scope(state,close){
    const previous=third
    third=false
    pos.set(...state.at)
    look=Math.PI/2;pitch=0;camera.fov=29
    camera.updateProjectionMatrix()
    host.classList.add('scope')
    scopeExit=()=>{
      scopeExit=null;close()
      third=previous
      camera.fov=third?normalFov:74;camera.updateProjectionMatrix()
      pitch=-.15;dirty=true
      host.classList.remove('scope')
      clearGuide()
    }
    setHint(hint,'Q    Stop using binoculars')
    dirty=true
  }
  const market=town?street({shops,get,call,bar,sheet,signal:abort.signal,notify,transition,hud,scope,walk:place=>{
    const [x,,z]=place.at
    const points=[new T.Vector3(pos.x,0,3),new T.Vector3(x,0,3),new T.Vector3(x,0,z+Math.sign(3-z)*.67)]
    guidance={name:place.name,points,i:0,face:z>3?0:z<3?Math.PI:Math.PI/2}
    canvas.dataset.route='0/3'
    setHint(hint,'G    Stop walking')
  }}):null
  function openStreet(){
    if(!pos||paused())return
    if(scopeExit){scopeExit();return}
    if(guidance){clearGuide();return}
    keys.clear()
    market.directory()
  }
  const hint=town?action(bar,'G    Find shop',openStreet):school?action(bar,hintText(),()=>guideTarget()):null
  function guideTarget(id=challenge?.target){
    if(guidance){clearGuide();return}
    if(!challenge||challenge.atGate){guide();return}
    const person=crowd?.people.find(p=>p.info.id===id&&!p.finished)
    if(!person){challenge.show();return}
    guide(person,person.info.name,person)
  }
  function clearGuide(){
    guidance=null
    if(hint)setHint(hint,town?'G    Find shop':hintText())
    delete canvas.dataset.route
  }
  function guide(target=goal(),name=destination(),person){
    if(!pos||!crowd||paused())return
    if(guidance){clearGuide();return}
    if(!changeStance(0)){notify('Stand up in an open space first.');return}
    const path=call('Route',pos.x,pos.y,pos.z,target.x,target.y,target.z)
    if(!path.length){notify('No route here.');return}
    guidance={name,person,points:path.map(p=>new T.Vector3(...p)),i:0,nextCheck:performance.now()+1300}
    canvas.dataset.route='0/'+path.length
    setHint(hint,'G    Stop walking to '+name)
  }
  function guideStep(){
    if(!guidance||paused())return null
    const {points,person}=guidance
    if(person){
      const d=pos.distanceTo(person)
      if(!Number.isFinite(d)){clearGuide();return null}
      if((d<1.16&&!blocked(person.x-pos.x,person.z-pos.z,d))||person.finished){
        look=Math.atan2(person.x-pos.x,person.z-pos.z)
        clearGuide()
        return null
      }
      if((guidance.nextCheck<performance.now()&&points.at(-1).distanceTo(person)>2.5)||guidance.i>=points.length){
        clearGuide()
        guide(person,person.info.name,person)
        return null
      }
    }
    while(guidance.i<points.length){
      const point=points[guidance.i]
      const step=new T.Vector3().subVectors(point,pos)
      if(school?Math.hypot(step.x,step.z)>.012:step.length()>.09){
        canvas.dataset.route=guidance.i+'/'+points.length
        return step
      }
      guidance.i++
    }
    if(town){look=guidance.face;idleFacing=look;dirty=true}
    clearGuide()
    return null
  }
  function attend(){
    clearGuide()
    keys.clear()
    study({call,sheet,notify,interrupted:r=>endDay(r.evidence?r:'Results'),finished:s=>{
      clockText=''
      moving=undefined
      camera.fov=third?normalFov:74
      camera.updateProjectionMatrix()
      camera.clearViewOffset()
      doorSet.sync(s.doorKey)
      hour=s.hour
      bag.refresh()
      clearGuide()
      dirty=true
    }})
  }
  function confirmQuestion(head,text,label,accept){
    keys.clear()
    function input(key){
      if(key==='A'){sheet.close();accept()}
      else if(key==='B')sheet.close()
    }
    const pane=sheet.show('confirmQuestion',input)
    element(pane,'h2',null,head)
    element(pane,'p',null,text)
    const buttons=element(pane,'div','paperActions')
    action(buttons,'Q    Back',()=>input('B'))
    action(buttons,'E    '+label,()=>input('A'),'ink')
  }
  function endDay(first='Gate'){
    clearGuide()
    keys.clear()
    function advance(key){
      const r=call('EndSchool',key)
      result(r)
    }
    function result(r){
      aftermath?.show(r.shot)
      if(r.confession && r.stage!==undefined){
        sheet.close()
        context.hidden=true
        hud.hidden=true
        schoolView?.hide()
        tree?.(r.tree)
        showing=friday({s:r,bar,canvas,definition,get,classic,actor,crowd,camera,sun,lighting,active,fetchBytes,call,error,signal:abort.signal,
          finish(state){showing=null;result(state)}})
        return
      }
      if(r.evidence){
        const choice=k=>{
          if(k==='B'||k==='A'){
            sheet.close()
            advance(k==='B'?'Stay':'Confirm')
          }
        }
        const pane=sheet.show('confirmQuestion',choice,{tags:'Evidence'})
        element(pane,'span','eyebrow','Evidence at school')
        element(pane,'h2',null,'Continue and alert the police?')
        for(const t of r.text.filter(t=>t&&!t.endsWith(': 0')))element(pane,'p',null,t)
        const buttons=element(pane,'div','paperActions')
        action(buttons,'Q    Stay',()=>choice('B'))
        action(buttons,'E    Continue',()=>choice('A'),'ink')
        return
      }
      if(r.cancelled)return
      if(r.blocked){notify('You can’t leave school yet.');return}
      if(r.scene){sheet.close();transition(r);return}
      const ended=r.end
      const proceed=()=>{
        if(!ended){advance('Continue');return}
        sheet.close()
        aftermath?.show()
        loss.open(r.cause??(r.confessed?'Confessed':'EndOfDay'))
      }
      if(ended&&(r.confessed||!r.text?.some(Boolean))){proceed();return}
      const pane=sheet.show('results',key=>{if(key==='A')proceed()},r.confessed?null:{tags:r.stage===undefined?'Results':'End',advance:true})
      element(pane,'span','eyebrow','After school')
      element(pane,'h2',null,r.confessed?'Heartbroken':ended?'Game over':r.confession?'Friday':'End of the day')
      for(const line of r.text??[])if(line)element(pane,'p',null,line)
      const controls=element(pane,'div','paperActions')
      action(controls,'E    Continue',proceed,'ink')
    }
    if(typeof first==='string')advance(first)
    else result(first)
  }
  function nearest(){
    if(mecha?.riding||bag?.wheelOpen||handling?.busy||campusMap?.active||activity?.busy)return
    if(vision?.active){
      const p=attackTarget()
      if(p)return {key:'KeyF',button:'X',hold:0,target:p.info.id,at:[p.x,p.y+1.5,p.z],
        caption:'Attack',label:'Confront '+p.info.name,action:()=>confront(p)}
      return
    }
    if(town)return scopeExit?{label:'Put away binoculars',action:scopeExit}:market.nearest(pos)
    if(home)return bedroomMenu?.near(pos)
    // PromptScript allows only doors while crouching and nothing while crawling.
    if(stance)return stance===1?doorSet.nearest(pos):undefined
    if(challenge?.atGate&&pos.distanceTo(gate)<2.4)return {label:'Exfiltrate',at:[gate.x,1,gate.z],action:challenge.exit}
    if(!mission&&school && hour>=15.5 && pos.distanceTo(gate)<2)return {label:'Go home',at:[gate.x,1,gate.z],action:endDay}
    if(!mission&&school && hour<15.5 && pos.distanceTo(desk)<1.45){
      return {label:'Attend class',caption:'Go To Class',at:[desk.x,desk.y+1,desk.z],action:attend}
    }
    if(cabinets?.holdAction()){
      const reserved=cabinets.reservedKeys()
      if(reserved&&!events?.active)return activity?.nearest(pos,look,null,reserved)
      return
    }
    if(cabinets?.holdKey()&&keys.has('KeyR'))return
    const machine=cabinets?.nearest(pos)
    if(machine)return machine
    if(events?.active)return
    const lookout=events?.nearest(pos)
    if(lookout)return lookout
    const game=computer?.nearest(pos)
    if(game)return game
    return activity?activity.nearest(pos,look,regularPrompt):regularPrompt()
  }
  function regularPrompt(){
    const found=handling?.nearest(pos)??bag?.nearest(pos,look)
    if(found)return found
    const door=doorSet?.nearest(pos)
    if(door)return door
    if(crowd){
      const person=nearbyStudent(crowd,pos,look,blocked,bag.equipped,controls?.target)
      const leave=person&&!bag.equipped&&followers?.stop(person)
      if(leave)return leave
      if(person?.report&&!person.alarmed&&!bag.equipped){
        return {key:'KeyE',hold:.5,target:person.info.id,social:person,at:[person.x,person.y+1.5,person.z],
          caption:person.report,label:person.report,action:()=>{
            const result=call('SchoolDialogue',person.info.id,'Report')
            if(result.ended)endDay('Results')
            else {followers.refresh();clockText='';dirty=true}
          }}
      }
      if(person&&(!person.alarmed||bag.equipped))return {key:bag.equipped?'KeyF':'KeyE',button:bag.equipped?'X':'',hold:bag.equipped?0:.5,target:person.info.id,social:!bag.equipped?person:null,at:[person.x,person.y+1.5,person.z],caption:bag.equipped?'Attack':bag.snack?'Give Snack':'Talk',label:(bag.equipped?'Confront ':bag.snack?'Give Snack to ':'Talk to ')+person.info.name,action:()=>bag.equipped?confront(person):converse(person)}
    }
  }
  function blocked(x,z,d){
    const origin=focus.set(pos.x,pos.y+(stance===2?.43:stance===1?.96:1.38),pos.z)
    if(sight)return sight.obscured(origin,pos.x+x,origin.y,pos.z+z)
    return distanceToWall(origin,boxes,Math.atan2(-x,-z),0,d)<d-.16
  }
  function witnesses(excluded){
    if(!sight||!crowd)return []
    return call('SchoolWitnesses',pos.x,pos.y,pos.z,stance,sight.blindSpots(pos,stance,crowd.people,undefined,bag?.ground)).filter(id=>id!==excluded?.info.id)
  }
  function attackTarget(){
    return bag?.equipped&&crowd?nearbyStudent(crowd,pos,look,blocked,true):null
  }
  function confront(person){
    clearGuide()
    keys.clear()
    context.hidden=true
    stance=0
    encounter=actions.encounter(person,pos,witnesses(person),camera,
      (point,angle)=>distanceToWall(point,boxes,angle,-.27,2.7),(r,yaw)=>{
        moving=undefined
        idleFacing=yaw
        bag.refresh()
        notify(r.witnesses?'Seen by '+r.witnesses+(r.witnesses===1?' witness':' witnesses'):'Sanity '+Math.round(r.sanity)+'%')
        challenge?.update(r.mission)
        dirty=true
      })
  }
  const passing=school?passingTalk(host,call,abort.signal):null
  let speaker,clubShot,speakerEyes
  const eyeCenter=new T.Vector3(),eyePoint=new T.Vector3(),opticalAxis=new T.Vector3()
  const frameTarget=new T.Vector3()
  const frameRotation=new T.Quaternion()
  const frameAngles=new T.Euler(0,0,0,'YXZ')
  let offset=0
  function converse(person){
    clearGuide()
    keys.clear()
    stance=0
    context.hidden=hud.hidden=true
    schoolView?.hide()
    offset=0
    speaker=person
    person.passingFace=null
    const rig=crowd.show(person)
    speakerEyes=rig.bones.filter((_,i)=>/\/face\/atama_n\/eye_(?:Left|Right)$/.test(person.proto.bones[i][1]))
    rig.play(person.proto.names.idle,0)
    rig.root.rotation.y=Math.atan2(pos.x-person.x,pos.z-person.z)
    talk({person,sheet,call,signal:abort.signal,transition:state=>{
      practiceView=currentView()
      transition(state)
    },activity:scene=>{
      clubShot??=clubScene({scene,actor,crowd,call,camera,active,canvas,level,fetchBytes,signal:abort.signal,error})
    },finish:result=>{
      person.chat=null
      person.closeUp=false
      rig.expression(person.expression)
      speaker=null
      speakerEyes=null
      if(result?.ended){endDay('Results');return}
      if(result?.sparring)cabinets?.spar()
      hud.hidden=false;clockText='';bag.refresh()
      followers?.refresh()
      camera.clearViewOffset()
      dirty=true
    }})
  }
  function conversationView(dt){
    const p=speaker
    const yaw=Math.atan2(p.x-pos.x,p.z-pos.z)
    actor.group.visible=false
    const chat=p.chat
    if(chat&&!document.hidden&&!dialog.open){
      chat.age+=dt
      if(chat.age>=chat.duration)p.rig.play(p.idle||p.proto.names.idle,.32)
      crowd.update(dt,pos,look)
      doorSet.update(dt,crowd.people,pos)
    }
    const framing=chat?(innerWidth>760&&innerWidth>innerHeight?.135:0):p.closeUp?0:.035
    const t=matchMedia('(prefers-reduced-motion: reduce)').matches?1:1-Math.exp(-dt*10)
    const height=chat?(p.info.male?1.53:1.44):1.42
    const angle=yaw+(chat?.mood==='shy'?-.13:chat?.mood==='happy'?.1:0)
    focus.set(p.x,p.y+height,p.z)
    const d=distanceToWall(focus,boxes,angle,0,chat?1.02:p.closeUp?.66666:1.3)
    frameTarget.set(p.x-Math.sin(angle)*d,p.y+height,-p.z+Math.cos(angle)*d)
    frameAngles.set(chat?-.11:p.closeUp?0:-.095,-angle,0)
    camera.position.lerp(frameTarget,t)
    camera.quaternion.slerp(frameRotation.setFromEuler(frameAngles),t)
    offset=T.MathUtils.lerp(offset,framing,t)
    camera.setViewOffset(innerWidth,innerHeight,Math.round(innerWidth*offset),0,innerWidth,innerHeight)
    p.rig.update(dt)
    // The social menu moves the lens from the shoulder to a close-up.
    // Focus at the animated eyes in camera space, accounting for the
    // off-centre view and for walls that shorten the boom.
    if(speakerEyes.length){
      eyeCenter.set(0,0,0)
      for(const joint of speakerEyes)eyeCenter.add(joint.getWorldPosition(eyePoint))
      eyeCenter.multiplyScalar(1/speakerEyes.length)
    }else if(p.head)p.head.getWorldPosition(eyeCenter)
    else eyeCenter.set(p.x,p.y+height,-p.z)
    const depth=eyeCenter.sub(camera.position).dot(camera.getWorldDirection(opticalAxis))
    optics.draw(T.MathUtils.clamp(depth,.32,6),lighting.mood)
  }
  const interact=()=>{
    if(contact?.freeze)return
    if(paused()||laugh||!pos||bag?.working||computer?.active)return
    if(bedroomMenu?.active)return
    if(town){clearGuide();call('Move',pos.x,pos.y,pos.z,look,0,0,false,0)}
    const option=nearest()
    if(option&&!option.locked)option.action()
    dirty=true
  }
  if(school){
    let pointerButton,captured
    function pointedPrompt(target){
      const group=nearest()
      return target===context?group:group?.alternates?.[Number(target.dataset.alternate)]
    }
    on(host,'pointerdown',e=>{
      if(e.button===0&&encounter?.prompt&&e.target.closest?.('button.context')===context){
        encounter.prompt.action();return
      }
      if(e.button!==0||paused()||pointerButton)return
      const target=e.target.closest?.('button.context')
      if(!target)return
      const choice=pointedPrompt(target)
      if(!choice||choice.locked)return
      pointerButton=promptCode(choice)
      captured=e.pointerId
      target.setPointerCapture(captured)
      keys.add(pointerButton)
      controls.progress(choice,keys,performance.now())
    })
    const release=e=>{
      if(!pointerButton||e.pointerId!==captured)return
      keys.delete(pointerButton)
      controls.up(pointerButton,performance.now(),false)
      pointerButton=null
    }
    on(host,'lostpointercapture',release)
    on(host,'pointerup',release)
    on(host,'pointercancel',release)
    on(host,'click',e=>{
      if(e.detail||paused())return
      const target=e.target.closest?.('button.context')
      if(!target)return
      const choice=pointedPrompt(target)
      if(choice&&!choice.locked)choice.action()
    })
  }else on(context,'click',interact)
  const button = document.createElement('button')
  setHint(button,'E    Exit')
  button.hidden=true
  button.className='depart'
  const nearExit=()=>home&&pos&&bedroomMenu?.near(pos)?.id===1
  function leaveForStreet(){
    if(!nearExit()||bedroomMenu.active)return
    effect('open')
    transition(call('Street'))
  }
  let visibleChoice
  function touchChoice(refresh=false){
    if(encounter&&!dialog.open&&!document.hidden)return encounter.prompt
    if(!started||paused()||contact?.freeze||laugh||!pos||bag?.working||
       computer?.active||shutter?.active||bedroomMenu?.active)return
    if(context.hidden)return vision?.timePrompt()
    return refresh?nearest():visibleChoice
  }
  bindTouchActions(host,touchChoice,(expected,key)=>{
    const current=touchChoice(true)
    const choice=current&&[current,...current.alternates??[]].find(row=>samePrompt(expected,row))
    if(!choice)return
    if(key==='KeyF'&&home)leaveForStreet()
    else if(key&&choice.social){passing.tick(choice.social);passing.key(key)}
    else if(school){choice.action();dirty=true}
    else interact()
  },abort.signal)
  const shopButton=home?action(bar,'F    Shopping street',leaveForStreet,'depart'):null
  if(shopButton){shopButton.hidden=true;bar.prepend(button,shopButton)}
  on(button,'click',interact)
  on(window, 'keydown', (e) => {
    if(encounter?.prompt&&e.code==='KeyF'&&!dialog.open&&!e.repeat&&!e.metaKey&&!e.altKey){
      e.preventDefault()
      encounter.prompt.action()
      return
    }
    if (paused() || handling?.busy || activity?.busy || bag?.working || computer?.active || e.metaKey || e.altKey) return
    if(!started){
      // A direction held through the loading panel may never auto-repeat.
      // Share the live set so keyup and blur still cancel it before spawn.
      // Never carry an action (especially E) into the first playable frame.
      if(school&&!e.ctrlKey&&(/^Key[WASD]$/.test(e.code)||!prefs.ToggleRun&&/^Shift(Left|Right)$/.test(e.code))){
        keys.add(e.code)
        e.preventDefault()
      }
      return
    }
    if(mecha&&!contact?.freeze&&(mecha.riding||available())&&mecha.input(e)){
      e.preventDefault()
      dirty=true
      return
    }
    if(e.code==='PadAim'||e.code==='PadShoot'){
      if(cabinets?.bundleButton(e.code==='PadAim'?'aim':'fire'))return
      if(e.code==='PadAim')startAim()
      else if(shutter?.active)shutter.snap()
      return
    }
    if(contact?.freeze){
      if(contact.struggle)struggle.key(e)
      if(confrontation&&!e.repeat&&['KeyE','Enter'].includes(e.code)){
        advanceNotice=true;e.preventDefault()
      }
      return
    }
    if(bag?.wheelOpen&&!e.repeat&&bag.key(e.code)){e.preventDefault();dirty=true;return}
    if(laugh){
      if(e.code==='ControlLeft'&&!e.repeat){e.preventDefault();laugh.press()}
      return
    }
    if(!e.repeat&&keys.has('KeyE')&&['ControlLeft','ShiftLeft','TouchRun'].includes(e.code)&&
      available()&&call('SchemeStep',e.code==='ControlLeft')){
      e.preventDefault();dirty=true;return
    }
    // The touch button latches itself, independently of the keyboard's run preference.
    if(e.code==='TouchRun'){keys.add(e.code);e.preventDefault();return}
    if(!e.repeat&&vision?.key(e.code)){e.preventDefault();return}
    if(!e.repeat&&e.code==='ControlLeft'&&available()){
      bag?.key(e.code)
      controls.down(e.code,performance.now());e.preventDefault();return
    }
    if(e.ctrlKey&&!school&&!bedroomMenu?.active)return
    if(bedroomMenu?.handle(e))return
    if(shutter?.zoom&&e.fromTouch&&e.code==='TouchZoomOut'){
      keys.add(e.code);e.preventDefault();return
    }
    if(shutter?.zoom&&!e.fromPad&&(e.code==='Tab'||!e.fromTouch&&e.code==='ShiftLeft')){
      keys.add(e.code)
      e.preventDefault()
      if(e.code==='Tab'||e.repeat)return
    }
    if(school&&e.code==='Tab'&&!e.ctrlKey&&!shutter?.active&&available()&&!vision?.active){
      e.preventDefault()
      if(!e.repeat){
        keys.clear();controls.cancel();context.hidden=true
        unlock();clearLook();drag=false
        kit.open(!!e.fromTouch)
      }
      return
    }
    if(shutter?.active&&/^Key[WASD]$/.test(e.code)){
      keys.add(e.code);e.preventDefault();return
    }
    if(shutter?.active&&(!e.repeat||!e.code.startsWith('Arrow'))){
      if(e.repeat||shutter.key(e.code)){e.preventDefault();return}
    }
    if(showing){if(!e.repeat&&['KeyE','Enter'].includes(e.code))showing.advance();return}
    if(!e.repeat&&prefs.ToggleRun&&e.code.startsWith('Shift'))running=!running
    if(home&&nearExit()&&e.code==='KeyF'&&!e.repeat){leaveForStreet();return}
    if(town&&!e.repeat){
      if(e.code==='KeyG'){openStreet();return}
      if(scopeExit){
        if(['KeyQ','KeyE','Escape'].includes(e.code))scopeExit()
        else if(!e.code.startsWith('Arrow'))return
      }
    }
    if(school&&!e.repeat){
      if(schoolView&&['Enter','NumpadEnter','Escape','KeyP'].includes(e.code)){
        e.preventDefault()
        pauseSchool(e.code==='Escape'?'Quit':undefined)
        return
      }
      if(!bag.wheelOpen&&!bag.equipped&&!shutter?.active&&passing.key(e.code)){e.preventDefault();return}
      if(e.code==='KeyG'){guideTarget();return}
      if(campusMap&&e.code==='Space'&&available()&&!vision?.active){
        keys.clear();context.hidden=true;campusMap.open(pos,!!e.fromPad);e.preventDefault();return
      }
      if(challenge&&e.code==='KeyM'){challenge.show();return}
      if(available()&&controls.down(e.code,performance.now())){e.preventDefault();return}
      if(cabinets?.waterKey(e.code)||(e.code==='KeyR'&&cabinets?.holdKey())||(e.code==='KeyE'&&cabinets?.holdAction())){
        keys.add(e.code);e.preventDefault();return
      }
      if(/^Digit[1-4]$/.test(e.code)){e.preventDefault();kit.number(e.code);return}
      if(bag.key(e.code)){dirty=true;return}
      if(['KeyE','KeyQ','KeyF','KeyR'].includes(e.code)){
        keys.add(e.code);e.preventDefault()
        const choice=nearest()
        controls.progress(choice,keys,performance.now())
        return
      }
    }
    if(!e.repeat && e.code==='KeyV'){
      third=!third
      camera.fov=third?normalFov:74
      camera.updateProjectionMatrix()
      pitch=third?Math.min(-0.12,pitch):pitch
      dirty=true
    }
    if (!school&&e.code === 'KeyE' && !e.repeat)interact()
    if (
      [
        'KeyW',
        'KeyA',
        'KeyS',
        'KeyD',
        'ArrowRight',
        'ArrowLeft',
        'ArrowUp',
        'ArrowDown',
        'ShiftLeft',
        'ShiftRight',
      ].includes(e.code)
    ) {
      if(guidance&&!e.code.startsWith('Shift'))clearGuide()
      keys.add(e.code)
      e.preventDefault()
    }
  })
  on(window,'keyup',e=>{
    if(e.code==='PadAim'&&!cabinets?.bundleButton('release'))releaseAim()
    keys.delete(e.code)
    controls?.up(e.code,performance.now(),!e.cancelled&&available())
  })
  on(window, 'blur', () => {
    keys.clear()
    controls?.cancel()
    if(holdCamera&&!sheet.open)shutter?.close()
    holdCamera=false
    clearLook()
    unlock()
    drag = false
  })
  on(canvas,'wheel', e=>{
    if(shutter?.zoom&&!paused()){
      camera.fov=T.MathUtils.clamp(camera.fov-wheelSteps(e),30,60)
      camera.updateProjectionMatrix();dirty=true;e.preventDefault();return
    }
    if(scopeExit){
      camera.fov=T.MathUtils.clamp(camera.fov+e.deltaY*.04,3,60)
      camera.updateProjectionMatrix();dirty=true;e.preventDefault();return
    }
    if (!third||paused()||e.ctrlKey||e.metaKey)return
    if(school){
      if(available()){
        orbit.scroll(wheelSteps(e))
        e.preventDefault()
        dirty=true
      }
      return
    }
    distance=T.MathUtils.clamp(distance+e.deltaY*0.003,1.5,3.8)
    e.preventDefault()
    dirty=true
  })
  const clampPitch=v=>{
    if(shutter?.active)return T.MathUtils.clamp(v,-.095,.32)
    if(!third)return T.MathUtils.clamp(v,-1.3,1.3)
    if(!school)return T.MathUtils.clamp(v,-.88,-.075)
    const height=stance===2?.23:stance===1?.71:1.09
    const ceiling=Math.asin(Math.min(1,(height-.17)/Math.max(.2,distance)))
    return T.MathUtils.clamp(v,-89.5*Math.PI/180,ceiling)
  }
  let yawLeft=0,tiltLeft=0,yawVelocity=0,tiltVelocity=0
  function clearLook(){
    yawLeft=tiltLeft=yawVelocity=tiltVelocity=0
  }
  function rotate(dt){
    if(!dt||!(yawLeft||tiltLeft||yawVelocity||tiltVelocity))return
    // RPG_Camera smooths toward the mouse angles over 80 ms. Evaluate a
    // critically damped spring using elapsed real time, including slow motion.
    const omega=2/.08,decay=Math.exp(-omega*dt)
    const a=yawVelocity-omega*yawLeft,b=tiltVelocity-omega*tiltLeft
    const yaw=(yawLeft-a*dt)*decay,tilt=(tiltLeft-b*dt)*decay
    look+=yawLeft-yaw
    pitch=clampPitch(pitch+tiltLeft-tilt)
    yawVelocity=(yawVelocity-omega*a*dt)*decay
    tiltVelocity=(tiltVelocity-omega*b*dt)*decay
    yawLeft=yaw
    tiltLeft=tilt
    if(Math.abs(yaw)+Math.abs(tilt)+Math.abs(yawVelocity)+Math.abs(tiltVelocity)<.00002)clearLook()
    dirty=true
  }
  function startAim(){
    if(mecha?.riding||paused()||contact?.freeze||!shutter||shutter.active||cabinets?.carryingBundle?.())return
    clearLook()
    aim()
    holdCamera=shutter.active
  }
  function releaseAim(){
    if(!holdCamera)return
    holdCamera=false
    if(!paused())shutter.close()
    clearLook()
  }
  function unlock(){
    if(document.pointerLockElement===canvas)document.exitPointerLock()
  }
  abort.signal.addEventListener('abort',unlock,{once:true})
  if(school)on(canvas,'contextmenu',e=>e.preventDefault())
  // pointerdown only fires on the first button in a chord. Use mouse
  // edges so left-click can take a photo while right-click remains held.
  on(canvas,'mousedown',e=>{
    if(paused()||contact?.freeze)return
    if(e.button===2){startAim();return}
    if(e.button!==0)return
    if(shutter?.active){shutter.snap();return}
    if(school&&!document.pointerLockElement&&canvas.requestPointerLock){
      try{canvas.requestPointerLock()?.catch(()=>{})}catch{}
    }
  })
  on(window,'mouseup',e=>{if(e.button===2)releaseAim()})
  on(canvas,'pointerdown',e=>{
    if(paused()||contact?.freeze||document.pointerLockElement===canvas)return
    if(e.pointerType!=='mouse'&&e.button===0&&shutter?.active){shutter.snap();return}
    drag=true
    if(e.pointerType!=='mouse'||!school)canvas.setPointerCapture(e.pointerId)
  })
  on(window,'pointerup',()=>{drag=false})
  on(canvas,'lostpointercapture',()=>{drag=false})
  function turnView(x,y){
    if(events?.spy.active){events.spy.turn(x,y);return}
    const dx=x*sensitivity*lookX,dy=-y*sensitivity*lookY
    if(school&&!shutter?.active){
      yawLeft+=dx
      tiltLeft=clampPitch(pitch+tiltLeft+dy)-pitch
    }else{
      look+=dx
      pitch=clampPitch(pitch+dy)
    }
    dirty=true
  }
  touchLook(canvas,abort.signal,()=>paused()||contact?.freeze,(dx,dy)=>{
    const scale=720/Math.max(340,Math.min(innerWidth,innerHeight))
    turnView(dx*scale,dy*scale)
  })
  on(canvas,'pointermove',e=>{
    if(paused()||contact?.freeze||!drag&&!shutter?.active&&!school)return
    if(school&&e.pointerType==='mouse'&&!document.hasFocus())return
    turnView(e.movementX,e.movementY)
  })
  const axis = (p, m) => Number(keys.has(p)) - Number(keys.has(m))
  function draw(time) {
    if (done) return
    if(paused()||contact?.freeze){
      clearLook()
      if(!radialOpen())unlock()
    }
    if(loss?.active){frame=requestAnimationFrame(safeDraw);return}
    if(rate&&time-last<1000/rate-1){frame=requestAnimationFrame(safeDraw);return}
    if(prefs.DisplayFPS){
      sampleFrames++
      if(time-sampleStart>650){
        fps.textContent=Math.round(sampleFrames*1000/(time-sampleStart))+' FPS'
        sampleStart=time
        sampleFrames=0
      }
    }
    if(quality.sample(time-last,rate,started&&!paused()&&!contact?.freeze&&!shutter?.active&&!speaker&&!events?.active))
      applyQuality()
    const unscaled = Math.max(0,Math.min(.1,(time-last)/1000))
    last = time
    rotate(unscaled)
    const focusHeld=controls?.step(performance.now(),available())
    clockRate=vision?.update(unscaled,!!focusHeld,stance)??1
    const dt=unscaled*clockRate
    if(school){
      canvas.dataset.stance=String(stance)
      if(!paused())pathfinder.tick(dt,!guidance&&!pathfinder.route&&campusMap?.mini.route(time,pos))
    }
    if(school&&pos)hearAt(pos,look,dialog.open||!!campusMap?.active,
      !!(sheet.open||speaker||clubShot||showing||schoolView?.lesson||loss?.active||document.hidden))
    if(pos&&actor){
      const focused=speaker||confrontation||shutter?.selfie
      listen(pos,focused?-camera.rotation.y:look,focused?camera.rotation.x:pitch,stance,paused()||!!speaker,hour,lighting.mood,crowd?.people,heartLevel,bpm)
    }
    if(school&&pos)active?.air?.(pos,paused()?0:dt,!!showing)
    if(town&&pos)active?.pedestrians?.(paused()?0:dt,prefs)
    if(pos&&!showing)lighting.update(hour,pos,actor,crowd)
    if(pos&&actions)actions.robot(robotState,pos,paused()?0:dt)
    if(aftermath?.draw(dt)){frame=requestAnimationFrame(safeDraw);return}
    if(bedroomMenu?.update(paused()?0:dt)){
      if(done)return
      keys.clear()
      present()
      canvas.dataset.triangles=renderer.info.render.triangles
      bedroomMenu.draw?.()
      frame=requestAnimationFrame(safeDraw)
      return
    }
    if(cabinets?.draw(time)){
      frame=requestAnimationFrame(safeDraw)
      return
    }
    if(clubShot&&!showing){
      clubShot(dt)
      present()
      frame=requestAnimationFrame(safeDraw)
      return
    }
    if(encounter){
      if(!document.hidden&&!dialog.open){
        crowd.update(dt,pos,look,react)
        doorSet.update(dt,crowd.people,pos)
        if(encounter(dt))encounter=null
        const prompt=encounter?.prompt
        context.hidden=!prompt
        if(prompt){
          context.disabled=false
          if(context.dataset.target!==prompt.label){
            context.dataset.target=prompt.label
            context.setAttribute('aria-label','F '+prompt.label)
            setHint(context,'F    '+prompt.label)
          }
        }
        schoolView?.option(prompt,camera)
      }
      present()
      reactions?.witness(renderer,level)
      frame=requestAnimationFrame(safeDraw)
      return
    }
    if(speaker){
      conversationView(dt)
      frame=requestAnimationFrame(safeDraw)
      return
    }
    if(showing){
      showing.draw(paused()?0:dt)
      if(!done){
        present()
        frame=requestAnimationFrame(safeDraw)
      }
      return
    }
    if(schoolView?.lesson){
      const {camera:eye,look:angles,actor:seat,yaw,clip}=schoolView.lesson
      const rad=Math.PI/180
      actor.group.visible=true
      actor.root.position.set(...seat)
      actor.root.rotation.y=yaw*rad
      if(classItems!==schoolView.lesson){
        classItems=schoolView.lesson
        const active=[]
        if(classItems.pen)active.push({key:'LifeNotePen'})
        if(classItems.paper)active.push({key:'Paper'})
        actor.setProps(active)
      }
      actor.play(clip,0)
      actor.update(dt)
      camera.position.set(eye[0],eye[1],-eye[2])
      camera.rotation.set(-angles[0]*rad,-angles[1]*rad,angles[2]*rad,'YXZ')
      if(camera.fov!==60){camera.fov=60;camera.updateProjectionMatrix()}
      present()
      frame=requestAnimationFrame(safeDraw)
      return
    }
    if(classItems){actor.setProps();classItems=undefined}
    if (paused())keys.clear()
    updateClock(time)
    if(bag&&!paused())bag.tickMenu(dt,!handling?.busy&&!contact?.freeze&&!shutter?.active&&!bag.working&&!computer?.active&&!laugh)
    const gameAction=paused()?undefined:events?.gameAction(dt)??computer?.tick(dt)??cabinets?.gameAction?.(dt)??handling?.step(dt,pos)
    const step=guideStep()
    let bearing=onRail()&&railReady?Math.atan2(roomFocus.x-roomEye.x,roomEye.z-roomFocus.z):look
    if(step){
      bearing=Math.atan2(step.x,step.z)
      const change=bearing-look
      look+=Math.atan2(Math.sin(change),Math.cos(change))*(1-Math.exp(-7*dt))
    }
    const [padH,padV,padTurn,padTilt]=padAxes()
    if(guidance&&(padH||padV))clearGuide()
    const h = axis('KeyD', 'KeyA')||padH,
      v = step?1:axis('KeyW', 'KeyS')||padV,
      turn = axis('ArrowRight', 'ArrowLeft')||padTurn,
      tilt = axis('ArrowUp', 'ArrowDown')||padTilt
    if (!paused()&&(turn || tilt)) {
      const rotation=80*Math.PI/180*(prefs.Sensitivity||3)
      look += turn*unscaled*(padTurn?rotation:2)*lookX
      pitch = clampPitch(pitch + tilt*unscaled*(padTilt?rotation:1.4)*lookY)
      dirty = true
    }
    const sprint=!!step||keys.has('TouchRun')||(prefs.ToggleRun?running:keys.has('ShiftLeft')||keys.has('ShiftRight'))
    const allowSprint=sprint&&(stance!==2||canOccupy(pos,boxes,schoolShapes[1],height))
    if(contact?.freeze){
      moving=undefined
    }else if(laugh){
      if(!paused()&&laugh.tick(dt)){
        laugh=null
        moving=undefined
      }
    }else if(shutter?.active){
      if(!paused()){
        if(shutter.zoom){
          const next=cameraFov(camera.fov,dt,keys,connectedPad())
          if(next!==camera.fov){camera.fov=next;camera.updateProjectionMatrix()}
        }
        const [dx,dz,,pose]=call('SchoolMove',pos.x,pos.y,pos.z,look,h,v,false,dt,stance,true)
        if(dx||dz)slide(pos,boxes,dx,dz,height,bodyShape())
        moving=!!(h||v)
        actor.root.rotation.y=idleFacing=look
        actor.play(stance?pose:shutter.selfie?shutter.pose:'f02_cameraPose_00',.12)
        dirty=true
      }
    }else if(gameAction||computer?.active||bag?.working){
      const action=paused()?undefined:gameAction??bag.tick(dt)
      if(action){
        pos.set(...action.position)
        actor.root.rotation.y=idleFacing=action.yaw
        if(action.clip){
          if((events?.active||action.handling)&&action.time!=null)actor.seek(action.clip,action.time)
          else actor.play(action.clip,.1)
          canvas.dataset.clip=action.clip
        }
        moving=undefined
        if(!action.busy)clockText=''
      }
    }else if (h || v || moving !== false || mecha?.riding) {
      const motion=school
        ?call('SchoolMove',pos.x,pos.y,pos.z,bearing,h,v,allowSprint,dt,stance,false)
        :call('Move',pos.x,pos.y,pos.z,bearing,h,v,sprint,dt)
      const [dx,dz,angle,clip,blend,nextStance]=motion
      if(school)stance=nextStance
      if(h||v||moving||mecha?.riding)idleFacing=angle
      moving=!!(h||v)
      actor.root.rotation.y=idleFacing
      actor.play(clip,blend)
      canvas.dataset.clip=clip
      const next = pos.clone()
      if(step&&school&&guidance){
        if(!followPath(next,guidance,Math.hypot(dx,dz),boxes,height,bodyShape(),doorSet)){
          clearGuide()
          notify('The path is blocked.')
        }
      }else if(step&&town)next.addScaledVector(step,Math.min(1,Math.hypot(dx,dz)/step.length()))
      else slide(next,boxes,dx,dz,height,bodyShape())
      if(mecha?.riding){
        next.x=T.MathUtils.clamp(next.x,-71,71)
        next.z=T.MathUtils.clamp(next.z,-100,140.5)
        next.y=Math.max(0,next.y)
      }
      if(town){next.x=T.MathUtils.clamp(next.x,-16.38,6.12);next.z=T.MathUtils.clamp(next.z,-.61,5.77)}
      pos=next
      dirty = true
    }
    if(gameAction?.handling)actor.root.position.copy(pos)
    if(!paused()&&!laugh&&!gameAction?.handling&&(!events?.active||gameAction?.time==null)){
      actor.root.position.copy(pos)
      actor.update(dt)
    }
    if(crowd&&!paused()){
      events?.tick(dt,crowd,activity?.busy)
      canvas.dataset.shown=crowd.update(dt,pos,look,react)
      handling?.draw(dt)
      actions?.placeHeld()
      const closed=doorSet.update(dt,crowd.people,pos)
      if(closed&&!gameAction&&!contact?.freeze&&!canOccupy(pos,closed,bodyShape())){
        slide(pos,boxes,0,0,height,bodyShape())
        actor.root.position.copy(pos)
        dirty=true
      }
      cabinets?.nearby(dt,!bag?.working&&!shutter?.active)
      followers?.tick(dt)
    }
    contacts.update(paused()?0:dt,actor,pos,crowd,stance,
      !nearSenpai&&!contact?.freeze&&!laugh&&!bag?.working&&!gameAction&&!shutter?.active,height)
    let option
    if(!paused()){
      if(!contact?.freeze&&!laugh&&!bag?.working&&!computer?.active&&!shutter?.active)option=nearest()
      if(controls?.progress(option,keys,performance.now()))option=undefined
      context.hidden=!option
      visibleChoice=option
      if(option){
        if(home&&option.id===1)option.street=true
        const label=schoolView?(option.caption??option.label):option.label
        const shortcut=promptCode(option).slice(-1)
        const hint=option.locked?label:shortcut+'    '+label
        if(context.dataset.hint!==hint||context.dataset.target!==option.label){
          setHint(context,hint)
          context.dataset.target=option.label
          context.dataset.marker=option.social?.info?.name||option.label
          context.setAttribute('aria-label',(option.locked?'':shortcut+' ')+option.label)
          context.disabled=!!option.locked
        }
      }
    }
    passing?.tick(!bag?.wheelOpen?option?.social:null)
    if (dirty || ((third||school) && !paused())) {
      actor.root.position.copy(pos)
      const lower=stance===2?1.06:stance===1?.5:0
      if(orbit&&third&&!paused())distance=orbit.step(dt,stance,bag?.boxed).distance
      focus.set(pos.x,pos.y+(orbit?orbit.view.height:1-lower),pos.z)
      if(orbit&&third){
        // The entrance reference puts the standing eye line 10 cm higher
        // than the raw pivot. Keep this correction on the follow camera.
        focus.y+=mecha?.riding ? .46 : .1
        // QualityManagerScript and ZoomScript offset the pivot by the
        // horizontal projection of the view, before clipping the arm.
        const side=(prefs.CameraPosition===1?.25:prefs.CameraPosition===2?-.25:0)*Math.cos(pitch)
        behind=followCamera.step(focus,side,look,pitch,mecha?.riding?distance+2.3:distance,camera,unscaled,stance)
        actor.group.visible=followCamera.visible
      }else{
        followCamera?.reset()
        const wanted=third?distanceToWall(focus,boxes,look,pitch,distance):0
        behind=Math.min(wanted,T.MathUtils.damp(behind,wanted,14,dt))
        actor.group.visible=behind>.7
      }
      canvas.dataset.view=third?'follow':'first'
      camera.rotation.set(pitch, -look, 0, 'YXZ')
      if(mecha?.riding&&mecha.cockpit(behind)){
        actor.group.visible=false
        camera.position.set(pos.x,pos.y+1.56,-pos.z)
      }else if(onRail())followRoom(dt)
      else if(shutter?.selfie){
        actor.group.visible=true
        camera.position.set(pos.x+Math.sin(look)*.76,pos.y+1.59-lower,-pos.z-Math.cos(look)*.76)
        camera.rotation.set(-.09,-look+Math.PI,0,'YXZ')
      }else if(actor.group.visible||school&&third) {
        const side=school?0:prefs.CameraPosition===1?.36:prefs.CameraPosition===2?-.36:0
        arm.set(side,0,behind).applyQuaternion(camera.quaternion)
        camera.position.set(focus.x,school?focus.y:T.MathUtils.lerp(pos.y+1.48-lower,focus.y,Math.min(behind/2,1)),-focus.z).add(arm)
        if(!school) camera.position.y=Math.min(pos.y+2.62,camera.position.y)
      }else camera.position.set(pos.x,pos.y+1.49-lower,-pos.z)
      canvas.dataset.distance=behind.toFixed(2)
      if(shutter?.active&&!paused())shutter.draw()
      if(gameAction?.busy)cabinets?.throwCamera?.()
      events?.spy.render()
      if(contact?.struggle&&contact.freeze)struggle.draw(contact,actor)
      if(confrontation){
        idleFacing=confrontation.yaw
        canvas.dataset.view=confrontation.group?'group':'notice'
        if(confrontation.clip)canvas.dataset.clip=confrontation.clip
        drawConfrontation(confrontation,actor,crowd,camera,present)
      }else{
        present()
        reactions?.witness(renderer,level)
      }
      if(!paused())schoolView?.option(option,camera)
      canvas.dataset.position = [pos.x, pos.z]
        .map((n) => n.toFixed(3))
        .join(',')
      canvas.dataset.triangles = renderer.info.render.triangles
      canvas.dataset.height=pos.y.toFixed(3)
      if(crowd) {
        canvas.dataset.walking=crowd.people.filter(p=>p.role==='walk').length
        canvas.dataset.phase=crowd.people[0]?.phase
      }
      button.hidden = !nearExit()
      if(shopButton)shopButton.hidden=button.hidden
      dirty = false
      if(school)active.tick(pos)
    }
    frame = requestAnimationFrame(() => safeDraw(performance.now()))
  }
  function error(e) {
    if (done) return
    status.hidden = false
    status.textContent = String(e).slice(0, 260)
    host.dispatchEvent(new CustomEvent('sceneerror', { bubbles: true, detail: e }))
    console.error(e)
  }
  let graphicsNotice
  on(canvas,'webglcontextlost',e=>{
    // Let Three rebuild the GPU state from live geometry and images.
    e.preventDefault()
    if(done||graphicsLost)return
    graphicsLost=true
    kit?.close()
    cancelAnimationFrame(frame)
    keys.clear()
    unlock()
    status.hidden=false
    status.textContent='Restoring graphics…'
    restoreTimer=setTimeout(()=>{
      if(!graphicsLost||done)return
      status.hidden=true
      graphicsNotice=recovery('Graphics paused',started?
        'Waiting for your browser to restore graphics. Returning to the title will lose unsaved progress.':
        'The browser interrupted graphics while loading.',started?null:retry)
    },12000)
  })
  on(canvas,'webglcontextrestored',()=>{
    if(done||!graphicsLost)return
    clearTimeout(restoreTimer)
    graphicsNotice?.remove()
    graphicsLost=false
    status.hidden=loaded
    if(!loaded)status.textContent='Finishing loading…'
    dirty=true
    last=clockLast=performance.now()
    quality.recover()
    applyQuality()
    if(loaded)frame=requestAnimationFrame(safeDraw)
  })
  function safeDraw(t) {
    if(done||graphicsLost)return
    try {
      draw(t)
      started=true
      if(campusMap&&!done){
        const hide=paused()||!actor||!pos||!schoolView?.navigation||speaker||showing||clubShot||
          shutter?.active||bag?.wheelOpen||computer?.active||events?.active||host.dataset.cabinet
        if(hide&&kit.preview)kit.close()
        if(hide)campusMap.mini.hide()
        else campusMap.mini.update(t,pos,look,actor.root.rotation.y,guidance,pathfinder.route,
          challenge&&!challenge.atGate?null:goal())
      }
    } catch (e) {
      if(done||graphicsLost)return
      if(!started)throw e
      cancelAnimationFrame(frame)
      keys.clear()
      unlock()
      console.error(e)
      const box=recovery('Game paused','Try resuming here. Returning to the title will lose unsaved progress.',null)
      const resume=action(box,'Resume',()=>{
        box.remove()
        last=clockLast=performance.now()
        frame=requestAnimationFrame(safeDraw)
      },'sceneRetry')
      box.insertBefore(resume,box.querySelector('.sceneTitle'))
      resume.focus({preventScroll:true})
    }
  }
  on(window, 'resize', () => (dirty = true))
  const fetchBytes=name=>get(name,abort.signal).then(r=>r.arrayBuffer())
  const cabinets=school&&!mission?schoolCabinets({host,canvas,get,call,sheet,signal:abort.signal,notify,error,level,
    renderer,clearGuide,keys,classic,view:()=>({actor,crowd,pos,camera,active,doorSet,schoolView,blocked,witnesses,bag,look,boxes,slabs,height,stance,sweep:(p,y,a,d)=>distanceToWall(p,boxes,y,a,d)}),back:({position:[x,y,z,yaw]},keepLook=false)=>{
      pos.set(x,y,z);idleFacing=yaw;if(!keepLook)look=yaw
      moving=undefined;dirty=true
    }}):null
  async function load() {
    status.hidden=false
    status.textContent=school?'Loading school grounds…':town?'Loading shopping street…':'Loading home…'
    try {
      const setup=async()=>{
        const result=await scenery(await fetchBytes('world/'+(town?(classic?'Eighties':'')+'Street'+(night?'Night':''):classic&&!school?'EightiesHome':scene)),home&&night,classic,school&&call('SchoolSale'),school&&call('SchoolDetectors'))
        if(done){result.dispose?.();return}
        const {root,data,samples}=result
        const markers=new Map(data.markers)
        pos=vector(markers.get(town?'Yandere-chan':school?'YandereChan':'HomeYandereChan'))
        boxes=collisionBoxes(data.boxes)
        slabs=collisionBoxes(data.boxes,true)
        canvas.dataset.meshes=data.meshCount??data.meshes.length
        if(school){
          campus=result
          schoolCollisions()
          height=ground(settings.grid,samples)
          doorSet=doors(settings.doors,boxes,call,canvas,classic,data.emergencyExit)
          sight=visibility(boxes,data.boxes,settings.templates[0].StudentScript.Mask.m_Bits,settings.props)
          followCamera=schoolOrbit(sight,boxes)
          if(data.tree?.pivot){
            const geometry=data.tree
            const joint=new T.Matrix4().set(...geometry.pivot)
            const parent=new T.Matrix4().set(...geometry.parent)
            const nodes=new Map(),delta=new T.Matrix4()
            function update(o,base){
              o.matrix.multiplyMatrices(delta,base)
              o.matrixWorldNeedsUpdate=true
            }
            const limb={attach(o){
              nodes.set(o,o.matrix.clone())
              update(o,nodes.get(o))
              o.userData.unregister=()=>nodes.delete(o)
            }}
            geometry.objects.forEach(id=>doorSet.joints.set(id,limb))
            tree=values=>{
              const center=new T.Vector3(...values.slice(0,3)).applyMatrix4(parent)
              const scale=values.slice(3).map((v,i)=>v/geometry.scale[i])
              delta.copy(joint).scale(new T.Vector3(...scale)).setPosition(center).multiply(joint.clone().invert())
              nodes.forEach((base,o)=>update(o,base))
            }
          }
          bag.bind(root,doorSet.joints)
          handling?.bind(doorSet.joints)
          cabinets?.attach(doorSet.joints)
          events?.bind(doorSet.joints)
          fixtures?.bind(doorSet.joints,boxes,root)
          const counts=call('PrepareRoutes',samples)
          canvas.dataset.connected=counts[1]
          active=stream(result,fetchBytes,canvas,()=>notify('Campus download interrupted. Retrying…'),doorSet.joints,prefs)
          await active.refresh(pos)
        }else{
          active=result
          canvas.dataset.region=[pos.x,pos.z].join(',')
          if(home&&night&&!classic)monitor(result)
        }
        if(!done){level.add(root);lighting.bind(result)}
      }
      const player=async()=>{
        const [raw,editor]=await Promise.all([fetchBytes('actor'),customHero?fetchBytes('editor/protagonist').then(packet):null])
        const look=editor?appearance(editor,customHero):null
        const body=await playerModel(raw,night&&home,classic,uniforms?.[0],look,school)
        if(customHero)canvas.dataset.hair=customHero.hair
        if(done){body.dispose();return}
        actor=body
        level.add(actor.group)
        canvas.dataset.joints=actor.bones.length
      }
      const roster=async()=>{
        if(!school)return
        weekday=call('SchoolWeekday')
        const [raw,models,motion]=await Promise.all([fetchBytes(classic?'classic':'students'),customHero?
          Promise.all(['female','male'].map(role=>fetchBytes('editor/'+role).then(packet))):null,
weekday?fetchBytes('weekday/'+weekday):undefined])
        if(done){models?.forEach(model=>model.images.forEach(i=>i.close()));return}
        const students=await cast(raw,call("Students"),call,uniforms,models,get,abort.signal)
        if(models)canvas.dataset.custom=students.people.filter(p=>p.custom).length
        await students.attachWeekday(motion)
        if(done){students.dispose();return}
        crowd=students
        level.add(crowd.group)
        canvas.dataset.students=crowd.people.length
      }
      const actionsPack=()=>school?fetchBytes('school-actions').then(packet):null
      let tracks
      if(handheld){
        // Avoid inflating the cast, campus and animations in the same heap peak.
        await Promise.all([setup(),schoolView?.ready])
        if(done)return
        await player()
        if(done)return
        await roster()
        if(done)return
        tracks=await actionsPack()
      }else{
        [tracks]=await Promise.all([actionsPack(),setup(),player(),roster(),schoolView?.ready])
      }
      if(done){tracks?.images.forEach(i=>i?.close());return}
      if(tracks)actions=schoolActions(tracks,{actor,crowd,bag,call,level,canvas,signal:abort.signal,notify})
      handling?.init(actor,crowd,tracks)
      if(schoolView){
        followers=schoolFollowers({definition,level,view:schoolView,crowd,call,signal:abort.signal})
        computer=schoolComputer({call,sheet,schoolView,definition,level,actor,clearGuide,keys,signal:abort.signal,error})
        photos=photoAlbum({store:photoStore,call,signal:abort.signal,display:schoolView.photograph,notify})
        if(photos)shutter=schoolCamera({call,camera,canvas,get,level,geometry,signal:abort.signal,classic,photos,notify,
          view:schoolView,sheet,transition,error,prepare:preparePhoto,refreshSettings})
      }
      if(schoolView&&!mission){
        files=schoolFiles({store:schoolStore,call,signal:abort.signal,thumb:schoolView.thumbnail,capture,restore,notify})
      }
      await Promise.all([files?.ready,photos?.ready])
      if(done)return
      if(home&&night)roomLight(active,actor)
      if(home){
        bedroomMenu=bedroom({host,model:active,definition,renderer,get,call,transition,signal:abort.signal,notify,classic,camera,actor,photoStore,schoolStore,saveProfile,
          changed:()=>{dirty=true;drag=false;keys.clear();context.hidden=true;moving=true;actor.root.position.copy(pos);actor.root.rotation.y=idleFacing}})
        await bedroomMenu.ready
        if(done)return
      }
      celEdges(actor)
      actor.style.quality(prefs)
      if(school)refreshSettings()
      bag?.init(actor,tracks,classic)
      if(school){
        campusMap=schoolMap({host,call,get,signal:abort.signal,notify,areas:settings.areas,gate,classic,
          onSelect:place=>{
            if(place)clearGuide()
            pathfinder.clear()
            if(!campusMap.active)notify(place?'Trail to '+place.name:'Trail cleared')
          },
          locker:settings.points[settings.anchors.YandereShoeLockerScript],doors:settings.doors,landmarks:settings.landmarks})
        vision=schoolVision({actor,crowd,bag,attackTarget,call,level,camera,canvas,host,schoolView,settings,classic,mission,signal:abort.signal,tracks})
      }
      if(school&&homeSlot){
        try{await restore(call('SchoolResume',homeSlot.slot,homeSlot.data))}
        catch(e){notify('Could not restore this school file. The save is unchanged.');console.warn(e)}
        finally{homeSlot=null}
        if(done)return
      }
      if(school&&practiceView){
        const saved=call("SchoolReturn",JSON.stringify(practiceView))
        practiceView=undefined
        if(saved)await restore(saved)
        if(done)return
      }
      if(challenge)challenge.update(mission)
      await aftermath?.arrival(active,({hero,yaw,hour:t})=>{
        pos.set(...hero)
        idleFacing=look=yaw
        hour=t
        moving=undefined
        dirty=true
        lastPlayer=null
        keys.clear()
        elapsed=0
        clockLast=0
        clockText=''
      })
      if(done)return
      environment(scene,night,{boxes:[...boxes,...slabs.filter(s=>!s.tilted)],doors:doorSet?.portals??[],classic,canvas})
      loaded=true
      if((home&&!night||school)&&!mission)checkpoint?.({
        home,host,signal:abort.signal,notify,pose:currentView,label:()=>clockText.split('|')[0],
        ready:()=>!done&&loaded&&!paused()&&!moving&&!guidance&&!confrontation&&
          (home?!bedroomMenu?.active:available()&&!schoolView?.lesson&&!nearSenpai&&!vision?.active&&!host.dataset.cabinet),
        resume:saved=>{
          const next=call('Depart')
          if(next.scene!=='SchoolScene')throw Error('Could not resume school.')
          transition({...next,homeSlot:saved})
        }
      })
      if(!graphicsLost){
        status.hidden=true
        safeDraw(performance.now())
        if(home&&!night&&!done)preloadSchool?.({classic,signal:abort.signal})
      }
    } catch(e){
      if(done)return
      dispose()
      failedToLoad(e)
    }
  }
  load()
  return dispose
  function dispose() {
    if(done)return
    done = true
    clearTimeout(restoreTimer)
    graphicsNotice?.remove()
    hearAt(null)
    contacts.dispose()
    environment(null)
    clearTimeout(noticeTime)
    sheet.close()
    showing?.dispose()
    abort.abort()
    cancelAnimationFrame(frame)
    fixtures?.dispose()
    reactions?.dispose()
    struggle?.dispose()
    bag?.dispose()
    challenge?.dispose()
    active?.dispose()
    if (actor) actor.dispose()
    if (crowd) crowd.dispose()
    optics.dispose()
    lighting.dispose()
    renderer.dispose()
    renderer.forceContextLoss()
    canvas.remove()
    status.remove()
    button.remove()
    context.remove()
  }
}
