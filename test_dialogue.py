"""Regression checks for the local speech index and bounded decode cache."""

from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace as Obj
import unittest
from unittest.mock import patch

from speech_assets import Index, Recordings, spoken
from acoustic_data import allowed


class SpeechAssets(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.bank = self.root / "sharedassets1.resource"
        self.bank.write_bytes(b"RIFFfirstOggSotherRIFFthird")
        self.index = [[self.bank.name, i * 9, 9, 1, 48000] for i in range(3)]

    def test_surface_takes(self):
        for gait in ("Walk", "Run"):
            for material in ("Wood", "Dirt", "YS_FS_Grass_", "", "Carpet", "Bare"):
                for number in range(1, 9):
                    name = (gait + "Bare" if material == "Bare" else
                            "Carpet" + gait + "0" if material == "Carpet" else material + gait)
                    self.assertTrue(allowed(name + str(number)), (name, number))
        for other in ("CarpetWalk1", "RockRun2", "Run0", "Run9", "Music", "Walk2.mp3", "../Impact"):
            self.assertFalse(allowed(other), other)

    def test_per_scene_references(self):
        def obj(kind, **fields):
            return Obj(type=Obj(name=kind), read=lambda: Obj(**fields), read_typetree=lambda: fields)

        def ptr(fid, path):
            return dict(m_FileID=fid, m_PathID=path)

        def clip(name):
            return obj("AudioClip", m_Name=name, m_Length=1.5, m_Channels=1, m_Frequency=48000,
                       m_Resource=Obj(m_Source=self.bank.name, m_Offset=9, m_Size=9))

        level = Obj(externals=[Obj(path="archive/sharedassets1.assets")],
                    objects={2: obj("AudioSource", m_Resource=ptr(1, 77), m_Volume=.7, m_Pitch=.9)})
        libraries = {"sharedassets1.assets": Obj(objects={
            77: clip("Spoken"), 78: clip("Silence_10_Sec"), 79: clip("Theme"), 80: clip("DramaticBoom"),
            81: obj("Texture2D"), 82: clip("Unrelated"),
        })}
        bindings = {
            42: dict(type="EightiesCutsceneScript", fields={
                "FinalCutsceneClips": [ptr(1, n) for n in (77, 78, 79, 80, 81)],
                "Music": ptr(1, 82)}),
            43: dict(type="CutsceneManagerScript", fields={"Voice": ptr(0, 2)}),
        }
        index = Index()
        first = index.scene(self.root, 42, level, bindings, libraries)
        second = index.scene(self.root, 43, level, bindings, libraries)
        self.assertEqual(first, second)
        self.assertEqual(first["clips"], {"1-77": [1, 1.5]})
        self.assertEqual(first["sources"], {"2": [1, 77, .7, .9]})
        self.assertEqual(index.lines, [self.index[1]])
        self.assertTrue(spoken("MissionModeScript", "InfoObjective"))
        self.assertFalse(spoken("MissionModeScript", "Music"))

    def test_cache_respects_byte_limit_and_recency(self):
        pool = Recordings(self.root, self.index, limit=18)
        self.assertEqual(pool.line(1), ("audio/wav", b"RIFFfirst"))
        self.assertEqual(pool.line(2), ("audio/ogg", b"OggSother"))
        pool.line(1)
        pool.line(3)
        self.assertEqual(list(pool.recent), [1, 3])
        self.assertEqual(pool.size, 18)
        small = Recordings(self.root, self.index, limit=8)
        self.assertEqual(small.line(3)[1], b"RIFFthird")
        self.assertEqual(small.size, 0)

    def test_concurrent_requests_share_native_decode(self):
        self.bank.write_bytes(b"FSB5voice")
        pool = Recordings(self.root, self.index)
        with patch("fmod_toolkit.raw_to_wav", return_value={"1": b"RIFFdata"}) as decoder:
            with ThreadPoolExecutor(max_workers=5) as threads:
                result = list(threads.map(pool.line, [1] * 10))
            decoder.assert_called_once_with(b"FSB5voice", "1", 1, 48000, convert_pcm_float=True)
        self.assertEqual(result, [("audio/wav", b"RIFFdata")] * 10)

    def test_bounds_and_local_only(self):
        pool = Recordings(self.root, self.index)
        for number in (0, -1, 4, True, 1.1, "1"):
            with self.subTest(number=number), self.assertRaises(KeyError):
                pool.line(number)
        with TemporaryDirectory() as outside:
            external = Path(outside) / "other"
            external.write_bytes(b"RIFFfirst")
            link = self.root / "link"
            link.symlink_to(external)
            for path, offset, size in [(link.name, 0, 9), (str(external), 0, 9),
                                       (self.bank.name, 0, 28), (self.bank.name, -1, 1),
                                       (self.bank.name, 9, 0)]:
                with self.subTest(path=path, offset=offset), self.assertRaises(OSError):
                    Recordings(self.root, [[path, offset, size, 1, 48000]]).line(1)


if __name__ == "__main__":
    unittest.main()
