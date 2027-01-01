// Only the local preview has a speech endpoint. The static build replaces
// this entire module with the read-only provider in hosting/voice-bank.js.
export {deviceReader} from './device-speech.js'
export const bundledVoices=false

export function speechRenderer(token){
  return async fill=>{
    const response=await fetch('/runtime/spoken',{
      method:'POST',headers:{'X-Session':token,'Content-Type':'application/json'},
      body:JSON.stringify(fill)
    })
    if(response.status===204)return null
    if(!response.ok){
      const error=Error('Voice unavailable ('+response.status+')')
      // Only rejected queue entries are safe to resubmit.
      error.busy=response.status===429
      throw error
    }
    return response
  }
}
