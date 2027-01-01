import * as T from './vendor/three.module.min.js'

// HighlightingRenderer in the school uses a full-size silhouette and two
// diagonal blur passes at quarter resolution. The outer fringe is composited
// with the graded camera image, leaving the original interior visible.
export function visionMask(level,camera,settings){
  const shape=new T.WebGLRenderTarget(1,1)
  const blur=[0,1].map(()=>new T.WebGLRenderTarget(1,1,{depthBuffer:false}))
  const screen=new T.OrthographicCamera(-1,1,1,-1,0,1)
  const uniforms={image:{value:null},offset:{value:new T.Vector2()}}
  const filter=new T.ShaderMaterial({
    uniforms,depthTest:false,depthWrite:false,
    vertexShader:`varying vec2 v;
      void main(){v=uv;gl_Position=vec4(position.xy,0.,1.);}`,
    fragmentShader:`uniform sampler2D image;uniform vec2 offset;varying vec2 v;
      void main(){
        vec2 other=vec2(offset.x,-offset.y);
        gl_FragColor=.3*(texture2D(image,v+offset)+texture2D(image,v-offset)
                          +texture2D(image,v+other)+texture2D(image,v-other));
      }`
  })
  const quad=new T.Mesh(new T.PlaneGeometry(2,2),filter)
  quad.frustumCulled=false
  const stage=new T.Scene()
  stage.add(quad)
  const swatches=new Map(),saved=new Map(),clear=new T.Color()
  const palette=settings.grid.vision??{}
  function brush(tint){
    if(!swatches.has(tint)){
      const m=new T.MeshBasicMaterial({color:tint,side:T.DoubleSide,fog:false,toneMapped:false})
      swatches.set(tint,m)
    }
    return swatches.get(tint)
  }
  function mark(obj,tint){
    if(!obj.isMesh||!obj.visible||saved.has(obj))return
    const material=obj.material
    if(Array.isArray(material)?!material.some(m=>m.visible):!material.visible)return
    saved.set(obj,[material,obj.layers.mask])
    obj.material=brush(tint)
    obj.layers.enable(30)
  }
  function draw(renderer,w,h,actor,people,state){
    const hidden=[]
    const layers=camera.layers.mask,target=renderer.getRenderTarget()
    const sky=level.background,shadow=renderer.shadowMap.enabled
    const alpha=renderer.getClearAlpha()
    renderer.getClearColor(clear)
    try{
      for(const mesh of actor.meshes)mark(mesh,0)
      for(const person of people){
        const color=state.colors[person.info.id]
        if(color==null||!person.rig||person.finished&&!person.fallen)continue
        const rig=person.rig
        if(!rig.root.visible){
          // A tracked student may have been culled by the campus camera.
          // Show them just for this silhouette, then restore the cull state.
          hidden.push(rig.root)
          rig.root.visible=true
        }
        for(const mesh of rig.meshes)mark(mesh,color)
      }
      level.traverseVisible(obj=>{
        const {visionColor,visionId,visionProp}=obj.userData
        const color=visionColor??palette[visionId]
        if(color!=null)mark(obj,color)
        if(visionProp){
          const evidence=state.evidence.includes(visionProp)
          const original=settings.props[visionProp].ids.map(id=>palette[id]).find(c=>c!=null)
          const tint=obj.parent.isBone?0:evidence?0xff8000:original??0x00ffff
          for(const child of obj.children)mark(child,tint)
        }
      })
      camera.layers.set(30)
      level.background=null
      renderer.shadowMap.enabled=false
      renderer.setClearColor(0,0)
      shape.setSize(w,h)
      renderer.setRenderTarget(shape)
      renderer.render(level,camera)
      for(let i=0;i<blur.length;i++){
        const out=blur[i],d=.65+i*.25
        out.setSize(Math.max(1,w>>2),Math.max(1,h>>2))
        uniforms.image.value=i?blur[i-1].texture:shape.texture
        uniforms.offset.value.set(d/out.width,d/out.height)
        renderer.setRenderTarget(out)
        renderer.render(stage,screen)
      }
      return {shape:shape.texture,blur:blur[1].texture}
    }finally{
      for(const [obj,[material,mask]] of saved){
        obj.material=material
        obj.layers.mask=mask
      }
      saved.clear()
      for(const node of hidden)node.visible=false
      camera.layers.mask=layers
      level.background=sky
      renderer.shadowMap.enabled=shadow
      renderer.setClearColor(clear,alpha)
      renderer.setRenderTarget(target)
    }
  }
  function dispose(){
    for(const m of swatches.values())m.dispose()
    for(const target of [shape,...blur])target.dispose()
    quad.geometry.dispose()
    filter.dispose()
  }
  return {draw,dispose}
}
