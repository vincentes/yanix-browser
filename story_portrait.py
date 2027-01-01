"""The installed bedroom's portrait camera, actor and picture frame."""
from types import SimpleNamespace
import numpy as np
from actors import Rig
from world import matrix,flat


def basis(source,tid):
    pose=np.eye(4)
    while tid:
        node=source.objects[tid].read()
        pose=matrix(node)@pose
        tid=node.m_Father.path_id
    return flat(pose)


def prepare(world):
    source=world.scene if world.level==10 else world.load('level10')
    # ScreenshotTestScript uses this square orthographic camera and the male
    # character's idle pose. Render once in memory without writing a PNG.
    camera=source.objects[43071].read()
    rig=Rig(world,source,49794)
    for part in (49990,43167,43138,43141,43137,43140):rig.renderer(part)
    default=world.resolve(source,rig.animation.m_Animation).peek_name()
    rig.bind_clips([default])
    actor=dict(**rig.describe(),default=default,parent=basis(source,22172))
    petals=source.objects[45282].read().m_Materials[0]
    petal=world.out['materials'][world.material(petals,source)][:3]
    size=source.objects[38569].read().m_LocalScale
    sky=world.texture(source,SimpleNamespace(file_id=11,path_id=55))
    world.out['portrait']=dict(actor=actor,camera=basis(source,38570),size=camera.orthographic_size,
                              background=sky,petals=petal,spread=[size.x,size.y])


def frames(world,setup):
    prepare(world)
    if world.level==10:
        # The alternate Sunday frame carries the stock portrait texture.
        # It remains available until the live render has finished.
        ref=world.scene.objects[44969].read().m_Materials[0]
        frame=world.out['cast']['Shrine']['renderers'][3]
        frame['materials'][0]=world.out['materials'][world.material(ref)][:3]
        world.out['portrait']['frame']=['Shrine',3]
    elif world.level==60:
        frame=setup(1936)
        frame.renderer(2885)
        world.out['cast']['Frame']=dict(**frame.describe(),parent=basis(world.scene,2418),default='',exhibit=True)
        world.out['portrait']['frame']=['Frame',0]
