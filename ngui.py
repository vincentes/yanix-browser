"""Read the shipped NGUI transform and widget hierarchy for the compatibility runtime.

All roots and texture groups are scoped here to the known build. The browser sends
no object paths or asset references to the local reader.
"""
import io,json,sys,struct
from pathlib import Path
# Atlas payloads need the portable decoder in the UI worker. Metadata
# discovery in the parent does not decode that sprite array.
if __name__=="__main__":
    sys.modules["UnityPy.UnityPyBoost"]=None
from scene_data import TypeTreeGenerator,schema
from asset_io import asset_file
from picture import texture_image

# (Transform ID, name of the view). The scene component remains in charge of visibility.
PANELS={
    0:{144:'Resolution'},
    1:{54:'Welcome',56:'Fade'},
    2:{78:'White',81:'First',95:'Backdrop',105:'Second',106:'Background'},
    5:{10666:'Intro',12306:'Dark',13603:'Skip'},
    6:{20:'Intro',25:'Dark',28:'Skip'},
    11:{95:'Loading'},
    17:{12:'Fun'},18:{12:'Fun'},
    28:{12406:'Street',13191:'Barber',15402:'Skip',17115:'Yakuza'},
    30:{587:'Joke'},
    31:{9121:'Final',11070:'EndSkip',9029:'Dark',9155:'Dialogue',11069:'Skip'},
    34:{13:'Warning'},
    53:{16:'Fun',28:'End'},
    58:{14:'Disclaimer'},64:{15:'VideoWarning'},
    7:{252:'Fade',271:'Screen',284:'Buttons'},
    8:{917:'Dark',1078:'Continue'},
    4:{1621:'Gender',1610:'Appearance',1714:'Finish',1682:'White',1530:'Uniform',1760:'Black',1131:'Confirmation'},
    9:{237:'Calendar',206:'Stats'},
    10:{24888:'Directory',21953:'Directory',23637:'Exit',23479:'Anime',25735:'Sleep',22368:'Internet',22530:'Internet',23853:'Cyberstalk',
        22396:'Corkboard',22403:'Corkboard',23376:'Corkboard',26081:'Corkboard',25145:'Games',22046:'Games',23546:'Scheme',23327:'Scheme',33120:'Scheme',21577:'Shrine',25156:'Manga',21614:'BringItem',
        25785:'PartTime',23524:'Cooking',22553:'Carrot',35481:'Hardware',23842:'Prisoner'},
    15:{3035:'Tea',3099:'Subtitles',3576:'Elimination',3587:'Intro',4831:'Skip'},
    19:{16:'Credits'},
    45:{638:'TrueEnding',695:'Timeline'},
    46:{207:'Fade'},
    37:{5441:'Gallery',6870:'Skip'},
    40:{52:'Rejection'},48:{5:'Limit'},
    56:{13912:'Novel',13865:'Ending'},
    35:{5898:'Scene',6827:'Skip'},
    36:{330:'Scene',341:'Dark',375:'Skip'},
    16:{3579:'Preparing',3674:'Mission'},
    24:{17:'Anime'},
    3:{7005:'Darkness'},
    38:{4037:'Pause',4058:'Loss',4061:'LossFade',5140:'Play',5268:'Prompt',5706:'Skip',5953:'Detection'},
    43:{3983:'Prompt',4261:'Prompt',4302:'Prompt',4626:'Prompt',4689:'Prompt',4704:'Prompt',4725:'Prompt',4818:'Prompt',6943:'Pause',4278:'Loss',4282:'LossFade',4743:'Play',4820:'Prompt',6613:'Skip',6627:'Detection'},
    55:{9295:'Prompt',10840:'Prompt',11813:'Prompt',12308:'Prompt',10060:'Loss',10066:'LossFade',11812:'Play',11944:'Prompt',13645:'Detection'},
    50:{3573:'Portrait'},
    51:{16223:'Custom',16171:'Navigation',16169:'White',16182:'Reset',16231:'Random',16302:'Gender'},
    54:{4567:'Dream',5377:'Dark',6115:'Skip'},
    57:{12740:'Dream',15288:'Dark',16592:'Skip'},
    59:{1375:'Skip',1401:'First',1415:'Second'},
    63:{13393:'Map',13420:'Town',13432:'Prompt'},
    25:{228:'Chat'},
    29:{9:'Verification'},
    32:{4408:'Walk'},
    42:{43:'SkipTutorial',52:'Header',55:'Tutorial'},
    44:{4589:'Trial',7611:'Rank',8035:'Stats'},
    47:{92:'Week',144:'Stats'},
    49:{1633:'Tutorial',1724:'Skip'},
    52:{9771:'Confession'},
    60:{1440:'Scene',1574:'Skip',1464:'Screen',1466:'Buttons'},
    39:{12384:'Congratulations',8395:'Files',9545:'Checklist',8979:'Sponsors',9950:'Extras',6817:'Settings'},
}
ADDITIONAL={
  28:{'StreetShopInterfaceScript':{'SalonSurprise','SalonSinister'}},
  17:{'FunScript':{'Portraits'}},
  18:{'FunScript':{'Portraits'}},
  7:{'PhoneScript':{'InfoChanPortraits'}},
  44:{'CourtroomScript':{'RankIcons'}},
  45:{'TrueEndingScript':{'DarkLogo'}},
  42:{'EightiesCutsceneScript':{'RivalSilhouettes'}},
  16:{'MissionModeMenuScript':{'ConditionIcons','NemesisGraphic','YakuzaIcon','BlankPortrait'}},
  10:{'HomeVideoGamesScript':{'TitleScreens'},
      'StudentInfoMenuScript':{'UnknownPortrait','BlankPortrait','Headmaster','Counselor','InfoChan','RivalPortraits'},
      'StudentInfoScript':{'BlankPortrait','Headmaster','InfoChan','Counselor'}},
  39:{'TitleSaveFilesScript':{'DifficultyIcons','EightiesIcons','ModernIcons'},
     'TitleDemoChecklistScript':{'ItemTextures'},
     'TitleSponsorScript':{'SponsorLogos'},
     'TitleExtrasScript':{'PromoThumbnails','HumorThumbnails','ParodyThumbnails','LoreThumbnails'}},
}
WIDGETS={'UILabel','UITexture','UISprite','UIPanel','UIRoot'}
def rgba(v):
    return [round(v[k],5) for k in 'rgba']
def vector(q):
    return [round(x,7) for x in (q.x,q.y,q.z)]
def ref(d):
    return str(d['m_FileID'])+'-'+str(d['m_PathID']) if d and d.get('m_PathID') else ''
def describe(index,level,records,script_for,schema_for,*,roots=None,select=None):
    out={'level':index,'nodes':[],'textures':[],'fonts':[],'atlases':{}}
    textures=set()
    if index==28:
        # The service menu scrolls nine copies of the same textured quad
        # behind the NGUI layer, projected by its own perspective camera.
        tile=level.objects[17112].read()
        parent=level.objects[tile.m_Father.path_id].read()
        scroll=level.objects[20822]
        effect=scroll.read_typetree(nodes=schema_for(script_for(scroll)),check_read=True)
        out['scales']=dict(texture='3-286',speed=effect['Speed'],offset=effect['Offset'],
                           fov=level.objects[19750].read().field_of_view,z=parent.m_LocalPosition.z,
                           w=tile.m_LocalScale.x*parent.m_LocalScale.x,
                           h=tile.m_LocalScale.y*parent.m_LocalScale.y)
        textures.add(out['scales']['texture'])
    groups={}
    keyboard={}
    by_controller={'StudentInfoMenuScript':'Directory','StudentInfoScript':'Directory','HomeVideoGamesScript':'Games','TitleSaveFilesScript':'Files','TitleDemoChecklistScript':'Checklist','TitleSponsorScript':'Sponsors','TitleExtrasScript':'Extras'}
    fonts=set()
    atlases={}
    def visit(t,tag,up=0):
        # The pause menu at home includes every branch enabled by
        # PauseScreenScript.Start, including the 1989 notepad and Ideas.
        if index==10 and not roots and up==24888 and t not in (
            24681,24602,24566,24861,24609,24605,37629,24608,24654,24667,
            24361,24676,24435,23735,22632,23625):return
        if up and index in (38,43,55,63) and t in (roots or PANELS[index]):return
        if select:
            tag=select(t,up,tag)
            if not tag:return
        tr=level.objects[t].read()
        gid=tr.m_GameObject.path_id
        go=level.objects[gid].read()
        # Ignore the old file cards. The desktop patch already replaces these.
        if tag=='Files' and (go.m_Name.startswith('SaveData ') or t==8572):return
        rot=tr.m_LocalRotation
        row=dict(t=t,go=gid,layer=go.m_Layer,parent=up,name=go.m_Name,active=int(go.m_IsActive),p=vector(tr.m_LocalPosition),
            s=vector(tr.m_LocalScale),r=[*vector(rot),round(rot.w,7)],widgets=[],tag=tag)
        out['nodes'].append(row)
        for comp in go.m_Component[1:]:
            i=comp.component.path_id
            o=level.objects[i]
            if o.type.name!='MonoBehaviour':continue
            script=script_for(o)
            if script is None:continue
            kind=script.m_ClassName
            if index==28 and kind=='PromptSwapScript':
                swap=o.read_typetree(nodes=schema_for(script),check_read=True)
                for component,key in (('MySprite','KeyboardName'),('MyLetter','KeyboardLetter')):
                    if swap.get(key) and swap[component]['m_PathID']:
                        keyboard[swap[component]['m_PathID']]=swap[key]
            if kind not in WIDGETS:continue
            f=o.read_typetree(nodes=schema_for(script),check_read=True)
            color=rgba(f['mColor']) if 'mColor' in f else [1,1,1,f.get('mAlpha',1)]
            item=dict(id=i,kind=kind,enabled=int(f['m_Enabled']),c=color,z=f.get('mDepth',0),
                w=f.get('mWidth',0),h=f.get('mHeight',0),pivot=f.get('mPivot',4))
            if kind=='UIPanel' and f.get('mClipping'):
                clip=[f['mClipRange'][k] for k in 'xyzw']
                clip[:2]=[a+f.get('mClipOffset',{}).get(k,0) for a,k in zip(clip,'xy')]
                item.update(clip=clip)
            if kind=='UILabel':
                item.update(font=ref(f.get('mTrueTypeFont')),text=f.get('mText',''),size=f['mFontSize'],
                  style=f.get('mFontStyle',0),align=f.get('mAlignment',0),effect=f.get('mEffectStyle',0),
                  ink=rgba(f['mEffectColor']),offset=[f['mEffectDistance'][k] for k in ('x','y')],
                  top=rgba(f['mGradientTop']),bottom=rgba(f['mGradientBottom']),
                  gradient=[rgba(f[k]) for k in ('mGradientTop','mGradientBottom')] if f.get('mApplyGradient') else None,
                  spacing=[f.get('mSpacingX',0),f.get('mSpacingY',0)],overflow=f.get('mOverflow',0),
                  maxLines=f.get('mMaxLineCount',0),format=bool(f.get('mEncoding')))
                fonts.add(item['font'])
            elif kind=='UISprite':
                item.update(atlas=ref(f.get('mAtlas')),sprite=f.get('mSpriteName',''),type=f['mType'],
                    flip=f.get('mFlip',0),fill=f.get('mFillAmount',1),fillDir=f.get('mFillDirection',0),
                    fillCenter=f.get('mFillCenter',1),invert=bool(f.get('mInvert')))
                if item['atlas']:
                    names=atlases.setdefault(item['atlas'],set())
                    names.add(item['sprite'])
                    if item['sprite'] in ('A','B','X','Y','LB','RB','A_Key','E_Key'):
                        names.update(('E_Key','Q_Key','R_Key','F_Key','Shift_Key'))
            elif kind=='UITexture':
                item.update(texture=ref(f.get('mTexture')),uv=[f['mRect'][k] for k in ('x','y','width','height')],
                    flip=f.get('mFlip',0),type=f['mType'],fill=f.get('mFillAmount',1),
                    fillDir=f.get('mFillDirection',0),invert=bool(f.get('mInvert')))
                # The active rival head is loaded with that week's controller state.
                if index!=40 or t!=55:textures.add(item['texture'])
                groups.setdefault(tag,set()).add(item['texture'])
            row['widgets'].append(item)
        for ch in tr.m_Children:
            visit(ch.path_id,tag,t)
    for tid,tag in (roots or PANELS[index]).items():
        visit(tid,tag)
    if index in (3,38,43,50,51,54,55,57,59,63):
        # All referenced textures and fonts are external to these scene files.
        # Avoid mapping the entire 3D set a second time just to locate atlases.
        if not any(t.startswith("0-") for t in textures|fonts|set(atlases)):
            out["assetFiles"]=[Path(f.path).name for f in level.externals]
    if keyboard:
        for node in out['nodes']:
            for widget in node['widgets']:
                replacement=keyboard.get(widget['id'])
                if not replacement:continue
                if widget['kind']=='UILabel':widget['text']=replacement
                if widget['kind']=='UISprite':
                    widget['sprite']=replacement
                    atlases[widget['atlas']].add(replacement)
    for rec in records.values():
        if index==11 and rec['type']=='AnimatedGifScript':
            frame=rec['fields']
            sprite=frame['Sprite']['m_PathID']
            atlas=next(w['atlas'] for row in out['nodes'] for w in row['widgets'] if w['id']==sprite)
            atlases[atlas].update(frame['SpriteName']+str(n) for n in range(frame['Start'],frame['Limit']+1))
        if index==28 and rec['type']=='CreepyCutsceneScript':
            effect=level.objects[rec['fields']['Typewriter']['m_PathID']]
            values=effect.read_typetree(nodes=schema_for(script_for(effect)),check_read=True)
            out['barberRate']=values['charsPerSecond']
        if index==28 and rec['type']=='StreetShopScript' and rec['fields'].get('StoreType')==4:
            textures.add(ref(rec['fields']['EightiesWelcomePortrait']))
            textures.update(ref(item) for item in rec['fields']['EightiesIdlePortrait'])
        for key in ADDITIONAL.get(index,{}).get(rec['type'],()):
            values=rec['fields'].get(key,[])
            for value in values if isinstance(values,list) else [values]:
                textures.add(ref(value))
                groups.setdefault(by_controller.get(rec['type'],''),set()).add(ref(value))
        for k in ('VCR','Futura','FuturaCondensed','DefaultFont','EightiesFont','ModernFont','Arial'):
            if isinstance(rec['fields'].get(k),dict):fonts.add(ref(rec['fields'][k]))
    if index in (10,39) and not roots:
        out['groups']={tag:sorted(groups.get(tag,set())-{''}) for tag in PANELS[index].values()}
    out['textures']=sorted(textures-{''})
    out['fonts']=sorted(fonts-{''})
    out['atlases']={k:sorted(v-{''}) for k,v in atlases.items()}
    return out

def aligned_font(data):
    # A bundled TrueType font uses a legacy two-byte table alignment which
    # browser font sanitizers reject. Repack its sfnt directory in memory.
    # Keep each glyph, metric and hinting table byte-for-byte intact.
    if data[:4]!=b'\x00\x01\x00\x00':return data
    count=struct.unpack_from('>H',data,4)[0]
    tables=[struct.unpack_from('>4sIII',data,12+16*i) for i in range(count)]
    if all(offset%4==0 for _,_,offset,_ in tables):return data
    power=count.bit_length()-1
    width=16<<power
    out=bytearray(struct.pack('>IHHHH',65536,count,width,power,16*count-width))
    out.extend(bytes(16*count))
    def checksum(buf):
        return sum(n[0] for n in struct.iter_unpack('>I',buf)) & 0xffffffff
    for i,(tag,_,start,length) in enumerate(tables):
        if start+length>len(data):raise ValueError("Invalid TrueType table")
        offset=len(out)
        block=bytearray(data[start:start+length])
        block.extend(bytes(-length%4))
        if tag==b'head':
            block[8:12]=bytes(4)
            adjustment=offset+8
        struct.pack_into('>4sIII',out,12+16*i,tag,checksum(block),offset,length)
        out.extend(block)
    struct.pack_into('>I',out,adjustment,(0xb1b0afba-checksum(out))&0xffffffff)
    return bytes(out)

def assets(path,info):
    if 'assetFiles' in info:
        from types import SimpleNamespace
        files=[SimpleNamespace(path=Path(n).name) for n in info['assetFiles']]
        level=SimpleNamespace(name='level'+str(info['level']),externals=files)
    else:
        level=asset_file(path/('level'+str(info['level'])))
    libraries={level.name:level}
    result={'images':{},'borders':{},'fonts':{}}
    payload=io.BytesIO()
    def resolve(f,file,id):
        if not id:return None
        if file:
            name=Path(f.externals[file-1].path).name
            if name not in libraries:
                p=path/name
                if not p.is_file():p=path/'Resources'/name
                libraries[name]=asset_file(p)
            f=libraries[name]
        return f.objects.get(id)
    def lookup(key):
        file,id=map(int,key.split('-'))
        return resolve(level,file,id)
    def put(key,raw,group='images'):
        result[group][key]=[payload.tell(),len(raw)]
        payload.write(raw)
    def png(key,img):
        tmp=io.BytesIO()
        img.save(tmp,'PNG',compress_level=1)
        put(key,tmp.getvalue())
    if info.get('textureSizes') and info['textures']:
        info={**info,'fonts':[],'atlases':{}}
    for key in info['fonts']:
        font=lookup(key)
        if font and font.type.name=='Font':
            data=bytes(font.read().m_FontData)
            if data:put(key,aligned_font(data),'fonts')
    for key in info['textures']:
        tex=lookup(key)
        if tex and tex.type.name=='Texture2D':
            image=texture_image(path,tex)
            limit=info.get('textureSizes',{}).get(key)
            if limit:image.thumbnail((limit,limit))
            png(key,image)
    if info['atlases']:
        from UnityPy.helpers.TypeTreeNode import TypeTreeNode
        nodes={int(oid):TypeTreeNode.from_list(rows) for oid,rows in info.get('atlasSchemas',{}).items()}
        if not nodes:
            meta=asset_file(path/'globalgamemanagers.assets')
            gen=TypeTreeGenerator(meta.unity_version)
            gen.load_local_dll_folder(str(path/'Managed'))
        for key,names in info['atlases'].items():
            atlas=lookup(key)
            if not atlas:continue
            oid=atlas.parse_monobehaviour_head().m_Script.path_id
            tree=nodes[oid] if nodes else schema(gen,meta.objects[oid].read())
            record=atlas.read_typetree(nodes=tree,check_read=True)
            material=record.get('material') or record.get('mMaterial')
            if not material:continue
            obj=resolve(atlas.assets_file,material['m_FileID'],material['m_PathID'])
            tx=dict(obj.read().m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture
            image=texture_image(path,resolve(obj.assets_file,tx.file_id,tx.path_id))
            for spr in record['mSprites']:
                if spr['name'] not in names:continue
                ident=key+'/'+spr['name']
                x,y,w,h=[spr[k] for k in ('x','y','width','height')]
                png(ident,image.crop((x,y,x+w,y+h)))
                result['borders'][ident]=[spr.get('border'+k,0) for k in ('Left','Top','Right','Bottom')]
    hdr=json.dumps(result,separators=(',',':')).encode()
    return struct.pack('<I',len(hdr))+hdr+payload.getvalue()
if __name__=='__main__':
    sys.stdout.buffer.write(assets(Path(sys.argv[1]),json.load(sys.stdin)))
