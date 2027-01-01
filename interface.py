"""In-memory UI resources from the local player. No files are extracted to the site."""
import io,json,struct,sys
from pathlib import Path
# This worker reads a generated UIAtlas type tree. The native decoder
# crashes on its nested sprite array in the installed game.
if __name__=="__main__":
    sys.modules["UnityPy.UnityPyBoost"]=None
from scene_data import schema,TypeTreeGenerator
from asset_io import asset_file

def bundle(root, atlas_schemas=None):
    libraries={}
    def obj(index,oid):
        if index not in libraries:libraries[index]=asset_file(root/f'sharedassets{index}.assets')
        return libraries[index].objects[oid]
    stream=io.BytesIO()
    refs={}
    def put(name,payload):
        refs[name]=[stream.tell(),len(payload)]
        stream.write(payload)
    def png(name,image):
        raw=io.BytesIO()
        image.save(raw,'PNG',compress_level=2)
        put(name,raw.getvalue())
    for key,index,oid in [('menuFont',0,68),('clockFont',10,6528)]:
        put(key,bytes(obj(index,oid).read().m_FontData))
    for key,index,oid in [('logo',12,3254),('modern',39,134),('classic',39,211),('retroLogo',39,84)]:
        png(key,obj(index,oid).read().image)
    atlas=obj(0,73)
    oid=atlas.parse_monobehaviour_head().m_Script.path_id
    if atlas_schemas is None:
        # Standalone reader. The server supplies the schema it already loaded.
        meta=asset_file(root/'globalgamemanagers.assets')
        gen=TypeTreeGenerator(meta.unity_version)
        gen.load_local_dll_folder(str(root/'Managed'))
        nodes=schema(gen,meta.objects[oid].read())
    else:
        from UnityPy.helpers.TypeTreeNode import TypeTreeNode
        nodes=TypeTreeNode.from_list(atlas_schemas[str(oid)])
    contents=atlas.read_typetree(nodes=nodes,check_read=True)
    source=obj(0,51).read().image
    for ref in contents['mSprites']:
        if ref["name"] not in {"Heart","Arrow","Circle","A","B","X","Y","DPad","E","Q","F","R","Round","Button","Black","White","Square","Triangle"}:continue
        x,y,w,h=(ref[k] for k in ("x","y","width","height"))
        png('atlas'+ref["name"],source.crop((x,y,x+w,y+h)))
    meta=json.dumps(refs,separators=(',',':')).encode()
    return struct.pack('<I',len(meta))+meta+stream.getvalue()

if __name__=='__main__':
    tables=json.load(sys.stdin.buffer) if '--schema' in sys.argv else None
    sys.stdout.buffer.write(bundle(Path(sys.argv[1]),tables))
