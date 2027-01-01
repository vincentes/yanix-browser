"""Lazy render packet for the two games inside SchoolScene."""
from pathlib import Path
from types import SimpleNamespace
import json
import sys

from actors import Rig
from world import World,geometry


def motion(world,animation,source=None,names=None,*,keep_bind=()):
    if source is None:source=world.scene
    rig=Rig(world,source,animation)
    if names is None:names={"f02_danceMachineIdle_00","f02_danceLeft_00","f02_danceRight_00",
           "f02_danceUp_00","f02_danceDown_00","f02_timeSkip_00"}
    clips={}
    for ptr in rig.animation.m_Animations:
        obj=world.resolve(source,ptr)
        if obj and obj.peek_name() in names:
            clip=obj.read()
            clips[clip.m_Name]=clip
            if len(clips)==len(names):break
    paths=set()
    for clip in clips.values():
        for curve in clip.m_RotationCurves+clip.m_PositionCurves+clip.m_ScaleCurves:
            path=curve.path
            while path:
                paths.add(path)
                path=path.rpartition('/')[0]
    def bind(index,path):
        for child in rig.read(index).m_Children:
            name=rig.read(rig.read(child.path_id).m_GameObject.path_id).m_Name
            childpath=path+'/'+name if path else name
            if childpath not in paths:continue
            rig.joint(child.path_id)
            bind(child.path_id,childpath)
    bind(rig.origin,"")
    for key,clip in clips.items():
        rig.clips[key]=rig.tracks(clip,keep_bind=key in keep_bind)
    return {"paths":[item[1] for item in rig.bones],"clips":rig.clips}


def window_curves(clip):
    result=[]
    def sampled(values,field=None):
        def value(v):
            x=getattr(v,field) if field else v
            return x if -1e9<x<1e9 else 0
        return [[k.time,value(k.value),value(k.inSlope),value(k.outSlope)] for k in values]
    for curve in clip.m_ScaleCurves:
        for axis in ("x","y"):
            result.append([curve.path,"scale."+axis,sampled(curve.curve.m_Curve,axis)])
    for curve in clip.m_FloatCurves:
        result.append([curve.path,curve.attribute,sampled(curve.curve.m_Curve)])
    return result


def read(root,info):
    world=World(root,12,mip_limit=2048)
    scene=world.scene
    world.out["motion"]=motion(world,info["dancer"])
    sprites={};fonts={};targets={};animations={}
    for name,(f,i) in info["assets"].items():
        ptr=SimpleNamespace(file_id=f,path_id=i)
        obj=world.resolve(scene,ptr)
        kind=obj.type.name
        if kind=="Texture2D":
            sprites[name]=[world.texture(scene,ptr)]
        elif kind=="Sprite":
            sprite=obj.read()
            r=sprite.m_Rect
            sprites[name]=[world.texture(obj.assets_file,sprite.m_RD.texture),r.x,r.y,r.width,r.height]
        elif kind=="Font":
            raw=bytes(obj.read().m_FontData)
            if raw:fonts[name]=world.add(raw)
        elif kind=="RenderTexture":
            surface=obj.read()
            targets[name]=[surface.m_Width,surface.m_Height]
        elif kind=="AnimationClip":animations[name]=window_curves(obj.read())
    world.out.update(sprites=sprites,fonts=fonts,targets=targets,animations=animations,
        frame=info["frame"],label=info["label"])
    nodes=info["nodes"]+[n for prefab in info["prefabs"].values() for n in prefab]
    world.out["nodes"]=nodes
    for record in nodes:
        lookup={kind:i for i,kind,_ in record["components"]}
        if "MeshRenderer" not in lookup:continue
        body=scene.objects[lookup["MeshRenderer"]].read()
        mats=[world.material(ref) for ref in body.m_Materials]
        if record["go"]!=info["machine"]:
            record["material"]=mats[0]
            shader=world.resolve(scene,body.m_Materials[0]).read().m_SavedProperties
            color=dict(shader.m_Colors).get("_TintColor")
            if color:
                world.out["materials"][mats[0]][1]=[min(1.0,2*c) for c in (color.r,color.g,color.b,color.a)]
            continue
        model=world.resolve(scene,scene.objects[lookup["MeshFilter"]].read().m_Mesh).read()
        verts,indices,parts=geometry(model)
        world.out["machine"]={"v":world.add(verts.tobytes()),"i":world.add(indices.tobytes()),
                               "parts":parts,"materials":mats}
    return world


if __name__=="__main__":
    world=read(Path(sys.argv[1]),json.load(sys.stdin))
    sys.stdout.buffer.write(world.packet())
