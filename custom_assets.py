"""Appearance choices bound to the editor scene's own character rigs."""

from pathlib import Path
from functools import lru_cache
import json
import sys

from actors import Rig,components,ptr
from world import World

ACTORS={"protagonist":"Yandere","female":"StudentChanCosmetic","male":"StudentKunCosmetic"}

def build(path,records,role):
    w=World(path,51,mip_limit=768)
    src=w.scene
    config=next(v["fields"] for v in records.values() if v["type"]=="CustomModeScript")
    lead=role=="protagonist"
    male=role=="male"
    typ="Male" if male else "Female"
    fields=records[str(config[ACTORS[role]]["m_PathID"])]["fields"]
    comp=fields["CharacterAnimation"]["m_PathID"]
    rig=Rig(w,src,comp,character=True)
    @lru_cache(None)
    def read(i):return src.objects[i].read()
    rig.read=read
    def key(s):return fields[s]["m_PathID"]
    body=key("MyRenderer")
    def cloth(ref,mats):
        item=rig.renderer(body,mesh_ref=ptr(ref),textures=[ptr(x) if x else None for x in mats])
        for j,ref in enumerate(mats):
            if ref is None and j<len(item["materials"]):item["materials"][j]=[-2,[1,1,1,1],[1,1,0,0]]
        return rig.renderers.pop()
    uniforms=fields[("" if lead else typ)+"Uniforms"]
    textures=fields[("" if lead else typ)+"UniformTextures"]
    bodies={}
    for i in range(1,7):
        tex=textures[i]
        # Student and protagonist rigs use separate uniform mesh arrays.
        mats=[tex,tex,fields["FaceTexture"] if lead else None]
        bodies[str(i)]=cloth(uniforms[i],mats)
    if not male and not lead:
        teacher=fields["TeacherBodyTexture"]
        bodies["teacher"]=cloth(fields["TeacherMesh"],[None,teacher,teacher])
        bodies["coach"]=cloth(fields["CoachMesh"],[fields["CoachBodyTexture"]]*2+[fields["CoachFaceTexture"]])
        nurse=rig.renderer(body,mesh_ref=ptr(fields["NurseMesh"]))
        nurse["materials"]=[w.out["materials"][w.material(ptr(m),src)][:3] for m in fields["NurseMaterials"]]
        bodies["nurse"]=rig.renderers.pop()
    for field in ("LeftEyeRenderer","RightEyeRenderer"):
        item=rig.renderer(key(field))
        if not lead:item["materials"]=[[-2,[1,1,1,1],[1,1,0,0]]]
    base=len(rig.bones)
    accessories={}
    failures=[]
    saved={}
    def bind(i):
        if i in saved:return saved[i]
        obj=src.objects[i]
        if obj.type.name=="GameObject":
            result=[]
            for c in read(i).m_Component:
                kid=c.component.path_id
                kind=src.objects[kid].type.name
                if kind in ("SkinnedMeshRenderer","MeshRenderer"):result+=bind(kid)
                if kind=="Transform":
                    for ch in read(kid).m_Children:
                        gid=read(ch.path_id).m_GameObject.path_id
                        if read(gid).m_IsActive:result+=bind(gid)
        else:
            try:
                r=read(i)
                if not r.m_Materials:return []
                if obj.type.name=="SkinnedMeshRenderer" and not r.m_Mesh.path_id:return []
                if obj.type.name=="MeshRenderer":
                    mesh=components(src,r).get("MeshFilter")
                    if not mesh or not read(mesh).m_Mesh.path_id:return []
                n=len(rig.renderers)
                rig.renderer(i)
                result=[n]
            except (KeyError,ValueError,AttributeError,IndexError,TypeError) as exc:
                failures.append([i,str(exc)[:96]])
                result=[]
        saved[i]=result
        return result
    w.mip_limit=512
    groups={"hair":"Hairstyles" if lead else typ+"HairRenderers",
            "extra":"Accessories" if lead else typ+"Accessories","glasses":"Eyewear"}
    if role=="female":groups.update(teacher="TeacherHairRenderers",teacherExtra="TeacherAccessories")
    for output,field in groups.items():
        choices=[]
        for ref in fields.get(field,[]):
            i=ref["m_PathID"]
            parts=bind(i) if i and not ref["m_FileID"] else []
            choices.append(parts)
        accessories[output]=choices
    names=[*config[typ+"Idles"],*fields.get("PortraitPoses",[])]
    rig.bind_clips(names,strict=False)
    atlas=w.texture(src,ptr(fields["FaceTexture"]))
    palettes={k:[w.texture(src,ptr(f)) if f["m_PathID"] else -1 for f in fields.get(k,[])] for k in ("SkinTextures","FaceTextures")}
    from actor_dynamics import dynamics
    w.out["preview"]=dict(**rig.describe(),dynamics=dynamics(rig),choices=accessories,bodies=bodies,idles=config[typ+"Idles"],default=names[0],base=base,face=atlas,palettes=palettes)
    w.out["errors"]=failures
    return w

if __name__=="__main__":
    w=build(Path(sys.argv[1]),json.load(sys.stdin),sys.argv[2])
    if "--inspect" in sys.argv:
        actor=w.out["preview"]
        print({k:(sum(map(bool,v)),len(v))for k,v in actor["choices"].items()},len(actor["renderers"]),len(actor["bones"]),len(actor["clips"]),len(w.buf),len(w.out["textures"]))
        print(len(w.out["errors"]),w.out["errors"][:3])
    else:sys.stdout.buffer.write(w.packet())
