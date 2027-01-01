"""Exercise the same roster, portrait and dialogue paths used at the scene handoff."""
import base64
import io
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from PIL import Image

from custom_store import CustomSaves, defaults, local_text, verify
from profiles import Conflict


def roster():
    students = [{"Name": ""}]
    for i in range(1, 101):
        students.append({
            "Name": f"Student {i}",
            "ScheduleBlocks": [{"time": 7.5, "destination": "Locker", "action": "Stand"}],
        })
    topics = [{"ID": str(i), **{str(n): "0" for n in range(1, 26)}} for i in range(1, 101)]
    return {
        "Custom.json": students, "CustomTopics.json": topics,
        "Misc.json": dict(MaleUniform=1, FemaleUniform=1, SkinColor=[0]*101,
                          AnimSet=[0]*101, EyeWear=[0]*101),
    }


def portrait(width=512):
    out=io.BytesIO()
    Image.new("RGB",(width,512)).save(out,"JPEG")
    return base64.b64encode(out.getvalue()).decode("ascii")


class Roster(unittest.TestCase):
    def setUp(self):
        folder=TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root=Path(folder.name)
        self.store=CustomSaves(self.root)

    def test_roster_and_photos_are_atomic(self):
        other=CustomSaves(self.root)
        values=roster()
        revision=self.store.write(0,"",values)
        with self.assertRaises(Conflict):
            other.write(0,"",values)
        photos=[portrait()]*97
        for broken in [photos[:-1],photos+[portrait()],photos[:-1]+[portrait(511)],photos[:-1]+["/9j/2Q=="]]:
            with self.assertRaises(ValueError):
                self.store.write(0,revision,dict(values,portraits=broken))
        self.assertEqual(json.loads(other.snapshot())["values"],values)
        current=dict(values,portraits=photos)
        revision2=other.write(0,revision,current)
        self.assertNotEqual(revision,revision2)
        self.assertEqual(json.loads(self.store.snapshot())["values"],current)
        saved=json.loads((self.root/"Custom/file-0.previous").read_bytes())
        self.assertEqual(saved["revision"],revision)
        self.assertEqual(saved["values"],values)
        self.assertFalse((self.root/"file-0.json").exists())

    def test_corrupt_file_is_not_an_empty_roster(self):
        self.store.write(0,"",roster())
        path=self.root/"Custom/file-0.json"
        path.write_bytes(b"{")
        self.assertTrue(json.loads(self.store.snapshot())["error"])
        with self.assertRaises(ValueError):
            self.store.write(0,"",roster())
        self.assertEqual(path.read_bytes(),b"{")

    def test_missing_or_malformed_fields(self):
        for slot in (1,11,False,"0"):
            with self.assertRaises(ValueError):
                self.store.validate(slot,roster())
        for damage in (
            lambda a:a["Custom.json"].pop(),
            lambda a:a["Custom.json"][1]["ScheduleBlocks"].clear(),
            lambda a:a["Custom.json"][42]["ScheduleBlocks"][0].update(time=float("nan")),
            lambda a:a["Custom.json"][42]["ScheduleBlocks"][0].update(action=[]),
            lambda a:a["Misc.json"].update(MaleUniform=0),
            lambda a:a["Misc.json"]["SkinColor"].__setitem__(17,{}),
            lambda a:a["CustomTopics.json"][45].update({"25":"8"}),
            lambda a:a["CustomTopics.json"][1].update(ID="3"),
            lambda a:a.update({"extra.json":[]}),
        ):
            values=roster()
            damage(values)
            with self.assertRaises(ValueError):
                verify(values)

    def test_fixed_table_names_and_text_allowlist(self):
        resources=self.root/"StreamingAssets"
        tables=resources/"JSON"
        tables.mkdir(parents=True)
        for name,values in roster().items():
            (tables/name).write_text(json.dumps(values),encoding="utf-8-sig")
        self.assertEqual(defaults(self.root),roster())
        diary=resources/"CustomMode/Diaries"
        diary.mkdir(parents=True)
        (diary/"Diary1.txt").write_text("New day",encoding="utf-8-sig")
        (diary/"Diary2.txt").symlink_to(tables/"Misc.json")
        (diary/"Secret3.txt").write_bytes(b"z"*(256*1024+1))
        (diary/"Unexpected.txt").write_text("ignore")
        self.assertEqual(local_text(self.root),{"/CustomMode/Diaries/Diary1.txt":"New day"})
        (tables/"Misc.json").rename(resources/"copy")
        (tables/"Misc.json").symlink_to(resources/"copy")
        with self.assertRaises(ValueError):
            defaults(self.root)


if __name__=="__main__":
    unittest.main()
