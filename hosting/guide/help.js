const check=document.getElementById('check')
if(check){
  check.hidden=false
  check.onclick=()=>{
    const missing=[]
    if(!window.WebAssembly)missing.push('WebAssembly')
    if(!window.DecompressionStream)missing.push('DecompressionStream')
    const gl=document.createElement('canvas').getContext('webgl2')
    if(!gl)missing.push('WebGL 2')
    gl?.getExtension('WEBGL_lose_context')?.loseContext()
    check.nextElementSibling.textContent=missing.length?
      'Unavailable here — '+missing.join(', ')+'. Try updating your browser and enabling graphics acceleration.':
      'All three features are available. School performance will also depend on your memory and graphics hardware.'
  }
}
const filter=document.querySelector('.bindings input')
if(filter){
  filter.parentElement.hidden=false
  const rows=[...document.querySelectorAll('.bindings tbody tr')]
  filter.oninput=()=>{
    const words=filter.value.trim().toLowerCase().split(/\s+/)
    for(const row of rows)row.hidden=!words.every(w=>row.textContent.toLowerCase().includes(w))
    document.querySelector('.bindings [role=status]').hidden=rows.some(r=>!r.hidden)
  }
}
