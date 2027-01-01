using System.Text.Json;
using System.Numerics;
using Microsoft.JSInterop;

sealed partial class Player
{
    // Keep the animation component, Transform and GameObject as separate
    // references. A Play on one character must never wake another set.
    readonly Dictionary<string,Slot> storyCast = new();
    readonly Dictionary<int,Slot> storySets = new();
    readonly Dictionary<int,Slot> storyNodes=new();
    Slot? storyCamera;
    readonly List<(Slot Message,string Style,float Start)> balloons=[];
    float writing;
    Slot[] introShards=[];
    Quaternion glassSpin;
    float confessionTime,kettleTime,trayTime;
    void BindPlayback(){
        storyCast.Clear();
        storyLayers.Clear();
        storyFades.Clear();
        storyUniforms.Clear();
        storySenpai=null;
        storyProfile=null;
        balloons.Clear();
        storySets.Clear();
        storyNodes.Clear();
        storyCamera=null;
        writing=0;
        if(script=="LifeNoteScript"){
            var typewriter=root.Child("Typewriter");
            typewriter["mLabel"]=root.Child("Label");
            typewriter["mFullText"]=root.ArrayOf("Lines")[root.Int("ID")];
            typewriter["mCurrentOffset"]=0;
            typewriter["charsPerSecond"]=20;
        }
        introShards=[];
        glassSpin=Quaternion.Identity;
        confessionTime=kettleTime=trayTime=0;
        weekend=script=="SundayRivalCutsceneScript";
        if(scene=="HomeScene"&&!weekend)return;
        if(script=="EightiesCutsceneScript"){
            root.Child("Typewriter")["mLabel"]=root.Child("Label");
            root.Child("Typewriter")["gameObject"]=root.Child("Label").Child("gameObject");
        }
        if(!data.TryGetProperty("story",out var stories)||!stories.TryGetProperty(scene,out var info))return;
        foreach(var row in info.GetProperty("nodes").EnumerateObject()){
            var node=row.Value;
            var tr=Node(0,long.Parse(row.Name));
            var go=Node(0,node[0].GetInt64());
            var parent=node[1].GetInt64();
            go["transform"]=tr["transform"]=tr;
            tr["gameObject"]=go["gameObject"]=go;
            go["active"]=I(node[2].GetBoolean());
            if(tr.ContainsKey("panelId")&&!info.TryGetProperty("components",out _))continue;
            storyNodes[int.Parse(row.Name)]=tr;
            if(parent!=0)tr["parent"]=Node(0,parent);
            BindPart(tr,int.Parse(row.Name),node);
        }
        if(info.TryGetProperty("handovers",out var handovers))
            foreach(var pose in handovers.EnumerateObject())Node(0,long.Parse(pose.Name))["handover"]=pose.Value;
        BindStoryOptics(info);
        BindStoryControllers();
        if(script=="AlternateConfessionScript")root.Child("Ponytail")["children"]=new object?[]{Node(0,16438)};
        SetStoryUniforms(info);
        ReadStorySenpai();
        foreach(var row in info.GetProperty("actors").EnumerateObject()){
            var entry=row.Value;
            var actor=Node(0,entry[0].GetInt64());
            var tr=Node(0,entry[1].GetInt64());
            actor["transform"]=tr;
            actor["gameObject"]=tr["gameObject"];
            actor["Animation"]=tr["Animation"]=tr.Child("gameObject")["Animation"]=actor;
            actor["defaultClip"]=entry[2].GetString();
            var defaultClip=actor.Child(entry[2].GetString()??"");
            defaultClip["speed"]=1f;
            if(entry.GetArrayLength()>4)defaultClip["length"]=entry[4].GetSingle();
            if(info.TryGetProperty("clipTimes",out var durations))
                foreach(var duration in durations.EnumerateObject()){
                    var state=actor.Child(duration.Name);
                    state["length"]=duration.Value.GetSingle();
                    state.TryAdd("speed",1f);
                }
            if(entry[3].GetBoolean())actor["clip"]=actor["defaultClip"];
            storyCast[row.Name]=actor;
        }
        foreach(var entry in info.GetProperty("branches").EnumerateArray())
            storySets[entry.GetInt32()]=Node(0,entry.GetInt32());
        if(info.GetProperty("camera") is {ValueKind:JsonValueKind.Number} cameraId){
            var cam=Node(0,cameraId.GetInt64());
            var view=Node(0,info.GetProperty("cameraNode").GetInt64());
            cam["gameObject"]=view["gameObject"];
            cam["transform"]=view;
            if(script is "GenocideEndingScript" or "OsanaJokeScript" or "SuicideCutsceneScript" or "IntroScript" or "LivingRoomCutsceneScript" or "BusStopScript" or "PostCreditsScript" or "NextRivalCutsceneScript" or "ThanksForPlayingScript" or "VisualNovelScript" or "TrueEndingScript" or "CourtroomScript" or "AlternateConfessionScript" or "AbductionScript"){
                storyCamera=view;
                var go=root.Child("m_GameObject");
                root["gameObject"]=go;
                root["transform"]=go.Child("transform");
            }
        }
        if(script=="IntroScript"&&scene=="NewIntroScene"){
            BindIntro();
            var spawner=root.Child("GlassShardSpawner");
            spawner["transform"]=Node(0,15727);
            spawner["gameObject"]=Node(0,15727).Child("gameObject");
            var parts=new List<object?>();
            foreach(var child in info.GetProperty("shards").EnumerateArray()){
                var tr=Node(0,child.GetInt32());
                tr.Child("gameObject")["storyPart"]=child.GetInt32();
                parts.Add(tr);
            }
            spawner.Child("BrokenGlassParent")["children"]=parts.ToArray();
            fuel=800000;
            Run("GlassShardSpawnerScript","Start",spawner);
            introShards=spawner.ArrayOf("SpawnedShards").OfType<Slot>().Select(x=>x.Child("transform")).ToArray();
        }
        if(script=="CourtroomScript")root.Child("RyobaClothing")["newRenderer"]=Node(0,11189);
        if(script=="TrueEndingScript"){
            root.Child("Ryoba")["newRenderer"]=Node(0,1070);
            root.Child("Plate")["transform"]=Node(0,700);
        }
        if(script=="LivingRoomCutsceneScript")root.Child("CutsceneCamera")["origin"]=root.Child("CutsceneCamera").Read("localPosition");
        if(script=="WalkToSchoolManagerScript")
            root.Child("Typewriter")["mLabel"]=Node(0,7637);
    }
    static bool ActivePart(Slot tr){
        for(Slot? t=tr;t!=null;t=t.Read("parent") as Slot){
            if(t.Read("gameObject") is Slot go&&go.Int("active")==0)return false;
        }
        return true;
    }
    void AnimateSets(){
        if(script=="TimelineScript"||script=="StreetManagerScript"&&!DealerPlaying)return;
        if(script=="AlternateConfessionScript")confessionTime+=delta*scale;
        if(introShards.Length>0){
            var glass=root.Child("GlassShardSpawner");
            if(glass.Int("enabled")!=0&&glass.Child("gameObject").Int("active")!=0)
                Run("GlassShardSpawnerScript","Update",glass);
        }
        if(script=="PhoneScript"){
            foreach(var (message,_,_) in balloons.TakeLast(6)){
                if(message.Child("transform").Child("localScale").Num("x")<.999f)
                    Run("TextMessageScript","Update",message);
            }
        }
        if(script=="LivingRoomCutsceneScript"){
            kettleTime=root.Child("TeaSteam").Int("active")!=0?kettleTime+delta*scale:0;
            trayTime=root.Child("TeaSet").Int("active")!=0?trayTime+delta*scale:0;
            // LateUpdate adds its offset to the freshly sampled clip each frame.
            var tr=root.Child("CutsceneCamera");
            tr["position"]=tr["localPosition"]=tr.Read("origin");
        }
        if(script=="TrueEndingScript"&&root.Int("Pause")!=0)return;
        foreach(var actor in storyCast.Values){
            if(!ActivePart(actor.Child("transform")))continue;
            AdvanceStoryLayers(actor,delta*scale);
            if(actor.Read("clip") is not string name||name.Length==0)continue;
            var state=actor.Child(name);
            if(playing.Contains(state))continue;
            state["isPlaying"]=1;
            state["time"]=state.Num("time")+delta*scale*(state.ContainsKey("speed")?state.Num("speed"):1);
        }
    }
    void SpawnBalloon(Slot go){
        var msg=go.Child("TextMessageScript");
        var tr=go.Child("transform");
        tr["gameObject"]=go;
        msg["gameObject"]=go;
        msg["transform"]=tr;
        int i=root.Int("ID");
        bool right=I(root.ArrayOf("Speaker")[i])!=1;
        var style=(right?"RightMessage":"LeftMessage")+I(root.ArrayOf("Height")[i]);
        float y=root.Child("OldMessages").Child("localPosition").Num("y");
        msg["Right"]=I(right);
        balloons.Add((msg,style,y));
    }
    void PlaybackState(Slot state){
        ControllerState(state);
        if(script=="TimelineScript"||script=="StreetManagerScript"&&!DealerPlaying)return;
        StoryOpticsState(state);
        if(script is "WalkToSchoolManagerScript" or "AlternateConfessionScript" or "TrueEndingScript" or "BusStopScript")
            StoryPoseState(state);
        if(storyUniforms.Count>0)state["wardrobe"]=storyUniforms;
        if(storySenpai!=null)state["storySenpai"]=storySenpai;
        if(script=="AlternateConfessionScript")state["confessionTime"]=confessionTime;
        if(script=="CourtroomScript")state["expression"]=root.Child("RyobaClothing").Child("newRenderer").Child("shapes");
        if(script=="TrueEndingScript")state["expression"]=root.Child("Ryoba").Child("newRenderer").Child("shapes");
        if(script=="PhoneScript"){
            float offset=root.Child("OldMessages").Child("localPosition").Num("y");
            state["showPortrait"]=root.Int("MeetingInfoChan")!=0&&root.Read("InfoChanPortrait")!=null;
            state["rivalChat"]=Truth(Run("EventGlobals","get_OsanaConversation",null))?I(Run("DateGlobals","get_Week",null)):0;
            state["bubbles"]=balloons.Where(v=>offset-v.Start<1100).Select(row=>{
                var tr=row.Message.Child("transform");
                var p=Coords(tr.Child("localPosition"));
                p[1]+=offset-row.Start;
                return new object?[]{row.Style,p,tr.Child("localScale").Num("x"),row.Message.Child("Label").Read("text")};
            }).ToArray();
        }
        if(storyCamera!=null){
            state["camera"]=Coords(storyCamera.Child("localPosition"));
            state["angles"]=Coords(storyCamera.Child("localEulerAngles"));
            if(storyCamera.Read("parent") is Slot camParent)
                state["cameraParent"]=camParent.Int("storyId");
            if(storyCamera.Read("target") is Slot target)
                state["cameraTarget"]=target.Int("storyId");
        }
        if(storyCast.Count>0){
            var poses=new Dictionary<string,object>();
            foreach(var (name,actor) in storyCast){
                var tr=actor.Child("transform");
                if(!ActivePart(tr))continue;
                LayerState(state,name,actor);
                var parent=tr.Read("parent") as Slot;
                var clip=actor.Read("clip") as string??"";
                poses[name]=new object?[]{clip,actor.Child(clip).Num("time"),
                    parent?.Int("positionSet")==1?Coords(parent.Child("position")):null,
                    parent?.Int("eulerAnglesSet")==1?Coords(parent.Child("eulerAngles")):null,
                    tr.Int("positionSet")==1?Coords(tr.Child("localPosition")):null,
                    tr.Int("eulerAnglesSet")==1?Coords(tr.Child("localEulerAngles")):null};
            }
            state["cast"]=poses;
        }
        if(storySets.Count>0){
            state["sets"]=storySets.Where(pair=>ActivePart(pair.Value))
               .ToDictionary(pair=>pair.Key,pair=>Coords(pair.Value.Child("localPosition")));
        }
        if(script is "LivingRoomCutsceneScript" or "BusStopScript" or "PostCreditsScript" or "NextRivalCutsceneScript" or "TrueEndingScript" or "CourtroomScript"){
            state["parts"]=storyNodes.Where(pair=>pair.Value.Int("positionSet")!=0||pair.Value.Int("eulerAnglesSet")!=0)
                .ToDictionary(pair=>pair.Key,pair=>new object?[]{
                    pair.Value.Int("positionSet")!=0?Coords(pair.Value.Child("localPosition")):null,
                    pair.Value.Int("eulerAnglesSet")!=0?Coords(pair.Value.Child("localEulerAngles")):null,
                    pair.Value.Int("parentSet")!=0?(pair.Value.Read("parent") as Slot)?.Int("storyId"):null});
            if(script=="LivingRoomCutsceneScript"){
                state["cameraOffset"]=new float[]{root.Num("xOffset"),0,root.Num("zOffset")};
                state["osana"]=root.Int("OsanaCutscene")!=0;
                state["branch"]=root.Int("Branch");
                state["teaBasis"]=Basis(Node(0,3032));
                state["tea"]=root.Child("TeaSet").Int("active")!=0;
                state["teaClock"]=new[]{kettleTime,trayTime};
                state["cups"]=new{
                    Yandere=root.Child("YandereTeaCup").Int("active")!=0,
                    Rival=root.Child("RivalTeaCup").Int("active")!=0
                };
                var phase=root.Int("Phase");
                var fading=phase is 100 or 101&&(root.Int("DecisionMade")!=0||root.Child("Darkness").Child("color").Num("a")>=.1f);
                state["fading"]=I(fading);
                state["choice"]=!fading&&(root.Int("WaitingForInput")!=0||phase==100);
            }
            if(script=="TrueEndingScript"){
                state["wait"]=root.Num("WaitTimer");
                state["dropped"]=root.Child("Plate").Int("useGravity")!=0;
            }
            if(script=="BusStopScript")state["environment"]=Basis(Node(0,5304));
            if(script=="NextRivalCutsceneScript")state["motion"]=root.Child("Cutscene").Num("elapsedTime");
        }
        if(script=="AbductionScript")state["motion"]=root.Child("Anim1").Child("Scene").Num("time");
        if(script=="WalkToSchoolManagerScript"){
            var prompt=root.Child("PromptBar");
            state["prompts"]=prompt.Int("Show")==0?Array.Empty<string>():prompt.ArrayOf("Label").Select(l=>(l as Slot)?.Read("text") as string??"").ToArray();
        }
        if(script=="IntroScript"){
            state["brightness"]=root.Num("Brightness");
            if(scene=="NewIntroScene")IntroState(state);
            var glass=root.Child("GlassShardSpawner");
            state["glass"]=glass.Int("enabled")!=0&&glass.Child("gameObject").Int("active")!=0;
            state["fall"]=glass.Int("Fall");
            if(introShards.Length>0){
                state["glassSpin"]=new[]{glassSpin.X,glassSpin.Y,glassSpin.Z,glassSpin.W};
                if(glass.Int("Fall")!=0)state["glassY"]=introShards.Select(t=>t.Child("position").Num("y")).ToArray();
            }
        }
    }
    public string StoryInstances(){
        if(script!="DreamYandereScript"&&(script!="IntroScript"||scene!="NewIntroScene"))return "[]";
        return JsonSerializer.Serialize(root.Child("GlassShardSpawner").ArrayOf("SpawnedShards").OfType<Slot>().Select(go=>new{
            id=go.Int("storyPart"),
            p=Coords(go.Child("transform").Child("position")),
            r=Coords(go.Child("transform").Child("eulerAngles")),
            s=Coords(go.Child("transform").Child("localScale"))
        }));
    }
    void StoryLetters(){
        if(script is "FunScript" or "FunCutsceneScript"){LegacyLetters();return;}
        if(root.Read("Typewriter") is not Slot writer||writer.Read("mFullText") is not string text)return;
        if(script=="LifeNoteScript"&&root.Child("Controls").Int("active")==0)return;
        if(script=="VisualNovelScript"){
            if(root.Int("ID")==1&&text.Length==0){
                text=root.ArrayOf("Dialogue")[1] as string??"";
                writer["mFullText"]=text;
            }
            if(root.Child("DialogueLabel").Child("gameObject").Int("active")==0)return;
        }
        if(script is not ("EightiesCutsceneScript" or "WalkToSchoolManagerScript" or "VisualNovelScript" or "LifeNoteScript")){
            writer["mCurrentOffset"]=text.Length;
            return;
        }
        int count=writer.Int("mCurrentOffset");
        if(count<text.Length){
            writing+=delta*(script=="LifeNoteScript"?writer.Int("charsPerSecond"):20);
            int step=(int)writing;
            writing-=step;
            count=Math.Min(text.Length,count+step);
            writer["mCurrentOffset"]=count;
        }
        writer.Child("mLabel")["text"]=text[..count];
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string StoryInstances()=>live!.StoryInstances();
}
