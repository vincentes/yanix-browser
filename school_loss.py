"""Read the school defeat camera and player motion timings from the installed build."""
from pathlib import Path

import UnityPy
from school_events import clip_duration

MOTIONS=('f02_heartBrokenFall_00','f02_heartBrokenLoop_00','f02_swingB_00','f02_readyToFight_00',
         'f02_snapRise_00','f02_snapIdle_00','f02_snapWalk_00','f02_snapKill_00',
         'f02_stareAtKnife_00','f02_suicide_00',
         *(f'f02_snapTwitch_{i:02d}' for i in range(6)),
         *(f'f02_snap{verb}A_00' for verb in ('Bash','Gouge','Impale','Snap','Stomp')))


def describe(root,level,records,libraries):
    def fields(name):
        return next(r['fields'] for r in records.values() if r['type']==name)
    from actors import xyzw
    from world import xyz
    anchors={}
    for controller, names in (('HeartbrokenCursorScript', ('SnapDestination','SnapFocus','SnapPOV')),
                              ('SnappedYandereScript', ('SnapAttackPivot','FinalSnapPOV','SuicidePOV'))):
        actor=fields(controller)
        for name in names:
            t=level.objects[actor[name]['m_PathID']].read()
            anchors[name]=[*xyz(t.m_LocalPosition),*xyzw(t.m_LocalRotation)]
    lens=level.objects[fields('HeartbrokenCursorScript')['HeartbrokenCamera']['m_PathID']].read()
    controller=level.objects[fields('YandereScript')['CharacterAnimation']['m_PathID']].read()
    animations={}
    for ref in controller.m_Animations:
        if not ref.path_id:continue
        target=level
        if ref.file_id:
            name=Path(level.externals[ref.file_id-1].path).name
            if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
            target=libraries[name]
        obj=target.objects[ref.path_id]
        name=obj.peek_name()
        if name in MOTIONS:
            animations[name]=clip_duration(obj)
            if len(animations)==len(MOTIONS):break
    return dict(fov=lens.field_of_view,near=lens.near_clip_plane,far=lens.far_clip_plane,
                mask=lens.m_CullingMask.m_Bits,clips=animations,snapAnchors=anchors)
