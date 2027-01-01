"""Surface properties and face-only blend shapes on the local character rigs."""
import numpy as np


def surface(rig, ref):
    """Keep the original draw group's material even when a uniform replaces its atlas."""
    w=rig.world
    key=(rig.source.name,ref.file_id,ref.path_id)
    if key in rig.surfaces:
        return rig.surfaces[key]
    obj=w.resolve(rig.source,ref)
    if not obj or obj.type.name!='Material':return None
    mat=obj.read()
    asset=w.resolve(obj.assets_file,mat.m_Shader)
    if not asset:return None
    shader=(asset.assets_file.name,asset.path_id)
    if shader not in rig.shaders:
        source=asset.read().m_ParsedForm
        tags=dict(source.m_SubShaders[0].m_Tags.tags) if source.m_SubShaders else {}
        rig.shaders[shader]=source.m_Name,tags.get("RenderType")
    name,render_type=rig.shaders[shader]
    props=mat.m_SavedProperties
    colors=dict(props.m_Colors)
    floats=dict(props.m_Floats)
    result=None
    if name.startswith("Toon/Lighted"):
        edge=colors.get("_OutlineColor")
        color=[edge.r,edge.g,edge.b,edge.a] if edge else [0,0,0,1]
        result=dict(width=floats.get("_Outline",.002),edge=color,saturation=floats.get("_Saturation",1.0),
                    opaque=render_type=="Opaque")
    elif name.startswith("Legacy Shaders/Transparent/") and colors.get("_Color") and colors["_Color"].a==0:
        # HomeYandereScript's dormant eye overlays. Normal eyes are part of
        # the head atlas. YandereScript enables these only for custom colors.
        result=dict(hidden=True)
    rig.surfaces[key]=result
    return result


def character(rig,renderer,model,rest,part):
    refs=renderer.m_Materials
    if refs:
        groups=[surface(rig,refs[min(i,len(refs)-1)]) for i in range(len(part["groups"]))]
        if any(groups):part["surfaces"]=groups
    if not rest and not getattr(renderer,"m_Bones",None):return
    shapes=model.m_Shapes
    # Same sparse table as story_faces.expression. The rest value includes
    # controller overrides baked in Rig.renderer, e.g. the 1989 player.
    channels=[]
    # Blue, sweater and blazer exports label every channel "Untitled".
    # CosmeticScript.EyeTypeCheck addresses these by index, just as it
    # addresses the equivalent named channels on SailorUniform.
    indexed=model.m_Name in ("BlueUniform","SweaterUniform","BlazerUniform")
    for i,c in enumerate(shapes.channels):
        if i>12 or c.frameCount!=1:continue
        if not indexed and not c.name.startswith(("Face_","EyeType_")):continue
        frame=c.frameIndex
        shape=shapes.shapes[frame]
        start=shape.firstVertex
        vertices=shapes.vertices[start:start+shape.vertexCount]
        if not vertices:continue
        def pack(values,dtype="<f4"):
            return rig.world.add(np.asarray(values,dtype=dtype).tobytes())
        indices=pack([v.index for v in vertices],"<u4")
        positions=pack([(v.vertex.x,v.vertex.y,v.vertex.z) for v in vertices])
        normals=pack([(v.normal.x,v.normal.y,v.normal.z) for v in vertices]) if shape.hasNormals else None
        channels.append([i,rest.get(i,0),shapes.fullWeights[frame] or 100,indices,positions,normals])
    if channels:part["faceChannels"]=channels
