import {connectedPad} from './controller.js'
import * as T from './vendor/three.module.min.js'

const faceButtons={KeyE:'A',KeyQ:'B',KeyF:'X',KeyR:'Y'}
const padButtons=['A','B','X','Y']

// The running school camera and rigs remain mounted throughout. The
// installed controllers set the bar value, active prompt and shot timing.
export function schoolStruggle({canvas,camera,call,schoolView,level}){
  let presses=[],base,dropped=false,room
  const send=button=>call('SchoolStruggleInput',button)
  function key(e){
    const button=faceButtons[e.code]
    if(!button||e.ctrlKey)return
    e.preventDefault()
    if(!e.repeat)send(button)
  }
  function dispose(){
    if(!room)return
    room.removeFromParent()
    room.material.dispose()
    room.geometry.dispose()
    room=undefined
  }
  function update({contact,motions},crowd,bag){
    schoolView?.struggle(contact?.spikes,contact?.counter)
    if(contact?.room){
      const {box,at}=contact.room
      if(!room){
        const geometry=new T.BoxGeometry(...box.size)
        const surface=new T.MeshBasicMaterial({color:new T.Color(...box.color),side:T.BackSide,fog:false})
        room=new T.Mesh(geometry,surface)
        level.add(room)
      }
      room.position.set(at[0],at[1]+box.size[1]*.5,-at[2])
    }else dispose()
    if(!contact?.struggle||!contact.freeze){
      if(base||dropped)bag.refresh()
      base=undefined
      dropped=false
      presses=[]
      delete canvas.dataset.struggle
      return
    }
    canvas.dataset.struggle=contact.struggle
    if(contact.lost&&!dropped){
      bag.refresh()
      dropped=true
    }
    const weapon=bag.weapon
    if(weapon&&!dropped){
      base??=weapon.matrix.clone()
      weapon.matrix.copy(base).multiply(new T.Matrix4().makeRotationY(contact.turn*Math.PI/180))
      weapon.matrixWorldNeedsUpdate=true
    }
    if(contact.finished){
      const p=crowd.people.find(person=>person.info.id===contact.struggle)
      if(!p||p.fallen)return
      const response=motions.find(entry=>entry.id===contact.struggle)
      if(response?.clip)crowd.show(p).seek(response.clip,response.time)
      p.fallen=true
      p.finished=true
    }
  }
  function draw(contact,actor){
    actor.group.visible=true
    const [x,y,z]=contact.camera,[u,v,w]=contact.focus
    camera.position.set(x,y,-z)
    camera.lookAt(u,v,-w)
    const pad=connectedPad()
    for(let i=0;i<4;i++){
      const down=!!pad?.buttons[i]?.pressed
      if(down&&!presses[i])send(padButtons[i])
      presses[i]=down
    }
  }
  return {key,update,draw,dispose}
}
