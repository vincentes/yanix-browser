"""Read the school defeat camera and player motion timings from the installed build."""
from pathlib import Path

import UnityPy
from school_events import clip_duration

MOTIONS=('f02_heartBrokenFall_00','f02_heartBrokenLoop_00','f02_swingB_00','f02_readyToFight_00')


def describe(root,level,records,libraries):
    def fields(name):
        return next(r['fields'] for r in records.values() if r['type']==name)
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
                mask=lens.m_CullingMask.m_Bits,clips=animations)
