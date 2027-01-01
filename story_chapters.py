"""Bindings for the installed custom chapter scripts and their numbered PNGs."""
from contextlib import contextmanager
import os
import stat
import struct

@contextmanager
def _input(root,chapter,name):
    # Open each directory relative to its checked parent. Only fixed names
    # from the original controller and numeric chapter indices are accepted.
    flags=os.O_RDONLY|os.O_NOFOLLOW
    fds=[]
    try:
        fds.append(os.open(root,os.O_RDONLY|os.O_DIRECTORY))
        for part in ('StreamingAssets','CustomMode','Cutscenes',str(chapter)):
            fds.append(os.open(part,flags|os.O_DIRECTORY,dir_fd=fds[-1]))
        fds.append(os.open(name,flags|os.O_NONBLOCK,dir_fd=fds[-1]))
        if not stat.S_ISREG(os.fstat(fds[-1]).st_mode):
            raise ValueError('Expected an installed chapter file')
        with os.fdopen(fds[-1],'rb',closefd=False) as fp:yield fp
    finally:
        for fd in reversed(fds):os.close(fd)


def _png(root,chapter,frame,header_only=False):
    if not (0<=chapter<=12 and 1<=frame<=35):raise ValueError('Invalid chapter image')
    with _input(root,chapter,str(frame)+'.png') as fp:
        header=fp.read(24)
        if len(header)!=24 or header[:8]!=b'\x89PNG\r\n\x1a\n' or header[12:16]!=b'IHDR':
            raise ValueError('Expected a PNG chapter image')
        width,height=struct.unpack('>II',header[16:])
        if not (0<width<=8192 and 0<height<=8192 and width*height<=16777216):
            raise ValueError('Chapter image exceeds the texture limit')
        if not header_only:
            data=fp.read(67108865)
            if len(data)>67108864:raise ValueError('Oversize chapter image')
            return header+data


def image(root,ref):
    _,chapter,frame=ref.split('-')
    return _png(root,int(chapter),int(frame))


def describe(root,bindings,media):
    result={}
    fields=next(r['fields'] for r in bindings.values() if r['type']=='EightiesCutsceneScript')
    for chapter in range(13):
        key='FinalCutsceneLines' if chapter==12 else 'CutsceneLines'+str(chapter) if chapter else 'Lines'
        capacity=len(fields[key])-1
        try:
            with _input(root,chapter,'Script.txt') as fp:
                raw=fp.read(1048577)
                if len(raw)>1048576:continue
                script=raw.decode('utf-8-sig').splitlines()
        except (OSError,ValueError):continue
        if not script:continue
        script=script[:capacity]
        refs={}
        # The assembly starts on Renders[1]. Each later [image] tag adds a
        # layer. Missing numbered files leave the preceding layer visible.
        for frame in range(1,2+sum('[image]' in line for line in script[1:])):
            try:_png(root,chapter,frame,True)
            except (OSError,ValueError):continue
            ref=f'chapter-{chapter}-{frame}'
            refs[f'{frame}.png']=ref
            media['pictures'].append(ref)
        result[f'/CustomMode/Cutscenes/{chapter}/']={'lines':script,'images':refs}
    return result
