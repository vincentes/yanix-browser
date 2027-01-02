"""SchoolScene view bindings and the runtime-instantiated prompt and notice prefabs.

The installed build uses independent UIPanels on the same UI camera. Read only
the branches the browser can display. Keep transform IDs, including inactive
objects, so controller writes address the original GameObject or widget.
"""
from pathlib import Path
from asset_io import asset_file

# Roots under the UI camera's main, subtitle, social and timeless panels.
ROOTS={
    154163:'Note',
    209414:'Vision',118353:'VisionTag',
    151785:'Counselor',166479:'Counselor',188225:'Counselor',130866:'Counselor',
    109593:'Hud',134158:'Workbench',121341:'RivalBag',142579:'Trail',
    147606:'Loss',179162:'LossBackground',146620:'Hud',
    147590:'Gaming',169650:'Typewriter',182700:'PowerUp',170021:'GamingScreen',
    174770:'Ventilation',187202:'Hud',167999:'Hud',
    124935:'Capture',167800:'Viewfinder',178837:'Club',
    143649:'Hud',125699:'Hud',171825:'Hud',133648:'Hud',141476:'Hud',
    149491:'Hud',133890:'Hud',141017:'Hud',119521:'Subtitle',111344:'Event',183742:'Office',
    148676:'Hud',153129:'Controls',183903:'Class',174771:'Results',146743:'Results',
    127087:'Evidence',124169:'Mission',140654:'End',142278:'Confession',
    189236:'Friday',190271:'Friday',162390:'Friday',
    142621:'Social',138511:'Topics',181463:'Wheel',180267:'Task',145021:'TaskGame',
    117129:'Tutorial',207995:'Settings',107542:'Practice',188950:'Spar',109012:'Pickpocket',162188:'Alarm',117158:'Reaction',117197:'Weapons',187186:'Keyboard',108735:'Pause',
}
PHONE={
    108403:'Pause',108466:'Pause',108473:'Pause',200738:'Pause',180496:'Pause',
    124539:'Tutorials',119177:'Ideas',108413:'Phone',108427:'Time',108431:'Quit',108586:'Tasks',108392:'Stats',
    108267:'Objectives',189071:'Targets',151600:'Inventory',208704:'Schedule',
    108468:'Students',108339:'Student',108738:'Favor',113878:'Help',
    108475:'Gallery',108749:'Gallery',193332:'SchemeCategories',108230:'Schemes',
    213144:'Schemes',207898:'Schemes',192536:'Schemes',206993:'Schemes',190511:'Schemes',
    108611:'Drops',108686:'Services',198717:'Bounty',108641:'SaveLoad',108808:'Audio',
    172310:'SocialMedia',108396:'TextMessage',128178:'Challenges',
}

def radar_chart(root,level,chart,sources,result,fonts):
    from ngui import ref as asset_ref
    def tint(key):
        ptr=chart[key]
        file=ptr['m_FileID']
        if file not in sources:
            sources[file]=asset_file(root/Path(level.externals[file-1].path).name)
        material=sources[file].objects[ptr['m_PathID']].read()
        c=dict(material.m_SavedProperties.m_Colors)['_Color']
        return [c.r,c.g,c.b,c.a]
    theme=('circleMaterial','circleFillMaterial','radarScoreMaterial','radarScoreFillMaterial')
    result['chart']={k:chart[k] for k in ('radarSize','radarRange','rotationOffset','radarCirclesThickness',
        'radarLinesThickness','radarScoreLineThickness','scoreFontSize','scoreFontLength','minFromRingDist',
        'scoreFontShadow','scoreFontShadowOffset','fieldFontSize','fieldFontOffset')}
    result['chart']['colors']=[[tint(k+suffix) for k in theme] for suffix in ('','Eighties')]
    result['chart']['font']=asset_ref(chart['scoreFont'])
    fonts.add(result['chart']['font'])

def describe(root,level,records,script_for,schema_for):
    from ngui import describe as panel_data
    from ngui import ref as asset_ref
    def selected(t,parent,tag):
        # Several unrelated phone applications occupy the same coordinates.
        if t==179102:return None
        if parent==209414 and t not in (209406,209407,157193,181058,209415,209408):return None
        # The phone's scheme tracker shares this panel with the police checklist.
        if parent==146620:
            if t in (181938,122354,126097):return 'SchemeHud'
            if t!=136872:return None
        # This route ends at the four standard loss options.
        if tag=='Loss' and (t==185498 or parent==129809):return None
        return PHONE.get(t) if parent==108735 else tag
    def graph(source,roots,select=None):
        return panel_data(12,source,records if level is source else {},script_for,schema_for,
                          roots=roots,select=select)
    result=graph(level,ROOTS,selected)
    # The panel transforms under the UI camera scale world units to NGUI units.
    # Subtrees use those transforms at draw time; keep local transforms intact.
    transforms={}
    for tid in ROOTS:
        parent=level.objects[tid].read().m_Father.path_id
        if parent==147226:continue
        tr=level.objects[parent].read()
        if parent==174762:tr=level.objects[tr.m_Father.path_id].read()
        s=tr.m_LocalScale
        transforms[str(tid)]=[s.x,s.y,s.z]
    result['rootScale']=transforms

    # The button label, progress circle and notification are created by the
    # game at run time and have a different PPtr namespace from the level.
    def controller(name):
        return next(r['fields'] for r in records.values() if r['type']==name)
    prompt=level.objects[controller('PortalScript')['Prompt']['m_PathID']]
    f=prompt.read_typetree(nodes=schema_for(script_for(prompt)),check_read=True)
    templates={'Portrait':controller('StudentInfoMenuScript')['StudentPortrait'],
        "ServiceMessage":controller("TextMessageManagerScript")["Message"],
        'Notice':controller('NotificationManagerScript')['Notification'],
        'Prompt':f['ButtonObject'][0],'PromptB':f['ButtonObject'][1],'PromptX':f['ButtonObject'][2],'PromptY':f['ButtonObject'][3],'Caption':f['LabelObject'],'Circle':f['CircleObject']}
    files={Path(ref.path).name:i for i,ref in enumerate(level.externals,1)}
    student=controller('StudentManagerScript')['StudentChan']
    namespace=student['m_FileID']
    prefab=asset_file(root/Path(level.externals[namespace-1].path).name)
    sources={namespace:prefab}
    body=prefab.objects[student['m_PathID']].read()
    from reaction_ui import read as reaction_ui
    result['reaction']=reaction_ui(level,prefab,body,namespace,controller,script_for,schema_for,templates)
    root_transform=prefab.objects[body.m_Component[0].component.path_id].read()
    for child in root_transform.m_Children:
        key=prefab.objects[child.path_id].read().m_GameObject.path_id
        if prefab.objects[key].read().m_Name=='FollowCountdown':
            templates['Follow']={'m_FileID':namespace,'m_PathID':key}
            break
    atlases={k:set(v) for k,v in result['atlases'].items()}
    fonts=set(result['fonts'])
    # Store prefab-local IDs separately from scene IDs, as Unity does.
    result['prefabs']={}
    for name,ref in templates.items():
        file=ref['m_FileID']
        if file not in sources:
            sources[file]=asset_file(root/Path(level.externals[file-1].path).name)
        source=sources[file]
        def resolve(key):
            if not key:return ''
            index,path=map(int,key.split('-'))
            origin=files[Path(source.externals[index-1].path).name] if index else file
            return f'{origin}-{path}'
        go=source.objects[ref['m_PathID']].read()
        definition=graph(source,{go.m_Component[0].component.path_id:name})
        nodes=definition['nodes']
        if name=='Portrait':
            nodes=[r for r in nodes if r['name']!='Panties']
            for sprites in definition['atlases'].values():
                if 'Panties' in sprites:sprites.remove('Panties')
        for row in nodes:
            for widget in row['widgets']:
                for key in ('font','atlas','texture'):
                    if key in widget:widget[key]=resolve(widget[key])
        result['prefabs'][name]=nodes
        for key,names in definition['atlases'].items():
            atlases.setdefault(resolve(key),set()).update(names)
        fonts.update(resolve(f) for f in definition['fonts'])
    # WeaponMenuScript replaces both placeholder icons with the equipped
    # WeaponScript.SpriteName, including items absent from the initial menu.
    menu=controller('WeaponMenuScript')
    icons={v['m_PathID'] for field in ('Item','KeyboardItem') for v in menu[field]}
    names={r['fields']['SpriteName'] for r in records.values()
           if r['type'] in ('WeaponScript','ContainerScript') and r['fields'].get('SpriteName')}
    for row in result['nodes']:
        for widget in row['widgets']:
            if widget['id'] in icons and widget.get('atlas'):
                atlases[widget['atlas']].update(names)
    for names in atlases.values():
        if 'No' in names:names.add('Yes')
        if '5Bars' in names:names.update(f'{i}Bars' for i in range(6))
        if 'Unknown' in names:names.update(('Positive','Negative','Neutral','Love','Hate','Like','Dislike'))
    # RadarChart is an immediate-mode GL component. Its layout and materials
    # are scene data, separate from the NGUI sprites over the phone.
    radar_chart(root,level,controller('RadarChart'),sources,result,fonts)
    result['fonts']=sorted(fonts)
    result['atlases']={key:sorted(names) for key,names in atlases.items()}
    # Keep large phone illustrations out of the HUD. The browser requests a
    # group on first use, with atlas and font resources shared across groups.
    groups={'':set(),'RivalBag':set(),'Counselor':set(),'Phone':set(),'Social':set(),'Inventory':set(),'Students':set(),
            'Tasks':set(),'Mission':set(),'Tutorials':set(),'Favor':set(),'Schemes':set(),'Gallery':set()}
    def group(tag):
        if tag in ('Reaction','Trail','Vision','VisionTag'):return ''
        if tag in ('Task','Tasks','TaskGame'):return 'Tasks'
        if tag in ('Capture','Viewfinder'):return 'Gallery'
        if tag in ('Club','Practice','Spar','Pickpocket','Alarm','Gaming','Typewriter','GamingScreen','PowerUp'):return 'Social'
        if tag=='Tutorial':return 'Tutorials'
        if tag in ('Student','Students'):return 'Students'
        if tag in ('Social','Topics','Wheel'):return 'Social'
        if tag in ('Objectives','Targets','Challenges'):return 'Mission'
        if tag in ('SchemeCategories','Services','Bounty','Drops'):return 'Favor'
        return tag if tag in groups else 'Phone'
    limit={}
    for n in result['nodes']:
        for w in n['widgets']:
            key=w.get('texture')
            if not key:continue
            groups[group(n['tag'])].add(key)
            if n['tag']=='Inventory':limit[key]=max(limit.get(key,0),min(512,2*max(w['w'],w['h'])))
    for name,nodes in result['prefabs'].items():
        for n in nodes:
            for w in n['widgets']:
                if w.get('texture'):groups['' if name=='Detection' else 'Students'].add(w['texture'])
    extra={
        'GenericRivalBagScript':('RivalBag',['DiaryTextures','ModernDiaryTextures']),
        'CounselorScript':('Counselor',['HappyChibi','MadChibi','AnnoyedChibi']),
        'StatsScript':('Phone',['RyobaPortrait']),
        'ComputerGamesScript':('Social',['Textures']),
        'PracticeWindowScript':('Social',['AlbumCovers','EightiesAlbumCovers','GardeningIcons','DelinquentDificultyIcons']),
        'PhotoGalleryScript':('Gallery',['NoPhoto']),
        'TutorialWindowScript':('Tutorials',[name+'Texture' for name in
            ('Disabled','Clothing','Council','Distraction','Teacher','Persona','Locker','Police','Sanity','Senpai',
             'Vision','Weapon','Blood','Class','Money','Club','Pool','Rep')]),
        'SchemesSubMenuScript':('Favor',['RivalPortraits']),
        'SchemesScript':('Schemes',['SchemeIcons']),
        'ServicesScript':('Favor',['ServiceIcons']),
        'DropsScript':('Favor',['DropIcons']),
        'BountyMenuScript':('Favor',['InfoChan']),
        'MissionModeMenuScript':('Mission',['ConditionIcons','YakuzaIcon','NemesisGraphic','BlankPortrait']),
        'StudentInfoMenuScript':('Students',['UnknownPortrait','BlankPortrait','Headmaster','Counselor','InfoChan',
            'EightiesHeadmaster','EightiesCounselor','EightiesUnknown','Journalist','RivalPortraits']),
        'TaskListScript':('Tasks',['QuestionMark','Silhouette']),
        'TaskWindowScript':('Tasks',['Icons','GenericIcons','EightiesIcons']),
    }
    for r in records.values():
        if r['type'] not in extra:continue
        tag,fields=extra[r['type']]
        for field in fields:
            v=r['fields'].get(field,[])
            for item in v if isinstance(v,list) else [v]:
                key=asset_ref(item)
                if not key:continue
                groups[tag].add(key)
                if tag in ('Tasks','Schemes','Favor'):limit[key]=256
                if tag=='Tutorials':limit[key]=640
    groups['Gallery'].add('4-2431')  # SelfieGuide MeshRenderer, sharedassets10
    result['groups']={k:sorted(v) for k,v in groups.items() if v or not k}
    result['textures']=sorted(set().union(*groups.values()))
    result['textureSizes']=limit
    # This scene references external assets for every atlas, font and UI image.
    # Preserve the file table so loading a phone app does not need to parse
    # the large school scene again.
    if all(not key.startswith('0-') for key in result['textures']+result['fonts']+list(result['atlases'])):
        result['assetFiles']=[Path(item.path).name for item in level.externals]
    return result
