"""School file isolation, optimistic concurrency and recovery tests."""
import base64
import gzip
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from school_store import SchoolSaves,address
from profiles import Conflict

def record(owner=1):
    return dict(owner=owner,label='Monday, Week 1 12/31/2026 2:45:08 AM',
                thumbnail=base64.b64encode(b'\xff\xd8preview\xff\xd9').decode(),
                state=base64.b64encode(gzip.compress(b'school')).decode())

class SchoolFiles(unittest.TestCase):
    def setUp(self):
        tmp=TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name)
        self.store=SchoolSaves(self.root)

    def test_profiles_and_sessions(self):
        for store in (self.store,SchoolSaves()):
            first=store.write(address(1,1),'',record())
            store.write(address(11,1),'',record(-237))
            store.write(address(1,10),'',record(2))
            slots=json.loads(store.summary(1))
            self.assertEqual(len(slots),10)
            self.assertEqual(slots['1']['revision'],first)
            self.assertNotIn('state',slots['1'])
            self.assertIn('thumbnail',slots['1'])
            self.assertEqual(slots['10']['owner'],2)
            self.assertEqual(json.loads(store.read(11,1))['owner'],-237)
            self.assertEqual(json.loads(store.read(1,1))['state'],record()['state'])
        path=self.root/'School'/'file-101.json'
        self.assertTrue(path.exists())
        self.assertEqual(path.stat().st_mode&0o077,0)
        self.assertFalse((self.root/'file-1.json').exists())

    def test_delete_preserves_conflict_detection(self):
        other=SchoolSaves(self.root)
        slot=address(3,8)
        first=self.store.write(slot,'',record())
        with self.assertRaises(Conflict):other.write(slot,'',record())
        tombstone=other.write(slot,first,{})
        with self.assertRaises(Conflict):self.store.write(slot,first,record())
        with self.assertRaises(Conflict):self.store.write(slot,'',record())
        self.assertEqual(json.loads(self.store.read(3,8)),{'revision':tombstone})
        self.assertEqual(json.loads((self.root/'School'/'file-308.previous').read_bytes())['revision'],first)
        self.store.write(slot,tombstone,record())

    def test_reject_damage(self):
        slot=address(1,2)
        rev=self.store.write(slot,'',record())
        path=self.root/'School'/'file-102.json'
        path.write_bytes(b'{}')
        self.assertTrue(json.loads(self.store.summary(1))['2']['error'])
        with self.assertRaises(ValueError):self.store.write(slot,rev,record())
        self.assertEqual(path.read_bytes(),b'{}')

    def test_validation(self):
        for args in ((True,2),(0,1),(2,0),(11,11),('1',1),(4,6)):
            with self.assertRaises(ValueError):address(*args)
        for patch in ({'state':'MQ=='},{'state':'x#'},{'thumbnail':'MQ=='},{'label':'\n'},
                      {'owner':2**31},{'owner':False},{'path':'elsewhere'}):
            with self.assertRaises(ValueError):self.store.write(address(1,1),'',record()|patch)
        self.assertFalse((self.root/'School').exists())
