"""Prefab attachment points, locker accessories and uniform material changes."""
from actors import Rig,ptr,xyz


def shoes(w,rig,template,classic):
    source=rig.source
    fields=template["ShoeRemovalScript"]
    cosmetic=template["CosmeticScript"]
    male=fields["Male"]
    model=rig.read(fields["NewPairOfShoes"]["m_PathID"])
    pair=Rig(w,source,model.m_Component[1].component.path_id)
    root=pair.joint(pair.origin)
    info={"pair":{},"foot":[],"hand":[],"uniforms":{}}
    for i,side in enumerate(("Left","Right")):
        info["foot"].append(rig.joint(fields[side+"Foot"]["m_PathID"]))
        info["hand"].append(rig.joint(fields[side+"Hand"]["m_PathID"]))
        for name,tid in (("casual",fields[side+"CasualShoe"]["m_PathID"]),
                         ("school",pair.read(pair.origin).m_Children[i].path_id)):
            joint=pair.read(tid)
            obj=joint.m_GameObject.read()
            handle=next(part.component.path_id for part in obj.m_Component
                        if source.objects[part.component.path_id].type.name=="MeshRenderer")
            pair.ids[tid]=root
            index=len(pair.renderers)
            pair.renderer(handle)
            info["pair"].setdefault(name,[]).append([index,xyz(joint.m_LocalPosition)])
    info["model"]=dict(**pair.describe(),noShadow=True)
    prefix="Male" if male else "Female"
    normal=cosmetic[prefix+"Uniforms"]
    for n in ([1] if male else [6]) if classic else range(1,len(normal)):
        variant="school"+str(n)
        casual=cosmetic[prefix+"CasualTextures"][n]
        socks=cosmetic[prefix+"SocksTextures"][n]
        if classic and male:
            casual=cosmetic["EightiesMaleUniformTexture"]
            socks=cosmetic["EightiesMaleSocksTexture"]
        info["uniforms"][variant]=[w.texture(source,ptr(casual)),w.texture(source,ptr(socks)),1 if n==1 else 0 if n<4 else 2]
        if n==1 or classic:info["uniforms"]["school"]=info["uniforms"][variant]
    return info
