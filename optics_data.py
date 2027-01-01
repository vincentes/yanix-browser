"""Read lighting, surface and plant details for the playable and title scenes."""
import numpy as np


def rgb(c):
    return [c.r, c.g, c.b]


def collect(world, names, transforms, by_object, matrix):
    spec = {"lights": {}}
    world.out["lighting"] = spec
    world.surface_shaders = {}
    if world.level == 12:
        import campus_air
        campus_air.collect(world, names, transforms, by_object, matrix)
    for obj in world.scene.objects.values():
        if obj.type.name == "RenderSettings":
            rs = obj.read()
            spec["ambient"] = rgb(rs.m_AmbientSkyColor)
            spec["fog"] = [rs.m_Fog, rs.m_LinearFogStart, rs.m_LinearFogEnd,
                           rs.m_FogDensity, *rgb(rs.m_FogColor)]
            if world.level == 10:
                continue
            mat = world.resolve(world.scene, rs.m_SkyboxMaterial)
            if not mat or mat.type.name != "Material":
                continue
            props = mat.read().m_SavedProperties
            env = dict(props.m_TexEnvs)
            faces = ["_" + side + "Tex" for side in
                     ("Right", "Left", "Up", "Down", "Back", "Front")]
            if all(k in env and env[k].m_Texture.path_id for k in faces):
                sides = [world.texture(mat.assets_file, env[k].m_Texture) for k in faces]
                if all(i >= 0 for i in sides):
                    spec["sky"] = sides
                    spec["tint"] = rgb(dict(props.m_Colors)["_Tint"])
                    floats = dict(props.m_Floats)
                    spec["exposure"] = floats.get("_Exposure", 1)
                    spec["rotation"] = floats.get("_Rotation", 0)
        elif obj.type.name == "Light":
            light = obj.read()
            go = light.m_GameObject.path_id
            name = names[go][0]
            if not light.m_Enabled or name not in {
                "Sun", "Light", "CeilingLight", "MonitorLight", "NightLight", "DayLight",
            }:
                continue
            # HomeCamera enables these lights when the clock changes, which
            # means some of their parents are inactive in the saved scene.
            tr = by_object[go]
            m = np.identity(4)
            while tr in transforms:
                node = transforms[tr]
                m = matrix(node) @ m
                tr = node.m_Father.path_id
            spec["lights"][name] = {
                "at": m[:3, 3].round(6).tolist(),
                "forward": (m[:3, 2] / np.linalg.norm(m[:3, 2])).round(6).tolist(),
                "color": rgb(light.m_Color), "power": light.m_Intensity,
                "range": light.m_Range, "shadow": light.m_Shadows.m_Strength,
            }


def surface(world, source, mat, props, env):
    shader = world.resolve(source, mat.m_Shader)
    if not shader:
        return {}
    key = (shader.assets_file.name, shader.path_id)
    if key not in world.surface_shaders:
        parsed = getattr(shader.read(), "m_ParsedForm", None)
        world.surface_shaders[key] = getattr(parsed, "m_Name", "") or ""
    style = world.surface_shaders[key]
    data = {"shader": style, "name": mat.m_Name}
    colors = dict(props.m_Colors)
    floats = dict(props.m_Floats)
    def layer(prop):
        entry = env.get(prop)
        return world.texture(source, entry.m_Texture) if entry and entry.m_Texture.path_id else -1
    if world.level in (12, 39) and style.startswith("Hidden/Nature/Tree Creator "):
        # Tree Creator packs tangent-space x/y into alpha and green, shininess
        # into red, and transmission/gloss into a second atlas. Bark and leaves
        # reference the same texture objects but use different lighting passes.
        normal = layer("_BumpSpecMap")
        translucency = layer("_TranslucencyMap")
        if min(normal, translucency) >= 0:
            data.update(normal=normal, ag=True, cutoff=floats.get("_Cutoff", .3),
                        maps={"translucency": translucency, "leafShadow": layer("_ShadowTex")},
                        tree={"leaves": "Leaves" in style,
                              "dependency": floats.get("_TranslucencyViewDependency", 0),
                              "shadow": floats.get("_ShadowStrength", 0),
                              "tint": rgb(colors["_TranslucencyColor"]) if "_TranslucencyColor" in colors else [1,1,1],
                              "specular": rgb(colors["_SpecColor"]) if "_SpecColor" in colors else [.5,.5,.5]})
    if world.level == 12 and style == "Legacy Shaders/Self-Illumin/Diffuse" and "_Illum" in env:
        data["illumin"] = floats.get("_Emission", 1.0)
        data["maps"] = {"illum": world.texture(source, env["_Illum"].m_Texture)}
    if world.level == 12 and style.startswith("Standard"):
        maps = {k: layer(prop) for k, prop in (("spec", "_SpecGlossMap"), ("metal", "_MetallicGlossMap"), ("emission", "_EmissionMap"))}
        if any(i >= 0 for i in maps.values()):
            data["maps"] = {k: i for k, i in maps.items() if i >= 0}
            data["smoothness"] = floats.get("_GlossMapScale", 1)
    if world.level == 12 and style == "Special/WindowRefractionEffect":
        data["maps"] = {"pane": layer("_Diffuse")}
        data.update(normal=layer("_RefractionNormal"), ag=True,
                    strength=floats.get("_RefractionIntensity", 1), pane=floats.get("_Opacity", 1))
    if style == "Abcight/PlanarGrassBlades":
        data["colors"] = [rgb(colors[k]) for k in ("_BladeBottomColor", "_BladeTopColor")]
        data["blade"] = [floats["_"+key] for key in ("BladeHeight", "BladeHeightRandom", "BladeWidth", "BladeWidthRandom", "BladeBend")]
        data["lod"] = [floats["_TessellationFalloffStart"], floats["_TessellationFalloffLength"]]
        data["wind"] = [*rgb(colors["_WindFrequency"]), floats["_WindStrength"]]
        if "_WindMap" in env:
            data["maps"] = {"wind": world.texture(source, env["_WindMap"].m_Texture)}
    if "Outline" in style and "_Outline" in floats:
        data["width"] = floats["_Outline"]
        if "_OutlineColor" in colors:
            data["ink"] = rgb(colors["_OutlineColor"])
    if "Cutout" in style or floats.get("_Mode") == 1:
        data["cutoff"] = floats.get("_Cutoff", .5)
    if style.startswith("Standard") or "Specular" in style:
        data["gloss"] = floats.get("_Glossiness", floats.get("_Shininess", .25))
        data["metal"] = floats.get("_Metallic", 0)
        if "_SpecColor" in colors:
            data["specular"] = rgb(colors["_SpecColor"])
        if "_EmissionColor" in colors and max(rgb(colors["_EmissionColor"])) > 0:
            data["emission"] = rgb(colors["_EmissionColor"])
    if "_BumpMap" in env and env["_BumpMap"].m_Texture.path_id:
        bump = env["_BumpMap"].m_Texture
        data["normal"] = world.texture(source, bump)
        data["strength"] = floats.get("_BumpScale", 1)
        # Both DXT5 and DXT5Crunched encode x in alpha and y in green.
        data["ag"] = world.resolve(source, bump).read().m_TextureFormat in (12, 29)
    return data

