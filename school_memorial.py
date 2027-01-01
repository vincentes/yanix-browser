"""Extract the stage, framed portrait surfaces and flower vase for the morning assembly."""
import json
from pathlib import Path
import sys

from actors import Rig,components,ptr
from school_aftermath import Stage
from story_cast import attach_outfit


def build(path,script):
    world=Stage(path,12,mip_limit=512)
    scene=world.scene
    def transform(ref,source=scene):
        return source.objects[ref['m_PathID']].read().m_Component[0].component.path_id
    def props(rig,skip=()):
        def visit(t):
            obj=rig.read(t)
            parts=components(rig.source,obj)
            if 'MeshRenderer' in parts and 'MeshFilter' in parts:
                if rig.read(parts['MeshRenderer']).m_Enabled and rig.read(parts['MeshFilter']).m_Mesh.path_id:
                    rig.renderer(parts['MeshRenderer'])
            for child in obj.m_Children:
                n=child.path_id
                if n not in skip and rig.read(rig.read(n).m_GameObject.path_id).m_IsActive:visit(n)
        visit(rig.origin)
        return dict(**rig.describe(),noShadow=True)

    stage=Rig(world,scene,transform(script['m_GameObject']))
    portraits=transform(script['CanvasGroup'])
    world.out['portraitRoot']=stage.joint(portraits)
    world.out['stage']=props(stage,{portraits,transform(script['Headmaster']),transform(script['Counselor'])})
    frames=world.out['frames']=[]
    for frame,widget in zip(script['Canvases'][1:],script['Portraits'][1:]):
        rig=Rig(world,scene,transform(frame))
        plane=components(scene,scene.objects[widget['m_PathID']].read_typetree(wrap=True,check_read=False))['Transform']
        frames.append(dict(anchor=rig.joint(plane),model=props(rig)))

    # Use the same skeleton and replacement renderers as RiggedAccessoryAttacher.
    def outfit(rig,part,materials):
        attach_outfit(rig,[part])
        for b in rig.read(part).m_Bones:
            if b.path_id not in rig.ids:
                name=rig.read(rig.read(b.path_id).m_GameObject.path_id).m_Name
                if name=='PelvisRoot_New':rig.ids[b.path_id]=rig.joint(118864)
        renderer=rig.renderer(part)
        renderer['materials']=[world.out['materials'][world.material(ptr(dict(m_FileID=3,m_PathID=m)),scene)][:3] for m in materials]
    for old in (False,True):
        head=Rig(world,scene,268077)
        counselor=Rig(world,scene,268527)
        if old:
            outfit(head,271276,[84,86,85,86,79])
            outfit(counselor,271396,[70,69,71])
            counselor.renderer(235686)
        else:
            for mesh in (270402,270400,270401,270403,215718):head.renderer(mesh)
            outfit(counselor,271167,[62,63,64])
        clip=world.resolve(scene,head.animation.m_Animation).peek_name()
        # The standing clip uses the newer skeleton root name.
        head.paths.update({p.replace('PelvisRoot','PelvisRoot_New',1):i for p,i in head.paths.items()})
        head.bind_clips([clip])
        world.out['classic' if old else 'modern']=dict(head=head.describe(),pose=clip,counselor=counselor.describe())

    vase=script['FlowerVase']
    donor=world.resolve(scene,ptr(vase)).assets_file
    world.out['vase']=props(Rig(world,donor,transform(vase,donor)))
    return world.packet()


if __name__=='__main__':
    sys.stdout.buffer.write(build(Path(sys.argv[1]),json.load(sys.stdin)))
