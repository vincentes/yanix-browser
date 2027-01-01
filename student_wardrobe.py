"""Clothing resources selected by the installed CosmeticScript methods."""
from actors import ptr


def uniform_assets(rig,template,classic,body):
    w,source=rig.world,rig.source
    fields=template["CosmeticScript"]
    male=bool(template["StudentScript"]["Male"])
    gender="Male" if male else "Female"
    textures={}
    def add(field,items=None):
        def texture(name,t):
            if t["m_PathID"]:
                textures[name]=w.texture(source,ptr(t))
        if items is None:
            texture(field,fields[field])
        else:
            for i in items:
                if i<len(fields[field]):texture(field+str(i),fields[field][i])
    if male:
        body("DelinquentMesh",fields["DelinquentMesh"],[None]*3)
        if classic:
            for suffix in ("UniformTexture","CasualTexture","SocksTexture"):
                for style in ("Male","Delinquent"):
                    add("Eighties"+style+suffix)
        else:
            add("GrayscaleEyeTexture")
            for key in ("Eye","Cheek","Forehead","Mouth","Nose"):
                add(key+"Textures",range(3))
        add("SkinTextures",range(9))
        add("FaceTextures",range(9))
    else:
        if classic:
            body("SukebanMesh",fields["SukebanMesh"],[None]*3)
            add("EightiesRivalStockings",range(11,21))
        else:
            add("MusicStockings",range(1,7))
            for suffix in ("UniformTextures","CasualTextures","SocksTextures"):
                for key in ("Ganguro","Obstacle"):
                    add(key+suffix,range(1,7))
        for key in ("ShortWhiteSocks","BlackKneeSocks","RedSocks","YellowSocks","BlueSocks","PurpleSocks",
                    "GreenSocks","CyanSocks","PinkSocks"):
            add(key)
        if not classic:
            for key in ("Osana","Amai","Kizana","Dafuni","Sakyu","Inkyu","Turtle","Tiger","Bird","Dragon"):
                add(key+"Stockings")
        add("SkinTextures",[6])
        add("FaceTextures",[6])
    for suffix in ("UniformTextures","CasualTextures","SocksTextures"):
        add(gender+suffix,([8] if male else [6]) if classic else range(1,9))
    return textures


class Accessories:
    def __init__(self,rig):
        self.rig=rig
        self.saved={}

    def bind(self,ref):
        if not ref["m_PathID"]:return []
        return self.object(ref["m_PathID"])

    def object(self,identifier):
        if identifier in self.saved:return self.saved[identifier]
        rig=self.rig
        obj=rig.source.objects[identifier]
        source=obj.read()
        result=[]
        if obj.type.name=="GameObject":
            for comp in source.m_Component:
                i=comp.component.path_id
                kind=rig.source.objects[i].type.name
                if kind in ("SkinnedMeshRenderer","MeshRenderer"):
                    result.extend(self.object(i))
                if kind=="Transform":
                    for child in rig.read(i).m_Children:
                        go=rig.read(child.path_id).m_GameObject.path_id
                        if rig.read(go).m_IsActive:result.extend(self.object(go))
        elif obj.type.name in ("MeshRenderer","SkinnedMeshRenderer"):
            if not source.m_Materials:return []
            if obj.type.name=="SkinnedMeshRenderer" and not source.m_Mesh.path_id:return []
            if obj.type.name=="MeshRenderer":
                go=rig.read(source.m_GameObject.path_id)
                filters=[rig.read(c.component.path_id) for c in go.m_Component
                         if rig.source.objects[c.component.path_id].type.name=="MeshFilter"]
                if not filters or not filters[0].m_Mesh.path_id:return []
            ref=filters[0].m_Mesh if obj.type.name=="MeshRenderer" else source.m_Mesh
            # Several bandana and scarf helper joints carry zero-sized meshes.
            # Keep the joints for skinning, but there is nothing to draw here.
            model=rig.world.resolve(rig.source,ref).read()
            if not any(s.indexCount for s in model.m_SubMeshes):return []
            if not model.m_VertexData.m_VertexCount and not model.m_CompressedMesh.m_Vertices.m_NumItems:return []
            rig.renderer(identifier)
            result=[len(rig.renderers)-1]
        self.saved[identifier]=result
        return result


def socks(rig,template):
    if template["StudentScript"]["Male"]:return []
    fields=template["CosmeticScript"]
    models=Accessories(rig)
    return [models.bind(left)+models.bind(right)
            for left,right in zip(fields["LeftStockings"],fields["RightStockings"])]
