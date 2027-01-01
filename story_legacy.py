"""Fixed bindings for the legacy cinematic levels in the installed build."""
from pathlib import Path
import os
import stat


def selector(root):
    # Welcome and FunScript only distinguish a short menu token, empty input
    # or other non-empty input. Never forward arbitrary text to the browser.
    folder=Path(root)/'StreamingAssets'
    if folder.is_symlink():return None
    try:
        fd=os.open(folder/'Fun.txt',os.O_RDONLY|os.O_NOFOLLOW|os.O_NONBLOCK)
    except OSError:
        return None
    try:
        if not stat.S_ISREG(os.fstat(fd).st_mode):return None
        text=os.read(fd,7).decode('utf-8-sig',errors='replace')
    finally:
        os.close(fd)
    if text in ('',*(str(i) for i in range(11)),'69','666'):return text
    return 'other'


def prepare(world):
    # The first dress includes a body layer under its apron. Keep an opaque
    # dark underlayer and omit the separate body texture from the stage.
    slot=world.scene.objects[3238].read().m_Materials[0]
    world.materials[world.scene.name,slot.file_id,slot.path_id]=len(world.out['materials'])
    world.out['materials'].append([-1,[.19,.16,.23,1],[1,1,0,0],False])


def stage(world,records,visibility):
    if world.level==6:
        speeds=world.out['scroll']={}
        for item in records['IntroScene'].values():
            if item['type']!='ScrollingTexture':continue
            fields=item['fields']
            go=world.scene.objects[fields['m_GameObject']['m_PathID']].read()
            speeds[go.m_Component[0].component.path_id]=[fields['Offset'],fields['Speed']]
    if world.level==30:
        from actors import Rig
        from world import flat
        import numpy as np
        rig=Rig(world,world.scene,668)
        from story_cast import attach_outfit
        # Use the fully dressed uniform in the same level with the active
        # character's head, facial features, hair and animated armature.
        attach_outfit(rig,[819])
        for idx in (820,821,822,819,824):rig.renderer(idx)
        data=world.out['cast']['Joke']=dict(**rig.describe(),parent=flat(np.eye(4)),default='')
        joints=[]
        for entry in records['OsanaJokeScene'].values():
            if entry['type']!='ConstantRandomRotation':continue
            go=world.scene.objects[entry['fields']['m_GameObject']['m_PathID']].read()
            tid=go.m_Component[0].component.path_id
            if tid in rig.ids:joints.append(rig.ids[tid])
        data['rotation']=joints
    if world.level==33:
        # A fixed list of walls, entrances and two fully clothed reaction
        # performances. Only the active camera's room is drawn at a time.
        allowed={1842,1846,1843,1850,1851,1840,1848,1557,2696,2361,2568,
                 2389,2920,2600,2733,2799,2630,2576,2484,2284}
        for tid,obj in world.scene.objects.items():
            if obj.type.name=='Transform':visibility(tid,tid in allowed)
        world.out['altFov']=world.scene.objects[3115].read().field_of_view
