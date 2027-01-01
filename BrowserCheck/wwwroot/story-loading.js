// Keep the original load screen visible until the browser finishes building
// the school. Release it on an error, on cancellation or on the first frame.
export function schoolLoading({view,definition,call,get,bank,compose,draw}){
  const status=view.querySelector('.worldStatus')
  if(!status||status.hidden||!definition)return
  const saved=call('LoadingPanel')
  if(!saved)return
  const {dark,snapshot,sprite,frames,interval}=saved
  const scene='LoadingScene',s={scene}
  const entries=compose(definition,JSON.parse(snapshot),s)
  const image=entries.find(({node})=>node.id===sprite)?.widget
  const canvas=document.createElement('canvas')
  canvas.className='loadingPanel'
  canvas.dataset.scene=scene
  canvas.setAttribute('aria-hidden','true')
  Object.assign(canvas.style,{
    position:'fixed',inset:0,width:'100vw',height:'100dvh',zIndex:20,
    background:dark?'#000':'#fff'
  })
  const record={scene,s,canvas,entries,bindings:{}}
  let timer,done=false
  const start=performance.now()
  function paint(){
    if(!canvas.isConnected)return dispose()
    if(image&&frames.length){
      const index=Math.floor((performance.now()-start)/(interval*1000))%frames.length
      image.sprite=frames[index]
      canvas.dataset.frame=String(index)
    }
    draw(record)
  }
  const message=status.textContent
  const changes=new MutationObserver(()=>{
    if(!status.isConnected||status.hidden||status.textContent!==message)dispose()
  })
  function dispose(){
    done=true
    changes.disconnect()
    clearInterval(timer)
    canvas.remove()
  }
  changes.observe(status,{attributes:true,attributeFilter:['hidden'],childList:true})
  changes.observe(view,{childList:true})
  bank(get,scene).then(loaded=>{
    if(done||!status.isConnected||status.hidden)return dispose()
    record.bank=loaded
    document.querySelector('#player').append(canvas)
    paint()
    timer=setInterval(paint,interval*1000)
  }).catch(error=>{dispose();console.warn('Loading panel',error)})
}
