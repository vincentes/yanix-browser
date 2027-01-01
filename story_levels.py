"""Live binding points on the installed cinematic sets.

Only controller-facing transforms need to be mirrored in WebAssembly. Static
geometry and joint animation remain in the per-scene WebGL worker. All IDs
below are local to a level of the build checked by BrowserCheck.
"""
from pathlib import Path
import story_cast
import story_sequence
import story_street
import story_wardrobe

SETS={
    **story_cast.SETS,
    'StreetScene':28,
    'GenocideScene':31,
    'IntroScene':6, 'OsanaJokeScene':30, 'SuicideScene':33,
    'NewIntroScene':5, 'PhoneScene':7, 'OsanaWarningScene':8,
    'KokonaTutorialScene':49, 'WalkToSchoolScene':32,
}

# Animation component, followed by the enabled renderers for that outfit.
ACTORS={
    **story_cast.ACTORS,
    28:story_street.ACTORS,
    31:story_sequence.ACTORS,
    33:{'Mother':(3227,[3238,3130]),'SecondMother':(3231,[3254,3248]),'SecondDoor':(3234,[3138,3136])},
    5:{
        'Hands':(24407,[24768]),
        'Reflection':(24376,[24654,24728]),
        'Stalker':(24391,[24654,24728]),
        'FlashAyano1':(24403,[24709,24791,21678]),
        'FlashOsana1':(24398,[24689,24681]),
        'FlashAyano2':(24402,[24708,24792,21904]),
        'FlashOsana2':(24399,[24688,24680]),
        'FlashAyano3':(24401,[24710,24793,21222]),
        'FlashOsana3':(24400,[24687,24682]),
        'Corridor':(24392,[24648,24729]),
        'YoungMother':(24373,[24634,24771]),
        'YoungFather':(24369,[24627,22451]),
        'Mother':(24385,[24649,24772]),
        'Child':(24368,[24626,24625,24624,24623]),
        'Window':(24406,[24717,24731]),
        'Yandere':(24389,[24654,24728]),
        'Senpai':(24378,[24640,21739,21732,21733,21731,24635,22351]),
        'Osana':(24364,[24617,24714]),
        'OtherSenpai':(24360,[24613,21198,21205,21204,21206,22323]),
        'OtherOsana':(24366,[24622,24716]),
    },
    7:{'Osana':(505,[509,507])},
    8:{'Senpai':(1725,[1734,1478,1485,1484,1486,1480]),'Osana':(1726,[1735,1736])},
    49:{
        'KokonaAnim':(3410,[3417,3420,2690,2694]),
        'AyanoAnim':(3415,[3452,3426,2688,2692]),
        'Info':(3411,[3416,2689,2838]),
        'Senpai':(3413,[3450,2898,2891,2892,2890,3451,2870]),
    },
    32:{
        'Yandere':(7426,[7438,7553,6189,6190,6192,6193]),
        'Senpai':(7427,[7452,6664,6299,6305,6306,6307]),
        'RivalAnim':(7428,[7464,7539,6329,6330,6332,6333,7590,7595,6313,6437,7560]),
    },
}
# These subtrees are toggled or moved as units by the running scene.
BRANCHES={**story_cast.BRANCHES,28:[16610],31:[14641,12601,13958],6:[37,32,34],33:[1846,1850,2361],5:[11375,14920,15738,15962,16780,12067],32:[3693,4331],49:[1743]}
# Limit the environment to the relevant sets and the hallway itself.
HIDDEN={**story_cast.HIDDEN,32:[3081],5:[10728,10848,12136,14355,15727,16601,15232,17142,13444,15309,19808,19807,13709],8:[1265]}
EXTRA={31:[13798,13227,9013,9018,11686],32:[4326],33:[2568,3112],45:[700],10:[22016,34723,23718,23719],5:[14355],7:[263],49:[2139]}
CAMERAS={**story_cast.CAMERAS,28:story_street.SHOT_CAMERA,31:17987,6:39,30:808,33:3113,5:21045,7:497,8:1461,32:6162,49:2687}


def describe(path,index,level,bindings,libraries):
    from scene_data import UnityPy
    nodes={}
    animations={}
    def transform(tid):
        if not tid or tid in nodes:return
        t=level.objects[tid].read()
        go=t.m_GameObject.path_id
        g=level.objects[go].read()
        up=t.m_Father.path_id
        transform(up)
        p=t.m_LocalPosition
        q=t.m_LocalRotation
        scale=t.m_LocalScale
        nodes[tid]=[go,up,bool(g.m_IsActive),[p.x,p.y,p.z],[q.x,q.y,q.z,q.w],[scale.x,scale.y,scale.z]]
    def attach(component):
        comp=level.objects[component].read()
        go=level.objects[comp.m_GameObject.path_id].read()
        tid=go.m_Component[0].component.path_id
        transform(tid)
        return tid,comp
    # Some controllers query lengths before the WebGL stage has been built.
    timed={10:{'f02_endOfWeek_00'},32:{'f02_newWalk_00'},35:{'SenpaiMeet_1','AmaiMeet_3','AmaiShock_1','bakeryTalk_00'},
           49:{'Tutorial_Kokona_Intro'}}.get(index,())
    if index==28:timed=story_street.describe(bindings,transform)
    durations={}
    poses={}
    sampled=set()
    def clip(ref):
        if not ref.path_id:return ''
        lib=level
        if ref.file_id:
            key=Path(level.externals[ref.file_id-1].path).name
            if key not in libraries:libraries[key]=UnityPy.load(str(path/key)).file
            lib=libraries[key]
        obj=lib.objects[ref.path_id]
        name=obj.peek_name()
        if (index==46 or name in timed or index==35 and name in story_cast.HANDOVERS) and name not in sampled:
            sampled.add(name)
            c=obj.read()
            if index==35 and name in story_cast.HANDOVERS:story_cast.sample_handover(level,c,poses)
            durations[name]=max(k.curve.m_Curve[-1].time for group in (c.m_PositionCurves,c.m_RotationCurves,c.m_ScaleCurves) for k in group if k.curve.m_Curve)
        return name
    story_cast.references(index,level,bindings,transform)
    branches=BRANCHES.get(index,[])
    for tid in [*branches,*EXTRA.get(index,[])]:transform(tid)
    for key,(aid,_) in ACTORS.get(index,{}).items():
        tid,a=attach(aid)
        name=clip(a.m_Animation)
        if timed:
            for ref in a.m_Animations:
                if timed<=sampled:break
                clip(ref)
        animations[key]=[aid,tid,name,bool(a.m_PlayAutomatically)]
        if name in durations:animations[key].append(durations[name])
    shards=[]
    for joints in story_cast.JOINTS.get(index,{}).values():
        for tid in joints:transform(tid)
    if index==5:
        for child in level.objects[18755].read().m_Children:
            transform(child.path_id)
            shards.append(child.path_id)
        transform(15727)
    camera=CAMERAS.get(index)
    camera_node=attach(camera)[0] if camera else None
    info=dict(nodes=nodes,actors=animations,branches=branches,camera=camera,cameraNode=camera_node,shards=shards)
    if timed and durations:info['clipTimes']=durations
    if poses:info['handovers']=poses
    if index in story_wardrobe.SETTERS:info['wardrobe']=story_wardrobe.SETTERS[index]
    if index in story_wardrobe.COSTUMES:info['costumes']=story_wardrobe.COSTUMES[index]
    if index==31:
        info['sequences']=story_sequence.lengths(path,level,libraries)
        info['views']={'courtyard':{'camera':17993}}
    return info


def stage(world,setup,bake,branch,records):
    idx=world.level
    scene=world.scene
    story_wardrobe.prepare(world,records)
    if idx==35:world.bus=records
    def visibility(tid,value):
        world.visibility[scene.objects[tid].read().m_GameObject.path_id]=value
    for tid in BRANCHES.get(idx,[]):
        visibility(tid,True)
        branch(tid,tid)
    for tid in HIDDEN.get(idx,[]):visibility(tid,False)
    if idx==33:
        from story_legacy import prepare
        prepare(world)
    if idx==28:
        story_street.prepare(world,records,setup,bake,visibility)
    elif idx==31:
        story_sequence.stage(world,setup,bake,visibility)
    else:
        for key,(aid,parts) in ACTORS.get(idx,{}).items():
            story_cast.actor(world,setup,bake,key,aid,parts)
    if idx in (6,30,33):
        import story_legacy
        story_legacy.stage(world,records,visibility)
    if idx==46:
        from story_motion import actor
        actor(world,setup,'Camera',458,[])
    if idx==44:
        import story_final
        story_final.scales(world,setup)
        story_final.audience(world)
    if idx==37:
        from story_walk import gallery
        gallery(world,setup)
    if idx==10:
        from story_motion import weekend
        weekend(world,setup)
    if idx in (10,60):
        from story_portrait import frames
        frames(world,setup)
    if idx==32:
        rival=world.out['cast']['RivalAnim']
        rival['day']=[0,1,2,3,4,5]
        rival['classicDay']=[0,2,3,4,5,6,7,8,9,10]
    if idx==5:
        # The corridor stain is a legacy projector. There is no MeshRenderer
        # for it, so the static environment pass cannot pick it up.
        from world import matrix,flat
        projector=scene.objects[24408].read()
        material=world.resolve(scene,projector.m_Material)
        props=material.read().m_SavedProperties
        sheet=dict(props.m_TexEnvs)['_MainTex'].m_Texture
        tint=dict(props.m_Colors)['_TintColor']
        mount=scene.objects[15497].read()
        corridor=mount.m_Father.path_id
        world.out['corridorProjector']=dict(
            branch=corridor,world=flat(matrix(scene.objects[corridor].read())@matrix(mount)),
            texture=world.texture(material.assets_file,sheet),tint=[tint.r,tint.g,tint.b],
            fov=projector.m_FieldOfView,aspect=projector.m_AspectRatio,
            near=projector.m_NearClipPlane,far=projector.m_FarClipPlane)
        shards=world.out['shards']=[]
        for child in scene.objects[18755].read().m_Children:
            tid=child.path_id
            branch(tid,tid)
            shards.append(tid)
    import story_effects
    story_effects.prepare(world,branch)
    camera=CAMERAS.get(idx)
    if camera:
        c=scene.objects[camera].read()
        bg=c.m_BackGroundColor
        picture=world.out['picture']={'background':[bg.r,bg.g,bg.b],'fov':c.field_of_view}
        if idx==28:picture.update(near=c.near_clip_plane,far=c.far_clip_plane)
        if c.m_ClearFlags==1:
            settings=next(o.read() for o in scene.objects.values() if o.type.name=='RenderSettings')
            sky=world.resolve(scene,settings.m_SkyboxMaterial)
            if sky and sky.type.name=='Material':
                env=dict(sky.read().m_SavedProperties.m_TexEnvs)
                sides=['_'+side+'Tex' for side in ('Right','Left','Up','Down','Back','Front')]
                if all(side in env and env[side].m_Texture.path_id for side in sides):
                    world.mip_limit=512
                    picture['sky']=[world.texture(sky.assets_file,env[k].m_Texture) for k in sides]
            if settings.m_Fog and settings.m_FogMode==2:
                color=settings.m_FogColor
                picture['haze']=[color.r,color.g,color.b,settings.m_FogDensity]
            if settings.m_Fog and settings.m_FogMode==3 and settings.m_FogDensity>0:
                color=settings.m_FogColor
                picture['fog']=[[color.r,color.g,color.b],settings.m_FogDensity]
