"""Spoken lines from the local install, indexed by their scene references.

Keep decoded recordings out of the WebAssembly startup payload and the asset
cache on disk. A client can ask for a line number, never a filename or offset.
"""
from collections import OrderedDict
from pathlib import Path
import re
from threading import Lock

from asset_io import asset_file


# Only controller fields that actually contain dialogue. AudioSource objects
# may also hold background tracks and effects, so source type alone is not a
# useful discriminator.
FIELDS = {
    "IntroScript": "Narration",
    "RivalDataScript": "OsanaIntro OsanaBefriend OsanaBetray",
    "PhoneScript": "VoiceClips KidnapClip BefriendClip NonlethalClip",
    "PhoneEventScript": "EventClip",
    "AmbientEventScript": "EventClip",
    "SisterScriptsScript": "Clips",
    "OsanaTextMessageScript": "OsanaClips AltClips",
    "CorkboardSchemeScript": "MonologueVoice FinalVoice",
    "SundayRivalCutsceneScript": "YoureSafeNow",
    "HomeYandereScript": "MiyukiReaction",
    "StudentManagerScript": "YanderePinDown",
    "RivalMorningEventManagerScript": "SpeechClip",
    "RivalAfterClassEventManagerScript": "SpeechClip SabotagedSpeechClip ImpatientSpeechClip CancelledSpeechClip",
    "ModernRivalEventScript": "AlternateAudio",
    "EventManagerScript": "EventClip",
    "OsanaClubEventScript": "EventClip",
    "OsanaMorningFriendEventScript": "InterruptedClip",
    "NoteLockerScript": "NoteFind NoteFail NoteSuccess",
    "ClubManagerScript": "MotivationalQuotes",
    "ConfessionDataScript": "ConfessionSpeech ConfessionAccepted ConfessionRejected",
    "ConfessionManagerScript": "ConfessionAccepted ConfessionRejected ConfessionGiggle MyAudio",
    "OfferHelpScript": "EventClip EventClipWeek2 AltClip",
    "HeartbrokenScript": "NoticedClips",
    "CutsceneManagerScript": "Voice",
    "MissionModeScript": "InfoAccomplished InfoExfiltrate InfoObjective InfoFailure YakuzaSuccess",
    "MissionModeMenuScript": "YakuzaGreet YakuzaLines InfoLines",
    "YakuzaMenuScript": "DialogueClip Greeting BackOut Exit AssassinationPurchase OpenAssassinationMenu ContrabandPurchase OpenContrabandMenu Confirmation Farewell",
    "StreetManagerScript": "Yakuza",
    "WalkToSchoolDataScript": "Speech",
    "WalkToSchoolManagerScript": "Speech",
    "GenocideEndingScript": "EightiesSpeechClip SpeechClip OsanaClip AmaiClip",
    "CourtroomScript": "Voice Deaths Disappearances DeathsAndDisappearances SomeDeaths SomeDisappearances GuiltyClip InnocentClip",
    "TrueEndingScript": "Clip",
    "BusStopScript": "OsanaEliminations Speech Sigh",
    "PostCreditsScript": "Headmaster",
    "LivingRoomCutsceneScript": "RivalProtest",
    "VisualNovelDataScript": "VoiceLines",
    "VisualNovelScript": "VoiceLines AltVoiceLines",
    "FamilyVoiceScript": "GameOverLine MyAudio SpeechClip",
    "StalkerScript": "AlarmedClip SpeechClip",
    "EvilPhotographerScript": "SpeechClip ShockClip ShockedGameOverLine GameOverLine",
    "AddictVoiceScript": "VoiceClip",
    "KokonaTutorialIntroScript": "KokonaIntro KokonaYes KokonaNo AyanoYes AyanoNo",
    "LifeNoteScript": "Voices",
    "YanvaniaTextBoxScript": "Voices",
    "YanvaniaDraculaScript": "FinalLine",
    "MGPMManagerScript": "HardModeVoice Jukebox",
    "MGPMMenuScript": "Jukebox",
    "MGPMThanksScript": "Jukebox",
    "BeatEmUpScript": "DialogueClips",
    "FunCutsceneScript": "Voices EndVoices",
}
FIELDS = {k: frozenset(v.split()) for k, v in FIELDS.items()}


def spoken(kind, field):
    if kind in ("SubtitleScript", "EightiesClubDialogueScript"):
        return "Clip" in field or field == "AmaiLines"
    if kind in ("CounselorScript", "EightiesEndCutsceneScript"):
        return field.endswith(("Clip", "Clips"))
    if kind == "HeadmasterScript":
        return field.endswith(("Clip", "Clips")) and field != "HeadmasterShockClip"
    if kind == "EightiesCutsceneScript":
        return field in ("Clips", "FinalCutsceneClips") or field.startswith("CutsceneClips")
    if kind.startswith("Osana") and "Event" in kind and field.endswith("SpeechClip"):
        return True
    return field in FIELDS.get(kind, ())


class Index:
    def __init__(self):
        self.ids = {}
        self.lines = []

    def scene(self, root, number, level, bindings, libraries, alarms=None, templates=()):
        refs = {}
        sources = {}
        def add(ptr, field):
            if not isinstance(ptr, dict) or not ptr.get("m_PathID"):
                return
            fid, path = ptr.get("m_FileID"), ptr["m_PathID"]
            if not fid:
                obj = level.objects.get(path)
                if not obj or obj.type.name != "AudioSource":
                    return
                source = obj.read_typetree()
                clip = source.get("m_Resource") or source.get("m_audioClip")
                if clip and clip.get("m_FileID") and add(clip, field):
                    sources[str(path)] = [clip["m_FileID"], clip["m_PathID"],
                                          source.get("m_Volume", 1), source.get("m_Pitch", 1)]
                return
            ref = f"{fid}-{path}"
            if ref in refs:
                return True
            name = Path(level.externals[fid-1].path).name
            if not re.fullmatch(r"(?:sharedassets\d+|resources)\.assets", name):
                return
            if name not in libraries:
                libraries[name] = asset_file(root / name)
            obj = libraries[name].objects.get(path)
            if not obj or obj.type.name != "AudioClip":
                return
            clip = obj.read()
            if field == "AlarmReaction" and not re.fullmatch(
                    r"(?:Long)?(?:Female|Male|Delinquent)Scream\d+|Amai_Scream", clip.m_Name):
                return
            if field == "YanderePinDown" and clip.m_Name != "YanderePinDown":
                return
            if field == "Laughter" and not re.fullmatch(r"(?:Ryoba)?Laughter[1-4]", clip.m_Name):
                return
            if field == "EditedConversation" and clip.m_Name != "DoctoredAudio":
                return
            if field == "RivalDialogue" and not re.fullmatch(
                    r"(?:Amai[A-Za-z0-9_]+|Senpai(?:CookingEvent|Shrine)[A-Za-z0-9_]+|"
                    r"StoveEvent(?:Sabo)?_\d+|(?:Saki|Kenko|Ajia|Seiyo|Shoku)Line)", clip.m_Name):
                return
            if field == "AmaiKitchen" and clip.m_Name != "Ayano Talking in Kitchen":
                return
            if field == "Narration" and (number != 5 or clip.m_Name != "NewIntro"):
                return
            if field == "Jukebox" and not re.fullmatch("MiyukiVoice[125]", clip.m_Name):
                return
            if field == "YanvaniaTitle" and clip.m_Name not in ("YanvaniaMidori", "YanvaniaNarration", "YanvaniaVoice"):
                return
            # SilentClips are spoken counselor responses to a missed answer.
            if field != "SilentClips" and re.search("silen(ce|t)|music|jingle|theme|bgm|soundtrack|mastered|^PhoneVibrate$|^AppInstall$|^DramaticBoom$", clip.m_Name, re.I):
                return
            resource = clip.m_Resource
            if not resource or not resource.m_Source or not resource.m_Size:
                return
            key = (name, path)
            if key not in self.ids:
                self.lines.append([Path(resource.m_Source).name, resource.m_Offset,
                                   resource.m_Size, clip.m_Channels, clip.m_Frequency])
                self.ids[key] = len(self.lines)
            refs[ref] = [self.ids[key], round(clip.m_Length, 5)]
            return True

        for record in bindings.values():
            if record["type"] == "ModernRivalEventScript" and record["fields"].get("Week") == 2:
                for cue in record["fields"].get("Instructions", []):
                    add(cue.get("Audio"), "RivalDialogue")
            if record["type"] == "KokonaTutorialScript":
                for row in record["fields"].get("KokonaDialogue", []):
                    for clip in row.get("Audio", []):
                        add(clip, "TutorialSpeech")
            for field, value in record["fields"].items():
                if spoken(record["type"], field):
                    for ptr in value if isinstance(value, list) else (value,):
                        add(ptr, field)
        students = {}
        if number == 12:
            # These are prefab-local pointers, independent of the school's
            # object numbers. Resolve the speaking components before cloning
            # them. Do not expose an unrestricted prefab or audio-bank lookup.
            fields = {"TalkingScript": ("AmaiBusy", "AmaiReact"),
                      "StudentScript": ("BullyGiggles", "BullyLaughs", "PoisonDeathClip",
                                        "BurningClip", "FemaleAttacks", "PepperSpraySFX")}
            external = {Path(e.path).name:i for i,e in enumerate(level.externals,1)}
            for template in templates:
                name = template["source"]
                if name not in external:
                    continue
                fid = external[name]
                local = students.setdefault(name,{})
                for kind, names in fields.items():
                    for key in names:
                        value = template.get(kind,{}).get(key)
                        for ptr in value if isinstance(value,list) else (value,):
                            if not ptr or ptr.get("m_FileID")!=0 or not ptr.get("m_PathID"):
                                continue
                            pid = ptr["m_PathID"]
                            if key=="PepperSpraySFX" or add({"m_FileID":fid,"m_PathID":pid},key):
                                local[str(pid)] = fid
            for row in (alarms or {}).values():
                for ref in row:
                    add(ref, "AlarmReaction")
            for record in bindings.values():
                if record["type"] == "YandereScript":
                    f = record["fields"]
                    for ref in [f.get("Laugh"+str(i)) for i in range(1,5)] + f.get("EightiesLaughs",[]):
                        add(ref, "Laughter")
            add({"m_FileID": 0, "m_PathID": 266369}, "EditedConversation")
        if number == 60:
            # Event on the kitchen camera track points at this voice source.
            add({"m_FileID": 0, "m_PathID": 3782}, "AmaiKitchen")
        if number == 13:
            for path in (141, 143, 144):
                add({"m_FileID": 0, "m_PathID": path}, "YanvaniaTitle")
        if not refs:
            return None
        result = {"clips": refs, "sources": sources}
        if students:
            result["students"] = students
        return result


class Recordings:
    # FMOD uses a shared decode system. Serialize access across request threads
    # and bound memory by decoded byte count, including long conversations.
    lock = Lock()

    def __init__(self, root, index, limit=24*1024*1024):
        self.root = root.resolve()
        self.index = index
        self.limit = limit
        self.size = 0
        self.recent = OrderedDict()

    def line(self, number):
        if type(number) is not int or number < 1 or number > len(self.index):
            raise KeyError(number)
        with self.lock:
            if number in self.recent:
                self.recent.move_to_end(number)
                return self.recent[number]
            file, offset, size, channels, frequency = self.index[number-1]
            path = (self.root / file).resolve()
            if path.parent != self.root or offset < 0 or size <= 0 or offset+size > path.stat().st_size:
                raise OSError("Voice record outside its local audio bank")
            with path.open("rb") as bank:
                bank.seek(offset)
                data = bank.read(size)
            if data.startswith(b"OggS"):
                value = ("audio/ogg", data)
            elif data.startswith(b"RIFF"):
                value = ("audio/wav", data)
            else:
                import fmod_toolkit
                try:
                    decoded = fmod_toolkit.raw_to_wav(data, str(number), channels, frequency, convert_pcm_float=True)
                    wav = next(iter(decoded.values()))
                except Exception as exc:
                    raise OSError(f"Could not decode local dialogue line {number}") from exc
                value = ("audio/wav", wav)
            amount = len(value[1])
            if amount <= self.limit:
                while self.recent and amount+self.size > self.limit:
                    self.size -= len(self.recent.popitem(last=False)[1][1])
                self.recent[number] = value
                self.size += amount
            return value

