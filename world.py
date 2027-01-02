"""Read visible built-in mesh components of a local level into an in-memory WebGL frame.
The bridge runs in its own process so the native typetree reader stays separate from
the generated MonoBehaviour schemas used by the gameplay interpreter.
"""

import io, json, struct, sys, time
from types import SimpleNamespace
from pathlib import Path
from collections import Counter
import numpy as np
from asset_io import asset_file
from UnityPy.helpers.MeshHelper import MeshHandler


def xyz(v):
    return v.x, v.y, v.z


def matrix(t):
    q = t.m_LocalRotation
    x, y, z, w = q.x, q.y, q.z, q.w
    m = np.array(
        [
            [
                1 - 2 * (y * y + z * z),
                2 * (x * y - z * w),
                2 * (x * z + y * w),
                t.m_LocalPosition.x,
            ],
            [
                2 * (x * y + z * w),
                1 - 2 * (x * x + z * z),
                2 * (y * z - x * w),
                t.m_LocalPosition.y,
            ],
            [
                2 * (x * z - y * w),
                2 * (y * z + x * w),
                1 - 2 * (x * x + y * y),
                t.m_LocalPosition.z,
            ],
            [0, 0, 0, 1],
        ],
        dtype="f",
    )
    m[:3, :3] *= xyz(t.m_LocalScale)
    return m


def flat(m):
    return m.round(5).flatten().tolist()


def round_obstacle(m, collider):
    """Return the broad-phase box and the world-space capsule inside it."""
    axes = m[:3, :3]
    center = axes @ np.array(xyz(collider.m_Center)) + m[:3, 3]
    scales = np.linalg.norm(axes, axis=0)
    direction = getattr(collider, "m_Direction", None)
    segment = np.zeros(3)
    if direction is None:  # SphereCollider
        radius = collider.m_Radius * max(scales)
    else:
        radius = collider.m_Radius * max(scales[i] for i in range(3) if i != direction)
        length = scales[direction]
        if length > 1e-6:
            half = max(0., collider.m_Height * length / 2 - radius)
            segment = axes[:, direction] * (half / length)
    bounds = np.eye(4)
    bounds[:3, :3] *= 2 * (radius + abs(segment))
    bounds[:3, 3] = center
    return flat(bounds), np.round([radius, *segment], 6).tolist()


def geometry(mesh, *, skin=False, tree=False):
    ambient = None
    # Read the interleaved vertex streams directly for static batches.
    v = mesh.m_VertexData
    count = v.m_VertexCount
    if (
        count
        and v.m_DataSize
        and mesh.m_IndexBuffer
        and all(s.topology == 0 for s in mesh.m_SubMeshes)
    ):
        raw = v.m_DataSize if isinstance(v.m_DataSize, (memoryview,bytes)) else bytes(v.m_DataSize)
        ch = v.m_Channels
        sizes = (4, 2, 1, 1, 2, 2, 1, 1, 2, 2, 4, 4)
        strides = {}
        for c in ch:
            if c.dimension & 15:
                strides[c.stream] = max(
                    strides.get(c.stream, 0),
                    c.offset + (c.dimension & 15) * sizes[c.format],
                )

        def attr(i, n):
            if i >= len(ch) or not ch[i].dimension:
                return np.zeros((count, n), "f")
            c = ch[i]
            dtype = (
                "f4",
                "f2",
                "u1",
                "i1",
                "u2",
                "i2",
                "u1",
                "i1",
                "u2",
                "i2",
                "u4",
                "i4",
            )[c.format]
            off = sum(
                (s * count + 15) & ~15 for k, s in strides.items() if k < c.stream
            )
            a = np.ndarray(
                (count, n),
                dtype=dtype,
                buffer=raw,
                offset=off + c.offset,
                strides=(strides[c.stream], sizes[c.format]),
            )
            if 2 <= c.format <= 5:
                a = a / np.iinfo(dtype).max
            return a

        vertices = np.column_stack((attr(0, 3), attr(1, 3), attr(4, 2))).astype("<f4")
        if tree and len(ch)>3 and ch[3].dimension & 15 == 4:
            ambient = attr(3, 4)[:, 3]
        if skin:
            width = ch[12].dimension & 15 if len(ch)>=14 else 0
            # Rigidly weighted accessories omit the weight stream. Their
            # one stored bone index still addresses the full character rig.
            if width==0 and len(ch)>=14 and ch[13].dimension & 15 == 1:
                weights,joints=np.ones((count,1),dtype="<f4"),attr(13,1)
            elif 1<=width<=4 and ch[13].dimension & 15 == width:
                weights,joints=attr(12,width),attr(13,width)
            else:
                raise ValueError("Invalid number of skin influences")
        size = 4 if mesh.m_IndexFormat else 2
        indices = np.frombuffer(
            mesh.m_IndexBuffer if isinstance(mesh.m_IndexBuffer, (bytes,memoryview)) else bytes(mesh.m_IndexBuffer), dtype="<u" + str(size)
        ).astype("<u4")
        groups = []
        for sub in mesh.m_SubMeshes:
            a = sub.firstByte // size
            groups.append((a, sub.indexCount))
            if sub.baseVertex:
                indices[a : a + sub.indexCount] += sub.baseVertex
    else:
        h = MeshHandler(mesh)
        h.process()
        count = len(h.m_Vertices)

        # Some meshes store four-component normals. The shader expects exactly 3+3+2.
        def channel(values, width):
            if values is None or not len(values):
                return np.zeros((count, width), "f")
            return np.asarray(values, "f").reshape(count, -1)[:, :width]

        vertices = np.column_stack(
            (channel(h.m_Vertices, 3), channel(h.m_Normals, 3), channel(h.m_UV0, 2))
        ).astype("<f4")
        if tree and h.m_Colors is not None and len(h.m_Colors)==count:
            rgba = channel(h.m_Colors, 4)
            if rgba.shape[1]==4:
                ambient = rgba[:, 3]
        if skin:
            weights, joints = h.m_BoneWeights, h.m_BoneIndices
        groups = []
        parts = []
        offset = 0
        for tris in h.get_triangles():
            part = np.array(tris, dtype="<u4").ravel()
            groups.append((offset, len(part)))
            offset += len(part)
            parts.append(part)
        indices = np.concatenate(parts)
    if (
        vertices.shape != (count, 8)
        or not len(indices)
        or indices.max() >= count
        or not np.isfinite(vertices).all()
    ):
        raise ValueError("invalid vertex stream")
    if skin:
        weights = np.asarray(weights, dtype="<f4")
        joints = np.asarray(joints, dtype="<u2")
        if weights.ndim==2 and weights.shape[1]<4:
            pad=((0,0),(0,4-weights.shape[1]))
            weights=np.pad(weights,pad)
            joints=np.pad(joints,pad)
        if (weights.shape != (count,4) or joints.shape != (count,4)
                or not np.isfinite(weights).all() or joints.max() >= len(mesh.m_BindPose)):
            raise ValueError("Invalid skin weights or joint references")
        return vertices, indices, groups, weights, joints
    if tree:
        # Tree Creator uses the vertex alpha channel for ambient shading.
        # Meshes without authored colours receive the full ambient light.
        if ambient is None:
            ambient = np.ones(count, "f")
        vertices = np.column_stack((vertices,ambient)).astype("<f4",copy=False)
    return vertices, indices, groups


class World:
    def __init__(self, path, level, *, source=None, mip_limit=None):
        self.path = path
        self.level = level
        self.center = (0, -75)
        self.files = {}
        self.scene = self.load(source or "level" + str(level))
        self.mip_limit = mip_limit or (1024 if level==10 else 256 if level==12 else 512)
        self.textures = {}
        self.meshes = {}
        self.materials = {}
        self.buf = bytearray()
        self.out = dict(
            level=level,
            objects=[],
            meshes=[],
            materials=[],
            textures=[],
            boxes=[],
            markers=[],
            cameras=[],
        )
        self.errors = Counter()
        self.visibility = {}
        self.variants = {}

    def load(self, name):
        if name not in self.files:
            f = self.path / name
            if not f.is_file():
                f = self.path / "Resources" / name
            self.files[name] = asset_file(f)
        return self.files[name]

    def resolve(self, file, ptr):
        if not ptr.path_id:
            return None
        if ptr.file_id:
            file = self.load(Path(file.externals[ptr.file_id - 1].path).name)
        return file.objects[ptr.path_id]

    def add(self, buf):
        offset = len(self.buf)
        self.buf.extend(buf)
        self.buf.extend(bytes((-len(self.buf)) % 4))
        return [offset, len(buf)]

    def log(self, where, exc):
        self.errors[where] += 1
        if self.errors[where] <= 2:
            print(where, repr(exc)[:180], file=sys.stderr, flush=True)

    def texture(self, f, ptr):
        obj = self.resolve(f, ptr)
        if obj is None or obj.type.name != "Texture2D":
            return -1
        key = (obj.assets_file.name, obj.path_id)
        if key in self.textures:
            return self.textures[key]
        self.textures[key] = -1
        try:
            tex = obj.read()
            stream = tex.m_StreamData
            if not tex.image_data and stream and stream.path:
                with (self.path / Path(stream.path).name).open("rb") as file:
                    file.seek(stream.offset)
                    tex.image_data = file.read(stream.size)
            # Choose an existing mip for WebGL memory limits. Decoding happens in RAM.
            limit = self.mip_limit
            # The street's large facade sheets include lettering, doors and
            # window displays. Keep the next supplied mip for nearby storefronts.
            if self.level == 28 and tex.m_Name in {
                "BarberShopTexture","BookShopTexture","RamenShopTexture","ToyShopTexture",
                "MaidCafeTexture","LingerieStoreTexture","GameStoreTexture","SaikouStoreTexture",
                "GiftStoreTexture_1989","GiftStoreTexture_202X","ConvenienceStoreTexture",
                "EightiesConvenienceStoreTexture"}:
                limit = 1024
            if tex.m_TextureFormat in (10, 12):
                n = tex.m_MipCount or 1
                while n > 1 and max(tex.m_Width, tex.m_Height) > limit:
                    n -= 1
                    skip = (
                        ((tex.m_Width + 3) // 4)
                        * ((tex.m_Height + 3) // 4)
                        * (8 if tex.m_TextureFormat == 10 else 16)
                    )
                    tex.image_data = tex.image_data[skip:]
                    tex.m_Width = max(1, tex.m_Width // 2)
                    tex.m_Height = max(1, tex.m_Height // 2)
            image = tex.image
            # The desk and these opaque tool atlases use alpha as a secondary
            # mask. Preserve the diffuse RGB before resizing premultiplies it.
            if tex.m_Name in {"CounselorDeskTexture", "ImprovisedWeapons", "BladedWeapons", "RenaAxe", "Katana"}:
                image=image.convert("RGB")
            # Crunched textures often contain only the source level. Generate
            # the render mip in memory instead of sending unused full-size maps.
            factor=max(tex.m_Width,tex.m_Height)//limit
            if factor>1:
                if getattr(self, "channel_mip", False) and image.mode == "RGBA":
                    # Packed normal, specular and emission channels carry
                    # independent signals. Premultiplication corrupts RGB
                    # wherever a different signal happens to reach zero.
                    from PIL import Image
                    image = Image.merge("RGBA", [band.reduce(factor) for band in image.split()])
                else:
                    image=image.reduce(factor)
            packet = io.BytesIO()
            image.save(packet, "PNG", compress_level=1)
            self.textures[key] = len(self.out["textures"])
            self.out["textures"].append(self.add(packet.getvalue()))
        except Exception as ex:
            self.log("texture", ex)
        return self.textures[key]

    def material(self, ptr, source=None):
        source = source or self.scene
        key = (source.name, ptr.file_id, ptr.path_id) if ptr else (None, 0, 0)
        if key in self.materials:
            return self.materials[key]
        info = [-1, [1, 1, 1, 1], [1, 1, 0, 0], False]
        try:
            obj = self.resolve(source, ptr) if ptr else None
            if obj and obj.type.name == "Material":
                mat = obj.read()
                props = mat.m_SavedProperties
                color = dict(props.m_Colors).get("_Color")
                if color:
                    info[1] = [color.r, color.g, color.b, color.a]
                env = dict(props.m_TexEnvs)
                main = env.get("_MainTex") or env.get("_BaseMap")
                if main:
                    shop = self.street_maps.get(key) if hasattr(self,"street_maps") else None
                    info[0] = self.texture(self.scene,shop) if shop else self.texture(obj.assets_file, main.m_Texture)
                    info[2] = [
                        main.m_Scale.x,
                        main.m_Scale.y,
                        main.m_Offset.x,
                        main.m_Offset.y,
                    ]
                info[3] = (
                    mat.m_CustomRenderQueue >= 3000 or "glass" in mat.m_Name.lower()
                )
                if self.level==12 and mat.m_Name=="ToonWater" and "_SurfaceNoise" in env and "_SurfaceDistortion" in env:
                    colors=dict(props.m_Colors)
                    def channels(name):
                        c=colors[name]
                        return [c.r,c.g,c.b,c.a]
                    floats=dict(props.m_Floats)
                    noise=self.texture(obj.assets_file,env["_SurfaceNoise"].m_Texture)
                    distortion=self.texture(obj.assets_file,env["_SurfaceDistortion"].m_Texture)
                    info=[noise,channels("_WaterColor"),[1,1,0,0],"ToonWater",dict(
                        distortion=distortion,shallow=channels("_DepthGradientShallow"),deep=channels("_DepthGradientDeep"),
                        foam=channels("_FoamColor"),speed=channels("_SurfaceNoiseScroll")[:2],
                        amount=floats["_SurfaceDistortionAmount"],cutoff=floats["_SurfaceNoiseCutoff"])]
                if mat.m_Name in {"WaterWhite","WaterPlane","WaterRipples","WaterBlue","WaterFountainMain","FallingWaterHighlight","FallingWaterCastShaddow","CalmWaterShadowCast"}:
                    info[3]=mat.m_Name
                elif hasattr(self,"surface_shaders") and len(info)==4:
                    import optics_data
                    info.append(optics_data.surface(self,obj.assets_file,mat,props,env))
                if self.level in (12,39):
                    import fountain
                    if mat.m_Name in fountain.MATERIALS:
                        params=fountain.describe(self,obj.assets_file,mat)
                        if params:info[4:]=[params]
        except Exception as ex:
            self.log("material", ex)
        self.materials[key] = len(self.out["materials"])
        self.out["materials"].append(info)
        return self.materials[key]

    def street_layout(self, controllers, classic, night):
        scene=controllers["StreetScene"]
        manager=next(o["fields"] for o in scene.values() if o["type"]=="StreetManagerScript")
        self.visibility={}
        if classic:
            from video_camera import bind_overlay
            bind_overlay(self,scene)
            # StreetManagerScript.BecomeEighties replaces the artwork on
            # these two dedicated materials, retaining the original UVs.
            self.street_maps={}
            for shop in ("Konbini","GiftShop"):
                renderer=self.scene.objects[manager[shop]["m_PathID"]].read()
                mat=renderer.m_Materials[0]
                ref=manager["Eighties"+shop]
                self.street_maps[(self.scene.name,mat.file_id,mat.path_id)]=SimpleNamespace(
                    file_id=ref["m_FileID"],path_id=ref["m_PathID"])
            self.visibility[manager["KenchoShip"]["m_PathID"]]=False
        if not classic or not night:
            actor=self.scene.objects[manager["Yakuza"]["m_PathID"]].read()
            owner=self.scene.objects[actor.m_GameObject.path_id].read()
            transform=self.scene.objects[owner.m_Component[0].component.path_id].read()
            parent=self.scene.objects[transform.m_Father.path_id].read()
            self.visibility[parent.m_GameObject.path_id]=False
        for field,show in {
            "EightiesObjects":classic, "ModernObjects":not classic,
            "EightiesCivilians":classic, "ModernCivilians":not classic,
            "MaidPrompt":night,"MaidLabel":night,"InvertedSphere":night,
        }.items():
            values=manager[field]
            for ref in values if isinstance(values,list) else [values]:
                if ref and ref["m_PathID"]:self.visibility[ref["m_PathID"]]=show

    def home_layout(self, controllers, classic):
        """Resolve era changes through the level's HomeCameraScript references."""
        from home_props import add_props
        add_props(self,controllers,classic)
        home=controllers["HomeScene"]
        if classic:
            from video_camera import bind_overlay
            bind_overlay(self,home)
        camera=next(c["fields"] for c in home.values() if c["type"]=="HomeCameraScript")
        self.visibility={945:False,4786:False}
        if not classic:
            # Local monitor sprites used by the level's ChooseWebsite panel.
            self.out['monitor']=[self.texture(self.scene,SimpleNamespace(file_id=f,path_id=v)) for f,v in
                ((11,55),(3,1873),(3,1883),(3,2715),(3,2074))]
        for key,show in {
            "EightiesRoom":classic,"ModernDayRoom":not classic,
            "EightiesCarpet":classic,"ModernCarpet":not classic,
            "EightiesObjectsToEnable" if classic else "EightiesObjectsToDisable":classic,
        }.items():
            refs=camera[key]
            for value in refs if isinstance(refs,list) else [refs]:
                self.visibility[value["m_PathID"]]=show
        if classic:
            for ref in [*camera["ModernObjectsToDisable"],camera["CassetteTapes"],camera["ComputerScreen"]]:
                self.visibility[ref["m_PathID"]]=False
        for name,enabled in (("Triggers",not classic),("EightiesTriggers",classic)):
            trigger=home[str(camera[name][1]["m_PathID"])]["fields"]["m_GameObject"]
            obj=self.scene.objects[trigger["m_PathID"]].read()
            transform=self.scene.objects[obj.m_Component[0].component.path_id].read()
            parent=self.scene.objects[transform.m_Father.path_id].read()
            self.visibility[parent.m_GameObject.path_id]=enabled

    def write_grid(self,grid):
        classic=getattr(grid,"classic",None)
        sale=getattr(grid,"sale",None)
        modern_grid=grid.scan()
        if self.out.get("pedestrians"):
            from street_people import routes
            routes(self.out["pedestrians"],grid,modern_grid)
        self.out['grid']=self.add(modern_grid)
        if classic is not None:self.out['classicGrid']=self.add(classic.scan())
        if sale is not None:
            # Only the sale props differ. Store changed 16-bit samples.
            other=np.frombuffer(sale.scan(),dtype="<u2")
            delta=np.flatnonzero(other!=np.frombuffer(modern_grid,dtype="<u2"))
            self.out['saleGrid']=self.add(np.column_stack((delta,other[delta])).astype("<u4").tobytes())

    def read(self, grid=None, scan_only=False, index_only=False):
        g = {}
        tr = {}
        filt = {}
        actors = {}
        render = []
        boxes = []
        colliders = []
        cams = []
        for i, obj in self.scene.objects.items():
            kind = obj.type.name
            if kind not in (
                "GameObject",
                "Transform",
                "MeshFilter",
                "MeshRenderer",
                "BoxCollider","MeshCollider","SphereCollider","CapsuleCollider",
                "Camera",
                "SkinnedMeshRenderer",
            ):
                continue
            o = obj.read()
            if kind == "GameObject":
                # Both roots are active in the serialized school. Tag them
                # before descending into the child meshes and colliders.
                if self.level==12 and grid:
                    if o.m_Name=="SchoolNewspaperBoard":self.variants[i]=2
                    elif o.m_Name=="MetalDetectors":self.variants[i]=4
                g[i] = (o.m_Name, self.visibility.get(i,o.m_IsActive), o.m_Layer)
            elif kind == "Transform":
                tr[i] = o
                actors[o.m_GameObject.path_id] = i
            elif kind == "MeshFilter":
                filt[o.m_GameObject.path_id] = o.m_Mesh
            elif getattr(o,"m_Enabled",False):
                if kind == "SkinnedMeshRenderer" and not o.m_Bones:
                    # Some environments store time-of-day variations as blend shapes.
                    # Render only unrigged scenery in its serialized base pose.
                    filt[o.m_GameObject.path_id] = o.m_Mesh
                    render.append(o)
                elif kind == "MeshRenderer":
                    render.append(o)
                elif kind == "BoxCollider":
                    boxes.append(o)
                elif kind in ("MeshCollider","SphereCollider","CapsuleCollider") and not o.m_IsTrigger:
                    colliders.append((kind,o))
                elif kind == "Camera":
                    cams.append(o)
        if not scan_only and (self.level in (10,28) or self.level==12 and index_only):
            import optics_data
            optics_data.collect(self,g,tr,actors,matrix)
        if self.level in (5,12):
            # This tree is rigged for a story event. The campus can display its
            # serialized bind pose just like other static scenery in the area.
            for obj in self.scene.objects.values():
                if obj.type.name!="SkinnedMeshRenderer":continue
                o=obj.read()
                if not o.m_Enabled or not o.m_Bones:continue
                k=o.m_GameObject.path_id
                node=actors.get(k)
                parent=tr[node].m_Father.path_id if node else 0
                if parent and g[tr[parent].m_GameObject.path_id][0]=="NewMythTree":
                    filt[k]=o.m_Mesh
                    render.append(o)
                    self.out.setdefault("tree",{"objects":[]})["objects"].append(k)
        ident = np.eye(4, dtype="f")
        cache = {}

        def transform(t):
            if t in cache:
                return cache[t]
            o = tr[t]
            name, active, _ = g[o.m_GameObject.path_id]
            parent = o.m_Father.path_id
            if not active:
                m = None
                root = ""
            else:
                m, root = transform(parent) if parent in tr else (ident, name)
                if self.level==12 and self.variants and parent in tr:
                    era=self.variants.get(tr[parent].m_GameObject.path_id)
                    if era:self.variants.setdefault(o.m_GameObject.path_id,era)
                if m is not None:
                    m = m @ matrix(o)
            cache[t] = m, root
            return m, root

        if self.level==12 and "tree" in self.out:
            for k,(name,active,_) in g.items():
                if name=="NewTree" and k in actors:
                    tid=actors[k]
                    t=tr[tid]
                    m,_=transform(tid)
                    if m is not None:
                        self.out["tree"].update(pivot=flat(m),parent=flat(transform(t.m_Father.path_id)[0]),scale=xyz(t.m_LocalScale))
                        break
        for o in cams:
            k = o.m_GameObject.path_id
            if k not in actors:
                continue
            m, r = transform(actors[k])
            if m is not None:
                self.out["cameras"].append(
                    [g[k][0], flat(m), getattr(o, "field_of_view", 60)]
                )
        classic=getattr(grid,"classic",None)
        sale=getattr(grid,"sale",None)
        modern=(grid,) if sale is None else (grid,sale)
        # Concert scenery has runtime collision only during its performance.
        stage_objects=set(grid.settings.get("stageObjects",())) if grid else set()
        def grids(key):
            if key in stage_objects:return ()
            if classic is None:return (grid,)
            era=self.variants.get(key)
            # The optional detector posts are outside the student navigation
            # mask. Do not bake them into either year's permanent paths.
            if era==4:return ()
            if era==3 and sale is not None:return (sale,)
            return modern if era==1 else (classic,) if era==2 else (*modern,classic)

        movable_cleanup = set(grid.settings.get("movableCleanup", ())) if grid else set()
        for o in boxes:
            k = o.m_GameObject.path_id
            if k not in actors or k in movable_cleanup:
                continue
            m, r = transform(actors[k])
            if m is None:
                continue
            loc = ident.copy()
            loc[:3, 3] = xyz(o.m_Center)
            loc[:3, :3] *= xyz(o.m_Size)
            b = m @ loc
            layer=g[k][2]
            # In both gardens the two inclined walkable faces on each bridge
            # are Default-layer boxes. The nav scan otherwise sees only the
            # flat terrain under the deck and a wall at either end.
            if grid and layer==0 and not o.m_IsTrigger:
                parent=tr[actors[k]].m_Father.path_id
                if parent in tr and g[tr[parent].m_GameObject.path_id][0].startswith("bridge_wood_") and abs(b[1,0])+abs(b[1,2])>.01:
                    layer=8
            trigger=bool(o.m_IsTrigger)
            # The emergency gate has a proximity script instead of a
            # DoorScript. Keep the original trigger out of the navigation
            # grid, but give the physical panel its real hinge and volume.
            if self.level==12 and trigger and g[k][0]=="Door":
                parent=tr[actors[k]].m_Father.path_id
                root=tr[parent].m_Father.path_id if parent in tr else 0
                if root in tr and g[tr[root].m_GameObject.path_id][0]=="EmergencyExit":
                    self.out["emergencyExit"]=dict(id=k,pivot=flat(transform(parent)[0]),
                        at=transform(root)[0][:3,3].tolist())
                    trigger,layer=False,26
            self.out["boxes"].append([g[k][0], flat(b), trigger, layer,k])
            if classic is not None:self.out["boxes"][-1].append(self.variants.get(k,0))
            if grid and not o.m_IsTrigger:
                for scan in grids(k):scan.box(g[k][0],layer,b)
        # Student navigation uses a coarse occupancy grid. Player movement
        # needs the actual desk, trunk and post shapes even before a cell
        # has streamed in. Do not bake actors or inactive event stand-ins.
        if self.level in (10,12):
            for kind,o in colliders:
                k=o.m_GameObject.path_id
                if kind=="MeshCollider" or k not in actors or k in movable_cleanup:continue
                name,_,layer=g[k]
                if layer not in (0,1,21):continue
                m,root=transform(actors[k])
                if m is None or root in ("DisabledManagers","HauntedObjects","Family"):continue
                bounds,shape=round_obstacle(m,o)
                if shape[0]>0:
                    self.out["boxes"].append([name,bounds,False,layer,k,self.variants.get(k,0),shape])
        if grid:
            for kind,o in colliders:
                k=o.m_GameObject.path_id
                if k not in actors:continue
                m,_=transform(actors[k])
                if m is None:continue
                layer=g[k][2]
                if kind=="MeshCollider":
                    if grid.solid & (1<<layer) and o.m_Mesh.path_id:
                        vertices,indices,_=geometry(self.resolve(self.scene,o.m_Mesh).read())
                        points=vertices[:,:3]@m[:3,:3].T+m[:3,3]
                        for scan in grids(k):scan.mesh(layer,points,indices)
                else:
                    center=m[:3,:3]@np.array(xyz(o.m_Center))+m[:3,3]
                    scales=np.linalg.norm(m[:3,:3],axis=0)
                    radius=o.m_Radius*max(scales[0],scales[2])
                    for scan in grids(k):scan.round(layer,center,radius,getattr(o,'m_Height',0)*scales[1])
            # Campus adds contacts from renderer bounds before finalizing
            # all its navigation grids. Other levels can scan immediately.
            if not index_only or scan_only:self.write_grid(grid)
            if scan_only:
                return self.packet()
        for k, (name, active, _) in g.items():
            if (
                name
                in (
                    "YandereChan",
                    "Yandere-chan",
                    "HomeYandereChan",
                    "ExitTrigger",
                    "SchoolEntrance",
                    "MainCamera",
                    "HomeCamera",
                )
                and k in actors
            ):
                m, r = transform(actors[k])
                if m is not None:
                    self.out["markers"].append([name, flat(m)])
        print(
            "Nodes",
            len(g),
            "renderers",
            len(render),
            "boxes",
            len(self.out["boxes"]),
            file=sys.stderr,
            flush=True,
        )
        pending = {}
        # These pickup meshes are stored under an inactive debug group.
        # Recover only their visuals, without loading siblings or colliders.
        deliveries = set(grid.settings.get("deliveryObjects", ())) if grid else set()
        for o in render:
            k = o.m_GameObject.path_id
            if k not in actors or k not in filt:
                continue
            m, root = transform(actors[k])
            if m is None and k in deliveries:
                from school import Coordinates
                m = Coordinates(self.scene).transform(actors[k])
            if m is None or root in (
                "HomeCamera",
                "MainCamera",
                "HomeYandereChan",
                "Yandere-chan",
                "YandereChan",
                "UI Root",
                "UI Root (2D)",
            ):
                continue
            if self.level == 10 and root in (
                "SenpaiScene",
                "Basement",
            ):
                continue
            if self.level==12:
                if g[k][0]=="MysteriousOcclusionProblemSolver":
                    self.out["stairOccluder"]=k
                elif g[k][0]=="BD_ChangingBooth_Curtain":
                    # ChangingBoothScript.Start opens the otherwise closed
                    # fabric across the entrance to each unoccupied booth.
                    o.m_BlendShapeWeights=[0.,100.]
            batch = getattr(o, "m_StaticBatchInfo", None) or SimpleNamespace(
                firstSubMesh=0, subMeshCount=0
            )
            ptr = filt[k]
            if ptr.path_id:
                pending.setdefault((ptr.file_id, ptr.path_id), []).append(
                    (ptr, o, m, batch,k)
                )
        if index_only:
            return pending
        for instances in pending.values():
            ptr = instances[0][0]
            try:
                obj = self.resolve(self.scene, ptr)
                if not obj:
                    continue
                model = obj.read()
                selected = []
                for _, o, m, batch, go in instances:
                    start = batch.firstSubMesh if batch.subMeshCount else 0
                    end = (
                        start + batch.subMeshCount
                        if batch.subMeshCount
                        else len(model.m_SubMeshes)
                    )
                    for idx in range(start, min(end, len(model.m_SubMeshes))):
                        if self.level == 12:
                            b = model.m_SubMeshes[idx].localAABB
                            c = np.array(xyz(b.m_Center))
                            e = np.array(xyz(b.m_Extent))
                            if not batch.subMeshCount:
                                c = m[:3, :3] @ c + m[:3, 3]
                                e = np.abs(m[:3, :3]) @ e
                            if (
                                abs(c[0] - self.center[0]) > e[0] + 44
                                or abs(c[2] - self.center[1]) > e[2] + 44
                            ):
                                continue
                        mats = o.m_Materials
                        mat = mats[min(len(mats) - 1, idx - start)] if mats else None
                        selected.append(
                            (idx, None if batch.subMeshCount else flat(m), mat,self.variants.get(go,0))
                        )
                if not selected:
                    continue
                vertices, indices, groups = geometry(model)
                # Retain only referenced submeshes and vertex ranges in this region.
                chunks = []
                order = {}
                ranges = []
                offset = 0
                for idx, _, _, _ in selected:
                    if idx in order:
                        continue
                    lo, n = groups[idx]
                    chunks.append(indices[lo : lo + n])
                    order[idx] = len(ranges)
                    ranges.append((offset, n))
                    offset += n
                indices = np.concatenate(chunks)
                if len(order) < len(groups):
                    used, indices = np.unique(indices, return_inverse=True)
                    vertices = vertices[used]
                geo = len(self.out["meshes"])
                if self.level==10 and model.m_Name=='BD_Bedroom_DayTime':
                    # HomeCameraScript applies the second blend shape at night.
                    pose=vertices.copy()
                    ids=None if len(order)==len(groups) else {int(old):new for new,old in enumerate(used)}
                    shapes=model.m_Shapes
                    frame=shapes.shapes[shapes.channels[1].frameIndex]
                    for delta in shapes.vertices[frame.firstVertex:frame.firstVertex+frame.vertexCount]:
                        dest=delta.index if ids is None else ids.get(delta.index)
                        if dest is None:continue
                        pose[dest,:3]+=xyz(delta.vertex)
                        pose[dest,3:6]+=xyz(delta.normal)
                    self.out['nightPose']=(geo,self.add(pose.tobytes()))
                self.out["meshes"].append(
                    [
                        self.add(vertices.tobytes()),
                        self.add(indices.astype("<u4").tobytes()),
                        ranges,
                    ]
                )
                for idx, m, ptr, variant in selected:
                    record=[geo, m, self.material(ptr), order[idx]]
                    if variant:
                        record.extend([None,variant])
                    self.out["objects"].append(record)
            except Exception as ex:
                self.log("mesh", ex)
        self.out["errors"] = dict(self.errors)
        print(
            "Stats",
            [(k, len(v)) for k, v in self.out.items() if isinstance(v, list)],
            len(self.buf),
            self.errors,
            file=sys.stderr,
            flush=True,
        )
        return self.packet()

    def packet(self):
        meta = json.dumps(self.out, separators=(",", ":"), allow_nan=False).encode()
        meta += b" " * (-len(meta) % 4)
        return struct.pack("<I", len(meta)) + meta + self.buf


if __name__ == "__main__":
    start = time.monotonic()
    w = World(Path(sys.argv[1]), int(sys.argv[2]))
    if len(sys.argv)>=5 and not sys.argv[3].startswith("--"):
        w.center = (int(sys.argv[3]), int(sys.argv[4]))
    grid=None
    if "--street" in sys.argv:
        import street_people
        data = json.load(sys.stdin)
        w.street_layout(data,"--classic" in sys.argv,"--night" in sys.argv)
        grid = street_people.populate(w,data["StreetScene"])
    if "--home" in sys.argv:
        w.home_layout(json.load(sys.stdin),"--classic" in sys.argv)
    if "--grid" in sys.argv:
        from navigation import Grid
        grid=Grid(json.load(sys.stdin))
    blob = w.read(grid,"--scan" in sys.argv)
    print("Load seconds", round(time.monotonic() - start, 2), file=sys.stderr)
    if "--info" in sys.argv:
        print(w.out["markers"][:7])
        print([b for b in w.out["boxes"] if "Exit" in b[0]][:2])
    else:
        sys.stdout.buffer.write(blob)
