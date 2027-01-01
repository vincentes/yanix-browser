"""Render a fixed set of missing game lines offline. No request path for visitors."""
import argparse
import http.client
import json
import os
import re
import subprocess
import sys
import tempfile
import threading
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from cloud_voices import SERVER, api_key
from spoken_lines import request_key, script_text
from voice_direction import reading

MODEL = "eleven_v4"
FORMAT = "mp3_44100_128"
# Stock actors only. Keep a speaker's casting across changes of emotion.
ACTORS = {
    "player": "EXAVITQu4vr4xnSDxMaL",
    "classic": "hpp4J3VqNfWAUOO0d1Us",
    "jessica": "cgSgspJ2msm6clMCkdW9",
    "laura": "FGY2WhTYpPnrIDTdsKH5",
    "will": "bIHbv24MWmeRgasZH58o",
    "liam": "TX3LPaxmHKxFdv7VOQHJ",
    "matilda": "XrExE9yKIg1WjnnlVkGX",
    "chris": "iP95p4xoKVk53GoZ742B",
}
HOME = Path.home() / "Library/Caches/YanixPlayer/Speech/eleven-v4-browser"


def performance(actor, line, take=0):
    _, _, _, _, mood, text, cue, _, _ = request_key(line)
    direction, stability, _ = reading(text, mood, cue)
    # Preserve written pauses. A short acting cue is enough for a reply.
    if line.get("seconds") and len(text) > 14 * line["seconds"]:
        direction = "speaking quickly"
    if take and not line.get("timed"):
        # A clean alternate read is useful when a hesitation or acting tag
        # was pronounced as a word. Keep all dialogue and change the seed.
        text = re.sub(r"^\.{2,}", "", text).strip()
        direction, stability = "natural, conversational", .5
    if direction not in ("natural, conversational", "lively", "curious"):
        text = f"[{direction.split(',')[0]}] {text}"
    body = {"text": text, "model_id": MODEL, "language_code": "en",
                "voice_settings": {"stability": stability}, "seed": 917 + take}
    key = sha256(json.dumps([ACTORS[actor], FORMAT, body], sort_keys=True).encode()).hexdigest()
    return key, body


def atomic_file(path, data):
    path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as f:
        f.write(data)
    os.replace(f.name, path)


def generate(secret, actor, body):
    connection = http.client.HTTPSConnection(SERVER, timeout=65)
    try:
        url = f"/v1/text-to-speech/{ACTORS[actor]}?output_format={FORMAT}"
        connection.request("POST", url, json.dumps(body).encode(),
                           {"xi-api-key": secret, "Content-Type": "application/json",
                            "Accept": "audio/mpeg"})
        response = connection.getresponse()
        data = response.read(2 * 1024 * 1024)
        if response.status != 200:
            # Never log raw replies, line text, credentials or request headers.
            try:
                detail = json.loads(data)["detail"]["status"]
            except (KeyError, TypeError, ValueError):
                detail = ""
            code = detail if re.fullmatch(r"[a-z0-9_]{1,64}", str(detail)) else ""
            raise RuntimeError(f"ElevenLabs HTTP {response.status} {code}")
        cost = int(response.getheader("character-cost") or len(body["text"]))
        if response.getheader("Content-Type", "").split(";")[0] != "audio/mpeg" or not (
                1024 < len(data) < 2 * 1024 * 1024 and
                (data.startswith(b"ID3") or (data[0] == 255 and data[1] >= 224))):
            raise RuntimeError("Invalid audio response")
        return data, cost
    finally:
        connection.close()


class Budget:
    """Reserve before sending. Even an interrupted or ambiguous request counts."""
    def __init__(self, path, limit):
        import fcntl
        self.file = path.open("a+")
        fcntl.flock(self.file, fcntl.LOCK_EX | fcntl.LOCK_NB)
        self.file.seek(0)
        self.used = 0
        self.limit = limit
        self.lock = threading.Lock()
        self.attempted = set()
        self.finished = 0
        self.stopped = False
        for line in self.file:
            entry = json.loads(line)
            self.used += entry["reserve"]
            self.attempted.add(entry["key"])

    def reserve(self, key, amount):
        with self.lock:
            if self.stopped or self.used + amount > self.limit or key in self.attempted:
                return False
            self.used += amount
            self.attempted.add(key)
            self.file.write(json.dumps({"key": key, "reserve": amount}) + "\n")
            self.file.flush()
            os.fsync(self.file.fileno())
            return True

    def close(self):
        self.file.close()

    def charge(self, key, cost, reserved):
        # The provider reports actual credit usage per take. Keep the entire
        # reservation on an uncertain outcome, even across process restarts.
        with self.lock:
            self.file.write(json.dumps({"key": key, "reserve": cost-reserved, "cost": cost}) + "\n")
            self.file.flush()
            os.fsync(self.file.fileno())
            self.used += cost-reserved
            self.finished += 1
            if cost > reserved:
                self.stopped = True
                raise RuntimeError("Unexpected price. Check usage before continuing")
            if self.finished < 4 or not self.finished % 20:
                print(f"Rendered {self.finished}, reserved or spent {self.used}/{self.limit}", flush=True)


def casting(person, male, classic):
    if not person:
        return "classic" if classic else "player"
    if person >= 90:
        return "chris" if male else "matilda"
    pair = ("liam", "will") if male else ("laura", "jessica")
    return pair[(person + int(classic)) % 2]


def identity(actor, text):
    # Must match the lookup in hosting/voice-bank.js. Raw dialogue, previous
    # turns, per-player IDs, API keys and acting notes stay out of the index.
    return sha256((actor + "\n" + script_text(text)).encode()).hexdigest()[:32]


class VoicePack:
    """Read-only provider for the local WASM preview. No renderer or account."""
    available = True
    mime = "audio/mpeg"

    def __init__(self, directory):
        self.directory = directory
        data = json.loads((directory / "index.json").read_bytes())
        if data["model"] != MODEL or data["version"] != 1:
            raise ValueError("Unexpected voice bank model or version")
        self.clips = data["clips"]

    def line(self, data):
        _, person, male, classic, _, text, *_ = request_key(data)
        key = identity(casting(person, male, classic), text)
        digest = self.clips.get(key)
        if not isinstance(digest, str) or not re.fullmatch(r"[a-f0-9]{64}", digest):
            return None
        file = self.directory / (digest + ".mp3")
        if file.is_symlink() or not file.is_file() or file.stat().st_size > 2 * 1024 * 1024:
            return None
        audio = file.read_bytes()
        return audio if sha256(audio).hexdigest() == digest else None

    def warm(self, _text):
        pass

    def close(self):
        pass


def collect(paths, retakes):
    plan = {}
    for path in paths:
        source = json.loads(path.read_text())
        classic = source["classic"]
        cast = source["cast"]

        def add(person, text, mood, cue, rank, male=None, *, seconds=None, cast=cast, classic=classic):
            if not text or not any(c.isalpha() for c in text):
                return
            if male is None:
                male = bool(person and cast[str(person)]["male"])
            actor = casting(person, male, classic)
            line = {"person": person, "text": text, "mood": mood, "male": male, "classic": classic, "cue": cue}
            if seconds:
                line.update(timed=True, seconds=seconds)
            name = identity(actor, text)
            if name in plan and plan[name]["rank"] <= rank:
                return
            key, body = performance(actor, line, retakes.get(name, 0))
            plan[name] = {"key": key, "name": name, "rank": rank, "actor": actor, "line": line, "body": body}

        for turn in source["turns"]:
            add(**turn)
        extra_lines(source, add)
        for turn in source.get("timed", ()):
            if re.fullmatch(r"\s*\([^()]*\)\s*", turn["text"]):
                continue  # action caption with no spoken words
            add(turn["person"], turn["text"], "normal", "Event", 3, turn["male"], seconds=turn["seconds"])
    return sorted(plan.values(), key=lambda x: x["rank"])


def extra_lines(source, add):
    for key, texts in source["social"].items():
        for text in texts:
            for person in (2, 3):
                for male in (True, False):
                    add(person, text, "normal", "Social", 0 if key == "Dialogue" else 2, male)

    table = source["subtitles"]
    pupils = [(int(i), p) for i, p in source["cast"].items() if 2 <= int(i) < 90]
    classic = source["classic"]

    def missing(field, clips=None):
        records = table.get(clips or field.removesuffix("s") + "Clips", ())
        for i, text in enumerate(table.get(field, ())):
            if not text or not isinstance(text, str) or (i < len(records) and records[i]):
                continue
            yield i, text

    def student(text, cue, rank=2, mood="normal", ids=None):
        # Two male and two female student roles. Restrict persona-specific
        # reactions to the roles actually assigned that persona on campus.
        if ids is not None:
            for person in ids:
                add(person, text, mood, cue, rank)
        else:
            for person in (2, 3):
                for male in (True, False):
                    add(person, text, mood, cue, rank, male)

    for field in ("PlayerFarewells", "PlayerCompliments", "PlayerGossip", "PlayerFollows",
                  "PlayerLeaves", "PlayerDistracts", "PlayerLove", "OfferSnacks",
                  "RequestMedicines", "AskForHelps"):
        for _, text in missing(field):
            add(0, text, "normal", field.removesuffix("s"), 1)
    for field in table:
        if field.endswith("Apologies"):
            for _, text in missing(field):
                cue = field[:-3] + "y"
                if field.startswith(("Event", "Class", "Sad", "StopFollow")):
                    student(text, cue, 1, "shy")
                else:
                    add(0, text, "shy", cue, 1)
    for field, clips in (("SendToLockers", None), ("TaskInquiries", "TaskInquiryClips")):
        for i, text in missing(field, clips):
            if not i:
                add(0, text, "normal", "PlayerTurn", 1)
            elif field == "SendToLockers":
                student(text, "SendToLocker")
            elif str(i) in source["cast"]:
                add(i, text, "normal", "TaskInquiry", 2)

    for field in (
            "StudentFarewells", "StudentHighCompliments", "StudentMidCompliments",
            "StudentLowCompliments", "StudentGossip", "StudentFollows", "StudentLeaves",
            "StudentStays", "StudentDistracts", "StudentDistractRefuses",
            "StudentDistractBullyRefuses", "Impatiences", "ImpatientFarewells",
            "Forgivings", "AccidentForgivings", "InsanityForgivings", "TrespassForgivings",
            "GrudgeRefusals", "ProximityWarnings", "PhotoAnnoyances", "FoodAccepts",
            "FoodRejects", "GiveHelps", "RejectHelps", "LessDismissives", "ReturningWeapons"):
        for _, text in missing(field, "FoodRejectionClips" if field == "FoodRejects" else None):
            student(text, field.removesuffix("s"), 1)

    # These are the school controller's reaction arrays, including one per
    # item category. Some original clips omit 'Reaction' in their field name.
    for field in table:
        if not field.endswith(("Reactions", "Reports", "Grudges", "Fears", "Terrors", "Moods")):
            continue
        if field.startswith(("Teacher", "Senpai", "Rival", "Delinquent", "Obstacle", "Council", "Club",
                             "Raibaru", "Osana", "Slave", "Splash", "Note", "Hmm", "Tutorial")):
            continue
        cue = field[:-1]
        clips = {"TheftReactions": "TheftClips", "LightSwitchReactions": "LightSwitchClips"}.get(field)
        mood = "alert" if re.search("Blood|Corpse|Weapon|Murder|Limb|Terror|Death", cue) else "normal"
        if field in ("IntrusionReactions", "SuspiciousReactions"):
            mood = "doubt"
        ids = None
        for prefix, persona in (("Pet", 2), ("Hero", 3), ("Coward", 4), ("Evil", 5),
                                ("Loner", 1), ("Lovestruck", 7)):
            if field.startswith(prefix):
                ids = [i for i, p in pupils if p["persona"] == persona]
                break
        for _, text in missing(field, clips):
            student(text, cue, 2 if ids is None else 4, mood, ids)

    # Persona identifiers match PersonaSubtitleScript.UpdateLabel.
    persona_names = ("Loner", "TeachersPet", "Heroic", "Coward", "Evil", "SocialButterfly",
                     "Lovestruck", "Dangerous", "Strict", "PhoneAddict", "Fragile", "Spiteful",
                     "Sleuth", "Vengeful", "Protective", "Violent", "Landline", "Nemesis", "Indifferent")
    for persona, name in enumerate(persona_names, 1):
        ids = [i for i, p in pupils if p["persona"] == persona]
        for text in source["persona"].get(name + "Reactions", ()):
            student(text, "Persona", 1, "doubt", ids)

    for i, text in missing("TaskRequirements", "TaskRequirementClips"):
        if i and str(i) in source["cast"]:
            add(i, text, "normal", "Task", 4)
    for _, text in missing("TeacherMurderReactions", "TeacherMurderClips"):
        add(94, text, "alert", "TeacherMurderReaction", 4, False)

    # Club leaders speak in their own voice. The 1989 scene in particular
    # has blank recording slots even for introductions and goodbyes.
    leaders = {p["club"]: i for i, p in pupils if 21 <= i <= 71 and i % 5 == 1}
    if 7 in leaders:
        leaders[12] = leaders[7]  # alternate photography greeting
    for field in table:
        if not field.startswith("Club") or "Clips" in field:
            continue
        info = re.fullmatch(r"Club(\d+)Info(Light|Dark)?", field)
        if info:
            club = int(info[1])
            if club in leaders:
                for _, text in missing(field, field.replace("Info", "Clips")):
                    add(leaders[club], text, "normal", "ClubInfo", 4)
            continue
        cue = {"ClubActivities": "ClubActivity", "ClubEarlies": "ClubEarly",
               "ClubDenies": "ClubDeny", "ClubYeses": "ClubYes", "ClubNoes": "ClubNo",
               "ClubPracticeYeses": "ClubPracticeYes", "ClubPracticeNoes": "ClubPracticeNo"
               }.get(field, field.removesuffix("s"))
        common = cue in ("ClubGreeting", "ClubJoin", "ClubAccept", "ClubFarewell", "ClubActivity")
        for club, text in missing(field, cue + "Clips"):
            if club in leaders:
                add(leaders[club], text, "normal", cue, 2 if common else 4)

    # Named task lines belong to their actual owner. Never fill an indexed
    # entry that the scene already resolves to a performance.
    for field in table:
        match = re.fullmatch(r"Task([0-9]+)Lines(Eighties)?", field)
        if not match or bool(match[2]) != classic or match[1] not in source["cast"]:
            continue
        for _, text in missing(field, field.replace("Lines", "Clips")):
            add(int(match[1]), text, "normal", "Task", 5)
    if classic:
        # Shared request scripts are assigned to specific students by the
        # controller. Do not pay for a male or female version no one can say.
        for n in range(1, 11):
            bank = f"TaskGenericEightiesLines{n}"
            for person, opener in source["requests"].items():
                if opener not in table.get(bank, ()):
                    continue
                gender = "Male" if source["cast"][person]["male"] else "Female"
                for _, text in missing(bank, f"TaskGenericEighties{gender}Clips{n}"):
                    add(int(person), text, "normal", "Task", 5)
        for field in table:
            if field.startswith("Delinquent") and "Clips" not in field:
                cue = field.removesuffix("s")
                for _, text in missing(field):
                    rank = 5 if re.search("Shove|Annoy|React|Weapon|Threat", field) else 6
                    restored = text in source.get("recovered", {}).get(cue, ())
                    student(text, cue, rank, ids=[i for i, p in pupils if p["club"] == 14
                            and not (restored and 76 <= i <= 80 and p["male"])])


def render(plan, cache, budget, count, jobs):
    secret = api_key()
    if not secret:
        raise RuntimeError("Configure the ElevenLabs key on the build machine")
    todo = [item for item in plan if item["key"] not in budget.attempted
            and not (cache / (item["key"] + ".mp3")).is_file()]
    if count:
        todo = todo[:count]
    print(f"Queued {len(todo)} {MODEL} takes", flush=True)

    def one(item):
        key = item["key"]
        # Even if the provider does not return usage, never count on a discount.
        reserved = max(8, len(item["body"]["text"].encode()))
        if not budget.reserve(key, reserved):
            return
        try:
            audio, cost = generate(secret, item["actor"], item["body"])
            atomic_file(cache / (key + ".mp3"), audio)
            budget.charge(key, cost, reserved)
        except Exception:
            budget.stopped = True
            raise

    with ThreadPoolExecutor(max_workers=jobs) as pool:
        for _ in pool.map(one, todo):
            pass
    print(f"Completed {budget.finished} takes. Budget used or reserved {budget.used}/{budget.limit}")


def compact_pauses(samples):
    """Trim only quiet blocks. Keep a short natural breath at each break."""
    block = 441  # 10 ms at 44.1 kHz
    quiet = [max(abs(x) for x in samples[i:i+block]) < 195 for i in range(0, len(samples), block)]
    start = 0
    keep = []
    for i, silent in enumerate(quiet + [False]):
        if silent:
            continue
        before, after = (0, 8) if not start else (13, 0) if i == len(quiet) else (10, 9)
        if i - start > before + after + 3:
            keep.extend((samples[block*start:block*(start+before)], samples[block*(i-after):block*i]))
        else:
            keep.append(samples[block*start:block*i])
        keep.append(samples[block*i:block*(i+1)])
        start = i+1
    return b"".join(keep)


def fit_to_scene(audio, seconds):
    # Only scripted events have a hard end time. Ordinary conversations and
    # original performances keep their complete audio and natural speaking rate.
    target = seconds - .16
    if not .3 < seconds <= 120:
        raise ValueError("Invalid dialogue duration")
    if len(audio) <= target * 16000:  # source is constant 128 kbit/s MP3
        return audio

    def convert(data, *options):
        return subprocess.run(["ffmpeg", "-v", "error", *options, "pipe:1"], input=data,
                              stdout=subprocess.PIPE, check=True).stdout

    pcm = convert(audio, "-f", "mp3", "-i", "pipe:0", "-ac", "1", "-ar", "44100", "-f", "s16le")
    pcm = compact_pauses(memoryview(pcm).cast("h"))
    # Preserve pitch and fit the whole utterance, including its last word.
    tempo = max(1, len(pcm) / (88200 * target))
    if tempo > 1.6:
        raise ValueError("A scheduled turn needs a faster take")
    return convert(pcm, "-f", "s16le", "-ac", "1", "-ar", "44100", "-i", "pipe:0",
                   "-af", f"atempo={tempo:.6f}", "-map_metadata", "-1", "-c:a", "libmp3lame",
                   "-b:a", "128k", "-f", "mp3")


def assemble(plan, cache, output):
    clips = {}
    for item in plan:
        file = cache / (item["key"] + ".mp3")
        if not file.is_file():
            continue
        audio = file.read_bytes()
        if item["line"].get("timed"):
            audio = fit_to_scene(audio, item["line"]["seconds"])
        digest = sha256(audio).hexdigest()
        clips[item["name"]] = digest
        target = output / (digest + ".mp3")
        if not target.is_file() or target.read_bytes() != audio:
            atomic_file(target, audio)
    if not clips:
        raise RuntimeError("No generated takes in cache")
    index = {"model": MODEL, "version": 1, "clips": clips}
    atomic_file(output / "index.json", json.dumps(index, sort_keys=True, separators=(",", ":")).encode())
    print(f"Packed {len(clips)} of {len(plan)} requested takes")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("script", type=Path, nargs="+")
    parser.add_argument("--cache", type=Path, default=HOME)
    parser.add_argument("--retakes", type=Path, default=Path(__file__).with_name("voice-takes.json"),
                        help="Map of cue hashes to approved replacement take numbers")
    parser.add_argument("--render", action="store_true", help="Explicitly request paid synthesis")
    parser.add_argument("--batch", help="Stable budget ledger name shared by all passes of this batch")
    parser.add_argument("--limit", type=int, help="Cumulative credit limit, including previous passes")
    parser.add_argument("--count", type=int)
    parser.add_argument("--jobs", type=int, default=2, choices=range(1, 5))
    parser.add_argument("--pack", type=Path, help="Write only mp3 files and a hashed lookup index")
    args = parser.parse_args()
    plan = collect(args.script, json.loads(args.retakes.read_text()))
    missing = [item for item in plan if not (args.cache / (item["key"] + ".mp3")).is_file()]
    print(f"{len(plan)} directed takes, {len(missing)} uncached, "
          f"{sum(len(item['body']['text']) for item in missing)} uncached characters", flush=True)
    if args.render:
        if not re.fullmatch(r"[\w-]{1,60}", args.batch or "") or not args.limit or args.limit < 1:
            parser.error("Rendering requires --batch and a positive --limit")
        args.cache.mkdir(parents=True, exist_ok=True, mode=0o700)
        budget = Budget(args.cache / (args.batch + ".jsonl"), args.limit)
        try:
            render(plan, args.cache, budget, args.count, args.jobs)
        finally:
            budget.close()
    if args.pack:
        assemble(plan, args.cache, args.pack)


if __name__ == "__main__":
    main()
