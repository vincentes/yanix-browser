"""Read controller bindings from the installed build. No exported models, textures or audio."""

from pathlib import Path
import json
import sys

# Generated MonoBehaviour schemas contain nested managed arrays. Keep them
# on the portable reader. The native type tree finalizer can fault in GC.
sys.modules["UnityPy.UnityPyBoost"] = None
import UnityPy
from UnityPy.helpers import TypeTreeHelper
from asset_io import asset_file
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator

CONTROLLERS = {
    10: {
        "EightiesEffectEnablerScript","RetroCameraEffect","CameraFilterPack_Colors_Adjust_PreFilters",
        "HomeClockScript","StatsScript","TaskListScript","TaskWindowScript","SaveLoadMenuScript","IdeasMenuScript",
        "HomeYandereScript","YandereScript",
        "RiggedAccessoryAttacher","HomeCameraScript", "HomeSleepScript", "HomeTriggerScript", "HomeInteractionScript",
        "HomeExitScript", "SundayRivalCutsceneScript","HomeSenpaiShrineScript","PhoneScript","OsanaTextMessageScript",
        "StudentInfoMenuScript","StudentInfoScript","StudentManagerScript","PauseScreenScript","RadarChart","OpinionsLearnedScript",
        "HomeMangaScript","HomeVideoGamesScript","HomeInternetScript","HomeWindowScript","HomeCyberstalkScript","SocialMediaScript","HomeCorkboardScript","PhotoGalleryScript","InputDeviceScript","BringItemScript","CorkboardSchemeScript","PromptBarScript","InventoryScript","HomeTalkScript","HiddenMoneyScript","TaskManagerScript","JsonScript","HomeCursorScript",
        "PartTimeJobWindowScript","HomeDarknessScript","CookingMenuScript","HardwareMenuScript","CarrotMenuScript",
    },
    11: {"SceneLoader","AnimatedGifScript"},
    25: {"YancordManager","ChatPartnerScript","MessageScript"},
    29: {"DiscordVerificationScript"},
    16: {"MissionModeMenuScript","NewMissionWindowScript","PromptBarScript","StudentManagerScript","JsonScript","ReputationSetterScript"},
    28: {"AstarPath","AIPath","EightiesEffectEnablerScript","RetroCameraEffect","CameraFilterPack_Colors_Adjust_PreFilters",
         "JsonScript","CreepyCutsceneScript","AnimationSequenceController","HomeClockScript","PromptBarScript","StalkerYandereScript","YakuzaMenuScript","StreetManagerScript","StreetShopScript","StreetShopInterfaceScript","StreetCivilianScript"},
    32: {"WalkToSchoolManagerScript","WalkToSchoolDataScript","PromptBarScript","CosmeticScript"},
    5: {"IntroScript","GlassShardSpawnerScript"},
    6: {"IntroScript","ScrollingTexture"},
    17: {"FunScript","TypewriterEffect","WobbleScript"},
    18: {"FunScript","TypewriterEffect","WobbleScript"},
    30: {"OsanaJokeScript","ConstantRandomRotation"},
    33: {"SuicideCutsceneScript","SuicideCutsceneEndScript","DelaySpawningObjectsAmaiCutscene"},
    34: {"NoAnimationWarningScript"},
    53: {"FunCutsceneScript","TypewriterEffect","Figure8Movement"},
    26: {"Menu","MenuButton","GameController","FlipBook","FlipBookPage"},
    27: {"GameController","Chair","Chef","CustomerSpawner","ExitMaidMinigame","FailGame","FoodMenu","GameStarter","InteractionMenu","Meter","ServingCounter","Timer","TipCard","TipPage","YandereController"},
    31: {"GenocideEndingScript","GenericAnimationSequenceController","CosmeticScript","StudentScript","JsonScript","YandereScript"},
    44: {"CourtroomScript","EightiesStatsScript","RiggedAccessoryAttacher"},
    45: {"TrueEndingScript","TimelineScript","RiggedAccessoryAttacher"},
    46: {"AbductionScript","JsonScript"},
    52: {"AlternateConfessionScript","JsonScript"},
    42: {"EightiesCutsceneScript","EightiesStatsScript"},
    8: {"OsanaWarningScript"},
    19: {"CreditsScript","JsonScript"},
    49: {"KokonaTutorialIntroScript"},
    7: {"PhoneScript","OsanaTextMessageScript"},
    47: {"WeekSelectScript","EightiesStatsScript","ReputationSetterScript","StudentManagerScript","JsonScript"},
    40: {"RivalRejectionProgressScript"},
    48: {"WeekLimitScript"},
    24: {"LifeNoteScript"},
    12: {"HeadmasterScript","MemorialSceneScript","StruggleBarScript","HeartbrokenCursorScript","ShoulderCameraScript","LocationScript","MoneyLabelScript","StatsScript","ScheduleScript","StudentInfoMenuScript",
         "StudentInfoScript","InventoryMenuScript","NewSettingsScript","IdeasMenuScript","CombatMinigameScript","ARMiyukiScript","MiyukiEnemyScript","PickpocketMinigameScript","PhoneMinigameScript","VandalizeCakeMinigameScript","ModernRivalEventScript","VentilationSystemScript","InventoryItemScript","ThreadSpoolScript","BucketScript","StolenPhoneSpotScript","CameraEffectsScript","PracticeWindowScript","HintScript",
         "PhonePromptBarScript","ShutterScript","ChangingBoothScript","ComputerGamesScript","TypewriterScript","SpyScript","MouseOrbitAndZoom","ClothScript","SewingMachineScript","GrowShrinkScript","EightiesClubDialogueScript","DropsScript","BountyMenuScript","SaveLoadMenuScript","AudioMenuScript","TextMessageManagerScript","RadarChart","TutorialWindowScript","IronMaidenScript","FreezerKillScript",
         "PhoneEventScript","OfferHelpScript","AudioSoftwareScript",
         "AmbientEventScript","SisterScriptsScript","GenericRivalEventScript","DelinquentVoicesScript","ConvoManagerScript","OsanaPoolEventScript",
         "EightiesEndCutsceneScript","EmergencyShowerScript","YandereShowerScript","GenericEightiesTaskScript","ModernTaskPromptScript","TaskKittenScript","TaskListScript","TaskMinigameScript","TaskTapePlayerScript","FoldedUniformScript","AttackManagerScript","TagScript","WitnessCameraScript","PopulationManagerScript","AreaScript","DailyQuestsScript","HeartbrokenScript","GenericBentoScript","DrinkingFountainScript","BloodCleanerScript","NoteLockerScript","SchemesScript","SchemesSubMenuScript","WashingMachineScript","FindStudentLockerScript","RooftopCorpseDisposalScript","CleanUpScript","MissionModeMenuScript","NewMissionWindowScript","MissionModeScript","KokonaTutorialScript","NemesisScript","WeaponMenuScript","PickUpScript","TaskPickupScript","CollectibleScript","PoisonBottleScript","PoisonScript","ClubWindowScript","PassTimeScript","PassTimeBookScript","BodyHidingLockerScript","GloveScript","MaskScript","CardboardBoxScript","LeaveGiftScript","NoteWindowScript","FountainScript","SabotageVendingMachineScript","OsanaVendingMachineEventScript","VendingMachineScript","OsanaMorningFriendEventScript","OsanaMondayBeforeClassEventScript","OsanaTuesdayLunchEventScript","OsanaWednesdayLunchEventScript","OsanaThursdayAfterClassEventScript","OsanaFridayLunchEventScript","OsanaFridayBeforeClassEvent1Script","OsanaFridayBeforeClassEvent2Script","RivalMorningEventManagerScript","RivalAfterClassEventManagerScript","ModernRivalSabotageScript","ModernRivalTaskScript","RivalDeskScript","EventManagerScript","GenericRivalBagScript","BakeSaleScript","RivalScheduleScript","GateScript","RadioScript","InfoChanWindowScript","SinkScript","EmergencyExitScript","SecuritySystemScript","SecurityCameraScript","JsonScript","SubtitleScript","InterestManagerScript","PersonaSubtitleScript","YandereScript", "ClockScript","StudentManagerScript","ListScript","CleaningManagerScript","AstarPath","DoorScript","ClassScript","PortalScript","TrailWindowScript","YandereShoeLockerScript","DelinquentManagerScript","AdviceWindowScript","BentoScript","BugListScript","ClubManagerScript","ConfessionSceneScript","ConfessionDataScript","ConfessionManagerScript","CounselorScript","DatingMinigameScript","DialogueWheelScript","DoorGapScript","DumpsterLidScript","EndOfDayScript","FavorMenuScript","GardenHoleScript","GrowStationScript","HardwareManagerScript","IncineratorScript","InventoryScript","LoveManagerScript","PauseScreenScript","PhotoGalleryScript","PlantScript","RemovableItemManagerScript","RivalPhoneScript","SchemeManagerScript","SchoolMangaScript","SenpaiLoveWindowScript","ServicesScript","SocialMediaScript","SocialScript","AppearanceWindowScript","ReputationSetterScript","NotificationManagerScript","CutsceneManagerScript","OpinionsLearnedScript","BookbagScript","TopicInterfaceScript","TaskWindowScript","RivalBagScript","TallLockerScript","TaskManagerScript","TranqCaseScript","VoidGoddessScript","WeaponScript","WoodChipperScript","PoliceScript","ReputationScript","WeaponManagerScript","OsanaMondayLunchEventScript","OsanaClubEventScript","ContainerScript","TrashCanScript","PromptBarScript"},
    35: {"BusStopScript","PedestrianManagerScript"},
    36: {"PostCreditsScript"},
    37: {"ThanksForPlayingScript","StalkerYandereScript"},
    15: {"LivingRoomCutsceneScript","RivalDataScript","CosmeticScript"},
    56: {"VisualNovelScript","VisualNovelDataScript","JsonScript","StudentScript","CosmeticScript"},
    60: {"NextRivalCutsceneScript","PhoneScript","OsanaTextMessageScript","FixedFrameAnimation","AudioHandler_AmaiEndOfTheWeek"},
    9: {"CalendarScript","EightiesStatsScript"},
    4: {"CustomizationScript"},
    0: {"ResolutionScript"},
    58: {"DisclaimerScript"},
    64: {"DisclaimerScript"},
    1: {"WelcomeScript"},
    2: {"SponsorScript"},
    39: {
        "NewSettingsScript","NewTitleScreenScript","PlaytimeDisplayScript",
        "RetroCameraEffect","QualityManagerScript","CameraFilterPack_Colors_Adjust_PreFilters",
        "TitleSaveFilesScript",
        "TitleSaveDataScript","TitleScreenOsanaScript",
        "PromptBarScript",
        "TitleDemoChecklistScript",
        "TitleSponsorScript",
        "TitleExtrasScript",
    },
}


import arcade,side_levels
import school_cabinets
CONTROLLERS[12].update(school_cabinets.CONTROLLERS)
CONTROLLERS[12].add('RummageSpotScript')
CONTROLLERS[12].add('FootprintSpawnerScript')
CONTROLLERS[12].update({'CounselorDoorScript','DetectClickScript'})
CONTROLLERS[12].update({'CraftableItemScript','WorkbenchScript','NewArcScript','SpawnedObjectManagerScript'})
CONTROLLERS[12].update({'MopScript','MopHeadScript'})
CONTROLLERS[12].update({'ManholeScript','DumpsterHandleScript','FallCheckerScript','TarpScript','MechaScript'})
CONTROLLERS[12].update({
    'PowerSwitchScript','PowerOutletScript','ElectrifiedPuddleScript','WaterCoolerScript',
    'MaskingTapeScript','GenericPromptScript','StringTrapScript','SabotageAirUnitScript','InstantDeathColliderScript',
    'BucketPourScript','DeathColliderScript','PillowScript','DisplayCaseScript','RobotChanScript','CabinetDoorScript','CarryableCardboardBoxScript',
    'ConsoleLogScript','DebugEnablerScript','ChainScript',
    'MatchTriggerScript','BlowtorchScript','GasLeakScript','BarrelScript',
    'FallingObjectScript','StudentCrusherScript','FanCoverScript','CutRopeScript','RooftopScript',
    'DrainPoolScript','PoolSwitchScript','PoolSignScript','ToiletEventScript','BatheEventScript'
})
CONTROLLERS[10].update({
    'HomePrisonerScript','HomePrisonerChanScript','PrisonerManagerScript','PrisonerBanterScript',
    'HomePantyChangerScript','HomeVideoCameraScript','HomeYandereDetectorScript'
})
CONTROLLERS[12].update({'TranqDetectorScript'})
CONTROLLERS[12].update({
    'MatchmakingResultsWindowScript','SuitorBoostScript','RoseBushScript',
    'RingScript','RingEventScript','RingTheftScript','IDCardScript',
    'AnswerSheetScript','SafeScript','LockpickScript','CigsScript','SakeScript'
})
CONTROLLERS[12].update({
    'MetalDetectorScript','TrespassScript','HidingSpotScript','LightSwitchScript',
    'BugScript','PhoneJammerScript','DelinquentScript','JournalistScript',
    'SnappedYandereScript','LowRepGameOverScript','SanityPillsScript','AlphabetScript'
})
CONTROLLERS.update(arcade.CONTROLLERS)
CONTROLLERS.update(side_levels.CONTROLLERS)


def schema(gen, script):
    fullname=".".join(v for v in (script.m_Namespace,script.m_ClassName) if v)
    try:
        node = gen.get_nodes_up(script.m_AssemblyName, fullname)
    except AssertionError as e:
        raise ValueError(f"Could not load {fullname}") from e
    rows = node.to_dict_list()
    for t in rows:
        ch = t.pop("m_Children", [])
        if t["m_Type"] == "string" and ch and ch[0].m_Children[-1].m_Type == "string":
            t["m_Type"] = "vector"
        if t["m_Name"] == "m_Enabled" and t["m_Level"] == 1:
            t["m_MetaFlag"] = 16384
    return type(node).from_list(rows)


# Presentation timing is independent of audio playback. Only read clip headers
# and expose image references that belong to the active controller's display.
DISPLAY={
    "EightiesCutsceneScript":{"RivalSilhouettes"},
    "PhoneScript":{"InfoChanPortraits"},
    "RivalRejectionProgressScript":{"RivalHeads","ModernRivalHeads"},
    "WeekSelectScript":{"ModernSleeveTexture"},
    "IntroScript":{"Textures"},
    "CourtroomScript":{"RankIcons"},
    "TrueEndingScript":{"DarkLogo"},
    "StreetShopInterfaceScript":{"SalonSurprise","SalonSinister"},
    "StreetShopScript":{"WelcomePortrait","IdlePortrait","ThanksPortrait","EightiesWelcomePortrait","EightiesIdlePortrait","EightiesThanksPortrait","EightiesWelcomePortraitAlt","EightiesIdlePortraitAlt","EightiesThanksPortraitAlt","ShopkeeperPortraits","EightiesPortraits"},
}
def presentation(root, level, bindings, libraries):
    durations={}
    pictures=[]
    sources={}
    for record in bindings.values():
        fields=record["fields"]
        display=DISPLAY.get(record["type"],set())
        for key,value in fields.items():
            for ptr in value if isinstance(value,list) else (value,):
                if not isinstance(ptr,dict) or not ptr.get("m_PathID"):
                    continue
                if not ptr.get("m_FileID"):
                    src=level.objects.get(ptr["m_PathID"])
                    if src is None or src.type.name!="AudioSource":continue
                    # Clock metadata applies to unvoiced cues and speech alike.
                    o=src.read_typetree()
                    ptr=o.get("m_Resource") or o.get("m_audioClip")
                    if not ptr or not ptr.get("m_FileID") or not ptr.get("m_PathID"):continue
                    sources[str(src.path_id)]=[ptr["m_FileID"],ptr["m_PathID"],o.get("Loop",False),o.get("m_PlayOnAwake",False),o.get("m_Pitch",1)]
                fid,path=ptr["m_FileID"],ptr["m_PathID"]
                name=Path(level.externals[fid-1].path).name
                if not name.startswith("sharedassets") and name!="resources.assets":
                    continue
                if name not in libraries:
                    libraries[name]=asset_file(root/name)
                obj=libraries[name].objects.get(path)
                if obj is None:continue
                ref=f"{fid}-{path}"
                if obj.type.name=="AudioClip" and ref not in durations:
                    durations[ref]=round(obj.read().m_Length,5)
                if obj.type.name=="Texture2D" and key in display:
                    pictures.append(ref)
    return {"sources":sources,"lengths":durations, "pictures":list(dict.fromkeys(pictures))}


def read(root, *, panel_schemas=None):
    TypeTreeHelper.read_typetree_boost = None
    settings = asset_file(root / "globalgamemanagers")
    scenes = next(
        o.read().scenes
        for o in settings.objects.values()
        if o.type.name == "BuildSettings"
    )
    meta = asset_file(root / "globalgamemanagers.assets")
    scripts = {
        i: o.read() for i, o in meta.objects.items() if o.type.name == "MonoScript"
    }
    gen = TypeTreeGenerator(settings.unity_version)
    gen.load_local_dll_folder(str(root / "Managed"))
    cache = {}
    result = {}
    import story_wardrobe
    from story_legacy import selector
    from custom_store import defaults,local_text
    import acoustic_data, speech_assets
    acoustics=acoustic_data.SoundBank()
    voices=speech_assets.Index()
    context = {'dialogue':{},'recordings':voices.lines,'media':{},'funSelector':selector(root),'custom':defaults(root),'customText':local_text(root)}
    libraries={}
    context["acoustics"]=acoustics.scan(root,libraries)
    def script_for(obj):
        return scripts.get(obj.parse_monobehaviour_head().m_Script.path_id)
    def schema_for(script):
        key=script.m_AssemblyName,script.m_Namespace,script.m_ClassName
        if key not in cache:
            cache[key]=schema(gen,script)
        return cache[key]
    for idx, wanted in CONTROLLERS.items():
        level = asset_file(root / f"level{idx}")
        bindings = {}
        case_script = None
        floors = []
        for obj in level.objects.values():
            if obj.type.name != "MonoBehaviour":
                continue
            script = script_for(obj)
            if not script:
                continue
            name = script.m_ClassName
            if name=="KatanaCaseScript" and idx==12:
                case_script=obj
            if name=="FloorSoundScript" and idx in (10,12,28):
                floors.append(obj.read_typetree(nodes=schema_for(script)))
            outfit = idx==35 and name=="CosmeticScript" and obj.path_id==10959
            if not outfit and name not in wanted and not (name=="UniformSetterScript" and obj.path_id in story_wardrobe.SETTERS.get(idx,())):
                continue
            fields = obj.read_typetree(nodes=schema_for(script), check_read=True)
            if name=="UniformSetterScript":fields=story_wardrobe.fields(fields)
            if idx==28 and name=="AIPath":
                # Gravity and legacy offsets may use the A* NaN sentinel.
                # Only export planar steering controls to the browser.
                fields={k:fields[k] for k in ("m_GameObject","m_Enabled","maxSpeed","maxAcceleration",
                    "rotationSpeed","slowWhenNotFacingTarget","pickNextWaypointDist")}
            if idx==10 and name=="YandereScript":
                fields={k:v for k,v in fields.items() if k in {
                    "m_GameObject","m_Enabled","Hairstyles","Hairstyle","Home","StudentManager","Idles","Walks","MyRenderer"
                }}
            if outfit:
                fields={k:v for k,v in fields.items() if k in ("m_GameObject","m_Enabled","SkinColor","SkinTextures","FaceTextures")}
            if idx==31 and name=="YandereScript":
                fields={k:v for k,v in fields.items() if k in ("m_GameObject","m_Enabled","Hairstyles","Hairstyle","CustomHair","StudentManager")}
            if idx==31 and name=="StudentScript":
                fields={k:v for k,v in fields.items() if k in ("m_GameObject","m_Enabled","CharacterAnimation","Cosmetic","StudentID")}
            if idx==56 and name in ("StudentScript","CosmeticScript"):
                fields={k:v for k,v in fields.items() if k in {
                    "m_GameObject","m_Enabled","Cosmetic","FaceTextures","SkinTextures","SkinColor","FemaleHairRenderers","Armband","CharacterAnimation","StudentID","LeftEyeRenderer","RightEyeRenderer"
                }}
            # Keep controller settings and references, including array lengths.
            # Local menu text is needed for the widget tree. No browser navigation to outside URLs.
            for key, items in fields.items():
                if isinstance(items, list) and any(isinstance(v, str) for v in items):
                    if 'URL' in key:
                        fields[key]=[""] * len(items)
                    elif idx in (0,1,2,4,9,11,39,58,64) and name not in ("HomeTriggerScript","HomeCameraScript","HomeYandereScript","CustomizationScript","NewSettingsScript","TitleExtrasScript","EightiesStatsScript","TitleSaveFilesScript","CalendarScript") and key not in (
                        "RivalNames","EightiesRivalNames",
                        "Qualities",
                        "DifficultyNames",
                        "ChallengeNames",
                        "EightiesChallengeNames",
                        "ItemNames", "ItemDescs","Sponsors",
                    ):
                        fields[key] = [""] * len(items)
            bindings[str(obj.path_id)] = {"type": name, "fields": fields}
        if idx==10:
            from home_data import home_data
            context["bedroom"]=home_data(level,bindings,script_for,schema_for,root,libraries)
        if idx in (10,12,28,26,27,44,45,46,52):
            from locations import locate
            context.setdefault("locations",{})[Path(scenes[idx]).stem]=locate(level,bindings,script_for,schema_for)
        if idx==27:
            from cafe import tables
            context["cafe"]=tables(root,level,bindings,script_for,schema_for)
        if idx==12 and "StudentManagerScript" in wanted:
            import school_loss
            context["schoolLoss"]=school_loss.describe(root,level,bindings,libraries)
            from school import bindings as student_bindings
            context["school"]=student_bindings(root,level,bindings,script_for,schema_for)
            if case_script is not None:
                from school import weapon_case
                weapon_case(level,case_script,context["school"]["grid"],script_for,schema_for)
            import school_struggle
            context["struggle"]=school_struggle.read(root,level,bindings,context["school"],libraries)
            context["cabinets"]=school_cabinets.read(root,level,bindings,script_for,schema_for,libraries)
            context["school"]["grid"]["danceMachine"]=context["cabinets"]["original"]
            import school_sparring
            context["sparring"]=school_sparring.read(root,level,bindings,context["school"],libraries,script_for,schema_for)
            import school_cake
            context["cake"]=school_cake.read(root,level,bindings,context["school"],libraries,script_for,schema_for)
            import school_handset
            context["handset"]=school_handset.read(root,level,bindings,context["school"],libraries,script_for,schema_for)
            import school_workbench
            context['bench']=school_workbench.read(root,level,bindings,context['school'],libraries,context['locations']['SchoolScene'],script_for,schema_for)
            import school_counselor
            context['counselor']=school_counselor.read(root,level,bindings,context['school'],libraries,script_for,schema_for)
            import school_hearing
            context["hearing"]=school_hearing.read(root,level,bindings,context["school"],libraries,context["locations"]["SchoolScene"],script_for,schema_for)
            import school_display
            context["school"]["grid"]["display"]=school_display.read(root,level,bindings,libraries,script_for,schema_for)
            import school_map
            context["schoolMap"]=school_map.read(root,level,bindings,context["school"],libraries,script_for,schema_for)
            import school_rival
            context["rival"]=school_rival.read(root,level,bindings,context["school"],libraries,context["locations"]["SchoolScene"],script_for,schema_for)
            import school_water
            context["water"]=school_water.read(root,level,bindings,context["school"],libraries,context["locations"]["SchoolScene"],script_for,schema_for)
            import school_handling
            context["school"]["handling"]=school_handling.read(root,level,bindings,context["school"],libraries,context["locations"]["SchoolScene"],script_for,schema_for)
            import school_alarm
            context["roofAlarm"]=school_alarm.read(level,bindings,context["school"],libraries,script_for,schema_for)
            import school_pocket
            context["pocket"]=school_pocket.read(root,level,bindings,context["school"],libraries,script_for,schema_for)
            import school_augmented
            context["augmented"]=school_augmented.read(root,level,bindings,context["school"],libraries,settings,script_for,schema_for)
            from school_ui import describe as school_panels
            context.setdefault("panels",{})[Path(scenes[idx]).stem]=school_panels(root,level,bindings,script_for,schema_for)
        if idx in side_levels.CONTROLLERS:
            context.setdefault("story",{})[Path(scenes[idx]).stem]=side_levels.describe(root,idx,level,bindings,libraries)
        if idx in side_levels.CONTROLLERS or idx in arcade.CONTROLLERS or idx in (5,6,7,8,10,12,15,16,17,18,19,24,26,27,28,30,31,32,33,34,35,36,37,40,42,44,45,46,47,48,49,52,53,56,60):
            media=bindings if idx!=12 else {k:v for k,v in bindings.items() if v["type"] in ("EightiesEndCutsceneScript","KokonaTutorialScript","SubtitleScript","HeartbrokenScript")}
            context["media"][Path(scenes[idx]).stem]=presentation(root,level,media,libraries)
        if idx==42:
            import story_chapters
            context['chapters']=story_chapters.describe(root,bindings,context['media'][Path(scenes[idx]).stem])
        if idx in (10,12,44,52):
            # Serialized labels hold default captions before a controller updates them.
            label_fields={"ConfessLabels","SenpaiLabels","OutcomeLabels","Choices","RankDesc","GuiltyLabel","InnocentLabel","Subtitle","Label","Labels","DescriptionLabel","TextLabel","NameLabel","TitleLabel","InfoLabel","OptionLabels","ButtonLabels"}
            seen={}
            for record in bindings.values():
                if idx==12 and record["type"] not in ("KokonaTutorialScript","ClubWindowScript","TaskWindowScript","ServicesScript"):continue
                for key,value in record["fields"].items():
                    if key not in label_fields:continue
                    for ptr in value if isinstance(value,list) else [value]:
                        if not isinstance(ptr,dict) or not ptr.get("m_PathID") or ptr.get("m_FileID"):continue
                        i=ptr["m_PathID"]
                        if i in seen:continue
                        obj=level.objects.get(i)
                        if obj is None or obj.type.name!="MonoBehaviour":continue
                        script=script_for(obj)
                        if script and script.m_ClassName=="UILabel":
                            record_label=obj.read_typetree(nodes=schema_for(script),check_read=True)
                            seen[i]=record_label.get("mText","")
            context.setdefault("labels",{})[Path(scenes[idx]).stem]=seen
        import story_levels
        if idx in story_levels.SETS.values():
            import story_optics
            info=story_levels.describe(root,idx,level,bindings,libraries)
            story_optics.bind(info,root,level,libraries,script_for,schema_for)
            context.setdefault("story",{})[Path(scenes[idx]).stem]=info
        from ngui import PANELS,describe
        if idx in arcade.PANELS:PANELS[idx]=arcade.PANELS[idx]
        if idx in PANELS:
            view=describe(idx,level,bindings,script_for,schema_for)
            if idx==55:
                from story_gui import _prefab
                notice=next(o["fields"]["Notification"] for o in bindings.values() if o["type"]=="NotificationManagerScript")
                view["notice"]=_prefab(root,level,view,libraries,script_for,schema_for,notice,"Notice")[2]
            if idx==51:
                from custom_ui import templates
                templates(root,level,bindings,view,script_for,schema_for)
            if idx==25:
                from chat_data import read_chat
                context["chat"]=read_chat(root,level,bindings,view,libraries,script_for,schema_for)
            if idx==31:
                from story_sequence import subtitle
                subtitle(root,level,view,libraries,script_for,schema_for)
            if idx in (19,45):
                from story_gui import add_labels
                add_labels(root,level,bindings,view,libraries,script_for,schema_for)
            if idx in (7,60):
                from story_gui import add_messages
                add_messages(root,level,bindings,view,libraries,script_for,schema_for)
            context.setdefault("panels",{})[Path(scenes[idx]).stem]=view
            if idx==10:
                from story_gui import add_messages,_prefab
                from school_ui import radar_chart
                fonts=set(view["fonts"])
                radar_chart(root,level,next(r['fields'] for r in bindings.values() if r['type']=="RadarChart"),{},view,fonts)
                view["fonts"]=sorted(fonts)
                directory=next(item['fields'] for item in bindings.values() if item['type']=="StudentInfoMenuScript")
                portrait=_prefab(root,level,view,libraries,script_for,schema_for,directory["StudentPortrait"],"Portrait")[2]
                view["prefabs"]={"Portrait":[r for r in portrait if r["name"]!="Panties"]}
                for row in view["prefabs"]["Portrait"]:
                    for w in row["widgets"]:
                        if w.get("texture"):view["groups"]["Directory"].append(w["texture"])
                weekend=describe(idx,level,{},script_for,schema_for,roots={28295:'Screen',28353:'Buttons',33125:'Skip'})
                add_messages(root,level,bindings,weekend,libraries,script_for,schema_for)
                context["panels"]["WeekendScene"]=weekend
        if idx in arcade.CONTROLLERS:
            name=Path(scenes[idx]).stem
            context.setdefault("arcades",{})[name]=arcade.read(root,idx,level,bindings,script_for,schema_for,libraries,context["panels"][name])
        if idx in (10,12,28):
            acoustics.add_scene(root,Path(scenes[idx]).stem,level,floors,libraries,script_for,schema_for)
            context.setdefault("soundControls",{})[Path(scenes[idx]).stem]=acoustics.controllers(level,bindings)
            import story_optics
            camera={"camera":{10:43046,12:213268,28:19743}[idx]}
            story_optics.bind(camera,root,level,libraries,script_for,schema_for)
            if "optics" in camera:
                context.setdefault("cameraProfiles",{})[Path(scenes[idx]).stem]=camera["optics"][2]
        alarms=context["hearing"]["alarm"]["voices"] if idx==12 else None
        templates=context["school"]["templates"] if idx==12 else ()
        dialogue=voices.scene(root,idx,level,bindings,libraries,alarms,templates)
        if dialogue:context['dialogue'][Path(scenes[idx]).stem]=dialogue
        result[Path(scenes[idx]).stem] = bindings
        missing = wanted - {v["type"] for v in bindings.values()}
        if missing:
            raise ValueError(f"Controller missing in level {idx}: {missing}")
    # The static UI workers have no need to load a second copy of the CLR
    # metadata generator. Give them the installed atlas schema only.
    if panel_schemas is not None:
        for oid,script in scripts.items():
            if script.m_ClassName in ("UIAtlas","NGUIAtlas"):
                panel_schemas[str(oid)]=[
                    {k:v for k,v in row.items() if k!="m_Children"}
                    for row in schema_for(script).to_dict_list()]
    context["effects"]=acoustics.records
    return json.dumps(
        {"data": result, **context, "scenes": [Path(s).stem for s in scenes]},
        separators=(",", ":"),
    ).encode()


if __name__ == "__main__":
    import sys

    raw = read(Path(sys.argv[1]))
    for level, items in json.loads(raw)["data"].items():
        print(level, [o["type"] for o in items.values()])
