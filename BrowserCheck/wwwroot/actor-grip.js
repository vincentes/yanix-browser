// YandereScript plays the grip clips continuously. Their curves are applied
// above locomotion in animation-layer order, fading in and out over the pose
// produced by the mixer. Some keyed finger values equal the bind pose.
const order=['singleSaw','fist','carry','mopCarry','bucketCarry','grip','holdHead','holdTorso',
  'carryCan','leftGrip','carryShoulder','holdScythe','carryFlashlight','carryBox','holdBook',
  'holdingKitten','carryDramatic','mopping','reachForWeapon','reachIntoWeaponBag'].map(name=>'f02_'+name+'_00')
order.push('f02_phonePose_01')

export function gripLayer(root,animations){
  const layers=[]
  const reach='f02_reachForWeapon_00'
  const reachBag='f02_reachIntoWeaponBag_00'
  const phone='f02_phonePose_01'
  let selected,elapsed=0,applied=false,reaching=1,intoBag=1,gaze=0
  function visionPose(weight){
    gaze=weight
    if(gaze)prepare(phone)
  }
  function select(name,draw,bag){
    selected=name
    prepare(name)
    if(draw){prepare(reach);reaching=0}
    if(bag){prepare(reachBag);intoBag=0}
  }
  function prepare(name){
    if(!name||layers.some(layer=>layer.name===name))return
    const clip=animations.get(name)
    if(!clip)return
    const curves=[]
    for(const track of clip.tracks){
      const [joint,key]=track.name.split('.')
      const target=root.getObjectByName(joint)?.[key]
      if(target)curves.push({target,rest:target.clone(),pose:target.clone(),sample:track.createInterpolant()})
    }
    layers.push({name,curves,duration:clip.duration,speed:name==='f02_holdBook_00'?.5:name==='f02_mopping_00'?2:1,weight:0})
    layers.sort((a,b)=>order.indexOf(a.name)-order.indexOf(b.name))
  }
  function before(){
    if(!applied)return
    for(let i=layers.length-1;i>=0;i--)if(layers[i].weight)
      for(const {target,rest} of layers[i].curves)target.copy(rest)
    applied=false
  }
  function after(dt){
    // Paired animations use seek() and supply their own complete hand pose.
    if(!dt)return
    elapsed+=dt
    for(const layer of layers){
      let time=elapsed*layer.speed%layer.duration
      if(layer.name===phone)layer.weight=gaze
      else if(layer.name===reachBag){
        layer.weight=Math.max(0,1-intoBag*2)
        time=Math.min(layer.duration,intoBag*2)
        intoBag+=dt
      }else if(layer.name===reach){
        // WeaponMenu resets this layer, played at 2x and faded over 0.5s.
        layer.weight=Math.max(0,1-reaching*2)
        time=Math.min(layer.duration,reaching*2)
        reaching+=dt
      }else{
        const goal=layer.name===selected?1:0
        layer.weight+=(goal-layer.weight)*Math.min(dt*10,1)
      }
      if(layer.weight<.0001){layer.weight=0;continue}
      for(const {target,rest,pose,sample} of layer.curves){
        rest.copy(target)
        pose.fromArray(sample.evaluate(time))
        if(target.isQuaternion)target.slerp(pose,layer.weight)
        else target.lerp(pose,layer.weight)
      }
    }
    applied=true
  }
  return {select,before,after,visionPose}
}
