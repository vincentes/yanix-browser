import * as T from './vendor/three.module.min.js'

// The directional map only sees the roof or a tree crown. Add the part
// of ambient occlusion that a front-facing depth image cannot see under
// shoes and tables. Use their live ankle joints and original submesh
// bounds. All receivers share one dynamic draw, with no shadow textures.
export function floorOcclusion(scene,model){
  const capacity=768
  const geometry=new T.InstancedBufferGeometry().copy(new T.PlaneGeometry(2,2))
  function attribute(name){
    const a=new T.InstancedBufferAttribute(new Float32Array(capacity*4),4)
    a.setUsage(T.DynamicDrawUsage)
    geometry.setAttribute(name,a)
    return a
  }
  const centers=attribute('centerOpacity'),shape=attribute('axes')
  const material=new T.ShaderMaterial({
    transparent:true,depthWrite:false,side:T.DoubleSide,forceSinglePass:true,
    vertexShader:`
      attribute vec4 centerOpacity,axes;
      varying vec3 stamp;
      void main(){
        vec2 delta=position.xy*axes.xy;
        vec2 offset=mat2(axes.zw, -axes.w,axes.z)*delta;
        vec3 p=centerOpacity.xyz+vec3(offset.x,.006,offset.y);
        gl_Position=projectionMatrix*viewMatrix*vec4(p,1.);
        stamp=vec3(position.xy,centerOpacity.w);
      }`,
    fragmentShader:`
      varying vec3 stamp;
      void main(){
        float falloff=max(0.,1.-dot(stamp.xy,stamp.xy));
        gl_FragColor=vec4(.008,.008,.015,falloff*falloff*falloff*stamp.z);
      }`,
  })
  const mesh=new T.Mesh(geometry,material)
  mesh.frustumCulled=false
  mesh.renderOrder=-2
  mesh.visible=false
  scene.add(mesh)
  const furniture=model.data.furniture?model.source.read(model.data.furniture,Float32Array):[]
  const ankles=new WeakMap(),point=new T.Vector3()
  let total=0
  function add(x,y,z,w,d,alpha,cos=1,sin=0){
    if(total===capacity||alpha<.003)return
    centers.setXYZW(total,x,y,z,alpha)
    shape.setXYZW(total,w,d,cos,sin)
    total++
  }
  function joints(rig,student){
    if(!ankles.has(rig)){
      const pair=['LeftFoot','RightFoot'].map(name=>student?
        rig.bones[student.proto.bones.findIndex(b=>b[1].endsWith('/'+name))]:rig.joint?.(name))
      ankles.set(rig,pair)
    }
    return ankles.get(rig)
  }
  const fade=r=>1-T.MathUtils.smoothstep(r,9*9,16*16)
  function actor(rig,student,pos){
    if(!rig?.root)return
    for(let node=rig.root;node;node=node.parent)if(!node.visible)return
    const {x,y,z}=rig.root.position
    const strength=fade((x-pos.x)**2+(z-pos.z)**2)
    if(!strength||Math.abs(y-pos.y)>2)return
    const pair=joints(rig,student)
    if(!student?.fallen)add(x,y,-z,.61,.61,.175*strength)
    for(let i=0;i<pair.length;i++){
      const bone=pair[i]
      if(!bone)continue
      // SchoolScene's two FootprintSpawner child transforms sit just
      // forward of the heels. The reflected parent is in matrixWorld.
      point.set(i?-.007:.007,-.07,.06).applyMatrix4(bone.matrixWorld)
      const weight=1-T.MathUtils.smoothstep(point.y-y,.01,.34)
      if(!weight||Math.abs(point.x-x)>2||Math.abs(point.z+z)>2)continue
      const m=bone.matrixWorld.elements
      const length=Math.max(.01,Math.hypot(m[8],m[10]))
      add(point.x,y,point.z,.19,.32,.37*weight*strength,m[10]/length,-m[8]/length)
    }
  }
  function update(pos,hero,crowd,enabled){
    if(!enabled){mesh.visible=false;return}
    total=0
    actor(hero,null,pos)
    if(crowd)for(const p of crowd.people)actor(p.rig,p,pos)
    for(let i=0;i<furniture.length;i+=6){
      const y=furniture[i+1]
      if(Math.abs(pos.y-y)>2)continue
      const era=furniture[i+5]
      if(era&&era!==model.era&&!(era===3&&model.sale))continue
      const x=furniture[i],z=furniture[i+2]
      const opacity=fade((x-pos.x)**2+(z-pos.z)**2)
      if(!opacity)continue
      const w=furniture[i+3],d=furniture[i+4]
      add(x,y,-z,w*1.35+.22,d*1.35+.22,.25*opacity)
    }
    if(!total){mesh.visible=false;return}
    for(const attr of [centers,shape]){
      attr.clearUpdateRanges()
      attr.addUpdateRange(0,total*4)
      attr.needsUpdate=true
    }
    geometry.instanceCount=total
    mesh.visible=total>0
  }
  function dispose(){
    mesh.removeFromParent()
    geometry.dispose()
    material.dispose()
  }
  return {update,dispose}
}
