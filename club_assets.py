"""Read the inactive stage objects switched on by ClubManagerScript."""

from pathlib import Path
import json,sys

from actors import Rig,outfit_renderer
from school import Coordinates,path_id
from world import World,flat


def outfits(world):
    # RiggedAccessoryAttacher finds these scene objects by name. Resolve the
    # installed models once and leave binding to the individual student rigs.
    wanted={"FemaleCookingApron","MaleCookingApron","PainterApron","PainterApronFemale",
            "LabcoatMale","LabcoatFemale","MaleWristWrappings","FemaleWristWrappings"}
    scene=world.scene
    result={}
    for obj in scene.objects.values():
        if obj.type.name!="GameObject":continue
        name=obj.peek_name()
        if name not in wanted:continue
        root=obj.read().m_Component[0].component.path_id
        rig=Rig(world,scene,root)
        renderer=outfit_renderer(rig,obj.path_id)
        if renderer:
            rig.renderer(renderer)
            result[name]=rig.describe()
        wanted.remove(name)
        if not wanted:break
    return result


def build(path,fields):
    world=World(path,12,mip_limit=512)
    scene=world.scene
    coords=Coordinates(scene)
    roles={}
    for key in ("Cake","GameScreens","Cultists"):
        values=fields[key]
        for index,ref in enumerate(values if isinstance(values,list) else [values]):
            game=path_id(ref)
            if not game:continue
            obj=scene.objects[game].read()
            links=[scene.objects[p.component.path_id] for p in obj.m_Component]
            transform=links[0].read()
            parent=transform.m_Father.path_id
            animation=next((i for i in links if i.type.name=="Animation"),None)
            clip=""
            if animation:
                rig=Rig(world,scene,animation.path_id)
                for child in transform.m_Children:
                    go=scene.objects[scene.objects[child.path_id].read().m_GameObject.path_id].read()
                    for part in go.m_Component:
                        i=part.component.path_id
                        if scene.objects[i].type.name=="SkinnedMeshRenderer":rig.renderer(i)
                motion=world.resolve(scene,rig.animation.m_Animation)
                if motion:
                    clip=motion.peek_name()
                    rig.clips[clip]=rig.tracks(motion.read())
            else:
                renderer=next(i for i in links if i.type.name=="MeshRenderer")
                rig=Rig(world,scene,renderer.path_id)
                rig.renderer(renderer.path_id)
            roles[key+str(index)]=dict(parent=flat(coords.transform(parent)),motion=clip,
                    rig=dict(**rig.describe(),noShadow=not bool(animation)))
    world.out["roles"]=roles
    world.out["outfits"]=outfits(world)
    return world


if __name__=="__main__":
    world=build(Path(sys.argv[1]),json.load(sys.stdin))
    sys.stdout.buffer.write(world.packet())
