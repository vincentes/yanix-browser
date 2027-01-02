"""Per-profile checkpoints for the browser. Never open the Windows registry or save files."""

from contextlib import contextmanager
import fcntl
import json
import math
import os
from pathlib import Path
import secrets
import tempfile
import threading

DEFAULT = Path.home() / 'Library' / 'Application Support' / 'Yanix Browser' / 'Profiles'
SLOTS = (0,1,2,3,11,12,13)
LIMIT = 2*1024*1024
# Names in TitleDemoChecklistScript.RememberChecklistProgress. The
# cumulative counter has its own range alongside these boolean flags.
CHECKLIST_FLAGS = frozenset((
    "Attack Befriend Betray Bully Burn Crush Drown Electrocute "
    "Expel Fan Frame Kidnap Matchmake MurderSuicide Poison Pool "
    "Push Reject Suicide DrivenToMurder HeadHunter PantyQueen RichGirl WeaponMaster "
    "Alphabet Amai Dance Genocide Headmaster Journalist LifeNote Maid "
    "Mission Miyuki Basement Panther Selene SNAP Yakuza Yanvania "
    "Custom Delinquent Dream Explode Happy Maiden Robot S+ "
).split())



class Conflict(Exception):
    """A different tab saved a newer version of this slot."""


def validate(slot,values):
    if slot not in SLOTS or type(values) is not dict or len(values)>35000:
        raise ValueError('Invalid slot')
    prefix=f'Profile_{slot}_'
    for key,v in values.items():
        if not key.startswith(prefix) or len(key)>300 or not key.isprintable():
            raise ValueError('Invalid property')
        # Topic indexes contain 2,500 entries and exceed 13KB on day one.
        if type(v) is str and len(v)<=(131072 if key.endswith('_Keys') else 8192):continue
        if type(v) in (float,int) and -1e30<=v<=1e30 and math.isfinite(v):continue
        raise ValueError('Invalid value')
    if slot==0:
        ranges={'TotalPlaytime':(0,2147483647),'FPSIndex':(0,3),'ResolutionID':(0,40),'Sensitivity':(0,10),'DrawDistance':(1,1000),
                'DrawDistanceLimit':(1,1000),'DisableFarAnimations':(0,20),'LowDetailStudents':(0,10),
                'CameraPosition':(0,2),'SubtitleSize':(0,3),'ParticleCount':(0,3)}
        allowed=set(('DisableBloom DisableOutlines DisablePostAliasing EnableShadows DisableObscurance Vsync Fog HighPopulation RimLight DepthOfField MotionBlur InvertAxisX InvertAxisY RivalDeathSlowMo TutorialsOff HintsOff ToggleRun OpaqueWindows ColorGrading ToggleGrass HairPhysics DisplayFPS DisableStatic DisableDisplacement DisableAbberation DisableVignette DisableDistortion DisableScanlines DisableNoise DisableTint MinimalistHUD DisableMirrors').split())
        allowed.update(('CensorBlood','CensorPanties','BlurKillingAnims'))
        allowed.update('Checklist_'+name for name in CHECKLIST_FLAGS)
        ranges['Checklist_HeadsHunted']=(0,2147483647)
        for key,value in values.items():
            prop=key[len(prefix):]
            low,high=ranges.get(prop,(0,1) if prop in allowed else (1,0))
            if type(value) is not int or not low<=value<=high:raise ValueError('Invalid setting')
        return values
    if values:
        for key,lowest,highest in (('Week',1,12),('Weekday',0,6)):
            value=values.get(prefix+key)
            if type(value) is not int or not lowest<=value<=highest:raise ValueError('Invalid calendar')
    return values


def parallel_profile(root=DEFAULT):
    """Take a one-time snapshot of the saved game for side-by-side testing."""
    import re
    import shutil
    from contextlib import ExitStack
    destination = root.with_name(root.name + " Browser")
    root.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
    if destination.is_symlink():
        raise ValueError("Unexpected browser profile link")
    if destination.is_dir():
        return destination
    # Lock the save stores in the same order for concurrent launches. Copy only
    # committed files. The running build keeps its current revision and session.
    with ExitStack() as locks, tempfile.TemporaryDirectory(dir=root.parent) as staging:
        snapshot = Path(staging) / "snapshot"
        snapshot.mkdir(mode=0o700)
        for name in ("", "School", "Custom", "Photos"):
            folder = root / name
            if folder.is_symlink() or not folder.is_dir():
                continue
            locks.enter_context(Profiles(folder).exclusive())
            if destination.is_dir():
                return destination
            target = snapshot / name
            target.mkdir(mode=0o700, exist_ok=True)
            for entry in folder.iterdir():
                if (re.fullmatch(r"file-[0-9]+\.(?:json|previous)", entry.name)
                        and not entry.is_symlink() and entry.is_file()):
                    shutil.copyfile(entry, target / entry.name)
                    (target / entry.name).chmod(0o600)
        if not destination.exists():
            snapshot.rename(destination)
    return destination

class Profiles:
    validate=staticmethod(validate)
    limit=LIMIT

    def __init__(self,root=None):
        self.root=root
        self.memory={}
        self.lock=threading.Lock()

    @contextmanager
    def exclusive(self):
        with self.lock:
            if self.root is None:
                yield
                return
            self.root.mkdir(parents=True,exist_ok=True,mode=0o700)
            with (self.root/'.lock').open('ab') as stream:
                fcntl.flock(stream,fcntl.LOCK_EX)
                yield

    def _read(self,slot):
        blank={'revision':'','values':{}}
        if self.root is None:return self.memory.get(slot,blank)
        file=self.root/f'file-{slot}.json'
        if not file.exists():return blank
        if file.is_symlink() or file.stat().st_size>self.limit+1024:raise ValueError('Invalid profile file')
        stored=json.loads(file.read_bytes())
        if stored.get('version')!=1 or type(stored.get('revision')) is not str:
            raise ValueError('Unknown profile version')
        self.validate(slot,stored['values'])
        return stored

    def snapshot(self):
        slots={}
        with self.exclusive():
            for i in SLOTS:
                try:slots[i]=self._read(i)
                except (ValueError,KeyError,TypeError,AttributeError,RecursionError,OSError):
                    # Isolate damaged files and never treat them as empty save slots.
                    slots[i]={'revision':None,'values':{},'error':True}
        return json.dumps({'persistent':self.root is not None,'slots':slots},separators=(',',':')).encode()

    def write(self,slot,expected,values):
        self.validate(slot,values)
        if type(expected) is not str:raise ValueError('Missing revision')
        rev=secrets.token_hex(16)
        record={'version':1,'revision':rev,'values':values}
        raw=json.dumps(record,separators=(',',':')).encode()
        if len(raw)>self.limit:raise ValueError('Profile too large')
        with self.exclusive():
            current=self._read(slot)
            if current['revision']!=expected:raise Conflict
            if self.root is None:
                self.memory[slot]=record
            else:
                target=self.root/f'file-{slot}.json'
                with tempfile.NamedTemporaryFile(dir=self.root,delete=False) as out:
                    tmp=Path(out.name)
                    try:
                        out.write(raw)
                        out.flush()
                        os.fsync(out.fileno())
                        out.close()
                        if target.exists():
                            # Keep the previous complete revision for recovery, including after deletion.
                            old=self.root/f'file-{slot}.previous'
                            backup=self.root/('.backup-'+secrets.token_hex(8))
                            os.link(target,backup)
                            os.replace(backup,old)
                        os.replace(tmp,target)
                    finally:tmp.unlink(missing_ok=True)
        return rev
