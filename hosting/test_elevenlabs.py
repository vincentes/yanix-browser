"""Offline tests. No production cache, network, Keychain or API charges."""
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from hosting import elevenlabs as voices


class VoiceTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.script = self.root / "script.json"
        row = {"text": "Morning!", "person": 3, "cue": "Social", "mood": "happy", "rank": 0}
        self.script.write_text(json.dumps({
            "classic": False,
            "cast": {"3": {"male": False, "club": 0, "persona": 6}},
            "turns": [row, row],
            "subtitles": {"StudentStays": ["recorded", "new"], "StudentStayClips": [8, None]},
            "social": {}, "persona": {}, "requests": {},
        }))

    def test_takes(self):
        plan = voices.collect([self.script], {})
        self.assertEqual(len(plan), 5)
        self.assertEqual(plan[0]["name"], "0c89fc641e74b7d4fa5c4ddee4622118")
        self.assertTrue(all(x["body"]["model_id"] == "eleven_v4" for x in plan))
        self.assertEqual([x["line"]["text"] for x in plan[1:]], ["new"] * 4)
        replacement = voices.collect([self.script], {plan[0]["name"]: 1})
        self.assertNotEqual(replacement[0]["key"], plan[0]["key"])
        self.assertEqual(replacement[0]["name"], plan[0]["name"])
        self.assertEqual(replacement[1:], plan[1:])

    def test_club_deny_prefers_existing_audio(self):
        data = json.loads(self.script.read_text())
        data["cast"]["21"] = {"male": False, "club": 1, "persona": 6}
        data["subtitles"].update(ClubDenies=["", "What a relief!"], ClubDenyClips=[None, 123])
        self.script.write_text(json.dumps(data))
        self.assertFalse(any(row["line"]["person"] == 21 for row in voices.collect([self.script], {})))
        data["subtitles"]["ClubDenyClips"][1] = None
        self.script.write_text(json.dumps(data))
        plan = voices.collect([self.script], {})
        self.assertEqual([row["line"]["cue"] for row in plan if row["line"]["person"] == 21], ["ClubDeny"])

    def test_reservation_survives_interruption(self):
        ledger = self.root / "cost.jsonl"
        budget = voices.Budget(ledger, 50)
        try:
            self.assertTrue(budget.reserve("first", 30))
            budget.charge("first", 12, 30)
            self.assertTrue(budget.reserve("second", 18))
        finally:
            budget.close()
        budget = voices.Budget(ledger, 50)
        self.addCleanup(budget.close)
        self.assertEqual(budget.used, 30)
        self.assertFalse(budget.reserve("second", 18))
        self.assertFalse(budget.reserve("third", 21))
        self.assertTrue(budget.reserve("third", 20))
        self.assertEqual(budget.used, 50)

    def test_scheduled_and_shared_speech(self):
        data = json.loads(self.script.read_text())
        data.update(classic=True, timed=[
            {"person": 3, "male": False, "text": "(Waves across the room.)", "seconds": 5},
            {"person": 3, "male": False, "text": "See you there.", "seconds": 3},
        ])
        data["cast"].update({"76": {"male": True, "club": 14, "persona": 16},
                             "81": {"male": False, "club": 14, "persona": 16}})
        data["subtitles"]["DelinquentAnnoys"] = ["It's late."]
        data["recovered"] = {"DelinquentAnnoy": ["It's late."]}
        self.script.write_text(json.dumps(data))
        plan = voices.collect([self.script], {})
        events = [x["line"] for x in plan if x["line"].get("timed")]
        self.assertEqual([(t["text"], t["seconds"]) for t in events], [("See you there.", 3)])
        self.assertEqual([t["line"]["person"] for t in plan if t["line"]["cue"] == "DelinquentAnnoy"], [81])

    def test_pause_fit(self):
        from array import array
        # Quiet padding and a pause surrounding two speech-like peaks.
        pcm = array("h", ([0]*44100 + [3500]*4410 + [0]*44100 + [3100]*4410 + [0]*44100))
        trimmed = memoryview(voices.compact_pauses(memoryview(pcm))).cast("h")
        self.assertEqual(sum(1 for x in trimmed if x == 3500), 4410)
        self.assertEqual(sum(1 for x in trimmed if x == 3100), 4410)
        self.assertGreater(len(trimmed), 2*4410)
        self.assertLess(len(trimmed), len(pcm)//2)

    @patch.object(voices, "api_key", return_value="unit-test")
    @patch.object(voices, "generate", return_value=(b"ID3" + bytes(1600), 7))
    def test_replays(self, service, _key):
        plan = voices.collect([self.script], {})
        budget = voices.Budget(self.root / "cost.jsonl", 22)
        self.addCleanup(budget.close)
        for _ in range(2):
            voices.render(plan, self.root, budget, 1 if not budget.used else 0, 2)
        self.assertLessEqual(budget.used, 22)
        self.assertEqual(len(list(self.root.glob("*.mp3"))), service.call_count)
        pack = self.root / "static"
        voices.assemble(plan, self.root, pack)
        data = (pack / "index.json").read_text()
        with patch.object(voices, "api_key", side_effect=AssertionError("connected during playback")):
            bank = voices.VoicePack(pack)
            line = plan[0]["line"]
            self.assertEqual(bank.line(line), b"ID3" + bytes(1600))
            self.assertIsNone(bank.line({**line, "text": "Unscripted text"}))
            self.assertIsNone(bank.line({**line, "male": True}))
        self.assertNotIn("Morning", data)
        self.assertNotIn("unit-test", data)
        self.assertNotIn("cost", data)
        self.assertEqual(json.loads(data)["model"], "eleven_v4")
        self.assertLess(service.call_count, len(plan))


if __name__ == "__main__":
    unittest.main()
