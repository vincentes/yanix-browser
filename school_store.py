"""Ten in-school checkpoints per browser profile, independent of the weekly files."""
import base64
import functools
import json
from pathlib import Path

import profiles

PROFILES=tuple(p for p in profiles.SLOTS if p)
SLOTS=range(1,11)

def address(profile,slot):
    if type(profile) is not int or profile not in PROFILES or type(slot) is not int or slot not in SLOTS:
        raise ValueError('Invalid school slot')
    return profile*100+slot

def valid_bytes(text,size):
    if type(text) is not str or len(text)>size:raise ValueError('Invalid payload')
    return base64.b64decode(text,validate=True)

class SchoolSaves(profiles.Profiles):
    limit=7*1024*1024
    slots=SLOTS
    endpoint='school'
    payload='state'
    address=staticmethod(address)

    def __init__(self,root=None):
        super().__init__(None if root is None else Path(root)/'School')

    @staticmethod
    def validate(slot,values):
        if type(slot) is not int or type(values) is not dict:raise ValueError('Invalid school file')
        address(*divmod(slot,100))
        if not values:return
        if values.keys()!={'owner','label','thumbnail','state'}:raise ValueError('Invalid school fields')
        owner,label=values['owner'],values['label']
        if type(owner) is not int or not -(2**31)<=owner<2**31:raise ValueError('Invalid playthrough')
        if type(label) is not str or not 1<=len(label)<=160 or any(ord(c)<32 or c=='\x7f' for c in label):
            raise ValueError('Invalid label')
        # Never inflate the managed scene graph in the local server.
        if not valid_bytes(values['state'],6*1024*1024).startswith(b'\x1f\x8b\x08'):
            raise ValueError('Invalid state')
        photo=valid_bytes(values['thumbnail'],200*1024)
        if not photo.startswith(b'\xff\xd8') or not photo.endswith(b'\xff\xd9'):
            raise ValueError('Invalid preview')

    def _entry(self,profile,slot,full):
        try:
            record=self._read(self.address(profile,slot))
            values=record['values']
            return {'revision':record['revision'],**{k:v for k,v in values.items() if full or k!=self.payload}}
        except (ValueError,KeyError,TypeError,AttributeError,RecursionError,OSError):
            return {'revision':None,'error':True}

    def summary(self,profile):
        with self.exclusive():
            return json.dumps({s:self._entry(profile,s,False) for s in self.slots},separators=(',',':')).encode()

    def read(self,profile,slot):
        with self.exclusive():
            return json.dumps(self._entry(profile,slot,True),separators=(',',':')).encode()

    def routes(self):
        for profile in PROFILES:
            name=f'/runtime/{self.endpoint}/{profile}'
            yield name,functools.partial(self.summary,profile)
            for slot in self.slots:
                yield f'{name}/{slot}',functools.partial(self.read,profile,slot)
