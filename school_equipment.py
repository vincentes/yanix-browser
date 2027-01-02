"""Held and recoverable objects need their own geometry after a cell unloads."""

from types import SimpleNamespace

import numpy as np

from world import flat, geometry, matrix, xyz


def fixtures(settings):
    scene = settings["data"]["SchoolScene"]
    places = settings["locations"]["SchoolScene"]
    # Only the selected piece of hardware enters play. Its geometry must
    # be available even when that scene instance starts out inactive.
    hardware = next((row["fields"]["Hardware"] for row in scene.values()
                     if row["type"] == "HardwareManagerScript"), [])
    from_home = {str(ref["m_PathID"]) for ref in hardware[1:] if ref.get("m_PathID")}
    def in_inventory(meta):
        name = meta["name"]
        return (meta["type"] == "WeaponScript" and meta["active"] and
                "From Home" not in name and "Delinquent" not in name and
                name not in {"Fragile Knife", "KitchenKnifeInBlock"})

    return {k: scene[k]["fields"] for k, meta in places.items() if k in from_home or in_inventory(meta)}


def rest_pose(points):
    """Choose a broad resting face from the actual model, in grip coordinates."""
    center = points.mean(axis=0)
    vertices = points - center
    # Start on both sides of the narrowest axis. Improve the support plane
    # by tilting it in smaller steps while the centre of mass can be lowered.
    _, axes = np.linalg.eigh(vertices.T @ vertices)
    directions = np.array([[x, y, z] for x in (-1, 0, 1) for y in (-1, 0, 1)
                           for z in (-1, 0, 1)], dtype=float)
    up = axes[:, 0]
    if np.max(vertices @ up) < -np.min(vertices @ up):
        up = -up
    for step in (.3, .1, .04, .017, .006, .002, .0007, .0002):
        options = up + directions * step
        options /= np.linalg.norm(options, axis=1)[:, None]
        up = options[np.argmax((vertices @ options.T).min(axis=0))]
    along = axes[:, -1]
    if along[2] < 0:
        along = -along
    right = np.cross(up, along)
    right /= np.linalg.norm(right)
    pose = np.eye(4)
    pose[:3, :3] = [right, up, np.cross(right, up)]
    pose[:3, 3] = -pose[:3, :3] @ center
    pose[1, 3] = .001 - np.min(points @ up)
    return flat(pose)


def build(world, tools):
    scene = world.scene
    world.surface_shaders = {}
    meshes = []
    cache = {}
    items = {}

    def read(i):
        return scene.objects[i].read()

    def asset(ref):
        return SimpleNamespace(file_id=ref["m_FileID"], path_id=ref["m_PathID"])

    def shape(ref):
        obj = world.resolve(scene, ref)
        key = obj.assets_file.name, obj.path_id
        if key not in cache:
            model = obj.read()
            vertices, indices, groups = geometry(model)
            cache[key] = len(meshes), vertices[:, :3]
            # WeaponScript animates channel 0 of each coiled item. The deltas
            # are in mesh space, before the renderer's (sometimes 100x) scale.
            morph = []
            shapes = model.m_Shapes
            if shapes and shapes.channels:
                index = shapes.channels[0].frameIndex
                frame = shapes.shapes[index]
                weight = 100 / (shapes.fullWeights[index] or 100)
                positions = np.zeros((len(vertices), 3), dtype="<f4")
                normals = np.zeros_like(positions)
                for delta in shapes.vertices[frame.firstVertex:frame.firstVertex + frame.vertexCount]:
                    positions[delta.index] = xyz(delta.vertex)
                    normals[delta.index] = xyz(delta.normal)
                morph = [world.add((v * weight).tobytes()) for v in (positions, normals)]
            meshes.append([world.add(vertices.tobytes()), world.add(indices.tobytes()), groups, morph])
        return cache[key]

    def parts(tool, classic):
        pieces, bounds = [], []
        saw = classic and tool["WeaponID"] == 7
        wand = classic and tool["WeaponID"] == 14

        def visit(gid, parent=None):
            go = read(gid)
            if wand and gid == tool["ModernObject"]["m_PathID"]:
                return
            if parent is not None and not go.m_IsActive and not (wand and gid == tool["EightiesObject"]["m_PathID"]):
                return
            components = {scene.objects[c.component.path_id].type.name: c.component.path_id
                          for c in go.m_Component}
            node = read(components["Transform"])
            renderer = components.get("SkinnedMeshRenderer")
            if "MeshFilter" in components:
                renderer = components.get("MeshRenderer")
            main = renderer == tool["MyRenderer"]["m_PathID"]
            local = matrix(node)
            if main and saw:
                local[:3, 3] = [.005, .045, -.0075]
            transform = parent @ local if parent is not None else np.eye(4)
            if renderer:
                render = read(renderer)
                # The coiled items are SkinnedMeshRenderers. Their authored
                # packed state is the base mesh with zero unravel weight.
                mesh = read(components["MeshFilter"]).m_Mesh if "MeshFilter" in components else render.m_Mesh
                if main and saw:
                    mesh = asset(tool["EightiesCircularSaw"])
                if render.m_Enabled and mesh.path_id and render.m_Materials:
                    idx, vertices = shape(mesh)
                    materials = [world.material(ref) for ref in render.m_Materials]
                    override = tool["EightiesCircularSawTexture"]
                    if main and classic and override["m_PathID"]:
                        atlas = world.texture(scene, asset(override))
                        original = world.out["materials"][materials[0]]
                        materials[0] = len(world.out["materials"])
                        world.out["materials"].append([atlas, *original[1:]])
                    blade = components["Transform"] == tool["Blade"]["m_PathID"]
                    pieces.append([idx, flat(transform), materials, blade])
                    bounds.append(vertices @ transform[:3, :3].T + transform[:3, 3])
            for child in node.m_Children:
                visit(read(child.path_id).m_GameObject.path_id, transform)

        visit(tool["m_GameObject"]["m_PathID"])
        if not pieces:
            return None
        return dict(parts=pieces, rest=rest_pose(np.concatenate(bounds)))

    for key, tool in tools.items():
        modern = parts(tool, False)
        if not modern:
            continue
        record = dict(modern=modern,
                      rotation=[tool["CustomRotation"][axis] for axis in ("x", "y", "z")])
        if tool["SkinnedMesh"]["m_PathID"]:
            record["unravel"] = [[tool[name][axis] for axis in ("x", "y", "z")]
                                 for name in ("UnravelPosition", "UnravelRotation")]
        if tool["WeaponID"] in (7, 14) or tool["EightiesCircularSawTexture"]["m_PathID"]:
            record["classic"] = parts(tool, True)
        items[key] = record
    return dict(items=items, meshes=meshes)
