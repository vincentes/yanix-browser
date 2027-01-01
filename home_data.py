"""Camera markers and colliders belonging to the local bedroom scene."""
from school import Coordinates,path_id

def home_data(level,bindings,script_for,schema_for,root,libraries):
    from pathlib import Path
    import UnityPy
    def shared(p):
        name=Path(level.externals[p['m_FileID']-1].path).name
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        return libraries[name]
    def book(p):
        source=shared(p)
        go=source.objects[p['m_PathID']].read()
        for ptr in go.m_Component:
            part=source.objects[ptr.component.path_id]
            if part.type.name!='MonoBehaviour':continue
            script=script_for(part)
            if not script or script.m_ClassName!='HomeMangaBookScript':continue
            data=part.read_typetree(nodes=schema_for(script),check_read=True)
            return dict(speed=data['RotationSpeed'],classic=[data['Eighties'+key] for key in ('Cover','Back','Spine')])
        raise ValueError("No book controller on "+go.m_Name)
    coords=Coordinates(level)
    out={"points":{},"triggers":{}}
    def read(i):return level.objects[i].read()
    def xyz(q):return [round(f,6) for f in (q.x,q.y,q.z)]
    def pose(i):
        if not i or str(i) in out["points"]:return
        transform=read(i)
        coords.point(i)
        go=read(transform.m_GameObject.path_id)
        out["points"][str(i)]={"at":coords.points[i][:4],"local":xyz(transform.m_LocalPosition),
            "scale":xyz(transform.m_LocalScale),"owner":transform.m_GameObject.path_id,
            "parent":transform.m_Father.path_id,"active":int(go.m_IsActive),"name":go.m_Name}
    for key,item in bindings.items():
        kind=item["type"]
        fields=item["fields"]
        if kind=="HomeCameraScript":
            for k in ("Destinations","Targets","EightiesDestinations","EightiesTargets","OutOfRoomDestinations","OutOfRoomTargets","Destination","Target","Focus"):
                values=fields[k]
                for value in values if isinstance(values,list) else [values]:pose(path_id(value))
        if kind in ("CorkboardSchemeScript","HardwareMenuScript"):
            links=("CorkboardPhotos","OsanaPhotos","m_GameObject") if kind=="CorkboardSchemeScript" else ("Hardware",)
            for field in links:
                value=fields[field]
                for obj in value if isinstance(value,list) else [value]:
                    if path_id(obj):pose(read(path_id(obj)).m_Component[0].component.path_id)
            if kind=="CorkboardSchemeScript":
                pose(23440)
                pose(22737)
                for value in fields["MonologueDestination"]:pose(path_id(value))
            else:pose(path_id(fields["CloseUp"]))
        if kind=="HomeMangaScript":
            out["books"]=[book(p) for p in [fields["MysteryManga"],*fields["MangaModels"]]]
        if kind=="HomeSenpaiShrineScript":
            for field in ("Destinations","Targets"):
                for item in fields[field]:pose(path_id(item))
            for field in ("LeftDoor","RightDoor"):pose(path_id(fields[field]))
        if kind=="HomeTriggerScript":
            go=read(path_id(fields["m_GameObject"]))
            tid=go.m_Component[0].component.path_id
            pose(tid)
            label=level.objects[path_id(fields["Label"])]
            t=label.read_typetree(nodes=schema_for(script_for(label)),check_read=True)
            lt=read(path_id(t['m_GameObject'])).m_Component[0].component.path_id
            coords.point(lt)
            desc=out["triggers"][key]={"name":t.get("mText",""),"id":fields["ID"],"point":coords.points[lt][:3]}
            for part in go.m_Component[1:]:
                obj=level.objects[part.component.path_id]
                if obj.type.name=="BoxCollider":
                    c=obj.read()
                    m=coords.transform(tid)
                    desc["center"]=(m[:3,:3]@xyz(c.m_Center)+m[:3,3]).round(4).tolist()
                    desc["radius"]=(abs(m[:3,:3])@xyz(c.m_Size)*.5).round(4).tolist()
    return out
