from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

from cloud_voices import CloudVoices, MEN, Refused, WOMEN, request_for
from spoken_lines import MOODS, Voices, request_key

LINE = dict(text="Good morning!", person=4, male=False, classic=False, mood="happy")


class Cloud(unittest.TestCase):
    def setUp(self):
        d = tempfile.TemporaryDirectory()
        self.addCleanup(d.cleanup)
        self.home = Path(d.name)

    def test_line_is_paid_for_once(self):
        with patch.object(CloudVoices, "_post", return_value=b"\1\0" * 4000) as post:
            first = CloudVoices("k", self.home).line(LINE)
            self.assertEqual(CloudVoices("k", self.home).line(LINE), first)
        self.assertTrue(first.startswith(b"RIFF"))
        post.assert_called_once()

    def test_falls_back_and_stops_after_refusal(self):
        v = CloudVoices("k", self.home)
        v.local = True
        with patch.object(CloudVoices, "_post", side_effect=Refused("no")) as post, \
                patch.object(Voices, "_render", return_value=b"RIFFlocal"):
            self.assertEqual(v.line(LINE), b"RIFFlocal")
            self.assertEqual(v.line({**LINE, "text": "Again."}), b"RIFFlocal")
        post.assert_called_once()

    def test_key_added_while_running(self):
        keys = iter(["", "bad", "bad", "good"])
        v = CloudVoices("", self.home, find=lambda: next(keys))
        v.local = v.available = True
        def post(voice, body):
            if v.key == "bad":
                raise Refused("no")
            return b"\1\0" * 4000
        with patch.object(v, "_post", side_effect=post), patch.object(Voices, "_render", return_value=b"local"):
            heard = []
            for i in range(4):
                v.checked = -100
                heard.append(v.line({**LINE, "text": f"Line {i}"}) == b"local")
        self.assertEqual(heard, [True, True, True, False])

    def test_outage_retries_next_line(self):
        v = CloudVoices("k", self.home)
        with patch.object(CloudVoices, "_post", side_effect=TimeoutError) as post:
            for text in ("One.", "Two."):
                with self.assertRaises(OSError):
                    v.line({**LINE, "text": text})
        self.assertEqual(post.call_count, 2)

    def test_speaker_keeps_voice(self):
        for male, cast in ((False, WOMEN), (True, MEN)):
            for person in range(101):
                ids = {request_for(request_key(dict(LINE, person=person, male=male, mood=m)))[0] for m in MOODS}
                self.assertEqual(len(ids), 1)
                self.assertLessEqual(ids, set(cast))

    def body(self, text, **extra):
        return request_for(request_key({**LINE, "mood": "normal", "text": text, **extra}))[1]

    def test_line_kind_beats_mood(self):
        said = self.body("Is that... blood?", cue="MurderReaction", mood="happy")["text"]
        self.assertEqual(said, "[terrified, voice shaking] Is that... blood?")

    def test_words_and_pauses(self):
        self.assertEqual(self.body("Oh. I was looking forward to it.", mood="shy")["text"],
                         "[quiet, disappointed] Oh... [pause] I was looking forward to it.")
        self.assertEqual(self.body("You said that. Do you mean it?", mood="upset")["text"],
                         "[hurt, voice tight] You said that. [pause] Do you mean it?")

    def test_timed_lines_never_get_longer(self):
        b = self.body("Oh. I was looking forward to it.", mood="shy", timed=True)
        self.assertNotIn("pause", b["text"])
        self.assertGreaterEqual(b["voice_settings"]["speed"], .97)

    def test_context_and_injection(self):
        b = self.body("Sure. [FF0000]Now[-] [screams] go", before="Will you [shouts] help?")
        self.assertEqual(b["previous_text"], "Will you shouts help?")
        self.assertEqual(b["text"].count("["), 1)
        for bad in (dict(cue="a b"), dict(cue=3), dict(before=5), dict(before="a" * 481), dict(timed=1)):
            with self.assertRaises(ValueError):
                self.body("Hello", **bad)

    def test_calm_lines_are_accepted(self):
        self.assertTrue(self.body("Okay. Thanks.", mood="calm")["text"].startswith("[touched, grateful] Okay... [pause]"))


if __name__ == "__main__":
    unittest.main()
