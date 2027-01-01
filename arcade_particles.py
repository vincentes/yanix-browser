"""Extract the particle emitters that accompany the installed arcade prefabs."""
from arcade import rgba


def number(x):
    return round(float(x),5)


def curve(data):
    if data.get("minMaxState")==1:
        points=data['maxCurve']['m_Curve']
        return [[number(k['time']),number(k['value']*data['scalar'])] for k in points]
    value=number(data['scalar'])
    if data.get("minMaxState")==3:
        return [number(data['minScalar']),value]
    return value


def gradient(data):
    if data.get("minMaxState")==1:
        keys=data['maxGradient']
        def stops(kind,count,channels):
            return [[number(keys[f'{kind}time{i}']/65535),
                *[number(keys[f'key{i}'][c]) for c in channels]] for i in range(count)]
        return [stops('c',keys['m_NumColorKeys'],'rgb'),stops('a',keys['m_NumAlphaKeys'],'a')]
    c=data['maxColor']
    return [[[0,*[number(c[k]) for k in 'rgb']]],[[0,number(c['a'])]]]


def appearance(world,source,link,cache):
    obj=world.resolve(source,link)
    if not obj:return
    key=(obj.assets_file.name,obj.path_id)
    if key in cache:return cache[key]
    material=obj.read()
    props=material.m_SavedProperties
    env=dict(props.m_TexEnvs)
    ref=env.get('_MainTex') or env.get('_BaseMap')
    if not ref or not ref.m_Texture.path_id:return
    index=world.texture(obj.assets_file,ref.m_Texture)
    if index<0:return
    colors=dict(props.m_Colors)
    tint=colors.get('_TintColor') or colors.get('_Color')
    multiplier=2 if '_TintColor' in colors else 1
    color=[v*multiplier for v in rgba(tint)] if tint else [1,1,1,1]
    shader=world.resolve(obj.assets_file,material.m_Shader)
    label=''
    if shader:
        shader_key=('shader',shader.assets_file.name,shader.path_id)
        if shader_key not in cache:cache[shader_key]=shader.read().m_ParsedForm.m_Name
        label=cache[shader_key]
    additive='Additive' in label or dict(props.m_Floats).get('_DstBlend')==1
    cache[key]=dict(map=index,tint=color,add=additive)
    return cache[key]


def emitter(world,source,obj,cache):
    ps=obj.read_typetree()
    init=ps['InitialModule']
    emit=ps['EmissionModule']
    if not emit['enabled']:return
    go=source.objects[ps['m_GameObject']['m_PathID']].read()
    renderer=None
    for entry in go.m_Component[1:]:
        comp=source.objects[entry.component.path_id]
        if comp.type.name=='ParticleSystemRenderer':
            renderer=comp.read()
            break
    if not renderer or not renderer.m_Enabled or not renderer.m_Materials:return
    texture=appearance(world,source,renderer.m_Materials[0],cache)
    if not texture:return
    info=dict(**texture,mode=renderer.m_RenderMode,stretch=number(renderer.m_LengthScale),
        limit=init['maxNumParticles'],loop=bool(ps['looping']),duration=number(ps['lengthInSec']),
        local=bool(ps['moveWithTransform']),speed=number(ps['simulationSpeed']),
        delay=curve(ps['startDelay']),rate=curve(emit['rateOverTime']),
        bursts=[[number(b['time']),curve(b['countCurve'])] for b in emit.get('m_Bursts',[])],
        life=curve(init['startLifetime']),size=curve(init['startSize']),
        velocity=curve(init['startSpeed']),spin=curve(init['startRotation']),
        gravity=curve(init['gravityModifier']),base=gradient(init['startColor']))
    shape=ps['ShapeModule']
    if shape['enabled']:
        info.update(shape=shape['type'],radius=number(shape['radius']['value']),angle=number(shape['angle']))
    if ps['SizeModule']['enabled']:info['grow']=curve(ps['SizeModule']['curve'])
    if ps['ColorModule']['enabled']:info['colors']=gradient(ps['ColorModule']['gradient'])
    if ps['RotationModule']['enabled']:info['rotate']=curve(ps['RotationModule']['curve'])
    uv=ps['UVModule']
    if uv['enabled']:info['tiles']=[uv['tilesX'],uv['tilesY'],uv['cycles']]
    return info


def particles(world,library):
    result=world.out['particles']={}
    cache={}
    for source in (world.scene,library):
        for idx,obj in source.objects.items():
            if obj.type.name!='ParticleSystem':continue
            data=emitter(world,source,obj,cache)
            if data:result[idx if source is library else -idx]=data
