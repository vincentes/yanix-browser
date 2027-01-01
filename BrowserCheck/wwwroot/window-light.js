import {fieldSampling} from './school-weather.js'

// The glazed bays in the school mesh repeat every six metres. Intersect
// either a sunlight ray or the floor's reflected view with that glazing.
// Height, sill and mullions are measured relative to each storey.
const aperture=`
  float throughWindow(vec3 p,vec3 ray,vec2 axis,float depth,float blur){
    float facing=dot(ray.xz,axis);
    if(facing<.04)return 0.;
    float travel=depth/facing;
    float h=p.y+ray.y*travel;
    float soft=blur+min(.18,travel*.021);
    if(h<1.07-soft||h>2.82+soft)return 0.;
    float side=abs(mod(dot(p.xz+ray.xz*travel,axis.yx),6.)-3.);
    float pane=(1.-smoothstep(1.8-soft,1.8+soft,side))*
      smoothstep(1.07-soft,1.07+soft,h)*(1.-smoothstep(2.82-soft,2.82+soft,h));
    float crossbar=1.-smoothstep(.065,.085+soft,abs(h-2.27));
    float upright=min(side,abs(side-.95)+step(2.27,h));
    float frame=max(crossbar,1.-smoothstep(.02,.045+soft,upright));
    return pane*(1.-frame*min(.9,.09/soft));
  }
`

const interior=`
  vec3 schoolPoint=(cameraPosition-vViewPosition*mat3(viewMatrix))*vec3(1.,1.,-1.);
  vec4 area=roomAt(schoolPoint);
  if(area.r>.005){
    vec3 n=normal*mat3(viewMatrix)*vec3(1.,1.,-1.);
    vec2 toward=area.ba*2.-1.;
    vec2 axis=abs(toward.x)>abs(toward.y)?vec2(sign(toward.x),0.):vec2(0.,sign(toward.y));
    float reach=area.g*smoothstep(.44,.96,length(toward));
    float facing=max(0.,dot(n.xz,axis));
    float late=campusSky.y;
    float cover=campusSky.x;
    float d=8.*(1.-area.g);
    vec3 local=vec3(schoolPoint.x,mod(schoolPoint.y+.3,4.)-.3,schoolPoint.z);
    vec3 bounce=mix(vec3(.8,.91,1.),vec3(1.,.7,.48),late);
    vec3 beam=mix(vec3(1.,.92,.78),vec3(1.,.48,.18),late);
    // Rooms beneath the roof lose the unoccluded part of the outdoor
    // directional light, even if the player has disabled shadow maps.
    vec3 lit=outgoingLight-.74*reflectedLight.directDiffuse;
    lit*=vec3(.8,.82,.88)+bounce*(.39+.31*facing)*reach*(1.-.24*cover);
    if(reach>.025){
      float sun=throughWindow(local,campusSun.xyz,axis,d,.06)*max(0.,dot(n,campusSun.xyz));
      lit+=diffuseColor.rgb*beam*(.67*campusSun.w*sun*reach);
      #ifdef POLISHED
        if(campusSky.z>.5&&n.y>.87&&abs(local.y)<.09){
          vec3 eye=normalize(schoolPoint-cameraPosition*vec3(1.,1.,-1.));
          float reflection=throughWindow(local,vec3(eye.x,-eye.y,eye.z),axis,d,.18);
          float angle=1.-abs(eye.y);
          lit+=bounce*reflection*reach*(.035+.12*angle*angle)*(1.-.34*cover);
        }
      #endif
    }
    outgoingLight=mix(outgoingLight,lit,area.r);
  }
`

const glass=`
  float grazing=1.-abs(dot(normalize(vViewPosition),normal));
  vec3 tint=mix(vec3(.65,.86,1.),vec3(1.,.63,.42),campusSky.y);
  outgoingLight=mix(outgoingLight,tint,(.05+.36*grazing*grazing)*(1.-.4*campusSky.x));
`

// Use the original world-space positions for the phase, including when
// several trees were merged into one streaming cell. Convert the sway
// back to object space so rotated or mirrored crowns lean together.
const leaves=`
  if(campusSky.z>.5){
    mat4 tree=modelMatrix;
    #ifdef USE_INSTANCING
      tree*=instanceMatrix;
    #endif
    vec3 world=(tree*vec4(transformed,1.)).xyz;
    float phase=dot(world,vec3(.53,.22,.32))+campusWind.z*1.48;
    float weight=.09*smoothstep(.65,4.2,world.y)*(.8+.36*sin(phase)+.14*sin(phase*3.1));
    vec3 displacement=weight*vec3(campusWind.x,0.,-campusWind.y);
    mat3 basis=mat3(tree);
    vec3 scale2=vec3(dot(basis[0],basis[0]),dot(basis[1],basis[1]),dot(basis[2],basis[2]));
    transformed+=(displacement*basis)/max(scale2,vec3(.00001));
  }
`

export function windowLight(weather){
  const applied=new WeakSet()
  return material=>{
    if(!material||applied.has(material)||!material.isMeshLambertMaterial&&!material.isMeshPhongMaterial)return
    applied.add(material)
    const name=material.name
    const leaf=name==='Optimized Leaf Material'
    const pane=material.userData.schoolWindow
    if(!leaf&&!pane&&(/hedge|bush|leaf|leaves|foliage|bark|sakura|grass/i.test(name)||material.transparent))return
    const polished=/floor|corridor|tile/i.test(name)
    const original=material.onBeforeCompile,key=material.customProgramCacheKey()
    material.customProgramCacheKey=()=>key+(leaf?'-sway':pane?'-glazing':polished?'-polished':'-interior')
    material.onBeforeCompile=function(shader,renderer){
      original.call(this,shader,renderer)
      Object.assign(shader.uniforms,weather.uniforms)
      if(leaf){
        shader.vertexShader='uniform vec4 campusWind,campusSky;\n'+
          shader.vertexShader.replace('#include <project_vertex>',leaves+'\n#include <project_vertex>')
        return
      }
      const prefix=pane?'':(polished?'#define POLISHED\n':'')+fieldSampling+aperture
      shader.fragmentShader='uniform vec4 campusSky,campusSun;\n'+prefix+
        shader.fragmentShader.replace('#include <opaque_fragment>',(pane?glass:interior)+'\n#include <opaque_fragment>')
    }
  }
}
