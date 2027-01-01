"""Camera, actor and prop bindings for the courtyard sequence."""
from pathlib import Path

ACTORS={
    'Girl':(22500,[22593,18203,18205,18209,18208,22887,22871]),
    'Boy':(22508,[22632,18403,18375,18456,18486,19535]),
    'Book':(22503,[22590]),
    'Camera':(22511,[]),
}

def lengths(root,level,libraries):
    from scene_data import UnityPy
    durations={}
    for aid,_ in ACTORS.values():
        for ref in level.objects[aid].read().m_Animations:
            if not ref.path_id:continue
            lib=level
            if ref.file_id:
                name=Path(level.externals[ref.file_id-1].path).name
                if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
                lib=libraries[name]
            asset=lib.objects[ref.path_id]
            name=asset.peek_name()
            if 'genocide' not in name.lower() or aid==22511 and not name.endswith('V2'):continue
            clip=asset.read()
            duration=max((curve.curve.m_Curve[-1].time for group in (clip.m_PositionCurves,clip.m_RotationCurves,clip.m_ScaleCurves) for curve in group if curve.curve.m_Curve),default=0)
            durations[clip.m_Name]=duration
    return durations


def stage(world,setup,bake,visibility):
    scene=world.scene
    visibility(15050,True)
    # Restrict the other room to the building interior and the speaker UI.
    for tid in (11227,9157,12991,10479,9363,11001,17346):visibility(tid,False)
    from actors import components
    from world import matrix
    settings=next(o.read() for o in scene.objects.values() if o.type.name=='RenderSettings')
    if settings.m_AmbientMode==1:
        world.out['trilight']=[settings.m_AmbientIntensity]+[[v.r,v.g,v.b] for v in (
            settings.m_AmbientSkyColor,settings.m_AmbientEquatorColor,settings.m_AmbientGroundColor)]
    light=scene.objects[22498].read()
    lamp=scene.objects[components(scene,light)['Transform']].read()
    x,y,z=matrix(lamp)[:3,2].tolist()
    c=light.m_Color
    world.out['keyLight']=[[c.r,c.g,c.b],light.m_Intensity,[-x,-y,z]]
    book=components(scene,scene.objects[22503].read())['Transform']
    hand=scene.objects[book].read().m_Father.path_id
    for key,(aid,parts) in ACTORS.items():
        rig=setup(aid)
        clips=[world.resolve(scene,r).peek_name() for r in rig.animation.m_Animations if r.path_id]
        clip=next(c for c in clips if 'genocide' in c.lower() and (aid!=22511 or c.endswith('V2')))
        joints=[]
        if key=='Camera':joints=[13798,16012,14684]
        if key=='Boy':joints=[hand,10084,9013]
        if key=='Girl':joints=[9469,9018]
        for tid in joints:rig.joint(tid)
        bake(rig,key,parts,exclude=set(clips)-{clip},base=clip)
        info=world.out['cast'][key]
        if joints:info['joints']={tid:rig.ids[tid] for tid in joints}
        if key=='Camera':
            from story_curves import scalar
            info['fade']=scalar(rig,clip,'material._Alpha')
        if key=='Book':info['mount']=hand
        if key=='Girl':info['eras']=[5,6]


def subtitle(root,level,view,libraries,script_for,schema_for):
    # The modern overlay uses TextMeshPro. The chapter in 1989 switches to
    # the existing NGUI subtitle label when it activates the retro UI camera.
    from scene_data import UnityPy
    def fields(o):
        return o.read_typetree(nodes=schema_for(script_for(o)),check_read=True)
    label=fields(level.objects[23258])
    go=level.objects[label['m_GameObject']['m_PathID']].read()
    tr=level.objects[go.m_Component[0].component.path_id].read()
    margins=label['m_margin']
    font=label['m_fontAsset']
    fid=font['m_FileID']
    lib=Path(level.externals[fid-1].path).name
    if lib not in libraries:libraries[lib]=UnityPy.load(str(root/lib)).file
    asset=fields(libraries[lib].objects[font['m_PathID']])
    ref=asset['m_SourceFontFile']
    key=f"{fid}-{ref['m_PathID']}"
    if key not in view['fonts']:view['fonts'].append(key)
    view['sequenceCaption']=dict(width=-margins['x']-margins['z'],y=tr.m_AnchoredPosition.y,
        size=label['m_fontSize'],c=[label['m_fontColor'][k] for k in 'rgba'],font=key)
