"""Import the number and description prefabs that CustomModeScript adds at runtime."""
from pathlib import Path

def templates(root,level,records,view,script_for,schema_for):
    from ngui import describe
    from scene_data import UnityPy
    script=next(v["fields"] for v in records.values()if v["type"]=="CustomModeScript")
    files={Path(e.path).name:i for i,e in enumerate(level.externals,1)}
    source_index=script["TextWindow"]["m_FileID"]
    source=UnityPy.load(str(root/Path(level.externals[source_index-1].path).name)).file
    def convert(k):
        if not k:return ''
        i,p=map(int,k.split('-'))
        file=files[Path(source.externals[i-1].path).name] if i else source_index
        return f'{file}-{p}'
    names=("NumberBubble","TextWindow")
    roots={source.objects[script[k]["m_PathID"]].read().m_Component[0].component.path_id:k for k in names}
    group=describe(51,source,{},script_for,schema_for,roots=roots)
    for node in group['nodes']:
        for w in node["widgets"]:
            for key in ("font","texture","atlas"):
                if key in w:w[key]=convert(w[key])
    for key,sprites in group['atlases'].items():
        atlas=view['atlases'].setdefault(convert(key),[])
        atlas[:]=sorted(set(atlas)|set(sprites))
    for key in ("fonts","textures"):
        view[key]=sorted(set(view[key])|set(map(convert,group[key])))
    view["rows"]=group['nodes']
    view["descriptions"]=script["DescText"]
    view["list"]=script["StudentList"]["m_PathID"]

