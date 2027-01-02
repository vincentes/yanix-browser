// Lay out the original widgets in CSS pixels on narrow touch screens. The
// controller still supplies the dates, highlight position, weather and fades.
const prompts=new Set(['ResetWeekWindow','ConfirmationWindow','SkipConfirmationWindow','ClubKickWarningWindow'])
const monthLabels=['Year','Month','Week']
const lines={'Rival Status Set 1':0,'Rival Status Set 2':15,'Details Set 1':30,'Details Set 2':35}
const darkInk=[.37,.1,.27,1],lightInk=[1,1,1,1]

export function touchCalendar(s,width,height,railHeight){
  const tall=height>width,retro=!!s.era
  const bottom=height-Math.max(54,railHeight)-8
  const margin=Math.max(14,width*.045)
  const available=width-2*margin
  const pitch=available/7
  const center=bottom*.53
  const sun=Math.min(170,available*.35,bottom*.23)
  const ink=retro?lightInk:darkInk
  const modal=s.reset||s.resetConfirmation||s.confirmSkip
  // The landscape grid extends just below 60% of the screen. On phones
  // with a deep safe-area inset, lift that row enough to fit the warning.
  const dialogHeight=tall?Math.min(156,bottom*.25):Math.min(108,Math.max(62,bottom-height*.625-5))
  const lift=modal&&!tall?Math.max(0,height*.625+5+dialogHeight-bottom):0

  return (node,w,t)=>{
    const {name,parent}=node
    function box(x,y,wide,high){
      t[0]=t[3]=1
      t[4]=x
      t[5]=y
      w.w=wide
      w.h=high
      w.pivot=4
    }
    function text(x,y,wide,high,size,color=ink){
      box(x,y,wide,high)
      w.size=Math.floor(size)
      w.align=w.effect=w.overflow=0
      w.gradient=null
      w.c=color
    }

    // The touch rail already owns these actions. Keep the question and
    // warning, including any club warning, without a second set of buttons.
    if(modal&&prompts.has(parent?.name)){
      const club=parent.name==='ClubKickWarningWindow'
      const high=dialogHeight
      const wide=Math.min(available,910)
      const y=club?bottom*.24:tall?bottom*.8:bottom-high/2
      const font=Math.min(retro?21:27,high*(retro ? .2 : .24))
      if(name==='ConfirmationBG')box(width/2,y,wide,high)
      else if(name==='ConfirmationBorder')box(width/2,y,wide+2,high+2)
      else if(name==='ConfirmationLabel'){
        // The controller repeats the warning below the question in red.
        w.text=w.text?.split(/\r?\n\r?\n/)[0]
        text(width/2,y-high*.22,wide-20,high*.43,font)
      }else if(name==='ConfirmationWarning'){
        text(width/2,club?y:y+high*.22,wide-20,high*(club ? .88 : .43),font,retro?[1,.74,.76,1]:[.68,.04,.18,1])
      }else return false
    }else if(modal&&name==='Deadline')return false
    else if(!tall){
      if(name==='Highlight'||parent?.name==='Day')t[5]-=lift
    }else if(node.tag==='Stats'){
      // The wider 1989 typeface needs a single column. The modern font
      // leaves room for both rival lists, followed by the two details lists.
      const rows=retro?41:26
      const line=Math.min(retro?26:30,(bottom-66)/rows)
      const start=56+(bottom-56-rows*line)/2
      const split=retro?30:15
      if(name==='Divider')box(width/2,start+(split-.6)*line,available,1)
      else if(Object.hasOwn(lines,name)){
        const first=lines[name],rival=first<30
        const paired=rival&&!retro
        const x=margin+(paired&&first>0?width*.47:0)
        const row=rival?(paired?0:first):split+(first===30?0:6)
        // Reserve enough space for the two-digit rival number as well.
        const font=paired?Math.min(line,width*.051):line
        text(x,start+row*line,paired?available-width*.47:available,(rival?14:5)*line,font)
        w.text=w.text?.trimEnd()
        w.pivot=0
      }
    }else if(name==='Sun'||name==='Cloud')box(width/2,bottom*.27,sun,sun)
    else if(name==='Atmosphere')text(width/2,bottom*.27,sun*.47,sun*.34,sun*.2,retro?[0,0,0,1]:darkInk)
    else if(monthLabels.includes(name)){
      const row=monthLabels.indexOf(name)
      const size=Math.min(retro?21:32,width*(retro ? .042 : .067))
      text(width-margin,22+(row+.5)*size,available*.4,size,size,ink)
      w.pivot=5
    }else if(name==='Highlight'||parent?.name==='Day'){
      // Day centers are 0.25 scene units apart. Project the live, fractional
      // position so rotating the device mid-slide never restarts the animation.
      const x=width/2+node.m.elements[12]*4*pitch
      if(name==='DayName'){
        if(retro||width<650)w.text=w.text?.slice(0,3)
        text(x,center-pitch*.79,pitch-2,pitch*.55,Math.min(28,pitch*.48))
      }else if(name==='Highlight'){
        // Modern mode offsets the highlight by 1/15 of a day.
        box(x-(retro?0:pitch/15),center,pitch,pitch*1.12)
      }else if(name==='DayNumber'){
        box(x,center+(retro?0:pitch*.105),pitch,pitch*1.16)
        w.size=pitch*(retro ? .59 : 1.12)
        w.offset=[pitch*.04,pitch*.04]
        if(!retro)w.c=[.8,.24,.56,1]
      }else if(name==='DayIcon')box(x,center,pitch*.4,pitch*.4)
    }else if(name==='Deadline'){
      const x=width/2+node.m.elements[12]*4*pitch
      text(x,center+pitch*1.14,pitch*2.8,pitch,Math.min(26,pitch*.44))
    }
    return true
  }
}
