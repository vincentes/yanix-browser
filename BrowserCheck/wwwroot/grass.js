import * as T from './vendor/three.module.min.js'

// The desktop shader tessellates invisible emitter meshes. WebGL has no
// tessellation stage, so distribute instances directly on those triangles.
// Buckets provide stable LOD and allow whole patches to leave the frustum.
const tile=8,density=48
const srgb=rgb=>new T.Color().setRGB(...rgb,T.SRGBColorSpace)
function grassSurface(settings,source,breeze){
  const {colors,wind,lod,maps}=settings
  const noise=maps?.wind>=0?source.texture(maps.wind,[1,1,0,0])?.clone():null
  if(noise){noise.colorSpace=T.NoColorSpace;noise.needsUpdate=true}
  const material=new T.MeshLambertMaterial({side:T.DoubleSide,vertexColors:true})
  const clock={value:0}
  material.name="Grass blades"
  material.onBeforeCompile=shader=>{
    Object.assign(shader.uniforms,{
      bladeTime:clock,breeze:{value:breeze},windField:{value:noise},wind:{value:new T.Vector4(...wind)},
      range:{value:new T.Vector2(...lod)}
    })
    shader.vertexShader=`
      attribute vec4 blade;
      attribute vec4 shape;
      uniform float bladeTime;
      uniform sampler2D windField;
      uniform vec4 wind,breeze;
      uniform vec2 range;
    `+shader.vertexShader.replace('#include <begin_vertex>',`
      vec2 world=(modelMatrix*vec4(blade.xyz,1.)).xz;
      float d=distance(cameraPosition.xz,world);
      float fade=1.-smoothstep(range.x,range.x+range.y,d);
      vec2 along=vec2(cos(blade.w),sin(blade.w));
      vec2 across=vec2(-along.y,along.x);
      float t=position.y;
      vec2 field=world*.071+wind.xz*bladeTime;
      float ripple=sin(world.x*.42+world.y*.64+bladeTime*1.95+shape.w);
      float gust=${noise?'2.*texture2D(windField,field).r-1.':'sin(field.x*9.+field.y*13.)'};
      vec2 lean=across*shape.z+vec2(.91,.42)*wind.w*(gust+.18*ripple)+breeze.xy*(.28+.1*gust);
      vec3 transformed=blade.xyz;
      transformed.xz+=along*shape.x*position.x+lean*(t*t*shape.y*fade);
      transformed.y+=shape.y*t*fade;
    `)
    // The two sides of a thin leaf receive the same sky contribution.
    shader.fragmentShader=shader.fragmentShader.replace('#include <normal_fragment_begin>',
      '#include <normal_fragment_begin>\nnormal *= faceDirection;')
  }
  material.customProgramCacheKey=()=>noise?'field-wind':'field'
  const bottom=srgb(colors[0]),top=srgb(colors[1]),middle=bottom.clone().lerp(top,.58)
  const tint=[bottom,bottom,middle,middle,top].flatMap(c=>c.toArray())
  return {material,tint,clock,dispose(){material.dispose();noise?.dispose()}}
}

function sample(obj,settings){
  const patches=new Map()
  const [height,dh,width,dw,bend]=settings.blade
  const p=obj.geometry.attributes.position,index=obj.geometry.index
  const a=new T.Vector3(),b=new T.Vector3(),c=new T.Vector3()
  const matrix=new T.Matrix4()
  if(obj.matrixAutoUpdate)obj.updateMatrix()
  for(let instance=0;instance<(obj.isInstancedMesh?obj.count:1);instance++){
    if(obj.isInstancedMesh){obj.getMatrixAt(instance,matrix);matrix.premultiply(obj.matrix)}
    else matrix.copy(obj.matrix)
    for(let i=0;i<index.count;i+=3){
      a.fromBufferAttribute(p,index.getX(i)).applyMatrix4(matrix)
      b.fromBufferAttribute(p,index.getX(i+1)).applyMatrix4(matrix).sub(a)
      c.fromBufferAttribute(p,index.getX(i+2)).applyMatrix4(matrix).sub(a)
      const area=.5*Math.abs(b.x*c.z-b.z*c.x)
      if(area<.001)continue
      let seed=Math.imul(914357,(a.x*311+b.z*97)|0)^Math.imul(964351,(a.z*311+c.x*97)|0)
      const random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
      const count=Math.floor(area*density+random())
      for(let k=0;k<count;k++){
        let u=random(),v=random()
        if(u+v>1){u=1-u;v=1-v}
        const x=a.x+b.x*u+c.x*v,y=a.y+b.y*u+c.y*v,z=a.z+b.z*u+c.z*v
        const key=Math.floor(x/tile)*4096+Math.floor(z/tile)
        let q=patches.get(key)
        if(!q){
          q={rows:[],x:(Math.floor(x/tile)+.5)*tile,z:(Math.floor(z/tile)+.5)*tile,y}
          patches.set(key,q)
        }
        q.rows.push(x,y,z,random()*2*Math.PI,width+dw*random(),
          height+(random()*2-1)*dh,(random()*2-1)*bend,random()*1.9)
      }
    }
  }
  return [...patches.values()]
}

function patchMesh(q,surface){
  const geometry=new T.InstancedBufferGeometry()
  geometry.setAttribute('position',new T.Float32BufferAttribute([
    -1,0,0,1,0,0,-.65,.58,0,.65,.58,0,0,1,0],3))
  geometry.setAttribute('normal',new T.Float32BufferAttribute(Array(5).fill([0,1,0]).flat(),3))
  geometry.setAttribute('color',new T.Float32BufferAttribute(surface.tint,3))
  geometry.setIndex([0,1,2,2,1,3,2,3,4])
  const data=new T.InstancedInterleavedBuffer(new Float32Array(q.rows),8)
  geometry.setAttribute('blade',new T.InterleavedBufferAttribute(data,4,0))
  geometry.setAttribute('shape',new T.InterleavedBufferAttribute(data,4,4))
  geometry.instanceCount=q.rows.length/8
  geometry.boundingSphere=new T.Sphere(new T.Vector3(q.x,q.y,q.z),tile*.76)
  const mesh=new T.Mesh(geometry,surface.material)
  mesh.name='Grass patch'
  mesh.receiveShadow=true
  mesh.matrixAutoUpdate=false
  return mesh
}

export function meadow(source,prefs,breeze=new T.Vector4()){
  const plots=new Map()
  let surface
  function add(mesh){plots.set(mesh,null)}
  function remove(mesh){
    const field=plots.get(mesh)
    for(const patch of field??[]){
      patch.mesh.removeFromParent()
      patch.mesh.geometry.dispose()
    }
    plots.delete(mesh)
  }
  function update(pos,time){
    const enabled=!!prefs.ToggleGrass
    if(!enabled&&!surface)return 0
    let count=0
    for(const [mesh,existing] of plots){
      const settings=mesh.material.userData.grass
      if(!enabled&&!existing)continue
      if(!surface)surface=grassSurface(settings,source,breeze)
      let field=existing
      if(!field){
        field=sample(mesh,settings)
        for(const patch of field){
          patch.mesh=patchMesh(patch,surface)
          patch.count=patch.rows.length/8
          patch.rows=null
          mesh.parent.add(patch.mesh)
        }
        plots.set(mesh,field)
      }
      const [near,ramp]=settings.lod
      for(const patch of field){
        const d=Math.hypot(pos.x-patch.x,pos.z-patch.z)
        const visible=enabled&&d<near+ramp+tile*.73&&Math.abs(patch.y-pos.y)<11
        patch.mesh.visible=visible
        if(!visible)continue
        const lod=d<near+tile*.5?1:d<near+ramp*.7?.53:.24
        patch.mesh.geometry.instanceCount=Math.ceil(patch.count*lod)
        count+=patch.mesh.geometry.instanceCount
      }
    }
    if(surface)surface.clock.value=time
    return count
  }
  function dispose(){
    for(const mesh of plots.keys())remove(mesh)
    surface?.dispose()
  }
  return {add,remove,update,dispose}
}

