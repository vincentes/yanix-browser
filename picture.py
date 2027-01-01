"""Decode a referenced display texture directly into the session pipe."""
from pathlib import Path
import sys
from types import SimpleNamespace

def texture_image(root, obj):
    tex=obj.read()
    stream=tex.m_StreamData
    # UnityPy's fallback searches the whole installation for a stream. The
    # installed player stores it beside its assets, with a byte range per map.
    if not tex.image_data and stream and stream.path:
        path=root/Path(stream.path).name
        if path.suffix=='.resS' and path.is_file() and not path.is_symlink():
            with path.open('rb') as src:
                src.seek(stream.offset)
                tex.image_data=src.read(stream.size)
            if len(tex.image_data)!=stream.size:raise ValueError("Truncated display texture")
    return tex.image

if __name__=="__main__":
    if sys.argv[2]=='42' and sys.argv[3].startswith('chapter-'):
        from story_chapters import image
        sys.stdout.buffer.write(image(Path(sys.argv[1]),sys.argv[3]))
        sys.exit(0)
    from world import World
    w=World(Path(sys.argv[1]),int(sys.argv[2]))
    file_id,path_id=map(int,sys.argv[3].split("-"))
    obj=w.resolve(w.scene,SimpleNamespace(file_id=file_id,path_id=path_id))
    if obj.type.name!="Texture2D":raise ValueError("Expected display texture")
    texture_image(w.path,obj).save(sys.stdout.buffer,"PNG",compress_level=1)
