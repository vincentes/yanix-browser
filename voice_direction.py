"""Acting directions for unrecorded lines.

Three things decide a reading, most specific first: the kind of line the game
chose (a murder witness, an apology, a club greeting), the mood its author
gave it, and the words themselves. The result is one bracketed direction for
the voice model plus pauses where a person would hesitate.
"""
import re

# direction, stability (lower is more emotional), speed
CUES = [(re.compile(p), v) for p, v in (
    (r"^Evil|KilledMood", ("cold, flat, unsettlingly calm", .5, .95)),
    (r"^Senpai.*(Murder|Corpse|Death|Blood|Violence)", ("horrified, voice breaking", .3, 1.0)),
    (r"^Delinquent.*(Murder|Corpse)|FriendCorpse", ("shocked, furious", .3, 1.05)),
    (r"^(Hero|Strict|Council).*(Murder|Corpse|Report|Notice|Counselor)", ("alarmed but determined", .35, 1.05)),
    (r"^Teacher.*(Murder|Corpse|Attack|Blood|Weapon|Insanity|CoverUp)", ("shocked, commanding", .35, 1.05)),
    (r"Report$", ("panicked, out of breath", .3, 1.08)),
    (r"Murder|Corpse|Limb|DeathReaction|Terror|Drown", ("terrified, voice shaking", .3, 1.05)),
    (r"Apology$", ("sincere, apologetic", .45, .97)),
    (r"Blood|Weapon|Violence|Insanity|Poison|Gas", ("frightened, on edge", .35, 1.04)),
    (r"Fear|Surrender$|Flee$|Coward|AskForHelp", ("scared, pleading", .35, 1.05)),
    (r"^Teacher", ("stern, disapproving", .5, .98)),
    (r"Taunt|Cheer|Win$", ("cocky, mocking", .35, 1.02)),
    (r"^Delinquent|Shov|Chasing|Spraying", ("gruff, threatening", .4, 1.0)),
    (r"Grudge|Unwelcome|ExplainKick|ClubKick", ("cold, holding back anger", .45, .97)),
    (r"Lewd|Pickpocket|Theft|Trespass|Photo|Prank|Splash", ("offended, angry", .35, 1.05)),
    (r"Eavesdrop|Intrusion|Suspicious|Stalking|Paranoid|Proximity", ("wary, suspicious", .45, .97)),
    (r"Impatience|Repeat|Interruption|^Dismissive|Annoy|ClubLate|ClubEarly", ("irritated, curt", .4, 1.05)),
    (r"Refus|Reject|Deny|ClubNo$|ClubQuit|PracticeNo", ("reluctant, polite", .5, .98)),
    (r"LostPhone", ("worried, distracted", .4, 1.02)),
    (r"HighCompliment|MidCompliment|PlayerCompliment", ("warm, impressed", .4, 1.02)),
    (r"Forgiving", ("relieved, softening", .45, .97)),
    (r"Gossip", ("hushed, conspiratorial", .4, 1.0)),
    (r"Love|Eulogy|BreakingUp", ("heartfelt, emotional", .35, .95)),
    (r"Greeting|Farewell|ClubJoin|ClubAccept|ClubRejoin|ClubYes|PracticeYes|AcceptFood", ("friendly, upbeat", .4, 1.03)),
    (r"^Club.*(Info|Activity|Practice|Exclusive)", ("enthusiastic, explaining", .45, 1.0)),
)]
MOODS = {
    "happy": ("cheerful", .4, 1.03),
    "shy": ("shy, hesitant", .45, .95),
    "upset": ("hurt, voice tight", .35, .98),
    "doubt": ("unsure, guarded", .45, .97),
    "alert": ("alarmed, urgent", .3, 1.08),
    "calm": ("calm, sincere", .5, .97),
    "normal": ("natural, conversational", .5, 1.0),
}
# Words that say more than the mood does. Checked for these moods only.
WORDS = [(moods.split(), re.compile(p, re.I), v) for moods, p, v in (
    ("shy calm", r"looking forward to|maybe later|wish i had|not all the same|don't have to like", ("quiet, disappointed", .4, .93)),
    ("happy", r"race you|loser|you're on|no shortcuts|just kidding|tease", ("playful, teasing", .35, 1.05)),
    ("happy", r"made my day|you remembered|finally|there you are", ("delighted, bright", .35, 1.05)),
    ("happy calm shy", r"\bthank|\bthanks|appreciate", ("touched, grateful", .4, .98)),
    ("upset", r"told you in private|find out|knew the exact|what you told|everyone", ("betrayed, hurt", .3, .96)),
    ("upset", r"trying to get somewhere|what do you want|leave me|go away", ("annoyed, curt", .4, 1.05)),
    ("doubt", r"late|hurry|cutting it close|the bell", ("nervous, rushed", .4, 1.06)),
    ("doubt", r"who sent you|what do you want|last time", ("suspicious, guarded", .45, .97)),
    ("normal neutral", r"\bsorry\b|forgive me|my fault", ("sincere, apologetic", .45, .97)),
    ("normal neutral", r"\bhelp\b.*!|stay away|get away|\bstop\b.*!", ("alarmed, urgent", .3, 1.07)),
    ("normal neutral", r"\bhaha|\bhehe", ("amused", .4, 1.03)),
    ("normal neutral", r"worried|afraid|scared|nervous", ("worried, uneasy", .4, .97)),
    ("normal neutral", r"\bthank", ("warm, grateful", .45, 1.0)),
)]
OPENER = re.compile(r"^((?:oh|hey|yeah|okay|um|uh|well|no|hmm|good|fair enough)(?:,? \w+)?)(?:\.|\.{3}) +(?=\w)", re.I)


def reading(text, mood, cue):
    for pattern, value in CUES:
        if pattern.search(cue):
            return value
    for moods, pattern, value in WORDS:
        if mood in moods and pattern.search(text):
            return value
    if mood in ("normal", "neutral"):
        if re.search(r"\.{3}", text):
            return "thoughtful, hesitant", .45, .97
        if text.endswith("!"):
            return "lively", .4, 1.03
        if text.endswith("?"):
            return "curious", .45, 1.0
    return MOODS.get(mood, MOODS["normal"])


def direct(key):
    """Directed text, stability and speed for one normalized request."""
    _, _, _, _, mood, text, cue, _, timed = key
    direction, stability, speed = reading(text, mood, cue)
    if timed:
        # The scene moves on at a fixed moment. Keep the emotion, not the pauses.
        return f"[{direction}] {text}", stability, max(1.0, speed)
    if mood in ("shy", "doubt", "upset", "calm"):
        text = OPENER.sub(r"\1... [pause] ", text, count=1)
        if "[pause]" not in text:
            # A beat before the question that the line has been building to.
            text = re.sub(r"([.!]) (?=[^.!?]{4,}\?$)", r"\1 [pause] ", text, count=1)
    return f"[{direction}] {text}", stability, speed
