import * as T from './vendor/three.module.min.js'

// The desk markings are nine original UI labels, five separately enabled
// groups. Their transforms are local to StudentManager's moving BullyGroup.
export function deskWriting(source,root){
  const data=source.data.desk
  const group=new T.Group(),fonts=new Map()
  let disposed=false,loading=false,mask=0
  group.visible=false
  root.add(group)
  async function bind(){
    loading=true
    await Promise.all(Object.entries(data.fonts).map(async([id,section])=>{
      const face=new FontFace('DeskWriting'+id,source.read(section))
      await face.load()
      if(disposed)return
      document.fonts.add(face)
      fonts.set(id,face)
    }))
    if(disposed)return
    for(const row of data.labels){
      const page=document.createElement('canvas')
      const g=page.getContext('2d')
      const pad=4,w=row.w+pad*2,h=row.h+pad*2
      page.width=w*2
      page.height=h*2
      g.setTransform(2,0,0,2,w,h)
      g.font=row.size+'px '+fonts.get(String(row.font[1])).family
      g.textAlign='center'
      g.textBaseline='middle'
      const [red,green,blue,alpha]=row.color
      g.fillStyle='rgba('+[255*red,255*green,255*blue,alpha].join(',')+')'
      const lines=row.text.split('\n')
      for(const [index,text] of lines.entries())
        g.fillText(text,0,(index-(lines.length-1)*.5)*row.size,row.w)
      const map=new T.CanvasTexture(page)
      map.colorSpace=T.SRGBColorSpace
      map.anisotropy=4
      const material=new T.MeshBasicMaterial({map,transparent:true,depthWrite:false,
        polygonOffset:true,polygonOffsetFactor:-1,polygonOffsetUnits:-1,side:T.DoubleSide,toneMapped:false})
      material.forceSinglePass=true
      const mesh=new T.Mesh(new T.PlaneGeometry(w,h),material)
      mesh.matrixAutoUpdate=false
      mesh.matrix.set(...row.matrix)
      mesh.userData.panel=1<<row.group
      mesh.visible=(mask&mesh.userData.panel)!==0
      group.add(mesh)
    }
  }
  function update(state){
    if(!data||!state){
      group.visible=false
      return
    }
    const [x,y,z,yaw]=state.at
    group.position.set(x,y,z)
    group.rotation.y=yaw
    group.visible=true
    if(state.mask!==mask){
      mask=state.mask
      for(const node of group.children)node.visible=(mask&node.userData.panel)!==0
    }
    if(!loading)bind().catch(e=>{if(!disposed)console.error('Desk font',e)})
  }
  return {update,dispose(){
    disposed=true
    for(const face of fonts.values())document.fonts.delete(face)
    fonts.clear()
  }}
}

