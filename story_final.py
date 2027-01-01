"""Scenery and camera-specific rigs on the ending route."""
import numpy as np
from actors import Rig
from world import flat,matrix


def scales(world,setup):
    # The balance is on its own camera layer. All four moving transforms
    # have their own poses in the courtroom script.
    rig=setup(7969)
    for part in [9575,9559,9579,9572,9578,9564]:rig.renderer(part)
    ids={t:rig.joint(t) for t in (7969,8023,6177,6178)}
    world.out['cast']['Scales']=dict(**rig.describe(),parent=flat(np.eye(4)),default='',joints=ids,overlay=True)


def audience(world):
    # The back benches use anonymous shadow materials. Pose the uniformed
    # male skeleton from the same ending route with the room's sitting clip.
    source=world.scene
    rig=Rig(world,world.load('level52'),21245)
    body=rig.renderer(21360)
    ref=source.objects[11168].read().m_Materials[0]
    material=world.out['materials'][world.material(ref)][:3]
    body['materials']=[material]*len(body['groups'])
    rig.bones[0][2:]=[[0,0,0],[0,0,0,1],[1,1,1]]
    group=source.objects[4159].read()
    default=source.objects[11149].read().m_Animation
    clip=world.resolve(source,default).read()
    rig.clips[clip.m_Name]=rig.tracks(clip)
    for ref in group.m_Children:
        seat=source.objects[ref.path_id].read()
        go=source.objects[seat.m_GameObject.path_id].read()
        if not go.m_IsActive:continue
        if not any(source.objects[c.component.path_id].type.name=='Animation' for c in go.m_Component):continue
        parent=flat(matrix(group)@matrix(seat))
        world.out['cast'][f'Seat{ref.path_id}']=dict(**rig.describe(),parent=parent,
            default=clip.m_Name,seated=True,loops=[clip.m_Name])
