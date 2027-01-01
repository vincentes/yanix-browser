"""School cabinets use the campus controllers, with their original Unity UI hierarchy."""
from pathlib import Path

from arcade import vector

CONTROLLERS={"DDRManager","DDRMinigame","DanceMinigamePromptScript",
             "RetroMinigameScript","RetroHeartScript"}


def read(root,level,bindings,script_for,schema_for,libraries):
    import UnityPy
    def pid(ptr):return ptr["m_PathID"]
    shared=next(i+1 for i,e in enumerate(level.externals) if Path(e.path).name=="sharedassets12.assets")
    name=Path(level.externals[shared-1].path).name
    if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
    package=libraries[name]
    def read_component(obj):
        return obj.read_typetree(nodes=schema_for(script_for(obj)),check_read=True)
    def script(key):
        return next(v["fields"] for v in bindings.values() if v["type"]==key)
    def transform(scene,gid):
        return scene.objects[gid].read().m_Component[0].component.path_id
    manager=script("DDRManager")
    ddr=bindings[str(pid(manager["ddrMinigame"]))]["fields"]
    prompt=script("DanceMinigamePromptScript")
    phone=script("RetroMinigameScript")
    cabinet=pid(prompt["DanceMinigame"])
    output={"level":12,"source":shared,"nodes":[],"prefabs":{},"levels":{},"assets":{}}
    def asset(ref,source=level):
        if not pid(ref):return ""
        fid=ref["m_FileID"] if source is level else shared
        key=str(fid)+"-"+str(pid(ref))
        output["assets"][key]=[fid,pid(ref)]
        return key
    for ref in manager["levels"]:
        # Only the installed level's controller fields and the duration of its
        # silent clock. No audio data, playback or reconstruction.
        item=read_component(package.objects[pid(ref)])
        duration=package.objects[pid(item["Song"])].read().m_Length
        item["Song"]={"length":duration}
        item["LevelIcon"]={"sprite":asset(item["LevelIcon"],package)}
        output["levels"][pid(ref)]={k:v for k,v in item.items() if not k.startswith("m_")}
    def values(d):return [round(float(x),6) for x in d.values()]
    def walk(scene,tid,output_rows,parent=0):
        t=scene.objects[tid].read()
        gid=t.m_GameObject.path_id
        g=scene.objects[gid].read()
        record={"go":gid,"t":tid,"up":parent,"name":g.m_Name,"layer":g.m_Layer,
                "p":vector(t.m_LocalPosition),"s":vector(t.m_LocalScale),
                "r":[*vector(t.m_LocalRotation),t.m_LocalRotation.w],"active":int(g.m_IsActive),
                "children":[],"components":[]}
        output_rows.append(record)
        if scene.objects[tid].type.name=="RectTransform":
            record["rect"]=[t.m_AnchoredPosition.x,t.m_AnchoredPosition.y,t.m_SizeDelta.x,t.m_SizeDelta.y,
                t.m_AnchorMin.x,t.m_AnchorMin.y,t.m_Pivot.x,t.m_Pivot.y]
        for c in g.m_Component[1:]:
            i=c.component.path_id
            obj=scene.objects[i]
            kind=obj.type.name
            data=None
            if kind=="MonoBehaviour":
                cls=script_for(obj)
                if not cls:continue
                kind=cls.m_ClassName
                if kind in ("Text","Image","RawImage","Shadow","UITexture","UILabel"):
                    data=read_component(obj)
            record["components"].append([i,kind,data["m_Enabled"] if data else 1])
            if kind in ("Image","Text","RawImage"):
                ui={"type":kind,"id":i,"color":values(data["m_Color"])}
                if kind=="Text":
                    font=data["m_FontData"]
                    ui.update(text=data["m_Text"],font=asset(font["m_Font"],scene),
                        size=font["m_FontSize"],align=font["m_Alignment"],
                        fit=font["m_MaxSize"] if font["m_BestFit"] else 0)
                elif kind=="Image":
                    ui.update(image=asset(data["m_Sprite"],scene),amount=data["m_FillAmount"])
                else:
                    ui.update(image=asset(data["m_Texture"],scene),uv=values(data["m_UVRect"]))
                record["ui"]=ui
            elif kind=="ScrollingImage":
                scroll=read_component(obj)
                record["scroll"]=[pid(scroll["image"]),scroll["scrollSpeed"]]
            elif kind=="UITexture":
                output["frame"]=[asset(data["mTexture"]),asset(phone["ModernTexture"]),data["mWidth"],data["mHeight"],tid]
            elif kind=="UILabel":
                output["label"]=[asset(data["mTrueTypeFont"]),data["mFontSize"],tid]
            elif kind=="Shadow":
                record["shadow"]=[values(data["m_EffectColor"]),values(data["m_EffectDistance"])]
            elif kind=="BoxCollider":
                body=obj.read()
                record["box"]=[i,vector(body.m_Center),vector(body.m_Size),int(body.m_IsTrigger)]
            elif kind=="SphereCollider":
                body=obj.read()
                record["sphere"]=[i,vector(body.m_Center),body.m_Radius]
            elif kind=="Camera":
                camera=obj.read_typetree()
                record["camera"]=[camera["field of view"],camera["near clip plane"],camera["far clip plane"],
                        camera["orthographic size"],*values(camera["m_NormalizedViewPortRect"])]
            elif kind=="Animation" and "rect" in record:
                record["clip"]=asset(obj.read_typetree()["m_Animation"],scene)
        if tid!=pid(prompt["PlayerLocation"]):
            for child in t.m_Children:
                record["children"].append(child.path_id)
                walk(scene,child.path_id,output_rows,tid)
    for gid in (cabinet,pid(phone["m_GameObject"]),pid(phone["MinigameCamera"])):
        walk(level,transform(level,gid),output["nodes"])
    for name in ("arrowPrefab","levelIconPrefab","ratingTextPrefab"):
        gid=pid(ddr[name])
        walk(package,transform(package,gid),output["prefabs"].setdefault(gid,[]))
    output["dancer"]=pid(manager["yandereAnim"])
    output["machine"]=pid(manager["m_GameObject"])
    output["original"]=level.objects[pid(manager["OriginalRenderer"])].read().m_GameObject.path_id
    return output
