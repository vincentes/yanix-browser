import {mobile} from './device.js'

// Several UI banks and the 3D scene can start together. Limit the total
// number of PNG decoders, including the temporary encoded Blob per job.
const limit=mobile?2:6, waiting=[]
let busy=0
async function decode(job){
  if(busy>=limit)await new Promise(resolve=>waiting.push(resolve))
  else busy++
  try{return await job()}
  finally{
    if(waiting.length)waiting.shift()()
    else busy--
  }
}

export async function decodeImages(refs,read,options){
  const images=new Array(refs.length)
  let next=0,failure
  async function run(){
    while(!failure&&next<refs.length){
      const i=next++
      if(!refs[i])continue
      try{
        images[i]=await decode(()=>createImageBitmap(
          new Blob([read(refs[i])],{type:'image/png'}),options))
      }catch(e){failure=e}
    }
  }
  await Promise.all(Array.from({length:Math.min(limit,refs.length)},run))
  if(failure){
    images.forEach(image=>image.close())
    throw failure
  }
  return images
}
