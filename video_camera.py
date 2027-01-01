"""Settings for the installed 1989 camera pass. Only references and scalars cross workers."""
from types import SimpleNamespace


def profile(video, tint):
    fields = {key: video[key] for key in (
        "noiseTexture", "staticIntensity", "displacementAmplitude", "displacementFrequency",
        "displacementSpeed", "chromaticAberration", "vignette", "bottomHeight", "bottomIntensity",
        "radialIntensity", "radialCurvature", "scanlineSize", "scanlineIntensity", "gammaScale")}
    fields["filter"] = tint["filterchoice"]
    fields["tint"] = tint["FadeFX"]
    return fields


def bind(world, settings):
    video = settings.copy()
    ref = video.pop("noiseTexture")
    noise = SimpleNamespace(file_id=ref["m_FileID"], path_id=ref["m_PathID"])
    video["noise"] = world.texture(world.scene, noise)
    world.out["retro"] = video


def bind_overlay(world, records):
    """Skip the inactive alternate UI camera and the unused portrait cameras."""
    for record in records.values():
        if record["type"] != "EightiesEffectEnablerScript":
            continue
        control = record["fields"]
        camera = world.scene.objects[control["m_GameObject"]["m_PathID"]].read()
        if not control["m_Enabled"] or not camera.m_IsActive:
            continue
        effect = records.get(str(control["EightiesEffects"]["m_PathID"]))
        tint = records.get(str(control["EightiesFilter"]["m_PathID"]))
        if effect and tint:
            settings = profile(effect["fields"], tint["fields"])
            # Home tints after the tape pass. Street uses the same preset
            # before it, as determined by the components on the UI camera.
            order = [part.component.path_id for part in camera.m_Component]
            settings["tintFirst"] = order.index(control["EightiesFilter"]["m_PathID"]) < order.index(control["EightiesEffects"]["m_PathID"])
            bind(world, settings)
            return
