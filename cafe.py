"""Bind the installed café minigame's serialized food, customer and sprite references."""
import io,json,struct,sys
from pathlib import Path
import UnityPy
from school import Coordinates

def tables(root,level,records,script_for,schema_for):
    coords=Coordinates(level)
    def fields(kind):
        return next(item["fields"] for item in records.values() if item["type"]==kind)
    def obj(reader):
        return reader.read_typetree(nodes=schema_for(script_for(reader)),check_read=True)
    def library(ref):
        name=Path(level.externals[ref["m_FileID"]-1].path).name
        return UnityPy.load(str(root/name)).file
    items=fields('FoodMenu')['foodItems']['array']
    packages=library(items[0])
    food=[]
    for ref in items:
        f=obj(packages.objects[ref["m_PathID"]])
        food.append([f["m_Name"],f["cookTimeMultiplier"],f["largeSprite"]["m_PathID"],f["smallSprite"]["m_PathID"]])
    prefabs=[]
    for ref in fields('CustomerSpawner')['customerPrefabs']:
        customer=packages.objects[ref['m_PathID']].read()
        components={script_for(c).m_ClassName:c for c in
            (packages.objects[entry.component.path_id] for entry in customer.m_Component) if c.type.name=="MonoBehaviour"}
        f=obj(components['AIController'])
        hair=[r['m_PathID'] for r in obj(components['CharacterHairPlacer'])['hairSprites']]
        prefabs.append([bool(f['Male']),f['distanceThreshold'],hair])
    assert len(prefabs)==len(fields('CustomerSpawner')['customerPrefabs'])
    for field in ('leftBounds','rightBounds'):
        coords.point(fields("YandereController")[field]["m_PathID"])
    parent=fields("FoodMenu")["menuSlotParent"]["m_PathID"]
    coords.point(parent,True)
    for child in coords.children[parent]:
        coords.point(child,True)
    coords.point(fields("FoodMenu")["menuSelector"]["m_PathID"])
    plate=obj(packages.objects[fields("ServingCounter")["platePrefab"]["m_PathID"]])
    return dict(foods=food,prefabs=prefabs,points=coords.points,cool=plate['timeToCool'])

def packet(root):
    """Read only the installed scenes' sprites, animation tracks and draw order."""
    payload=io.BytesIO()
    sprites={}
    rooms={}
    clips={}
    for idx in (26,27):
        level=UnityPy.load(str(root/f"level{idx}")).file
        library=UnityPy.load(str(root/f"sharedassets{idx}.assets")).file
        coords=Coordinates(level)
        scene=[]
        for ident,reader in library.objects.items():
            if reader.type.name=='AnimationClip':
                clip=reader.read_typetree()
                keys=clip["m_ClipBindingConstant"]["pptrCurveMapping"]
                if not keys:continue
                name=clip["m_Name"]
                if name=="Tray" and len(keys)==7:name="Chef Tray"
                events=[]
                for event in clip["m_Events"]:
                    if event["functionName"] in ("HairPose","PositionTray"):
                        x,y=map(float,event["data"].split(","))
                    elif event["functionName"]=="WalkPose":
                        x,y=0,event["floatParameter"]
                    else:continue
                    events.append([round(event["time"],5),round(x*100),round(y*100)])
                clips[name]=[clip["m_MuscleClip"]["m_StopTime"],[f'{idx}/{r["m_PathID"]}' for r in keys],events]
                continue
            if reader.type.name!='Sprite':continue
            sprite=reader.read()
            tex=library.objects.get(sprite.m_RD.texture.path_id)
            if not tex:continue
            base=tex.read().m_Name
            if base.startswith("Xbox"):continue
            src=sprite.image
            # Unity stores the pivot in the untrimmed frame. The decoded image
            # is a tight sub-rectangle and its vertical origin is at the top.
            offset=sprite.m_RD.textureRectOffset
            x=round(offset.x-sprite.m_Pivot.x*sprite.m_Rect.width)
            y=round(sprite.m_Pivot.y*sprite.m_Rect.height-offset.y-src.height)
            pos=payload.tell()
            src.save(payload,"PNG",compress_level=1)
            border=sprite.m_Border
            sprites[f'{idx}/{ident}']=[sprite.m_Name,x,y,pos,payload.tell()-pos,
                [round(n) for n in (border.x,border.w,border.z,border.y)]]
        for rid,obj in level.objects.items():
            if obj.type.name!='SpriteRenderer':continue
            render=obj.read()
            ref=render.m_Sprite
            if not ref.path_id:continue
            sheet=Path(level.externals[ref.file_id-1].path).stem.removeprefix('sharedassets')
            key=f'{sheet}/{ref.path_id}'
            if key not in sprites:continue
            entity=level.objects[render.m_GameObject.path_id].read()
            m=coords.transform(entity.m_Component[0].component.path_id)
            scene.append([entity.m_Name,key,*[round(float(n),4) for n in (*m[:3,3],m[0,0],m[1,1])],
                render.m_FlipX,render.m_SortingOrder,render.m_DrawMode,round(render.m_Size.x*100),
                round(render.m_Size.y*100),rid])
        rooms[idx]=sorted(scene,key=lambda r:(r[8],-r[4]))
    raw=json.dumps(dict(sprites=sprites,rooms=rooms,clips=clips),separators=(',',':')).encode()
    return struct.pack('<I',len(raw))+raw+payload.getvalue()

if __name__=="__main__":
    sys.stdout.buffer.write(packet(Path(sys.argv[1])))
