import * as T from './vendor/three.module.min.js'

// The installed LiquidPool material uses a noise map and two colors on a
// unit quad. Keep its outline in UV space as the scripted transform grows.
export function schoolPools(source,root,signal,call){
  const spec=source.data.pools
  const nodes=[]
  const square=new T.PlaneGeometry(1,1)
  const uv=[1,1,0,0]
  const color=rgba=>new T.Color().setRGB(...rgba.slice(0,3),T.SRGBColorSpace)
  const liquid=new T.ShaderMaterial({
    side:T.DoubleSide,transparent:true,depthWrite:false,
    uniforms:{
      noiseMap:{value:source.texture(spec.noise,uv)},
      tiling:{value:spec.scale},bias:{value:spec.bias},
      innerColor:{value:color(spec.inner)},outlineColor:{value:color(spec.outline)}
    },
    vertexShader:`
      varying vec2 poolUV;
      void main(){
        poolUV=uv;
        gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);
      }`,
    fragmentShader:`
      varying vec2 poolUV;
      uniform sampler2D noiseMap;
      uniform float tiling,bias;
      uniform vec3 innerColor,outlineColor;
      void main(){
        float ripple=texture2D(noiseMap,poolUV*tiling).r;
        float edge=length(poolUV-.5)+bias*(ripple-.32)*.10;
        float aa=max(.002,fwidth(edge)*.5);
        float alpha=1.-smoothstep(.43-aa,.43+aa,edge);
        if(alpha<.01)discard;
        vec3 tint=mix(innerColor,outlineColor,smoothstep(.408-aa,.408+aa,edge));
        gl_FragColor=vec4(tint,alpha);
        #include <colorspace_fragment>
      }`
  })
  const flower=new T.MeshBasicMaterial({map:source.texture(spec.flower,uv),
    side:T.DoubleSide,transparent:true,depthWrite:false,alphaTest:.02})
  const up=new T.Vector3(0,1,0)
  const prints=spec.prints.map(row=>{
    const ink=index=>new T.MeshBasicMaterial({map:source.texture(index,uv),side:T.DoubleSide,
      transparent:true,depthWrite:false,alphaTest:.02})
    return {shoe:ink(row.shoe),bare:ink(row.bare),offset:new T.Quaternion().fromArray(row.rotation)}
  })
  let items=[]
  signal.addEventListener('abort',()=>{
    for(const entry of Object.values(liquid.uniforms))if(entry.value?.isTexture)entry.value.dispose()
    liquid.dispose()
    flower.dispose()
    flower.map?.dispose()
    for(const pair of prints)for(const ink of [pair.shoe,pair.bare]){
      ink.map?.dispose()
      ink.dispose()
    }
    square.dispose()
  },{once:true})
  function update(list){
    items=list??[]
    for(let i=0;i<items.length;i++){
      const row=items[i]
      let mesh=nodes[i]
      if(!mesh){
        mesh=new T.Mesh(square,liquid)
        nodes.push(mesh)
        mesh.renderOrder=1
        root.add(mesh)
      }
      mesh.visible=true
      mesh.position.fromArray(row.at)
      if(row.foot){
        const print=prints[row.foot-1]
        mesh.scale.fromArray(row.scale)
        mesh.quaternion.setFromAxisAngle(up,row.turn*Math.PI/180).multiply(print.offset)
        mesh.material=row.flower?flower:row.bare?print.bare:print.shoe
      }else{
        mesh.scale.setScalar(row.size)
        mesh.rotation.set(Math.PI/2,row.turn*Math.PI/180,0,'YXZ')
        mesh.material=row.flower?flower:liquid
      }
    }
    for(let i=items.length;i<nodes.length;i++)nodes[i].visible=false
  }
  function touching(pos){
    const x=pos.x??pos[0],y=pos.y??pos[1],z=pos.z??pos[2]
    return items.some(({at,size,radius,foot})=>!foot&&Math.abs(y-at[1])<.3&&
      (x-at[0])**2+(z-at[2])**2<=(radius*size)**2)
  }
  function footfall(foot,yaw){
    if(foot.person)return false
    return call('SchoolFootfall',!!foot.left,foot.x,foot.y,foot.z,yaw)||touching(foot)
  }
  return {update,touching,footfall,get items(){return items}}
}
