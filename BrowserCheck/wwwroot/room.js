import * as T from './vendor/three.module.min.js'

// In-world website selector. Coordinates are the monitor's NGUI panel units.
export function monitor(world){
  if(!world.data.monitor)return
  const frame=new T.Group()
  frame.position.set(1.8225,1.2077,-2.590)
  frame.rotation.y=Math.PI
  frame.scale.setScalar(.0003837)
  function picture(i,x,y,w,h){
    const tex=world.source.texture(world.data.monitor[i],[1,1,0,0])
    const m=new T.MeshBasicMaterial({map:tex,transparent:true,depthWrite:false,side:T.DoubleSide})
    m.color.setRGB(1.07,1.07,1.07)
    const o=new T.Mesh(new T.PlaneGeometry(w,h),m)
    o.position.set(x,y,0)
    o.renderOrder=20+i
    frame.add(o)
  }
  picture(0,0,0,1817,962)
  picture(1,-300,250,384,384)
  picture(2,150,250,384,384)
  picture(3,-300,-204.5,384,384)
  picture(4,150,-204.5,381,387)
  const glow=new T.Mesh(new T.PlaneGeometry(4100,2960),new T.ShaderMaterial({
    transparent:true,depthWrite:false,blending:T.AdditiveBlending,side:T.DoubleSide,
    vertexShader:'varying vec2 p;void main(){p=uv*2.-1.;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
    fragmentShader:'varying vec2 p;void main(){float l=max(0.,1.-dot(p,p));gl_FragColor=vec4(.98,.76,.95,l*l*l*.055);}'
  }))
  glow.renderOrder=29
  glow.position.z=49
  frame.add(glow)
  world.root.add(frame)

}
export function roomLight(model,actor){
  // Home uses two broad point lights and a one-metre emitter at the display.
  // The legacy camera works in normalized range coordinates. Three's default
  // inverse-square law instead creates a hotspot at the floor emitter.
  const lights=T.ShaderChunk.lights_pars_begin
  const attenuation=lights.replace('float getDistanceAttenuation(',`
    float getDistanceAttenuation(float d,float range,float decay){
      float x=d/max(.1,range);
      float falloff=max(0.,1.-x*x);
      return falloff*falloff/(1.+25.*x*x);
    }
    float defaultAttenuation(`)
  const seen=new Set()
  for(const group of [model.root,actor.root]){
    const person=group===actor.root
    group.traverse(mesh=>{
      if(!mesh.isMesh)return
      for(const m of [mesh.material].flat()){
        if(!(m.isMeshLambertMaterial||m.isMeshPhongMaterial)||seen.has(m))continue
        seen.add(m)
        const original=m.onBeforeCompile
        const cache=m.customProgramCacheKey()
        m.onBeforeCompile=function(s,renderer){
          original.call(this,s,renderer)
          s.vertexShader='varying vec3 roomPoint;\n'+s.vertexShader.replace(
            '#include <project_vertex>',
            `#include <project_vertex>
            // mvPosition includes skinning and hardware-instanced placement.
            roomPoint=(vec4(mvPosition.xyz,0.)*viewMatrix).xyz+cameraPosition;`
          )
          // Recover the broad ceiling spot and blue floor fill in linear
          // light. Both fixtures sit just off their receiver planes, where
          // an unmodified point light contributes almost nothing at grazing
          // angles. Apply the fill only to the side facing the room.
          const bounce=person?
            `float height=smoothstep(.08,1.16,roomPoint.y);
             float up=dot(normal,viewMatrix[1].xyz);
             vec3 bounce=mix(vec3(.015,.018,.29),vec3(.105,.11,.24),height);
             bounce.b+=.13*height*(1.-smoothstep(.85,1.21,roomPoint.y));
             float wash=mix(.34,1.56,smoothstep(.02,.66,roomPoint.y))+.68*smoothstep(1.02,1.22,roomPoint.y);
             float lift=mix(1.,.56,smoothstep(.08,.57,up));
             outgoingLight=(outgoingLight+diffuseColor.rgb*bounce)*wash*lift;`:
            `float r2=dot(roomPoint.xz,roomPoint.xz);
             float up=dot(normal,viewMatrix[1].xyz);
             float ceiling=smoothstep(2.79,2.835,roomPoint.y)*max(-up,0.);
             float floorFill=(1.-smoothstep(.01,.32,roomPoint.y))*max(up,0.);
             float wall=1.-abs(up);
             float side=abs(dot(normal,viewMatrix[0].xyz));
             float raised=smoothstep(.08,1.8,roomPoint.y);
             float cool=1.-smoothstep(.5,2.85,abs(roomPoint.z));
             float pool=1.-smoothstep(1.0,8.0,r2);
             outgoingLight*=mix(.68,1.,raised);
             outgoingLight*=1.-floorFill*smoothstep(1.5,8.,r2)*.62;
             outgoingLight+=diffuseColor.rgb*(
               vec3(.046,.064,1.06)*pool*floorFill/(1.+.46*r2)+
               vec3(.074,.088,.13)*wall*side*raised*cool);
             outgoingLight+=vec3(.57,.51,.50)*ceiling/(1.+.13*r2+.019*r2*r2*r2);
             `
          s.fragmentShader='varying vec3 roomPoint;\n'+s.fragmentShader
            .replace('#include <lights_pars_begin>',attenuation)
            .replace('#include <opaque_fragment>',bounce+'\n#include <opaque_fragment>')
        }
        m.customProgramCacheKey=()=>cache+(person?'/roomActor':'/roomSurface')
        m.needsUpdate=true
      }
    })
  }
}
export function celEdges(rig){
  if(rig.style?.styled)return
  // Share the animated skeleton and mesh with an expanded reverse-face pass.
  const children=[]
  rig.root.traverse(mesh=>{
    if(!mesh.isSkinnedMesh)return
    const outline=mesh.clone(false)
    outline.material=mesh.material.map(material=>{
      const m=new T.MeshBasicMaterial({color:0x181323,side:T.BackSide,map:material.map,alphaTest:.4,visible:!material.transparent})
      m.onBeforeCompile=s=>{
        s.vertexShader=s.vertexShader.replace('#include <project_vertex>',
         'transformed += normalize(objectNormal)*0.003;\n#include <project_vertex>')
      }
      return m
    })
    outline.renderOrder=-1
    mesh.userData.edge=outline
    children.push([mesh.parent,outline])
  })
  children.forEach(([p,o])=>p.add(o))
}
