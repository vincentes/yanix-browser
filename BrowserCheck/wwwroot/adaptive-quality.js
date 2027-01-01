// Adjust the scene buffer only. The HUD, screen-space menus, hit testing
// and player preferences keep their own scale.
const modes=['auto','light','full']
const names={auto:'Auto',light:'Low power',full:'Full'}
const key='yanix.graphics'
export function qualityMode(){
  try{
    const mode=localStorage.getItem(key)
    if(modes.includes(mode))return mode
  }catch{}
  return 'auto'
}

export function graphicsButton(button){
  let mode=qualityMode()
  function render(){
    button.textContent='Graphics  '+names[mode]
    button.title='Auto adjusts scene detail to the frame rate. Low power reduces effects. Full keeps your chosen quality.'
  }
  button.addEventListener('click',()=>{
    mode=modes[(modes.indexOf(mode)+1)%modes.length]
    try{localStorage.setItem(key,mode)}catch{}
    render()
    window.dispatchEvent(new CustomEvent('graphicsmode',{detail:mode}))
  })
  render()
}

// Judge consecutive windows of real, rendered gameplay. Background gaps,
// one shader compile and paused dialogue cannot push quality down. A sustained
// recovery takes longer than a reduction to avoid repeated buffer allocation.
export function adaptiveQuality({handheld=false,limited=false,mode='auto'}={}){
  const start=()=>mode==='light'?2:mode==='auto'&&limited?1:0
  let level=start(),rest=2500,late=0,early=0
  let elapsed=0,frames=0,slow=0,fast=0
  function clear(){
    frames=elapsed=slow=fast=0
  }
  function reset(cooldown=0){
    rest=Math.max(rest,cooldown)
    late=early=0
    clear()
  }
  function setMode(value){
    if(!modes.includes(value))return
    mode=value
    level=start()
    rest=0
    reset(2500)
  }
  function sample(ms,cap=0,playing=true){
    if(mode!=='auto')return false
    if(!playing||ms<=0||!Number.isFinite(ms)||ms>400){
      reset()
      return false
    }
    if(rest>0){rest-=ms;return false}
    const limitedRate=cap>0&&cap<=30
    const target=limitedRate?1000/cap:handheld?1000/30:1000/45
    slow+=ms>target*1.18
    fast+=ms<(limitedRate?target*1.11:target*.83)
    frames++
    elapsed+=Math.min(120,ms)
    if(elapsed<1700||frames<12)return false
    late=slow/frames>.4?late+1:0
    early=fast/frames>.86&&slow/frames<.06?early+1:0
    clear()
    if(late>=2&&level<2){level++;reset(4500);return true}
    if(early>=5&&level>(limited?1:0)){level--;reset(9000);return true}
    return false
  }
  function recover(){
    if(mode==='auto')level=2
    reset(10000)
  }
  return {
    sample,setMode,recover,reset,
    get level(){return level},
    get scale(){return [1,.9,.78][level]},
    get reduced(){return level>0}
  }
}
