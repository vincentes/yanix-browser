"""Local browser gallery. Image bytes are fetched on demand, never sent off-device."""
import io
from pathlib import Path
from PIL import Image
import profiles
from school_store import PROFILES,SchoolSaves,valid_bytes


class Photographs(SchoolSaves):
    limit=1536*1024
    slots=range(1,26)
    endpoint='photos'
    payload='image'

    def __init__(self,root=None):
        profiles.Profiles.__init__(self,None if root is None else Path(root)/'Photos')

    @classmethod
    def address(cls,profile,slot):
        if type(profile) is not int or profile not in PROFILES or type(slot) is not int or slot not in cls.slots:
            raise ValueError('Invalid photograph ID')
        return profile*100+slot

    @classmethod
    def validate(cls,slot,values):
        if type(slot) is not int or type(values) is not dict:raise ValueError('Invalid photograph')
        cls.address(*divmod(slot,100))
        if not values:return
        if values.keys()!={'owner','flags','image'}:raise ValueError('Invalid photo fields')
        owner,flags=values['owner'],values['flags']
        if type(owner) is not int or not -(2**31)<=owner<2**31:raise ValueError('Invalid playthrough')
        if type(flags) is not list or len(flags)!=6 or any(type(n) is not int for n in flags):
            raise ValueError('Invalid tags')
        if flags[0]!=1 or not 0<=flags[5]<=97 or any(n not in (0,1) for n in flags[1:5]):
            raise ValueError('Invalid tag value')
        photo=valid_bytes(values['image'],cls.limit-512)
        if not photo.startswith(b'\xff\xd8') or not photo.endswith(b'\xff\xd9'):raise ValueError('Invalid photo data')
        try:
            with Image.open(io.BytesIO(photo),formats=['JPEG']) as jpeg:
                if jpeg.size!=(960,540):raise ValueError('Invalid photo size')
                jpeg.verify()
        except (Image.DecompressionBombError,OSError) as exc:
            raise ValueError('Unreadable photo') from exc
