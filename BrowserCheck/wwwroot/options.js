// Menu indexing and order mirror NewSettingsScript.UpdateLabels.
const titles=['Settings','Post-processing','Graphics','Gameplay','Content filters','1980s effects','Display']
const names=[
  titles.slice(1),
  ['Anti-aliasing','Ambient occlusion','Depth of field','Motion blur','Bloom','Chromatic aberration','Vignette'],
  ['Transparent windows','Distant animations','Disable mirrors','Rim light','Low-detail students','Outlines','Windowed','Draw distance','Particles','Color grading','Grass','Hair physics','Show frame rate','Shadows','Frame rate limit','VSync','Fog'],
  ['Run mode','Sensitivity','Disable tutorials','Camera position','Invert horizontal','Invert vertical','Subtitles','Rival slow motion'],
  ['Blur attacks','Censor underwear','Censor blood','TV heads','Hide attacks','Censor corpses','Censor weapons'],
  ['Disable static','Disable displacement','Disable aberration','Disable vignette','Disable distortion','Disable scanlines','Disable noise','Disable tint'],
  ['Resolution','Windowed','Minimal HUD']
]
const indexes=[0,1,8,25,33,36,44]
export function optionsPanel({s,heading,stack,send,hint,move,arrows,node,view,button}){
  const n=s.submenu
  if(s.phase===6){
    const values=n===4?[33,34,35,47,48,49,50].map(i=>s.values[i]):s.values.slice(indexes[n])
    heading(titles[n],n?'Settings':s.era?'1989':'2026')
    const list=node('div',view,null,'settingList')
    names[n].forEach((name,i)=>{
      const b=button(list,null,()=>send(...move(i+1-s.choice),n?'Right':'A'),i+1===s.choice)
      node('span',b,name)
      if(n)node('strong',b,values[i]??'Default')
      else node('span',b,'›')
    })
    list.querySelector('[aria-pressed="true"]')?.scrollIntoView({block:'nearest'})
    arrows('Up Down')
    if(n){
      arrows('Left Right')
      if([1,2,5].includes(n)){
        hint('X','Lowest')
        hint('Y','Defaults')
      }
      node('p',view,'Some graphics effects require the desktop renderer.','settingsNote')
    }else hint('A','Select')
    hint('B','Back')
    return
  }
  if(!n){
    heading('Extras',s.era?'1989':'2026')
    stack(['Promo videos','Humor videos','Parody videos','Lore videos','Portrait mode'],s.choice-1,i=>send(...move(i+1-s.choice),'A'))
    arrows('Up Down')
    hint('A','Select')
  }else if(n===5){
    heading('Portrait mode','Extras')
    node('p',view,'Press P to take portraits. Press Escape to return to the title screen.')
    hint('Portrait','Take portraits',()=>send('112'))
  }else{
    heading(s.heading,'Extras')
    const grid=node('div',view,null,'extraEntries')
    s.entries.slice(1).forEach((name,i)=>{
      const entry=node('div',grid,name||'')
      if(i+1===s.entry)entry.className='selected'
    })
    node('p',view,'The video catalog is available offline. Playback requires an external site.','settingsNote')
    arrows('Up Down Left Right')
  }
  hint('B','Back')
}
