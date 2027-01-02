using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    readonly Dictionary<Slot,(int File,long Asset)> images=new();
    readonly List<Slot> creditRows=[];
    readonly HashSet<Slot> playing=[];
    void BeginStory(){
        dates.Clear();creditRows.Clear();playing.Clear();images.Clear();chapterLayers.Clear();
        BindPlayback();
        BindLegacyStory();
        if(data.TryGetProperty("media",out var media)&&media.TryGetProperty(scene,out var cues)){
            foreach(var pair in cues.GetProperty("lengths").EnumerateObject()){
                string[] address=pair.Name.Split('-');
                Node(int.Parse(address[0]),long.Parse(address[1]))["length"]=pair.Value.GetSingle();
            }
        }
        if(script is "RivalRejectionProgressScript" or "CourtroomScript" or "TrueEndingScript" or "StreetManagerScript" or "EightiesCutsceneScript" or "PhoneScript" or "IntroScript" or "WeekSelectScript" or "SundayRivalCutsceneScript" or "NextRivalCutsceneScript")
            foreach(var (key,value) in pointers)if(key.Item1>0)images[value]=key;
        if(script is "CreditsScript" or "LivingRoomCutsceneScript" or "BusStopScript" or "PostCreditsScript" or "IntroScript" or "OsanaJokeScript" or "SuicideCutsceneScript" or "TrueEndingScript" or "EightiesEndCutsceneScript" or "AbductionScript" or "AlternateConfessionScript" or "GenocideEndingScript" or "CourtroomScript"){
            if(media.TryGetProperty(scene,out var current)&&current.TryGetProperty("sources",out var start)){
                foreach(var source in start.EnumerateObject()){
                    var audio=Node(0,long.Parse(source.Name));
                    var settings=source.Value;
                    audio["clip"]=Node(settings[0].GetInt32(),settings[1].GetInt64());
                    audio["loop"]=I(settings[2].GetBoolean());
                    audio["pitch"]=settings[4].GetSingle();
                    if(settings[3].GetBoolean()){audio["isPlaying"]=1;playing.Add(audio);PlaySpokenSource(audio);}
                }
            }
        }
        if(script=="CourtroomScript"){
            StartStatistics(items["EightiesStatsScript"]);
        }
        if(items.TryGetValue("NewSettingsScript",out var settingsPanel)){
            settingsPanel.Child("QualityManager")["DoNothing"]=1;
            // Scene changes rebuild the profile object. Run the desktop display
            // initializer before UpdateLabels can persist an empty bloom slot.
            preferences.TryAdd("Profile_0_ParticleCount",3);
            preferences.TryAdd("Profile_0_DisableFarAnimations",10);
            preferences.TryAdd("Profile_0_DrawDistanceLimit",350);
            preferences.TryAdd("Profile_0_Fog",1);
            preferences.TryAdd("Profile_0_EnableShadows",1);
            var vtuber=preferences.Read("VtuberID");
            Run("ResolutionScript","ResetGraphicsToDefault",new Slot{["Profile"]=settingsPanel.Child("Profile")});
            if(vtuber!=null)preferences["VtuberID"]=vtuber;
        }
        if(script is "AlternateConfessionScript" or "CreditsScript" or "WeekSelectScript" or "MissionModeMenuScript"){
            fuel=1400000;
            Run("JsonScript","Start",items["JsonScript"]);
        }
        if(script=="CreditsScript"&&root.Child("Jukebox").Child("clip").Num("length")==0){
            var credits=items["JsonScript"].ArrayOf("credits");
            root.Child("Jukebox").Child("clip")["length"]=credits.OfType<Slot>().Sum(c=>c.Int("size"))*root.Num("SpeedUpFactor")+10f;
        }
        if(script=="EightiesCutsceneScript"){
            root.Child("SkipTutorialButton")["active"]=1;
        }
        if(script=="PhoneScript")root.Child("Buttons").Child("gameObject")["active"]=1;
        if(script=="BusStopScript"&&I(Run("DateGlobals","get_Week",null))>1){
            Run("PedestrianManagerScript","Start",items["PedestrianManagerScript"]);
        }
        if(script=="SundayRivalCutsceneScript"){
            Run(script,"Awake",root);
            root.Child("SkipCircle").Child("transform").Child("parent").Child("gameObject")["active"]=1;
        }
        if(script=="NextRivalCutsceneScript"){
            var playback=root.Child("Cutscene");
            playback["targetFrameRate"]=60f;
            Run("FixedFrameAnimation","Start",playback);
        }
        if(script=="KokonaTutorialIntroScript"){
            root.Child("MainCamera").Child("transform")["eulerAngles"]=Vec(0,45,0);
            root.Child("KokonaAnim")["clip"]="Tutorial_Kokona_Intro";
            root.Child("AyanoAnim")["clip"]="Tutorial_Ayano_Pre-Intro";
            var clip=root.Child("KokonaAnim").Child("Tutorial_Kokona_Intro");
            clip.TryAdd("length",800f/30);
            clip["isPlaying"]=1;playing.Add(clip);
        }
        if(script=="IntroScript"){
            if(scene=="IntroScene"){
                // The old scene's narration ends at 156s, before the managed
                // 159.898s transition. Continue its silent clock through the fade.
                root["BGM"]=new Slot();
                var track=root.Child("Narration").Child("clip");
                track["length"]=Math.Max(160f,track.Num("length"));
            }
            else root.Child("MontageParent").Child("gameObject")["transform"]=root.Child("MontageParent");
            if(root.Child("Narration").Child("clip").Num("length")==0)root.Child("Narration").Child("clip")["length"]=Convert.ToSingle(root.ArrayOf("Cue")[^1])+9f;
            root.Child("FadeOutDarkness")["alpha"]=0f;
            root.Child("FadeOutDarkness").Child("color")["a"]=0f;
        }
    }
    void StoryTime(){
        LegacyTime();
        AnimateSets();
        ScrollStoryLabels();
        if(playing.Count>0){
            foreach(var obj in playing){
                if(obj.Int("isPlaying")==0)continue;
                var t=obj.Num("time")+delta*scale*(obj.ContainsKey("speed")?obj.Num("speed"):obj.ContainsKey("pitch")?obj.Num("pitch"):1f);
                var duration=obj.Read("clip") is Slot audio?audio.Num("length"):obj.Num("length");
                if(duration>0&&t>=duration){
                    if(obj.Int("loop")!=0)t%=duration;
                    else{t=duration;obj["isPlaying"]=0;}
                }
                obj["time"]=t;
            }
        }
    }
    readonly List<Slot> dates=[];
    object? SpawnDisplay(Slot source,Slot? at,Slot? rotation){
        var go=new Slot{{"active",1}};
        if(source.ContainsKey("storyPart"))go["storyPart"]=source.Int("storyPart");
        go.Child("transform")["position"]=at??Vec(0,0,0);
        go.Child("transform")["rotation"]=rotation??Rotation(0);
        if(script=="PhoneScript")SpawnBalloon(go);
        if(script is "TimelineScript" or "CreditsScript")SpawnStoryLabel(source,go);
        if(script=="EightiesCutsceneScript"){
            var graphic=go.Child("UITexture");
            graphic["gameObject"]=go;graphic["transform"]=go["transform"];
            graphic["depth"]=root.Child("Render").Int("depth");
            if(chapterLayers.Count>0)chapterLayers.Add(graphic);
        }
        return go;
    }
    static float[] Coords(Slot v)=>[v.Num("x"),v.Num("y"),v.Num("z")];
    static object[] PlayingClip(Slot animation){
        var name=animation.Read("clip") as string??"";
        var state=animation.Child(name);
        return [name,state.Num("time"),state.Num("speed")];
    }
    void StoryState(Slot state){
        if(VoicedStory)state["voiced"]=true;
        switch(script){
            case "AlternateConfessionScript":
                state["lines"]=new[]{"ConfessLabels","SenpaiLabels","OutcomeLabels"}.SelectMany(k=>root.ArrayOf(k).OfType<Slot>()).Where(l=>l.Num("alpha")>.04f).Select(l=>l.Read("text"));
                state["love"]=root.Int("LovePoints");state["ready"]=root.Child("SkipButton").Num("alpha")==1f;
                break;
            case "TimelineScript":
            case "CreditsScript":
                ScrollState(state);break;
            case "CourtroomScript":
                state["ready"]=root.Int("Phase")!=73||root.Child("RankDesc").Num("alpha")==1f;
                state["id"]=root.Int("FactID");
                state["guilt"]=root.Int("Guilt");
                state["innocence"]=root.Int("Innocence");
                state["rank"]=root.Int("Rank");
                state["picture"]=root.Int("Phase")>=72?ImageKey(root.Child("RankIcon").Read("mainTexture")):null;
                state["score"]=root.Int("Score");
                state["innocent"]=root.Int("Innocent")!=0;
                state["line"]=root.Int("Phase") switch{
                    67=>root.Child("FactLabel").Read("text"),
                    >=72=>root.Child("RankDesc").Read("text"),
                    _=>root.Child("Subtitle").Read("text")
                };
                break;
            case "GenericAnimationSequenceController":
            case "GenocideEndingScript":
                SequenceState(state);
                if(script=="GenericAnimationSequenceController")CourtyardVoice();
                break;
            case "EightiesEndCutsceneScript":
            case "TrueEndingScript":
                if(script=="TrueEndingScript")EndingVoice();
                state["id"]=root.Int("SpeechPhase");
                state["line"]=root.Child("Subtitle").Read("text");
                break;
            case "MissionModeMenuScript":
                MissionMenuState(state);break;
            case "NewTitleScreenScript":
                state["camera"]=Coords(root.Child("transform").Child("position"));
                state["lookAt"]=Coords(root.Child("LookAtTarget").Child("position"));
                break;
            case "WalkToSchoolManagerScript":
                state["pan"]=root.Num("ScrollSpeed");
                state["walk"]=root.Child("RivalAnim").Read("clip");
                state["week"]=Run("DateGlobals","get_Week",null);
                break;
            case "LivingRoomCutsceneScript":
                state["line"]=root.Child("Subtitle").Read("text");
                break;
            case "SundayRivalCutsceneScript":
                state["timer"]=root.Num("Timer");
                state["dark"]=root.Num("Alpha");break;
            case "PostCreditsScript":
            case "BusStopScript":
            case "NextRivalCutsceneScript":
                state["line"]=root.Child("Subtitle").Read("text");
                state["timer"]=root.Num("Timer");
                state["week"]=Run("DateGlobals","get_Week",null);
                state["result"]=root.Int("RivalEliminationID");
                state["dark"]=root.Num("Alpha");break;
            case "VisualNovelScript":
                state["line"]=root.Child("DialogueLabel").Read("text");
                state["speaker"]=root.Child("NameLabel").Read("text");
                break;
            case "EightiesCutsceneScript":
                state["line"]=root.Child("Typewriter").Read("mFullText");
                state["chapter"]=Run("GameGlobals","get_EightiesCutsceneID",null);
                ChapterImages(state);
                state["era"]=1;
                state["ready"]=root.Int("Phase")==1;
                state["canSkip"]=root.Child("SkipTutorialButton").Int("active")!=0;
                state["confirmSkip"]=root.Child("SkipTutorialWindow").Int("active")!=0;
                state["picture"]=ImageKey(root.Child("Render").Read("mainTexture"));
                state["shadow"]=root.Child("Silhouette").Num("alpha")>.01f?ImageKey(root.Child("Silhouette").Read("mainTexture")):null;
                break;
            case "WeekSelectScript":
                state["week"]=root.Int("CurrentWeek");
                state["camera"]=Coords(root.Child("transform").Child("position"));
                state["angles"]=new float[]{0,0,0};
                state["mode"]=root.Int("SettingWeek")!=0?"week":root.Int("SettingRivals")!=0?"rivals":"details";
                state["rival"]=root.Int("RivalID");
                state["detail"]=root.Int("DetailID");
                state["confirm"]=root.Child("AreYouSureWindow").Int("active");
                state["labels"]=root.Child("Stats").ArrayOf("Label").Select(o=>(o as Slot)?.Read("text")).ToArray();
                state["sleeves"]=root.ArrayOf("ModernSleeveTexture").Select(ImageKey).ToArray();
                state["fading"]=root.Int("Fading");
                break;
            case "PhoneScript":
                int count=root.Read("NewMessage")!=null?root.Int("ID")+1:0;
                state["phone"]=true;
                state["messages"]=root.ArrayOf("Text").Take(count).Zip(root.ArrayOf("Speaker"),(line,sender)=>new[]{sender,line}).ToArray();
                state["picture"]=ImageKey((root.Read("InfoChanPortrait") as Slot)?.Read("mainTexture"));
                state["installing"]=root.Int("ShowPauseMenu");
                state["auto"]=root.Int("Auto");
                state["fading"]=root.Int("FadeOut");
                // PhoneScript ignores advance until the first message exists,
                // and ignores skip until the button strip has slid into place.
                var buttons=root.Child("Buttons");
                bool ready=count>0&&root.Int("ShowPauseMenu")==0&&root.Int("FadeOut")==0;
                state["ready"]=ready;
                state["canSkip"]=ready&&buttons.Child("gameObject").Int("active")!=0&&buttons.Child("localPosition").Num("y")>-1f;
                break;
            case "IntroScript":
                state["picture"]=ImageKey(root.Child("Montage").Child("material").Read("mainTexture"));
                state["logo"]=root.Child("Logo").Child("gameObject").Int("active")!=0&&root.Child("Logo").Num("alpha")>0;
                state["line"]=root.Child("Label").Read("text");
                state["lines"]=root.ArrayOf("Lines").Length;
                state["timer"]=root.Num("Timer");
                state["fading"]=root.Int("FadeOut");
                break;
            case "KokonaTutorialIntroScript":
                var cam=root.Child("MainCamera").Child("transform");
                state["camera"]=Coords(cam.Child("position"));
                state["angles"]=Coords(cam.Child("eulerAngles"));
                state["cast"]=new{KokonaAnim=PlayingClip(root.Child("KokonaAnim")),AyanoAnim=PlayingClip(root.Child("AyanoAnim"))};
                state["line"]=root.Child("Subtitle").Read("text");
                state["speech"]=root.Int("SpeechID");
                break;
        }
        LegacyState(state);
        PlaybackState(state);
    }
    public string Hold(string button,int steps){
        var initial=root;
        for(int i=0;i<Math.Clamp(steps,1,180)&&initial==root&&requested=="";i++){
            Step(button,1f/30);
        }
        return JsonSerializer.Serialize(Snapshot());
    }
    string? ImageKey(object? texture)=>texture is Slot t&&images.TryGetValue(t,out var value)?value.File+"-"+value.Asset:null;
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Hold(string button,int steps)=>live!.Hold(button,steps);
}
