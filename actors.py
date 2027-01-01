"""Read rigged renderers, skeletons and legacy clips for local playback in WebGL."""

import json
from pathlib import Path
import sys
from types import SimpleNamespace

import numpy as np

from world import World, geometry, xyz


def ptr(field):
    return SimpleNamespace(file_id=field["m_FileID"], path_id=field["m_PathID"])


def xyzw(q):
    return q.x, q.y, q.z, q.w


def matrix_fields(m):
    return [getattr(m, f"e{row}{col}") for row in range(4) for col in range(4)]


def components(source, obj):
    go = source.objects[obj.m_GameObject.path_id].read()
    return {source.objects[c.component.path_id].type.name: c.component.path_id
            for c in go.m_Component}


class Rig:
    """IDs are local to the serialized file containing the Animation component."""
    def __init__(self, world, source, animation, *, character=False):
        self.character = character
        self.surfaces, self.shaders = {}, {}
        self.world = world
        self.source = source
        self.animation = self.read(animation)
        self.origin = components(source, self.animation)["Transform"]
        self.paths = {}
        self.ids = {}
        self.bones = []
        self.renderers = []
        self.clips = {}
        self.joint(self.origin)

    def read(self, i):
        return self.source.objects[i].read()

    def joint(self, i):
        if i in self.ids:
            return self.ids[i]
        if not i:
            raise ValueError("Renderer is outside its animation hierarchy")
        t = self.read(i)
        name = self.read(t.m_GameObject.path_id).m_Name
        parent = -1 if i == self.origin else self.joint(t.m_Father.path_id)
        path = "" if parent < 0 else "/".join(filter(None,(self.bones[parent][1],name)))
        self.ids[i] = self.paths[path] = index = len(self.bones)
        self.bones.append([parent,path,xyz(t.m_LocalPosition),xyzw(t.m_LocalRotation),xyz(t.m_LocalScale)])
        return index

    def renderer(self, i, *, textures=(), mesh_ref=None, overrides=None, bones=None):
        renderer = self.read(i)
        w = self.world
        skin = bool(getattr(renderer, "m_Bones", None))
        node = None
        if skin:
            reference = mesh_ref or renderer.m_Mesh
        else:
            comp = components(self.source, renderer)
            reference = mesh_ref or (renderer.m_Mesh if hasattr(renderer,"m_Mesh") else self.read(comp["MeshFilter"]).m_Mesh)
            node = self.joint(comp["Transform"])
        obj = w.resolve(self.source, reference)
        model = obj.read()
        channels = geometry(model,skin=skin)
        verts, indices, ranges = channels[:3]
        item = {"node":node, "index":w.add(indices.tobytes()), "groups":ranges}
        values = {}
        if skin:
            weights, joints = channels[3:]
            if bones is None:
                # A few accessory prefabs keep the exporter's full bind
                # palette with null entries for joints unused by this mesh.
                holes=[i for i,p in enumerate(renderer.m_Bones) if not p.path_id]
                if holes and np.isin(joints[weights>0],holes).any():
                    raise ValueError("Weighted joint missing from skin")
                bones=[self.joint(p.path_id or renderer.m_RootBone.path_id or self.origin)
                       for p in renderer.m_Bones]
            if len(bones) != len(model.m_BindPose):
                raise ValueError("Bind matrices do not match the skeleton")
            item.update(bones=bones,
                inverse=w.add(np.array([matrix_fields(m) for m in model.m_BindPose],dtype="<f4").tobytes()),
                weights=w.add(weights.tobytes()),joints=w.add(joints.tobytes()))
            # Apply the serialized expression in bind space, before skinning.
            shapes = model.m_Shapes
            values = dict(enumerate(renderer.m_BlendShapeWeights))
            values.update(overrides or {})
            for channel, amount in values.items():
                if amount == 0 or channel >= len(shapes.channels):
                    continue
                number = shapes.channels[channel].frameIndex
                shape = shapes.shapes[number]
                factor = amount / (shapes.fullWeights[number] or 100)
                start = shape.firstVertex
                for v in shapes.vertices[start:start+shape.vertexCount]:
                    verts[v.index,:3] += np.array(xyz(v.vertex))*factor
                    verts[v.index,3:6] += np.array(xyz(v.normal))*factor
        item["vertices"] = w.add(verts.tobytes())
        materials=[]
        for k in range(len(ranges)):
            if k < len(textures) and textures[k] is not None:
                index = w.texture(self.source, textures[k])
                materials.append([index,[1,1,1,1],[1,1,0,0]])
            else:
                refs=renderer.m_Materials
                ref=refs[min(k,len(refs)-1)] if refs else None
                materials.append(w.out["materials"][w.material(ref,self.source)][:3])
        item["materials"]=materials
        if self.character:
            from actor_materials import character
            character(self,renderer,model,values,item)
        self.renderers.append(item)
        return item

    def bind_clips(self, names, strict=True):
        wanted = set(names)
        for ref in self.animation.m_Animations:
            if not ref.path_id:
                continue
            obj = self.world.resolve(self.source,ref)
            if not obj or obj.peek_name() not in wanted:
                continue
            clip = obj.read()
            self.clips[clip.m_Name] = self.tracks(clip)
            wanted.discard(clip.m_Name)
            if not wanted:
                break
        if strict and wanted:
            raise ValueError(f"Missing legacy clips {sorted(wanted)}")

    def tracks(self, clip, *, keep_bind=False):
        tracks=[]
        duration=0
        for property_name, curves, coords in (
            ("quaternion",clip.m_RotationCurves,xyzw),
            ("position",clip.m_PositionCurves,xyz),
            ("scale",clip.m_ScaleCurves,xyz),
        ):
            for curve in curves:
                index = self.paths.get(curve.path)
                keys = curve.curve.m_Curve
                if index is None or not keys:
                    continue
                duration=max(duration,keys[-1].time)
                data=np.array([(k.time,*coords(k.value)) for k in keys],dtype="<f4")
                if len(data)>1 and np.allclose(data[:,1:],data[0,1:],atol=1e-6,rtol=1e-6):
                    data=data[:1]
                base=self.bones[index][{"position":2,"quaternion":3,"scale":4}[property_name]]
                if not keep_bind and len(data)==1 and np.allclose(data[0,1:],base,atol=1e-6,rtol=1e-6):
                    continue
                tracks.append([index,property_name,self.world.add(data[:,0].tobytes()),self.world.add(data[:,1:].tobytes())])
        if not tracks or not duration:
            raise ValueError("No matching curves for rig")
        return [duration,tracks]

    def describe(self):
        return dict(bones=self.bones, renderers=self.renderers, clips=self.clips)


def controller(data, scene, name):
    return next(v["fields"] for v in data[scene].values() if v["type"]==name)


def outfit_renderer(rig,go):
    """Select the outfit mesh from the controller's accessory hierarchy."""
    children=[]
    for ref in rig.read(go).m_Component:
        item=rig.source.objects[ref.component.path_id]
        if item.type.name=="SkinnedMeshRenderer":
            return item.path_id
        if item.type.name=="Transform":
            children=item.read().m_Children
    for ref in children:
        result=outfit_renderer(rig,rig.read(ref.path_id).m_GameObject.path_id)
        if result: return result


def classroom_props(w,rig,data):
    # PortalScript toggles two separate GameObjects. The pen inherits the
    # animated hand, while the paper stays on the desk, outside that rig.
    from world import flat,matrix
    level=w.load("level12")
    student=controller(data,"SchoolScene","YandereScript")
    portal=controller(data,"SchoolScene","PortalScript")
    source=Rig(w,level,student["CharacterAnimation"]["m_PathID"])
    def parts(ref):
        go=source.read(ref["m_PathID"])
        return {level.objects[c.component.path_id].type.name:c.component.path_id for c in go.m_Component}
    def transplant(joint):
        parent,path,*pose=source.bones[joint]
        if path not in rig.paths:
            linked=transplant(parent)
            rig.paths[path]=len(rig.bones)
            rig.bones.append([linked,path,*pose])
        return rig.paths[path]
    pen=source.renderer(parts(student["LifeNotePen"])["MeshRenderer"])
    pen["node"]=transplant(pen["node"])
    paper=parts(portal["Paper"])
    source.ids[paper["Transform"]]=0
    sheet=source.renderer(paper["MeshRenderer"])
    t=source.read(paper["Transform"])
    pose=matrix(t)
    while t.m_Father:
        t=source.read(t.m_Father.path_id)
        pose=matrix(t)@pose
    sheet["world"]=flat(pose)
    # The original shader renders this region of the material atlas opaque.
    sheet["opaque"]=True
    mic=source.renderer(parts(student["Microphone"])["MeshRenderer"])
    mic["node"]=transplant(mic["node"])
    return {"LifeNotePen":pen,"Paper":sheet,"DirectionalMic":mic}


def player(path,data):
    w=World(path,10)
    fields=controller(data,"HomeScene","HomeYandereScript")
    school=controller(data,"SchoolScene","YandereScript")
    rig=Rig(w,w.scene,fields["CharacterAnimation"]["m_PathID"],character=True)
    uniform=school["Schoolwear"]
    body=ptr(fields["UniformTextures"][uniform])
    rig.renderer(fields["MyRenderer"]["m_PathID"],textures=[body,body,ptr(fields["FaceTexture"])],
                 mesh_ref=ptr(fields["Uniforms"][uniform]))
    rig.renderer(fields["PonytailRenderer"]["m_PathID"])
    for eye in fields["Eyes"]:
        if eye["m_PathID"]:
            rig.renderer(eye["m_PathID"])
    day=list(range(len(rig.renderers)))
    accessory=data["HomeScene"][str(fields["Pajamas"]["m_PathID"])]["fields"]
    outfit=outfit_renderer(rig,accessory["accessory"]["m_PathID"])
    hair=outfit_renderer(rig,fields["OriginalHairs"][3]["m_PathID"])
    # The separate outfit prefab has a duplicate rig. Bind by name to the
    # animated hierarchy, as the game's accessory attacher does at startup.
    def names(renderer):
        return [(p.path_id,rig.read(rig.read(p.path_id).m_GameObject.path_id).m_Name) for p in rig.read(renderer).m_Bones]
    original={name:i for i,name in names(fields["MyRenderer"]["m_PathID"])}
    for i,name in names(outfit):
        rig.ids[i]=rig.joint(original[name])
    night=[len(day),len(day)+1,*day[2:]]
    rig.renderer(outfit)
    rig.renderer(hair)
    uniforms={uniform:day}
    for n in range(1,len(fields["Uniforms"])):
        if n==uniform: continue
        skin=ptr(fields["UniformTextures"][n])
        uniforms[n]=[len(rig.renderers),*day[1:]]
        rig.renderer(fields["MyRenderer"]["m_PathID"],textures=[skin,skin,ptr(fields["FaceTexture"])],
                     mesh_ref=ptr(fields["Uniforms"][n]))
    classic_day=[len(rig.renderers),len(rig.renderers)+1,*day[2:]]
    classic_night=[night[0],len(rig.renderers)+2,*day[2:]]
    rig.renderer(fields["MyRenderer"]["m_PathID"],
                 textures=[ptr(fields["EightiesSocks"]),ptr(fields["UniformTextures"][6]),ptr(fields["FaceTexture"])],
                 mesh_ref=ptr(fields["Uniforms"][6]),overrides={0:50,5:25,8:0,12:100})
    for kind in ("RyobaHair","RyobaLongHair"):
        rig.renderer(outfit_renderer(rig,fields[kind]["m_PathID"]))
    supplies=classroom_props(w,rig,data)
    rig.bind_clips([school[n] for n in ("IdleAnim","WalkAnim","RunAnim")]+
                   ["f02_ryobaIdle_00","f02_ryobaWalk_00","f02_ryobaRun_00","f02_gaming_00","f02_thinkLoop_00"])
    rig.bind_clips([*fields.get("FemaleIdles",[]),*fields.get("FemaleWalks",[]),"f02_newSprint_00"],strict=False)
    # These clips on the SchoolScene animation component share the player's
    # body rig, but are absent from HomeScene. The IDs belong to this build.
    extra={4933:"f02_spyingRight_00",5538:"f02_spying_00",6197:"f02_spyRecord_00",
           5730:"f02_sunbatheMurderA_00",5745:"f02_Tuesday_2_PushBook",6862:"f02_takingNotes_00",6116:"f02_sewing_00",5898:"f02_prepareFingerFood_00",
           7402:"f02_painting_01",5696:"f02_studentPickUp_00",7107:"f02_genericCrafting_00",
           7099:"f02_usingPrinter_01",6014:"f02_greet_00",
           5693:"f02_cameraPose_00",5904:"f02_selfie_00",7245:"f02_selfie_01",
           6611:"f02_kick_23",6003:"f02_playingGames_00",6052:"f02_sit_00",
           6548:"f02_painting_00",5733:"f02_performing_00",6270:"f02_onComputer_00"}
    resources=w.load("resources.assets")
    for key,name in extra.items():
        clip=resources.objects[key].read()
        if clip.m_Name!=name:raise ValueError("Unsupported school animation")
        rig.clips[name]=rig.tracks(clip)
    # The two scenes use separate file indices for the same resource library.
    library=next(i+1 for i,ref in enumerate(w.scene.externals) if Path(ref.path).name=="resources.assets")
    def resource(key):
        ref=school[key]
        if ref["m_FileID"]!=6:raise ValueError("Unsupported school costume")
        return SimpleNamespace(file_id=library,path_id=ref["m_PathID"])
    costumes={}
    face=ptr(fields["FaceTexture"])
    for name,mesh,tex in (("martial","JudoGiMesh","JudoGiTexture"),("art","ApronMesh","ApronTexture"),("gym","GymUniform","GymTexture")):
        fabric=resource(tex)
        rig.renderer(fields["MyRenderer"]["m_PathID"],textures=[face,fabric,fabric] if name=="martial" else [fabric,fabric,face],
                     mesh_ref=resource(mesh))
        costumes[name]=rig.renderers.pop()
    # WearLabCoat uses the coat as the outer garment. Only the animated
    # head and hands remain visible underneath it.
    source=next(i+1 for i,ref in enumerate(w.scene.externals) if Path(ref.path).name=="sharedassets10.assets")
    rig.renderer(fields["MyRenderer"]["m_PathID"],textures=[face,face,face],
        mesh_ref=SimpleNamespace(file_id=source,path_id=school["HeadAndHands"]["m_PathID"]))
    layer=costumes["coat"]=rig.renderers.pop()
    for m in layer["materials"][1:]:m[:2]=[-1,[1,.85,.77,1]]
    from actor_dynamics import dynamics
    w.out["actor"]=dict(**rig.describe(),props=supplies,day=day,night=night,costumes=costumes,
                        dynamics=dynamics(rig),schoolDynamics=dynamics(rig,school),
                        classicDay=classic_day,classicNight=classic_night,uniforms=uniforms)
    return w


if __name__ == "__main__":
    w=player(Path(sys.argv[1]),json.load(sys.stdin))
    if "--info" in sys.argv:
        actor=w.out["actor"]
        print(len(actor["bones"]),len(w.buf),len(w.out['textures']),[(k,len(v[1])) for k,v in actor["clips"].items()])
        for r in actor["renderers"]:
            print(len(r.get("bones",[])),r["groups"],r["materials"])
    else:
        sys.stdout.buffer.write(w.packet())
