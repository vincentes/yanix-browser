"""Browser Custom Mode owns one atomic roster set separate from the installed files."""
from pathlib import Path
import json
import math
import io
from PIL import Image
from school_store import valid_bytes
import profiles

TABLES=("Custom.json","CustomTopics.json","Misc.json")
def verify(values):
    if type(values) is not dict or set(values)!=set(TABLES):
        raise ValueError("Missing Custom Mode table")
    students,topics,misc=(values[k] for k in TABLES)
    if type(students) is not list or len(students)!=101 or type(topics) is not list or len(topics)!=100 or type(misc) is not dict:
        raise ValueError("Invalid Custom Mode roster size")
    def plain(v,depth):
        if depth>5:raise ValueError("Too many levels")
        if v is None or type(v)==bool:return
        if type(v) in (int,float) and -1e8<=v<=1e8 and math.isfinite(v):return
        if type(v)==str and len(v)<=4096:return
        if type(v)==list and len(v)<=512:
            for field in v:plain(field,depth+1)
            return
        if type(v)==dict and len(v)<=128:
            for k,field in v.items():
                if not isinstance(k,str) or len(k)>60 or not k.isascii() or not k.isalnum():raise ValueError("Invalid name")
                plain(field,depth+1)
            return
        raise ValueError("Invalid Custom Mode field")
    for table in values.values():plain(table,0)
    for i,student in enumerate(students):
        if not i and type(student)==dict and type(student.get("Name"))==str and student.get("ScheduleBlocks") is None:continue
        if not isinstance(student,dict) or type(student.get('Name'))!=str or type(student.get('ScheduleBlocks'))!=list:
            raise ValueError("Invalid student")
        if not 1<=len(student['ScheduleBlocks'])<=32 or any(type(v)!=dict or not {"destination","time","action"}<=v.keys() for v in student["ScheduleBlocks"]):
            raise ValueError("Invalid student schedule")
        for block in student["ScheduleBlocks"]:
            if type(block["time"]) not in (float, int) or any(type(block[key]) is not str for key in ("destination", "action")):
                raise ValueError("Invalid schedule entry")
    for number,row in enumerate(topics,1):
        if type(row)!=dict or row.get("ID")!=str(number) or not all(row.get(str(n)) in ("0","1","2","3")for n in range(1,26)):
            raise ValueError("Invalid preferences")
    for field in ("MaleUniform","FemaleUniform"):
        if type(misc.get(field))!=int or not 1<=misc[field]<=6:raise ValueError("Invalid uniform")
    for field in ("SkinColor","AnimSet","EyeWear"):
        if type(misc.get(field))!=list or len(misc[field])!=101 or any(type(n) is not int for n in misc[field]):raise ValueError("Invalid appearance list")

def defaults(data):
    folder=Path(data).resolve()/"StreamingAssets"/"JSON"
    tables={}
    for name in TABLES:
        ref=folder/name
        if ref.resolve()!=ref.absolute() or ref.stat().st_size>2*1024*1024:raise ValueError("Invalid Custom Mode data")
        tables[name]=json.loads(ref.read_text(encoding="utf-8-sig"))
    verify(tables)
    return tables

def local_text(data):
    """Import only the fixed story and dialogue text files read by the installed scripts."""
    root=Path(data).resolve()/"StreamingAssets"/"CustomMode"
    names=["ClubLeaders/"+name for name in (
        "Art","Bully","Cooking","Council","Delinquent","Drama","Gaming","Gardening",
        "MartialArts","Music","Newspaper","Occult","Photography","Science","Sports")]
    for i in range(1,11):
        names.extend("Confessions/"+name+str(i) for name in ("Accept","Confess","Reject"))
        names.extend("Diaries/"+name+str(i) for name in ("Photographer","Diary","Secret"))
        week="Events/Week"+str(i)+"/"
        names.append(week+"BefriendBetray")
        for day in ("Monday","Tuesday","Wednesday","Thursday","Friday"):
            names.extend(week+day+"/"+str(n) for n in range(1,4))
    names.extend("Newspaper/"+str(n) for n in range(1,51))
    result={}
    for name in names:
        p=root/(name+".txt")
        if p.is_file() and p.resolve()==p.absolute() and p.stat().st_size<=256*1024:
            result["/CustomMode/"+name+".txt"]=p.read_text(encoding="utf-8-sig",errors="replace")
    return result


class CustomSaves(profiles.Profiles):
    limit=16*1024*1024

    def __init__(self,root=None):
        super().__init__(None if root is None else Path(root)/"Custom")

    @staticmethod
    def validate(slot,values):
        if type(slot)!=int or slot!=0:raise ValueError("Invalid Custom Mode slot")
        if isinstance(values,dict) and "portraits" in values:
            values=dict(values)
            images=values.pop("portraits")
            if type(images) is not list or len(images)!=97:
                raise ValueError("Incomplete portrait set")
            for image in images:
                raw=valid_bytes(image,200*1024)
                if not raw.startswith(b"\xff\xd8") or not raw.endswith(b"\xff\xd9"):
                    raise ValueError("Invalid portrait bytes")
                try:
                    with Image.open(io.BytesIO(raw),formats=["JPEG"]) as jpeg:
                        if jpeg.size!=(512,512):raise ValueError("Invalid portrait size")
                        jpeg.load()
                except (OSError,Image.DecompressionBombError) as exc:
                    raise ValueError("Unreadable portrait") from exc
        verify(values)

    def snapshot(self):
        with self.exclusive():
            try:record=self._read(0)
            except (ValueError,KeyError,TypeError,AttributeError,RecursionError,OSError):
                record={"revision":None,"values":{},"error":True}
        return json.dumps(record,separators=(",",":")).encode()

