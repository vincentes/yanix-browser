"""Gallery records stay private to the current browser installation."""
import base64
import io
import json
import tempfile
from pathlib import Path
import unittest
from PIL import Image
from photo_store import Photographs
from profiles import Conflict


def capture(size=(960,540)):
    out=io.BytesIO()
    Image.new("RGB",size).save(out,"JPEG")
    return dict(owner=21,flags=[1,0,0,0,0,0],image=base64.b64encode(out.getvalue()).decode())


class Album(unittest.TestCase):
    def test_queue_and_isolation(self):
        with tempfile.TemporaryDirectory() as name:
            root=Path(name)
            store=Photographs(root)
            other=Photographs(root)
            slot=store.address(12,25)
            data=capture()
            first=store.write(slot,'',data)
            with self.assertRaises(Conflict):other.write(slot,'',data)
            self.assertEqual(json.loads(other.read(12,25)),dict(revision=first,**data))
            self.assertEqual(json.loads(other.read(2,25)),{'revision':''})
            listed=json.loads(other.summary(12))
            self.assertEqual(len(listed),25)
            self.assertNotIn('image',listed['25'])
            self.assertEqual(listed['25']['owner'],data['owner'])
            store.write(slot,first,{})
            self.assertNotIn('image',json.loads(other.read(12,25)))
            self.assertEqual(list(root.iterdir()),[root/'Photos'])

    def test_request_validation(self):
        gallery=Photographs()
        data=capture()
        for bad in (data|{'owner':True},data|{'image':'not-a-photo'},data|{'flags':[1]},
                    data|{'flags':[1,0,0,0,0,100]},data|{'path':'extra'},capture((2,2))):
            with self.assertRaises(ValueError):gallery.write(101,'',bad)
        for bad in (0,100,126,501,'101'):
            with self.assertRaises(ValueError):gallery.write(bad,'',data)
        entries=dict(gallery.routes())
        self.assertNotIn('/runtime/photos/0',entries)
        self.assertIn('/runtime/photos/13/25',entries)
        self.assertNotIn('/runtime/photos/11/26',entries)
