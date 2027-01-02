"""Run the browser simulation with the installed game's school data.

From the repository root run python EngineTests/run.py for both eras or pass
one scenario, e.g. python EngineTests/run.py routes flow player --classic.
Use python EngineTests/run.py methods for the full incident regression suite.
Optional --classic or --modern limits that suite to one era. Pass one or more
actions=PATH arguments to include published desktop or mobile animation packets.
"""
import base64
import json
import struct
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SMOKE = (
    ("locomotion",), ("routes", "flow", "player"), ("witnesses", "wall", "direct"),
    ("hearing", "floor"), ("bodies",), ("weaponmenu", "physics"), ("schoolphotos",),
    ("schooltasks", "--all"), ("schoollife",), ("itemhints",),
)


def method_cases(classic, packets=()):
    # Each row starts in a fresh process. Many rows also checkpoint and
    # resume inside a scene or follow the result into the next school day.
    cases = [
        "campusactions save", "campusactions walk exhibit", "campusactions walk freezer",
        "campusactions walk exhibit current", "campusactions walk freezer current",
        "eliminations", "deviceactions", "contextactions all save observe",
        "contextactions all save observe wait", "contextactions all save observe retro",
        "weaponmethods displays save", "weaponmethods displays break save",
        "weaponmethods order save", "weaponmethods return", "weaponmethods checklist",
        "weaponmethods checklist storecase nextday", "homeroutes ready",
        "homeroutes natural", "homeroutes hardware", "homeroutes day",
        "mealactions save eyes", "mealactions save eyes pillow caught",
        "mealactions save eyes headache cabinet", "mealactions headache cabinet",
        "mealactions save tray interrupt", "mealactions lethal skip", "contextactions roofnote save observe",
        "incidentresults roofnote save", "incidentresults roofnote skip save", "incidentresults roofnote dispose save",
        "pool 4", "disposal", "cleanup", "bodies trail save", "bodies key save",
    ]
    cases += ["bodies motion save", "bodies male motion save", "struggle 76"]
    cases += ["struggle 76 weapon" + mode for mode in ("", " idle", " wrong", " martial", " slow")]
    cases += ["timing " + mode for mode in ("save", "after save", "wall save", "slow", "head", "bonus", "locker")]
    cases += ["witnesses intervention " + mode for mode in (
        "save", "slow", "cancel", "coward", "wall", "obstacle", "evidence save", "teacher", "council",
    )]
    cases += ["witnesses report save", "witnesses report council save", "witnesses photo",
              "struggle 91 weapon defend counter"]
    # Start the photography club through the actual atmosphere and schedule rules.
    cases += ["sleuth " + mode for mode in (
        "fresh decision", "90 decision", "81 decision", "80 photo", "80 photo after", "75 photo slow",
        "90 grudge photo", "100 grudge save", "70 save", "50 save", "20 save",
    )]
    if classic:
        cases += ["sleuth fresh tenth photo", "sleuth fresh tenth save"]
    else:
        cases += ["sleuth 75 photo save", "sleuth 70 photo masked save"]
        cases += ["witnesses photo " + mode for mode in ("pair save", "masked save", "after save", "slow")]
        cases += ["struggle 10 weapon counter " + mode for mode in (
            "field", "defend", "defend field", "defend invincible", "slow",
        )]
    cases += ["indirectactions " + mode for mode in (
        "fragile", "natural", "robot", "ruined", "reputation", "casehome",
        "other", "counter", "assign", "frame", "declined", "service", "befriend", "betray",
    )]
    cases += ["mealactions save eyes " + mode for mode in (
        "lethal", "sedative", "drown", "headache", "tray", "tray lethal", "pillow",
    )]
    cases += ["mealactions garden serve save " + station + kind
              for station in ("", "lab ") for kind in ("", "headache", "lethal", "sedative")]
    cases += ["mealactions garden serve save eyes " + mode for mode in ("drown", "pillow", "lab headache cabinet")]
    cases += ["witnesses report landline", "witnesses report landline save",
              "contextactions gate save", "contextactions gate class", "contextactions gate staff save"]
    cases += ["bodies save " + mode for mode in (
        "burn", "garden", "sewer", "acid", "kiln", "wood", "locker", "freezer",
        "chest", "coffin", "roof",
    )]
    cases += ["incidentresults " + mode + " save" for mode in (
        "roof", "fountain", "weight", "air", "rope", "shelf", "door", "cooler",
        "power", "water", "spill", "loose", "shock", "rival", "freezer", "exhibit",
        "pillow", "battery", "drown", "lethal", "assign", "counter", "other",
        "assign dispose", "other dispose", "roof dispose",
    )]
    cases += ["incidentresults attack save", "incidentresults attack arrest save"]
    cases += ["incidentresults " + mode + " current save" for mode in (
        "freezer", "exhibit", "door", "cooler", "water", "spill", "loose", "power",
        "battery", "fountain", "weight", "air",
    )]
    if not classic:
        cases += ["deviceactions cooler current intervene"]
    if classic:
        cases += ["mealactions save phone", "mealactions save week4",
                  "mealactions save week5 pillow", "incidentresults chair save",
                  "incidentresults chair dispose save", "incidentresults idol save", "incidentresults idol dispose save"]
        cases += ["indirectactions reputation week8", "indirectactions ruined week8"]
        cases += ["classicmeet " + week + " 5" + variant for week in ("4", "6", "7", "9")
                  for variant in ("", " absent", " eliminated")]
        cases += ["contextactions idol " + mode for mode in (
            "absent", "early", "watched", "save", "wait", "late", "friday retro save", "armed wait", "armed retro",
        )]
    else:
        for day in ("monday", "tuesday", "wednesday", "thursday", "friday"):
            cases += ["deviceactions rival " + day, "mealactions lethal week2bag " + day + " save"]
        cases += ["contextactions gate " + mode for mode in (
            "wait save", "retro save", "miss save", "miss wait", "pass", "pass retro", "wednesday save",
        )]
        cases += ["incidentresults gate save", "incidentresults gate save dispose"]
        cases += ["contextactions idol", "pool 4 solo weight resume", "pool 4 solo weight chase",
                  "pool 4 alarm", "pool 4 fast", "pool 4 later", "pool 2",
                  "weaponmethods order mixed save", "mealactions save phone"]
        cases += ["mealactions save phone " + mode for mode in ("lethal", "headache", "sedative")]
        cases += ["mealactions phone " + mode for mode in (
            "week2 save sedative", "week2 save lethal", "week2 save", "mission lethal", "mission",
        )]
        cases += ["incidentresults " + mode for mode in (
            "pool save", "fan save", "robot save", "fragile save", "fragile save dispose",
            "freezer mission weapon", "pillow mission weapon", "roof mission dispose", "pillow mission",
        )]
        for condition, methods in (
            ("multi", "roof fountain rope battery power door lethal exhibit water spill loose shock shelf air weight cooler"),
            ("multi wrong", "roof fountain rope battery power door lethal exhibit"),
            ("collateral", "roof door battery exhibit fountain freezer pillow lethal power rope"),
            ("dispose wrong", "roof power door rope"),
        ):
            cases += [f"incidentresults {method} mission {condition}" for method in methods.split()]
    weapons = [["weaponmethods", path] for path in packets] or [["weaponmethods"]]
    cases += ["snapactions " + mode for mode in ("natural", "walk", "timed", "pair", "other", "blocked")]
    cases += ["schoolending", "schoolending guards save", "weaponmethods mastery",
              "weaponmethods hunter save", "weaponmethods hunter chain male acid save",
              "weaponmethods hunter debug", "mecha"]
    cases += ["weaponmethods hunter chain male award save" if classic else "weaponmethods hunter award save"]
    cases += ["weaponmethods hunter " + mode for mode in (
        "guards save", "intercept", "gate save", "robot save", "fan save",
        "observer save", "results day save",
        "chain manhole save" if classic else "manhole save")]
    if not classic:
        cases += ["weaponmethods hunter robot manhole save", "weaponmethods hunter fan manhole save",
                  "eveningrep skip save", "eveningrep miss week2 skip save"]
        cases += ["weaponmethods hunter "+kind+" results day save" for kind in ("gate", "robot", "fan")]
        cases += ["eveningrep " + mode + suffix for suffix in ("", " week2")
                  for mode in ("save", "miss save", "threshold save", "severe save")]
        cases += ["mecha " + mode for mode in ("mission", "challenge", "save", "shots",
                  "shots switch save", "shots wall", "shots wall switch")]
    return weapons + [case.split() for case in cases]


def school_data():
    sys.path.insert(0, str(ROOT))
    import scene_cache
    from serve import DATA, FrameCache

    raw, _ = scene_cache.read(DATA)
    scene = json.loads(raw)
    for key in ("effects", "acoustics", "recordings"):
        scene.pop(key, None)
    cache = FrameCache(scene["school"]["grid"], b"")
    try:
        batch = cache.fetch("index")
    finally:
        cache.close()
    size, = struct.unpack_from("<I", batch)
    meta = json.loads(batch[4:4 + size])
    return scene, meta, memoryview(batch)[4 + size:]


def main(args):
    subprocess.run(["dotnet", "build", "EngineTests", "--verbosity", "quiet"], cwd=ROOT, check=True)
    dll = ROOT / "EngineTests/bin/Debug/net10.0/EngineTests.dll"
    scene, meta, payload = school_data()
    methods = args[:1] == ["methods"]
    packets = [arg for arg in args if arg.startswith("actions=")]
    if methods:
        eras = [classic for classic in (False, True)
                if ("--modern" if classic else "--classic") not in args]
        if not eras or any(a not in ("--modern", "--classic") and a not in packets for a in args[1:]):
            raise SystemExit("usage: run.py methods [--classic | --modern] [actions=PATH ...]")
    else:
        eras = ["--classic" in args] if args else [False, True]
    for classic in eras:
        offset, size = meta.get("classicGrid", meta["grid"]) if classic else meta["grid"]
        scene["scan"] = base64.b64encode(payload[offset:offset + size]).decode("ascii")
        data = json.dumps(scene, separators=(",", ":")).encode()
        if methods or not args:
            rows = method_cases(classic, packets) if methods else SMOKE
            cases = [list(row) + (["--classic"] if classic else []) for row in rows]
        else:
            cases = [args]
        for case in cases:
            print("Running", *case, flush=True)
            subprocess.run(["dotnet", dll, *case], cwd=ROOT, input=data, check=True)


if __name__ == "__main__":
    main(sys.argv[1:])
