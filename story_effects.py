"""Installed cinematic particle modules and kitchen water materials."""
import numpy as np
from world import matrix,xyz

EMITTERS={
    5:[('bubbles',24980,24983),('blossoms',24981,24984),('stars',24982,24985)],
    15:[('kettle',7696,7701),('leftTea',7697,7702),('rightTea',7695,7700)],
    31:[('plaza',23101,23181)],
    52:[('tree',22160,22293)],
    60:[('steam',3884,3893),('boil',3885,3896),('splash',3891,3902)],
}


def span(record):
    value=record['scalar']
    return [record['minScalar'] if record['minMaxState']==3 else value,value]


def gradient(record):
    g=record['maxGradient']
    return [[g['atime'+str(i)]/65535,g['key'+str(i)]['a']] for i in range(g['m_NumAlphaKeys'])]


def material(world,renderer):
    source=world.scene.objects[renderer].read()
    ref=next(p for p in source.m_Materials if p.path_id)
    obj=world.resolve(world.scene,ref)
    props=obj.read().m_SavedProperties
    textures={k:world.texture(obj.assets_file,t.m_Texture) for k,t in props.m_TexEnvs if t.m_Texture.path_id}
    colors={k:[v.r,v.g,v.b,v.a] for k,v in props.m_Colors}
    return textures,dict(props.m_Floats),colors


def emitter(world,name,component,renderer):
    scene=world.scene
    pp=scene.objects[component].read_typetree()
    go=scene.objects[pp['m_GameObject']['m_PathID']].read()
    tid=go.m_Component[0].component.path_id
    transform=scene.objects[tid].read()
    m=np.eye(4)
    while tid:
        node=scene.objects[tid].read()
        m=matrix(node)@m
        tid=node.m_Father.path_id
    basis=m[:3,:3]
    scale=np.linalg.norm(basis,axis=0)
    rotation=basis/scale
    if pp['scalingMode']==1:
        scale=np.abs(xyz(transform.m_LocalScale))
        basis=rotation*scale
    if pp['scalingMode']==2:scale=np.ones(3)
    ini=pp['InitialModule']
    shape=pp['ShapeModule']
    velocity=pp['VelocityModule']
    drift=np.zeros((33,3))
    speeds=[]
    for i,axis in enumerate('xyz'):
        v=velocity[axis]
        if not velocity['enabled']:
            speeds.append([0,0])
        elif v['minMaxState']==1:
            # Curve velocity is integrated once to a displacement lookup,
            # relative to the particle's lifetime.
            samples=v['maxCurve']['m_Curve']
            values=np.interp(np.linspace(0,1,len(drift)),[k['time'] for k in samples],[k['value'] for k in samples])
            drift[1:,i]=np.cumsum((values[1:]+values[:-1])*.5)*v['scalar']/(len(drift)-1)
            speeds.append([0,0])
        else:speeds.append(span(v))
    spin=pp['RotationModule']
    tiles=pp['UVModule']
    tex,_,colors=material(world,renderer)
    result=dict(name=name,center=m[:3,3].tolist(),axes=basis.T.tolist(),type=shape['type'],
                box=[shape['m_Scale'][k] for k in 'xyz'],radius=shape['radius']['value'],
                max=ini['maxNumParticles'],rate=span(pp['EmissionModule']['rateOverTime']),
                size=span(ini['startSize']),scale=float(scale[0]),lifetime=span(ini['startLifetime']),
                start=span(ini['startRotation']),gravity=ini['gravityModifier']['scalar'],
                spin=span(spin['curve']) if spin['enabled'] else [0,0],velocity=speeds,
                warm=pp['prewarm'],texture=tex['_MainTex'],color=colors.get('_TintColor',[1,1,1,1]),
                alpha=gradient(pp['ColorModule']['gradient']))
    if shape['type']==4:
        result['cone']=[shape['angle'],*span(ini['startSpeed'])]
    if np.any(drift):result['drift']=drift.tolist()
    if tiles['enabled']:result['tiles']=[tiles['tilesX'],tiles['tilesY']]
    return result


def prepare(world,branch):
    if world.level not in EMITTERS:return
    world.out['emitters']=[emitter(world,*spec) for spec in EMITTERS[world.level]]
    if world.level==60:
        for tid in (2763,1434):branch(tid,tid)
        water,values,colors=material(world,3068)
        heat,distortion,_=material(world,2866)
        world.out['stove']=dict(water=2763,heat=1434,maps={**water,**heat},color=colors['_WaterColor'],
            waterSettings={k:values[k] for k in ('_BoilingSpeed','_BoilingScale','_Brightness','_BubblesAlpha',
                '_BubblesFrameCountX','_BubblesFrameCountY','_BubblesFrameRate','_DispAmount','_DispScale','_DispSpeed',
                '_DistortScale','_DistortSpeed','_DistortStrength','_FoamAlpha','_FoamNoiseScale','_FoamNoiseSpeed','_FoamWidth',
                '_FrameCountX','_FrameCountY','_FrameRate')},
            strength=distortion['_DistortionStrength'],speed=distortion['_Speed'])
