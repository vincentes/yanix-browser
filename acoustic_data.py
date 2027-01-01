"""Local game Foley, walking surfaces and positional sound sources.

Only the selected non-musical effects have endpoints. Bank filenames and byte
ranges stay on the local server, just like dialogue. No exported audio files.
"""
from pathlib import Path
import re
import numpy as np
from asset_io import asset_file
from school import Coordinates
from world import xyz


# The scene materials refer to eight different takes per gait.
STEP = re.compile(r"(?:(?:Wood|Dirt|YS_FS_Grass_)?(?:Walk|Run)|Carpet(?:Walk|Run)0|(?:Walk|Run)Bare)[1-8]")
EQUIP = re.compile(r"Equip(?:Axe|Bat|BoxCutter|CircularSaw|Dumbbell|Katana|Knife|RitualKnife|Scissors|Screwdriver|Scythe|Shovel|Syringe|Wand|Wrench)")
# Only these short effects may be triggered directly from a managed
# AudioSource. Doors, footsteps and equipped items use the contact system
# instead, so there is no second copy of the same movement.
CONTROLLER_EFFECTS = frozenset("""
    BucketFill BucketEmpty PickingUpBleach PourBleach DispenseCan VendingMachineBang Thud
    ShrineOpen ShrineClose OpenDrawer CloseDrawer MangaMove CashRegister
    IncineratorOpen IncineratorClose IncineratorActivate CurtainSound Washing
    DumpInAcid Woodchipper MovingStoneSlab SwingingDoorOpen SwingingDoorShut
    UI_Swoosh1 UI_Swoosh4 UI_PhoneForward UI_PhoneSelect UI_PhoneBack
    UI_WeaponMenuSelect UI_WeaponMenuOpen UI_WeaponMenuClose
    HeadmasterSitDown HeadmasterStandUp Shock Crumple
    RustlingClothUp RustlingClothDown RustlingClothIn RustlingClothOut
    AirBlast FingerSnap InsertCoin Sewing DigSound PinDownSFX DramaticWriting
    MetalDoorCreakOpen IronMaidenSlamShut SandbagThud PepperSpray SixTakedown
    SixSnarl1 SixSnarl2 SixSnarl3 SixSnarl4 SixSnarl5
""".split()) | {"Water Bubbling"}
CONTACT_EFFECT = re.compile(r"(?:WaterThunk|Thunk|Water Plop )[1-9]\d*")
EFFECTS = CONTROLLER_EFFECTS | frozenset("""
    DoorOpen SlidingDoorOpen SlidingDoorShut SwingingDoorOpen SwingingDoorShut
    PhoneVibrate CameraShutter UI_Paper UI_Swoosh UI_PageBack UI_PageForward
    Slam ClothSound RustlingClothIn RustlingClothOut RustlingClothDown RustlingClothUp
    YandereVisionActivate YandereVisionDeactivate YandereVisionDrone
    Wind AirVentDrone PoolAmbience FountainDrops Splash Impact PickUp Schoolbell
    MetalDoorCreakOpen CloseDrawer FingerSnap Walla heartbeat-1 heartbeat-2
    BigWaterSplash WaterSplash WaterThrow DipMop SweepMop Sewing SlidingDoorOpenLoud AirBlast Alarm
""".split()) | {"Birdsong Nature"}


def allowed(name):
    return name in EFFECTS or CONTACT_EFFECT.fullmatch(name) or STEP.fullmatch(name) or EQUIP.fullmatch(name) or re.fullmatch(r"Water Plop ?[0-9]+", name)


def library(root, libraries, name):
    if name not in libraries:
        libraries[name] = asset_file(root / name)
    return libraries[name]


class SoundBank:
    def __init__(self):
        self.records = []
        self.clips = {}
        self.worlds = {}
        self.surfaces = {}
        self.managed = {}

    def scan(self, root, libraries):
        # The same take can be referenced by multiple levels. Prefer the
        # version shared by the bedroom and school, in that order.
        for number in (10, 12, 21, 28, 31, 44):
            lib = library(root, libraries, f"sharedassets{number}.assets")
            for obj in lib.objects.values():
                if obj.type.name != "AudioClip":
                    continue
                name = obj.peek_name()
                if number == 44 and name != "Walla":continue
                if not name or not allowed(name):
                    continue
                if name in CONTROLLER_EFFECTS or CONTACT_EFFECT.fullmatch(name) or EQUIP.fullmatch(name):
                    self.managed.setdefault(f"sharedassets{number}.assets", {})[obj.path_id] = name
                if name in self.clips:
                    continue
                clip = obj.read()
                item = clip.m_Resource
                if not item or not item.m_Source or not item.m_Size:
                    continue
                self.records.append([Path(item.m_Source).name, item.m_Offset, item.m_Size,
                                     clip.m_Channels, clip.m_Frequency])
                self.clips[name] = [len(self.records), round(clip.m_Length, 4)]
        return dict(clips=self.clips, worlds=self.worlds)

    def controllers(self, level, bindings):
        """Bind local clip references without sending native bank paths."""
        clips = {}
        for fid, external in enumerate(level.externals, 1):
            for pid, name in self.managed.get(Path(external.path).name, {}).items():
                if name in self.clips:
                    clips[f"{fid}-{pid}"] = [name, self.clips[name][1]]
        sources = {}
        coords = Coordinates(level)
        for record in bindings.values():
            kind = record["type"]
            # Keep buttons and notifications centred. Machines and
            # workbenches stay fixed at their authored world positions.
            physical = kind in ("HeadmasterScript", "VendingMachineScript", "WorkbenchScript", "WashingMachineScript", "WoodChipperScript")
            carried = kind in ("BookbagScript", "ContainerScript", "TrashCanScript")
            for field in ("MyAudio", "MyAudioSource"):
                ref = record["fields"].get(field)
                if not isinstance(ref, dict) or ref.get("m_FileID"):
                    continue
                pid = ref.get("m_PathID")
                src = level.objects.get(pid)
                if not src or src.type.name != "AudioSource":
                    continue
                source = src.read_typetree()
                clip = source.get("m_Resource") or source.get("m_audioClip") or {}
                key = f"{clip.get('m_FileID')}-{clip.get('m_PathID')}"
                if not (physical or carried) and key not in clips:
                    continue
                point = None
                if physical:
                    go = level.objects[source["m_GameObject"]["m_PathID"]].read()
                    tid = go.m_Component[0].component.path_id
                    coords.point(tid)
                    point = coords.points[tid][:3]
                sources[str(pid)] = [clips.get(key, [None])[0], point, source.get("m_Volume", 1), source.get("m_Pitch", 1)]
        return dict(clips=clips, sources=sources)

    def add_scene(self, root, name, level, floors, libraries, script_for, schema_for):
        coords = Coordinates(level)
        areas, emitters = [], []
        self.worlds[name] = dict(floors=areas, emitters=emitters)
        for data in floors:
            ptr = data.get("Sound")
            if not ptr or not ptr.get("m_FileID") or not data.get("m_Enabled"):
                continue
            asset = Path(level.externals[ptr["m_FileID"] - 1].path).name
            key = (asset, ptr["m_PathID"])
            if key not in self.surfaces:
                obj = library(root, libraries, asset).objects.get(key[1])
                self.surfaces[key] = obj.read_typetree(nodes=schema_for(script_for(obj)))["m_Name"] if obj else ""
            surface = self.surfaces[key]
            if surface not in ("Concrete", "Grass", "Wood", "Dirt", "Carpet"):
                continue
            obj = level.objects[data["m_GameObject"]["m_PathID"]].read()
            if not obj.m_IsActive:
                continue
            parts = [level.objects[p.component.path_id] for p in obj.m_Component if p.component.path_id]
            world = coords.transform(parts[0].path_id)
            for part in parts:
                if part.type.name != "BoxCollider":
                    continue
                box = part.read()
                if not box.m_Enabled:
                    continue
                # Store the world-space centre of the walking surface and
                # two half-axes so slopes and rotated paths retain their shape.
                up = np.array([0, box.m_Size.y/2, 0])
                center = world @ np.array([*(np.array(xyz(box.m_Center)) + up), 1.0])
                ax, az = world[:3, 0]*box.m_Size.x/2, world[:3, 2]*box.m_Size.z/2
                geom = [round(float(x), 5) for x in (*center[:3], *ax, *az)]
                areas.append([surface, obj.m_Name, *geom])

        if name != "SchoolScene":
            return
        sounds = {"DropsSFX": "FountainDrops", "VentilationUnit": "AirVentDrone", "PoolAmbience": "PoolAmbience"}
        for src in level.objects.values():
            if src.type.name != "AudioSource":
                continue
            a = src.read_typetree()
            if not (a.get("m_Enabled") and a.get("Loop") and a.get("m_PlayOnAwake")):
                continue
            go = level.objects[a["m_GameObject"]["m_PathID"]].read()
            if not go.m_IsActive or go.m_Name not in sounds:
                continue
            clip = a.get("m_Resource") or a.get("m_audioClip")
            if not clip or not clip["m_FileID"]:
                continue
            asset = Path(level.externals[clip["m_FileID"]-1].path).name
            audio = library(root, libraries, asset).objects.get(clip["m_PathID"])
            if not audio or audio.peek_name() != sounds[go.m_Name]:
                continue
            tid = go.m_Component[0].component.path_id
            coords.point(tid)
            emitters.append([sounds[go.m_Name], *coords.points[tid][:3], round(a["m_Volume"], 4),
                             a["MinDistance"], a["MaxDistance"]])
