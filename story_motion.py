"""Read Animator transforms for installed cameras and props.

Legacy Animation and Animator use different key representations. The
Animator's streamed keys hold cubic coefficients relative to their key
time. Sample them at the clip's own frame rate before binding to Three.
"""
import zlib

import numpy as np
from world import matrix,flat


def samples(clip):
    muscle=clip.m_MuscleClip
    content=muscle.m_Clip.data
    stream=content.m_StreamedClip
    dense=content.m_DenseClip
    count=stream.curveCount
    keys=[[] for _ in range(count)]
    words=np.asarray(stream.data,dtype='<u4')
    values=words.view('<f4')
    j=0
    while j<len(words):
        time=float(values[j])
        n=int(words[j+1])
        j+=2
        for _ in range(n):
            k=int(words[j])
            keys[k].append((time,*values[j+1:j+5]))
            j+=5
    start=muscle.m_StartTime
    stop=muscle.m_StopTime
    rate=clip.m_SampleRate
    times=np.linspace(start,stop,round((stop-start)*rate)+1)
    curves=[]
    for channel in keys:
        k=np.asarray(channel,dtype='f8')
        idx=np.searchsorted(k[:,0],times+1e-6,side='right')-1
        idx=np.clip(idx,0,len(k)-1)
        t,a,b,c,d=k[idx].T
        dt=np.where(t < -1e18,0,np.maximum(times-t,0))
        curves.append(((a*dt+b)*dt+c)*dt+d)
    if dense.m_CurveCount:
        v=np.asarray(dense.m_SampleArray).reshape(-1,dense.m_CurveCount)
        tt=dense.m_BeginTime+np.arange(len(v))/dense.m_SampleRate
        curves.extend(np.interp(times,tt,k) for k in v.T)
    if content.m_ConstantClip:
        curves.extend(np.full(len(times),k) for k in content.m_ConstantClip.data)
    return (times-start).astype('<f4'),np.asarray(curves,dtype='<f4').T


def euler_quaternions(degrees):
    # Unity eulers apply rotations about Z, then X, then Y.
    half=degrees*(np.pi/360)
    sx,sy,sz=np.sin(half).T
    cx,cy,cz=np.cos(half).T
    return np.stack([sx*cy*cz+cx*sy*sz,
                     cx*sy*cz-sx*cy*sz,
                     cx*cy*sz-sx*sy*cz,
                     cx*cy*cz+sx*sy*sz],axis=-1).astype('<f4')


def actor(world,setup,key,aid,parts,nested=()):
    rig=setup(aid)
    for r in parts:rig.renderer(r)
    def bind(animation):
        controller=world.resolve(world.scene,animation.m_Controller)
        return world.resolve(controller.assets_file,controller.read().m_AnimationClips[0]).read()
    clip=bind(rig.animation)
    tracks=[]
    def add(curves,prefix):
        times,values=samples(curves)
        offset=0
        paths={zlib.crc32(path[len(prefix):].lstrip('/').encode()):joint
               for path,joint in rig.paths.items() if path.startswith(prefix)}
        for binding in curves.m_ClipBindingConstant.genericBindings:
            # The animation also carries a lens key on a camera-less
            # parent. The child Camera retains its own serialized lens.
            if binding.typeID==25 or binding.typeID==20 and binding.attribute==zlib.crc32(b'field of view'):
                offset+=1
                continue
            if binding.typeID!=4 or binding.attribute not in (1,2,3,4):
                raise ValueError('Expected Transform key')
            field=['','position','quaternion','scale','quaternion'][binding.attribute]
            width=4 if binding.attribute==2 else 3
            seq=values[:,offset:offset+width]
            offset+=width
            if binding.path not in paths:continue
            if binding.attribute==4:seq=euler_quaternions(seq)
            if np.allclose(seq,seq[0],atol=1e-6):seq=seq[:1]
            tracks.append([paths[binding.path],field,world.add(times[:len(seq)].tobytes()),world.add(seq.tobytes())])
        if offset!=values.shape[1]:raise ValueError('Invalid Transform channels')
        return float(times[-1])
    length=add(clip,'')
    for animator,tid in nested:
        prefix=rig.bones[rig.joint(tid)][1]
        length=max(length,add(bind(rig.read(animator)),prefix))
    if not tracks:raise ValueError('Empty Transform clip')
    rig.clips[clip.m_Name]=[length,tracks]
    m=np.eye(4)
    node=rig.read(rig.origin)
    while node.m_Father.path_id:
        node=rig.read(node.m_Father.path_id)
        m=matrix(node)@m
    world.out['cast'][key]=dict(**rig.describe(),parent=flat(m),default=clip.m_Name,
        animator=True,joints={rig.origin:0},loops=[])
    return rig


def weekend(world,setup):
    actor(world,setup,'Camera',49727,[])
    actor(world,setup,'StaticPhone',49721,[44971,44974],[(49722,36217)])
    actor(world,setup,'Phone',49725,[43239,43238],[(49281,22639)])
    # The animators position the camera and both phones, but the original
    # bedroom controllers place the real shrine and open its two doors.
    cabinet(world,setup)


def cabinet(world,setup):
    shrine=setup(23716)
    parts=[43375,43376,43377,43082,43360,43119,43384,43579,43578,43077,43687,43132,43361,43354]
    for part in parts:shrine.renderer(part)
    light=shrine.read(49779)
    rgb=light.m_Color
    source=[shrine.joint(23602),[rgb.r,rgb.g,rgb.b],light.m_Intensity,light.m_Range]
    world.out['cast']['Shrine']=dict(**shrine.describe(),parent=flat(np.eye(4)),
        default='',exhibit=True,light=source,doors=[shrine.ids[23718],shrine.ids[23719]],
        items=[0,0,0,0,1,2,3,4,4,5,6,7,8,9])
    return shrine
