"""Persistent level index for the local HTTP bridge.

The browser requests space by cell number and texture ID. All references are
assigned internally from active renderers. The worker never takes file names
or object paths from the tab. The two LRU caches are memory-only.
"""

from collections import defaultdict, OrderedDict
from pathlib import Path
from types import SimpleNamespace
import json
import struct
import sys
import time
import traceback

import numpy as np

from mesh_data import sections, static_mesh
from navigation import Grid
from world import World, geometry, flat, xyz


def packet(info, body=b""):
    header=json.dumps(info,allow_nan=False,separators=(",",":")).encode()
    header+=b" "*(-len(header)%4)
    return struct.pack("<I",len(header))+header+body


class Cache:
    def __init__(self,capacity):
        self.limit=capacity*1024*1024
        self.items=OrderedDict()
        self.bytes=0

    def put(self,key,value,size):
        while self.items and self.bytes+size>self.limit:
            self.bytes-=self.items.popitem(last=False)[1][0]
        self.items[key]=(size,value)
        self.bytes+=size
        return value

    def get(self,key):
        if key in self.items:
            self.items.move_to_end(key)
            return self.items[key][1]


def silhouette(name):
    # Keep a building's envelope and roof together across storeys. Exterior
    # casings and glass are separate renderers in the serialized batches.
    if "interior" in name:
        return False
    return (name.startswith(("exterior_", "roof_top_rail", "rooftop floor",
                             "m_roof_", "backdrop_", "gold ", "optimized leaf",
                             "optimized bark", "column exterior", "hm_exterior"))
            or name in {"column", "gold", "bd_big_clock", "clock face decoration",
                        "bd_decorative_objects", "new gate texture", "gate", "clouds",
                        "gym_exterior_texture", "gym_roof", "hillsoutsideschoolgrass"}
            or "exterior_window" in name or "exterior window" in name
            or name.startswith("window_glass_mat"))


def corridor(name):
    # Shared hallway surfaces run through whole wings and across stair landings.
    # Leave room-specific finishes, furniture and interactive doors in their
    # original cells so they can still be evicted floor by floor on phones.
    material=name.replace("_"," ")
    return (material.startswith(("interior wall", "interior exterior window wall",
                                 "interior window wall", "interior window frame",
                                 "interior double door wall", "staircase ",
                                 "floor corridor", "floor corner", "floor open corner",
                                 "floor end", "floor center", "column interior"))
            or material in {"floor 3 way", "floor 4 way", "ceiling support mat",
                             "ceiling all sides light", "floor left", "floor right"})


# These static meshes sometimes ship without a blocker, or with only a
# small capsule under the desk. Limit the fallback to solid, individual
# pieces. A whole batched room, archway or row is not a single obstacle.
solid_furniture={
    'classroomdesknew','genericclubprops_chairtexture','cookingclub_tablechair',
    'genericclubprops_bookshelve','genericclubprops_woodentable',
    'counselorloungechairtexture','counselordesktexture','drumseattexture',
}


def furniture_box(name,go,era,center,extent):
    x,y,z=map(float,center)
    w,h,d=map(float,extent)
    if name not in solid_furniture or not (.11<min(w,d) and max(w,d)<1.4 and .14<h<1.6):return
    bottom=y-h
    if abs(bottom-round(bottom/4)*4)>.05:return
    # Inset a little from the visual edge. Keep a clear aisle between
    # adjacent seats and clear headroom above each piece.
    box=np.diag([2*w-.04,2*h,2*d-.04,1.])
    box[:3,3]=x,y,z
    return [name,flat(box),False,21,go,era]


def room_obstacles(name,go,era,center,extent,baked):
    """Missing contacts on specific scenery, evaluated before cell streaming."""
    def block(x,y,z,width,height,depth,yaw=0):
        mat=np.diag([width,height,depth,1.])
        if yaw:
            a=np.deg2rad(yaw)
            c,s=np.cos(a),np.sin(a)
            mat[:3,:3]=np.array([[c,0,s],[0,1,0],[-s,0,c]])@mat[:3,:3]
        mat[:3,3]=x,y,z
        return [name,flat(mat),False,21,go,era]

    # The two sides of the divider belong to different materials in a
    # single building mesh. Stop at the opening to the changing area.
    if go==71654 and name=='m_wall_inside_roomb_bc':
        return [block(-22,1.5,47,.22,3,5.94)]
    # Both workstations are in one submesh. Use the desk edges in plan
    # view so the space between them, and the aisles, remain walkable.
    if go==104739 and name=='desk':
        return [block(-1.685,8.375,27.87,.95,.75,1.86,18),
                block(1.5,8.375,28.36,.95,.75,2.25,-14.6)]
    if go==104739 and name=='wood_table':
        return [block(-4.87,8.38,29.29,1.46,.76,.8)]
    x,y,z=map(float,center)
    w,h,d=map(float,extent)
    if name=='bluechairtexture':
        # The chairs around the gaming table are split at the seat.
        if not (.2<y-h-round((y-h)/4)*4<.3):return
    elif name not in ('shrinelamptexture','advertisingstand'):
        if baked or name not in ('cabinet01','counselorloungechairtexture','roundtabletexture',
                                  'drumtexture','bd_ia_trash_alts'):return
    if not (.1<min(w,d) and max(w,d)<1.7 and .16<h<1.5):return
    if name!='bluechairtexture' and abs(y-h-round((y-h)/4)*4)>.06:return
    return [block(x,y,z,2*w-.04,2*h,2*d-.04)]


class Campus(World):
    step=16
    def __init__(self,path,settings):
        super().__init__(path,12)
        self.pictures=[]
        self.sources=[]
        self.shape_weights={}
        self.tree_meshes=set()
        self.geometry_cache=Cache(256)
        self.maps=Cache(128)
        self.cells=defaultdict(list)
        self.bounds={}
        self.texture_reader=World(path,12,source="globalgamemanagers",mip_limit=256)
        self.texture_reader.files=self.files
        t=time.monotonic()
        grid=Grid(settings)
        if "eraObjects" in settings:
            for key,era in settings["eraObjects"].items():
                self.visibility[int(key)]=bool(era)
                if era:self.variants[int(key)]=era
            grid.classic=Grid(settings)
            if settings.get("bakeSale"):grid.sale=Grid(settings)
        self.outlines={int(go):rgb for go,rgb in settings.get("vision",{}).items()}
        plots={plot["go"]:plot for plot in settings.get("gardenPlots",())}
        event_objects=set(settings.get("eventObjects",[]))
        closed=settings.get("closedBox",{})
        moving=event_objects.union(settings.get("movingObjects",[]))
        portable=set(settings.get("portableObjects",[]))
        # Both robot hierarchies are enabled in the file. Their body and
        # accessories now follow one animated rig, including on day changes.
        self.visibility[1289]=self.visibility[22804]=False
        portable.update(settings.get("deliveryObjects",[]))
        pickup_cell=(0,0,-102,False)
        grouped=self.read(grid,index_only=True)
        import school_display
        school_display.bind(self,settings.get("display"))
        contacts={}
        extra={}
        initial=len(self.out['boxes'])
        blocked={row[4] for row in self.out['boxes'] if not row[2]}
        furniture=('desk','chair','table','shel','locker','bench','planter','cabinet')
        for instances in grouped.values():
            obj=self.resolve(self.scene,instances[0][0])
            if not obj: continue
            variants={}
            parts=sections(obj)
            for ref,renderer,matrix,batch,go in instances:
                weights=tuple(getattr(renderer,'m_BlendShapeWeights',()))
                if weights not in variants:
                    variants[weights]=len(self.sources)
                    self.sources.append(obj)
                    if any(weights):self.shape_weights[variants[weights]]=weights
                key=variants[weights]
                baked=batch.subMeshCount>0
                first=batch.firstSubMesh if baked else 0
                stop=first+batch.subMeshCount if baked else len(parts)
                transform=None if baked else flat(matrix)
                if baked and (go==settings.get('danceMachine') or go in moving):transform=flat(np.eye(4))
                for part in range(first,min(stop,len(parts))):
                    entry=parts[part]
                    center=entry['center']
                    extent=entry['extent']
                    if not baked:
                        center=matrix[:3,:3]@center+matrix[:3,3]
                        extent=np.abs(matrix[:3,:3])@extent
                    x,y,z=center.tolist()
                    if not all(np.isfinite(center)) or abs(x)>260 or abs(z)>300 or not -30<y<95:continue
                    ix,iz=round(x/self.step), round(z/self.step)
                    floor=-99 if extent[1]>2.35 else int(np.floor((y+.2)/4))
                    # Long surfaces have their own cell so they do not cause
                    # every object at the centre of the level to be resident.
                    large=bool(max(extent[0],extent[2])>10)
                    materials=renderer.m_Materials
                    mat=materials[min(len(materials)-1,part-first)] if materials else None
                    mid=self.material(mat)
                    row=self.out["materials"][mid]
                    if len(row)>4 and 'tree' in row[4]:
                        self.tree_meshes.add(key)
                    name=row[4].get("name","").lower() if len(row)>4 else ""
                    # Record the floor contact of static furniture before
                    # material batching removes its individual bounds.
                    if baked and transform is None and any(tag in name for tag in furniture):
                        w,h,d=map(float,extent)
                        bottom=y-h
                        level=round(bottom/4)*4
                        if h>.14 and .11<min(w,d) and max(w,d)<2 and abs(bottom-level)<.05:
                            contacts[go]=(x,level,z,w,d,self.variants.get(go,0))
                    if baked and transform is None and go not in blocked and name in solid_furniture:
                        volume=furniture_box(name,go,self.variants.get(go,0),center,extent)
                        if volume:
                            self.out['boxes'].append(volume)
                            blocked.add(go)
                    # Existing cabinet colliders cover only its two sides.
                    if (go not in blocked or name=='cabinet01') and go not in event_objects:
                        keypart=(go,name)
                        if keypart not in extra:
                            volumes=room_obstacles(name,go,self.variants.get(go,0),center,extent,baked)
                            if volumes:extra[keypart]=volumes
                    if go in portable:
                        cell=pickup_cell
                    elif silhouette(name):
                        cell=(round(x/(2*self.step)),round(z/(2*self.step)),-100,False)
                    elif corridor(name):
                        cell=(ix,iz,-101,large)
                    else:
                        cell=(ix,iz,floor,large)
                    if go in plots and part==first+1:
                        # The same plant texture can be tinted differently in
                        # the two stations. Assign independent materials and
                        # bind only the leaves to the station's script ID.
                        plot=plots[go]
                        ref=plot["texture"]
                        picture=self.texture(self.scene,SimpleNamespace(file_id=ref["m_FileID"],path_id=ref["m_PathID"]))
                        leaf=len(self.out["materials"])
                        self.out["materials"].append([picture,[1,1,1,1],[1,1,0,0],False])
                        self.cells[cell].append((key,part,leaf,flat(np.eye(4)) if baked else transform,plot["id"]))
                        continue
                    self.cells[cell].append((key,part,mid,transform,go))
                    if go==closed.get("go") and part==first:
                        ref=closed["mesh"]
                        model=self.resolve(self.scene,SimpleNamespace(file_id=ref["m_FileID"],path_id=ref["m_PathID"]))
                        # Swap visuals in the portable cell, keeping one collider.
                        if model is not None:
                            self.cells[cell].append((len(self.sources),0,mid,transform,closed["id"]))
                            self.sources.append(model)
                    p,q=center-extent,center+extent
                    if cell not in self.bounds:self.bounds[cell]=(p,q)
                    else:
                        lo,hi=self.bounds[cell]
                        self.bounds[cell]=(np.minimum(lo,p),np.maximum(hi,q))
        for volumes in extra.values():
            self.out['boxes'].extend(volumes)
        # A suggested route through a missing divider would now leave the
        # player stuck against it. Scan new obstacles in their own eras.
        for name,values,_,layer,_,era in self.out['boxes'][initial:]:
            box=np.asarray(values).reshape(4,4)
            if era in (0,1):grid.box(name,layer,box)
            if era in (0,2) and hasattr(grid,'classic'):grid.classic.box(name,layer,box)
            if era!=2 and hasattr(grid,'sale'):grid.sale.box(name,layer,box)
        self.write_grid(grid)
        self.out['furniture']=self.add(np.asarray(list(contacts.values()),dtype='<f4').tobytes())
        # Keep small corridor packets adjacent in the content packs. Loading
        # these first should never pull in an unrelated room's geometry.
        self.keys=sorted(self.cells,key=lambda k:(k==pickup_cell,k[2]!=-101))
        if pickup_cell in self.cells:
            self.out["portableCell"]=self.keys.index(pickup_cell)
        self.out["facades"]=[i for i,k in enumerate(self.keys) if k[2] in (-100,-101)]
        self.out["cells"]=[[*(self.bounds[k][0].round(3).tolist()),*(self.bounds[k][1].round(3).tolist()),len(self.cells[k])] for k in self.keys]
        self.out['textures']=[]
        # Preserve surface detail on nearby architecture and large silhouettes.
        # Small props stay on their original streaming budget.
        self.mip_limits = {i:1024 for i in self.out['lighting'].get('sky', [])}
        noise = self.out.get("retro", {}).get("noise", -1)
        if noise >= 0:
            self.mip_limits[noise] = 512
        self.channel_mips=set()
        entrance_maps={}
        for row in self.out['materials']:
            if len(row)<5:continue
            maps=row[4].get('maps',{})
            self.channel_mips.update(i for i in (row[4].get("normal",-1),*maps.values()) if i>=0)
            if row[0]<0:continue
            name=row[4].get('name','').lower()
            # Fence diamonds, the gilt school crest and fine hedge cutouts
            # need their authored sampler as well as their original atlas.
            if name in {'tilingtrellis','new gate texture','gate',
                    'hedge_leaves_02_d+a','hedge_leaves_d+a','hedge_d','longwalkwaypetals','walkway'}:
                index=row[0]
                if index not in entrance_maps:
                    tex=self.resolve(*self.pictures[index]).read()
                    sampler=tex.m_TextureSettings
                    entrance_maps[index]=[tex.m_MipCount>1,sampler.m_FilterMode,sampler.m_Aniso]
                row[4]['sampling']=entrance_maps[index]
                self.mip_limits[index]=1024
            if 'tree' in row[4]:
                # These few shared maps occupy most of the skyline. Keeping
                # their full mip also prevents premultiplying packed normals.
                for i in (row[0],row[4]['normal'],*row[4]['maps'].values()):
                    if i>=0:self.mip_limits[i]=1024
            elif name in {'walkway','walkway right','walkway left','longwalkwaypetals',
                          'classroomboardprops','classroomshelves','windows_light'}:
                self.mip_limits[row[0]]=1024
            elif any(tag in name for tag in ('pillar','classroom','column','desk','entrance','gate texture','boardprops')):
                self.mip_limits.setdefault(row[0],512)
            if any(n in name for n in ('walkway','floor','pavement','driveway','sakura','cherry','exterior','grass','tree','fountain','wall','locker','path','hedge','schoolground')):
                self.mip_limits.setdefault(row[0],512)
        self.out["mapCount"]=len(self.pictures)
        self.out["meshCount"]=len(self.sources)
        self.metadata=self.packet()
        self.buf.clear()
        print("Campus ready",len(self.sources),"meshes",len(self.keys),"cells",len(self.pictures),"maps",round(time.monotonic()-t,1),"s",file=sys.stderr,flush=True)

    def texture(self,source,ptr):
        obj=self.resolve(source,ptr)
        if not obj or obj.type.name!="Texture2D":return -1
        key=(obj.assets_file.name,obj.path_id)
        if key not in self.textures:
            self.textures[key]=len(self.pictures)
            self.pictures.append((source,ptr))
        return self.textures[key]

    def read_images(self,ids):
        body=bytearray()
        refs=[]
        decoder=self.texture_reader
        for index in ids:
            if not 0<=index<len(self.pictures):raise IndexError(index)
            cached=self.maps.get(index)
            if cached is None:
                decoder.buf.clear()
                decoder.out["textures"].clear()
                decoder.textures.clear()
                decoder.mip_limit = self.mip_limits.get(index, 256)
                decoder.channel_mip = index in self.channel_mips
                slot=decoder.texture(*self.pictures[index])
                if slot<0:
                    refs.append(None)
                    continue
                offset,size=decoder.out["textures"][slot]
                cached=self.maps.put(index,bytes(decoder.buf[offset:offset+size]),size)
            refs.append([len(body),len(cached)])
            body.extend(cached)
        return packet({"textures":refs,"ids":ids},body)

    def several(self,ids):
        chunks=[self.cell(i) for i in ids]
        return packet({"lengths":list(map(len,chunks))},b"".join(chunks))

    def warm(self):
        found=set(self.out['lighting'].get('sky', []))
        if self.out.get("blossom",-1)>=0:found.add(self.out["blossom"])
        facades=set(self.out.get("facades",()))
        for i,(x1,y1,z1,x2,y2,z2,n) in enumerate(self.out["cells"]):
            dist=max(0,x1,-x2)**2+max(0,z1+75,-75-z2)**2
            if i in facades:
                if dist>72**2:continue
            elif dist>39**2 or max(y1,-y2)>7:continue
            self.cell(i)
            for _,_,mat,_,_ in self.cells[self.keys[i]]:
                tex=self.out["materials"][mat][0]
                if tex>=0:found.add(tex)
                row=self.out["materials"][mat]
                if len(row)>4:
                    if row[4].get("normal",-1)>=0:found.add(row[4]["normal"])
                    found.update(i for i in row[4].get("maps",{}).values() if i>=0)
        self.read_images(sorted(found))
        return b"OK"

    def read_geometry(self,key):
        geo=self.geometry_cache.get(key)
        if geo is None:
            weights=self.shape_weights.get(key)
            model=self.sources[key].read() if weights else static_mesh(self.sources[key])
            v,i,r=geometry(model,tree=key in self.tree_meshes)
            # Bone-free skinned scenery still uses authored blend shapes. The
            # gym's three curtain channels, for example, default to fully open.
            if weights:
                shapes=model.m_Shapes
                for weight,channel in zip(weights,shapes.channels):
                    if not weight or not channel.frameCount:continue
                    frame=channel.frameIndex
                    blend=shapes.shapes[frame]
                    factor=weight/(shapes.fullWeights[frame] or 100)
                    for d in shapes.vertices[blend.firstVertex:blend.firstVertex+blend.vertexCount]:
                        v[d.index,:3]+=np.asarray(xyz(d.vertex))*factor
                        v[d.index,3:6]+=np.asarray(xyz(d.normal))*factor
            geo=self.geometry_cache.put(key,(v,i,r),v.nbytes+i.nbytes)
        return geo

    def cell(self,index):
        if not 0<=index<len(self.keys):raise IndexError(index)
        groups=self.cells[self.keys[index]]
        body=bytearray()
        objects=[]
        meshes=[]
        static=defaultdict(list)
        dynamic={}
        def emit(vertices,indices):
            a=len(body)
            body.extend(vertices[:,:8].astype("<f4",copy=False).tobytes())
            b=len(body)
            body.extend(indices.astype("<u4",copy=False).tobytes())
            meshes.append([[a,b-a],[b,len(body)-b],[[0,len(indices)]]])
            if vertices.shape[1]==9:
                # Store occlusion separately so ordinary batches retain
                # their original stride. Zero means no occlusion.
                shade=np.rint(np.clip(1-vertices[:,8],0,1)*255).astype("u1")
                meshes[-1].append([len(body),len(shade)])
                body.extend(shade.tobytes())
                body.extend(bytes((-len(body))%4))
            return len(meshes)-1
        for key,part,mat,transform,go in groups:
            era=self.variants.get(go,0)
            color=self.outlines.get(go)
            if transform is not None and (key,part) in dynamic:
                objects.append([dynamic[key,part],transform,mat,0,go,era,color])
                continue
            try:
                vertices,indices,ranges=self.read_geometry(key)
                if key in self.tree_meshes:
                    material=self.out["materials"][mat]
                    if len(material)<5 or 'tree' not in material[4]:
                        vertices=vertices[:,:8]
                start,count=ranges[part]
                if not count:continue
                tri=indices[start:start+count]
                lo,hi=int(tri.min()),int(tri.max())+1
                if hi-lo>count*2:
                    used,idx=np.unique(tri,return_inverse=True)
                    v=vertices[used]
                else:
                    v=vertices[lo:hi]
                    idx=tri-lo
                if transform is None:
                    static[mat,era,color].append((v,idx))
                else:
                    target=dynamic[key,part]=emit(v,idx)
                    objects.append([target,transform,mat,0,go,era,color])
            except Exception as e:
                self.log("campus mesh",e)
        for (mat,era,color),items in static.items():
            offset=0
            chunks=[]
            for verts,indices in items:
                chunks.append(indices+offset)
                offset+=len(verts)
            index=emit(np.concatenate([pair[0] for pair in items]),np.concatenate(chunks))
            objects.append([index,None,mat,0,0,era,color])
        return packet({"meshes":meshes,"objects":objects,"textures":[]},body)


def main():
    reader=sys.stdin.buffer
    config=json.loads(reader.readline())
    campus=Campus(Path(sys.argv[1]),config)
    output=sys.stdout.buffer
    for line in reader:
        try:
            op,ids=json.loads(line)
            if op=="index":data=campus.metadata
            elif op=="cells":data=campus.several(ids)
            elif op=="warm":data=campus.warm()
            elif op=="maps":data=campus.read_images(ids)
            else:raise ValueError("Unknown resource")
        except Exception:
            traceback.print_exc()
            data=b""
        output.write(struct.pack("<I",len(data)))
        output.write(data)
        output.flush()
        del data


if __name__=="__main__":
    main()
