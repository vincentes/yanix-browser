"""Read camera-distance displays and the active school colour preset."""
from pathlib import Path
import numpy as np

from asset_io import asset_file
from world import matrix, xyz


def read(root, level, records, libraries, script_for, schema_for):
    manager = next(r["fields"] for r in records.values() if r["type"] == "StudentManagerScript")

    def item(ptr):
        return level.objects[ptr["m_PathID"]]

    def component(obj):
        return obj.read_typetree(nodes=schema_for(script_for(obj)), check_read=True)

    def target(ptr):
        if not ptr.file_id:
            return level.objects[ptr.path_id].read()
        name = Path(level.externals[ptr.file_id - 1].path).name
        if name not in libraries:
            libraries[name] = asset_file(root / name)
        return libraries[name].objects[ptr.path_id].read()

    def pose(tr):
        # A mirror can have negative local X scale to flip its UVs. Camera
        # rotations inherit the parent's quaternion, never the handedness.
        world, rotation = np.eye(4), np.eye(3)
        while True:
            local = matrix(tr)
            rotation = (local[:3, :3] / xyz(tr.m_LocalScale)) @ rotation
            world = local @ world
            if not tr.m_Father.path_id:
                break
            tr = level.objects[tr.m_Father.path_id].read()
        return dict(at=world[:3, 3].round(6).tolist(), forward=rotation[:, 2].round(6).tolist(),
                    up=rotation[:, 1].round(6).tolist())

    mirrors = []
    for ref in manager["MirrorsAndMonitors"]:
        control = component(item(ref))
        if not control["MirrorBlocker"]["m_PathID"]:
            continue
        camera = item(control["MyCamera"]).read()
        image = target(camera.m_TargetTexture)
        tr = item(control["RenderTarget"]).read()
        mirrors.append(dict(renderer=control["MyRenderer"]["m_PathID"],
                            blocker=control["MirrorBlocker"]["m_PathID"],
                            width=image.m_Width, height=image.m_Height, fov=camera.field_of_view,
                            near=camera.near_clip_plane, far=camera.far_clip_plane, **pose(tr)))

    # QualityManagerScript selects the third filter on the school camera.
    filters = []
    owner = item(manager["MainCamera"]).read().m_GameObject.path_id
    for entry in level.objects[owner].read().m_Component:
        obj = level.objects[entry.component.path_id]
        if obj.type.name == "MonoBehaviour":
            script = script_for(obj)
            if script and script.m_ClassName == "CameraFilterPack_Colors_Adjust_PreFilters":
                filters.append(component(obj))
    grade = filters[2] if len(filters) > 2 else {}
    # QualityManager points at the camera on top of the school view. Other
    # RetroCameraEffect components belong to cutscenes, loading and defeat.
    quality = component(item(manager["QualityManager"]))
    video = component(item(quality["EightiesEffects"]))
    tint = component(item(quality["Tint"]))
    from video_camera import profile
    retro = profile(video, tint)
    return dict(window=manager["Window"]["m_PathID"], mirrors=mirrors, retro=retro,
                nashville=grade.get("FadeFX", 0) if grade.get("filterchoice") == 4 else 0)


def bind(world, settings):
    """Mark the original shared pane and camera-backed surfaces before batching."""
    if not settings:
        return

    def material(renderer_id):
        renderer = world.scene.objects[renderer_id].read()
        slot = world.material(renderer.m_Materials[0])
        return renderer.m_GameObject.path_id, world.out["materials"][slot]

    _, pane = material(settings["window"])
    pane[4]["schoolWindow"] = True
    mirrors = []
    for config in settings["mirrors"]:
        go, row = material(config["renderer"])
        _, blocker = material(config["blocker"])
        row[4]["maps"] = {"blocker": blocker[0]}
        row[4]["schoolMirror"] = True
        mirrors.append(dict(**config, name=row[4]["name"], era=world.variants.get(go, 0)))
    world.out["display"] = dict(mirrors=mirrors, nashville=settings["nashville"])
    if settings.get("retro"):
        from video_camera import bind as bind_video
        bind_video(world, settings["retro"])

