"""Local furniture that has independent transforms or a second camera pass."""
from types import SimpleNamespace

from actors import Rig
from story_motion import cabinet
from story_portrait import basis, frames
from world import flat, matrix, xyz


def ref(ptr):
    return SimpleNamespace(file_id=ptr['m_FileID'],path_id=ptr['m_PathID'])


def add_props(world,controllers,classic):
    source=world.scene
    cast=world.out["cast"]={}
    def controller(name):
        return next(entry["fields"] for entry in controllers["HomeScene"].values() if entry["type"]==name)
    def setup(tid):
        rig=Rig(world,source,tid)
        world.visibility[rig.animation.m_GameObject.path_id]=False
        return rig
    shrine=cabinet(world,setup)
    frame=cast['Shrine']
    script=controller('HomeSenpaiShrineScript')
    for key in ('Destinations','Targets'):
        frame[key]=[shrine.joint(p['m_PathID']) for p in script[key]]
    frame['parent']=basis(source,shrine.animation.m_Father.path_id)
    frames(world,setup)
    display=controller("HomeMangaScript")
    paths=[display["MysteryManga"],*display["MangaModels"]]
    node=source.objects[display["MangaParent"]["m_PathID"]].read()
    # HomeManga places each book a metre ahead of the camera, then turns
    # its parent by one step. Capture one independent hierarchy per title.
    volumes=[]
    for i,(p,meta) in enumerate(zip(paths,controllers["books"],strict=True)):
        obj=world.resolve(source,ref(p))
        library=obj.assets_file
        root=obj.read().m_Component[0].component.path_id
        rig=Rig(world,library,root)
        def bind(tid):
            transform=rig.read(tid)
            go=rig.read(transform.m_GameObject.path_id)
            for part in go.m_Component:
                ident=part.component.path_id
                if library.objects[ident].type.name!="MeshRenderer":continue
                covers=()
                if tid==root and classic and 0<i<=10:
                    covers=tuple(ref(pic) if pic['m_PathID'] else None for pic in meta["classic"])
                rig.renderer(ident,textures=covers)
            for child in transform.m_Children:bind(child.path_id)
        bind(root)
        volumes.append(dict(**rig.describe(),speed=meta["speed"]))
    camera=source.objects[43059].read()
    viewport=camera.m_NormalizedViewPortRect
    world.out["carousel"]=dict(volumes=volumes,center=xyz(node.m_LocalPosition),fov=camera.field_of_view,
                               viewport=[viewport.x,viewport.y,viewport.width,viewport.height])
