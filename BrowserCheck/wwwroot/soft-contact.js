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
  let total=0,detailed=false,casts=false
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
    if(!student?.fallen){
      add(x,y,-z,.61,.61,.185*strength)
      const weather=model.weather
      const sun=weather?.sun
      if(sun){
        // Blend a short penumbra into the ambient shadow under a tree.
        // Never project a second silhouette through the roof.
        const reach=Math.hypot(sun.x,sun.z)
        const exposure=sun.w*(1-weather.cover(x,y,z))
        if(reach>.02&&exposure>.02){
          const shift=casts?.26:.45
          add(x-shift*sun.x,y,-z+shift*sun.z,.42,.54+shift*reach,
            (casts?.11:.22)*strength*exposure*reach,sun.z/reach,sun.x/reach)
        }
      }
    }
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
      const c=m[10]/length,s=-m[8]/length
      add(point.x,y,point.z,.195,.33,.34*weight*strength,c,s)
      if(detailed)add(point.x,y,point.z,.107,.21,.32*weight*weight*strength,c,s)
    }
  }
  function update(pos,hero,crowd,enabled,shadows=true){
    if(!enabled){mesh.visible=false;return}
    total=0
    casts=shadows
    detailed=model.weather?.sky.z===1
    actor(hero,null,pos)
    if(crowd)for(const p of crowd.people)actor(p.rig,p,pos)
    // Draw broad furniture shadows first. Only spend remaining instances
    // on the leg contacts of nearby desks and chairs.
    const first=total
    for(let i=0;i<furniture.length;i+=6){
      const y=furniture[i+1]
      if(Math.abs(pos.y-y)>2)continue
      const era=furniture[i+5]
      if(era&&era!==model.era&&!(era===3&&model.sale))continue
      const x=furniture[i],z=furniture[i+2]
      const opacity=fade((x-pos.x)**2+(z-pos.z)**2)
      if(!opacity)continue
      const w=furniture[i+3],d=furniture[i+4]
      add(x,y,-z,w*1.35+.22,d*1.35+.22,.29*opacity)
    }
    if(detailed){
      const end=total
      for(let i=first;i<end&&total<=capacity-4;i++){
        const x=centers.getX(i),y=centers.getY(i),z=centers.getZ(i)
        const strength=1-T.MathUtils.smoothstep((x-pos.x)**2+(z+pos.z)**2,5*5,9*9)
        if(!strength)continue
        const w=(shape.getX(i)-.22)/1.35,d=(shape.getY(i)-.22)/1.35
        // ClassroomDeskNew combines desk and chair geometry. Their foot
        // spans differ from their tabletop / seat bounds.
        const desk=Math.abs(w-.243)<.002&&Math.abs(d-.365)<.002
        if(!desk&&(Math.abs(w-.224)>.002||Math.abs(d-.205)>.002))continue
        const dx=.212,dz=desk?.304:.184
        for(let a=-1;a<=1;a+=2)for(let b=-1;b<=1;b+=2){
          add(x+a*dx,y,z+b*dz,.135,.135,.42*strength)
        }
      }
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
