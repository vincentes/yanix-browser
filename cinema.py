"""Read a set of linked legacy animation tracks on demand, without an asset cache on disk."""

from pathlib import Path
import sys,json
from actors import World, Rig, controller, components, xyz


class Paths(dict):
    def get(self, key, default=None):
        return self.setdefault(key,len(self))

class Library:
    def __init__(self,world,source,animation):
        self.world=world
        self.paths=Paths()
        self.bones={}
        self.clips={}
        self.animation=source.objects[animation].read()
        self.source=source
    def tracks(self,clip):
        for channel in [clip.m_RotationCurves,clip.m_PositionCurves,clip.m_ScaleCurves]:
            for curve in channel:
                self.bones[self.paths.get(curve.path)]=[None,curve.path,(0,0,0),(0,0,0,1),(1,1,1)]
        return Rig.tracks(self,clip)
    def collect(self,names):
        Rig.bind_clips(self,names,strict=False)
        return {"paths":list(self.paths),"clips":self.clips}

def courtyard(w,manager,source,student):
    # The manager disables the campus blossom emitter and enables its own
    # local-space system, two canopy meshes and the rival's tear renderers.
    scene=w.scene
    root=scene.objects[manager["m_GameObject"]["m_PathID"]].read().m_Component[0].component.path_id
    tree=Rig(w,scene,root)
    for renderer in (231951,231926):
        tree.renderer(renderer)
    w.out['canopy']=dict(**tree.describe(),noShadow=True)
    system=scene.objects[272323].read()
    renderer=scene.objects[272917].read()
    w.out['blossom']=w.out["materials"][w.material(renderer.m_Materials[0])][0]
    def span(v):
        return [v.minScalar if v.minMaxState==3 else v.scalar,v.scalar]
    origin=scene.objects[components(scene,system)["Transform"]].read()
    w.out['petals']=dict(origin=xyz(origin.m_LocalPosition),box=xyz(system.ShapeModule.m_Scale),
        duration=span(system.InitialModule.startLifetime),size=span(system.InitialModule.startSize),
        rate=system.EmissionModule.rateOverTime.scalar,velocity=[span(getattr(system.VelocityModule,k)) for k in "xyz"])
    face=Rig(w,source,student["CharacterAnimation"]["m_PathID"])
    for ref in (student["Tears"],*student.get("NewTears",[])):
        if ref["m_PathID"]:face.renderer(ref["m_PathID"])
    head=face.bones[face.renderers[0]["node"]][0]
    w.out["drops"]=dict(**face.describe(),head=head,noShadow=True)

def confession(w,settings,chapter):
    manager=controller(settings["data"],"SchoolScene","ConfessionManagerScript")
    def lens(transform):
        camera=components(w.scene,w.scene.objects[transform].read())["Camera"]
        return w.scene.objects[camera].read_typetree()
    shot=lens(manager["ConfessionCamera"]["m_PathID"])
    panel=w.scene.objects[162390].read().m_Father.path_id
    ui=lens(w.scene.objects[panel].read().m_Father.path_id)
    w.out["lens"]=dict(fov=shot["field of view"],near=shot["near clip plane"],far=shot["far clip plane"],uiFov=ui["field of view"])
    rival="Amai" if chapter==2 else "Osana"
    wanted=[who+"Confession"+end for who in (rival,"Osana","Senpai") for end in ("","Accepted","Rejected")]
    p=settings["school"]["templates"][0]
    actors=Library(w,w.load(p["source"]),p["StudentScript"]["CharacterAnimation"]["m_PathID"])
    courtyard(w,manager,actors.source,p["StudentScript"])
    body=controller(settings["data"],"SchoolScene","YandereScript")
    lead=Library(w,w.scene,body["CharacterAnimation"]["m_PathID"])
    w.out['student']=actors.collect(set(wanted))
    if chapter==1:
        model=settings["school"]["templates"][1]
        male=Library(w,w.load(model["source"]),model["StudentScript"]["CharacterAnimation"]["m_PathID"])
        w.out['rivalMale']=male.collect(["MaleOsanaConfession"+end for end in ("","Accepted","Rejected")])
    w.out['lead']=lead.collect(['YandereConfessionAccepted','YandereConfessionRejected'])

if __name__=="__main__":
    import time
    start=time.monotonic()
    w=World(Path(sys.argv[1]),12)
    settings=json.load(sys.stdin)
    confession(w,settings,int(sys.argv[2]))
    if "--info" in sys.argv:
        for k in ("student","lead"):
            print(k,{name:round(v[0],3) for name,v in w.out[k]['clips'].items()})
        print(len(w.buf),round(time.monotonic()-start,3))
    else:
        sys.stdout.buffer.write(w.packet())
