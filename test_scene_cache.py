"""Validate the private scene cache without reading the installed game."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import signal
import subprocess
import tempfile
import unittest
from unittest.mock import patch

import scene_cache as cache


class TestSceneCache(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        root=Path(self.tmp.name)
        self.game=root/"Data"
        self.dest=root/"cache"
        for sub in ("Managed","StreamingAssets/CustomMode/Cutscenes/1","StreamingAssets/JSON"):
            (self.game/sub).mkdir(parents=True,exist_ok=True)
        self.reader=root/"reader"
        self.reader.mkdir()
        self.source=self.reader/"scene_data.py"
        self.source.write_text("version 1")
        self.patch=patch.object(cache,"HERE",self.reader)
        self.patch.start()
        self.addCleanup(self.patch.stop)

    def read(self):
        return cache.read(self.game,self.dest)

    def test_parallel_and_invalidation(self):
        packet=cache.encode(b'{"data":{}}',{"1":[{"t":"a"}]})
        with patch.object(cache,"build",return_value=packet) as build:
            with ThreadPoolExecutor(max_workers=4) as pool:
                for value in pool.map(lambda _: self.read(),range(6)):
                    self.assertEqual(value,(b'{"data":{}}',{"1":[{"t":"a"}]}))
            self.assertEqual(build.call_count,1)
            (self.reader/"test_something.py").write_text("new test")
            self.read()
            self.assertEqual(build.call_count,1)
            changes=[self.source,self.game/"Managed/game.dll",self.game/"level12",
                     self.game/"StreamingAssets/CustomMode/Cutscenes/1/1.png",
                     self.game/"StreamingAssets/JSON/Students.json",
                     self.game/"StreamingAssets/Fun.txt",
                     self.game/"StreamingAssets/CustomMode/1.txt"]
            for n,f in enumerate(changes,2):
                f.write_bytes(b"updated")
                self.read()
                self.read()
                self.assertEqual(build.call_count,n)
            entry,=self.dest.glob("*.tables")
            self.assertEqual(entry.stat().st_mode&0o077,0)
            entry.write_bytes(entry.read_bytes()[:-4])
            self.read()
            self.assertEqual(build.call_count,len(changes)+2)

    def test_fault_retry(self):
        crash=subprocess.CalledProcessError(-signal.SIGSEGV,"reader")
        with patch.object(cache.subprocess,"run",side_effect=[crash,subprocess.CompletedProcess([],0,b"OK")]) as runner:
            self.assertEqual(cache.build(self.game),b"OK")
            self.assertEqual(runner.call_count,2)
        for status,calls in [(1,1),(-signal.SIGSEGV,2)]:
            with patch.object(cache.subprocess,"run",side_effect=subprocess.CalledProcessError(status,"reader")) as runner:
                with self.assertRaises(subprocess.CalledProcessError):
                    cache.build(self.game)
                self.assertEqual(runner.call_count,calls)

    def test_volatile_or_unavailable(self):
        with patch.object(cache,"revision",side_effect=[b"one",b"two"]), \
             patch.object(cache,"build",return_value=cache.encode(b"{}",{})):
            self.assertEqual(self.read(),(b"{}",{}))
            self.assertFalse(list(self.dest.glob("*.tables")))
        with patch.object(cache,"build",return_value=cache.encode(b"{}",{})):
            self.assertEqual(cache.read(self.game,self.source),(b"{}",{}))

