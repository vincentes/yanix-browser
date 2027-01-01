using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    bool weekend;
    float galleryTime;
    void BindStoryControllers(){
        galleryTime=0;
        if(scene is not ("GenocideScene" or "ThanksForPlayingScene" or "VisualNovelScene" or "LivingRoomScene")&&!weekend)return;
        foreach(var row in data.GetProperty("data").GetProperty(scene).EnumerateObject()){
            string type=row.Value.GetProperty("type").GetString()!;
            if(weekend&&type is not ("HomeYandereScript" or "HomeCameraScript" or "SundayRivalCutsceneScript" or "PhoneScript"))continue;
            Slot obj=Node(0,long.Parse(row.Name));
            if(obj.Read("m_GameObject") is not Slot go)continue;
            go[type]=obj;
            obj["gameObject"]=go;
            obj["transform"]=go.Child("transform");
        }
        if(script=="VisualNovelScript"){
            var writer=root.Child("Typewriter");
            writer["mLabel"]=root.Child("DialogueLabel");
            writer["mFullText"]="";
        }
    }
    void GalleryMovement(){
        var actor=items["StalkerYandereScript"];
        var t=actor.Child("transform");
        galleryTime+=delta*scale;
        dx=dz=yaw=0;
        Run("StalkerYandereScript","UpdateMovement",actor);
        var position=t.Child("localPosition");
        float x=Math.Clamp(position.Num("x")+dx,-.4f,.4f);
        float z=Math.Clamp(position.Num("z")+dz,-.9f,138.9f);
        MovePart(t,"position",Vec(x,0,z));
        MovePart(root.Child("transform"),"position",Vec(x,2.274f,z-2.888f));
    }
    internal string GalleryInput(float h,float v,bool sprint,int steps){
        if(script!="ThanksForPlayingScript")return JsonSerializer.Serialize(Snapshot());
        horizontal=Math.Clamp(h,-1,1);
        vertical=Math.Clamp(v,-1,1);
        for(int i=0;i<Math.Clamp(steps,1,180)&&script=="ThanksForPlayingScript"&&requested=="";i++)
            Step(sprint?"LB":"",1f/30);
        horizontal=vertical=0;
        return JsonSerializer.Serialize(Snapshot());
    }
    internal string StoryDurations(string json){
        // AnimationState.length is consumed by the dialogue controller when
        // deciding whether to interrupt a gesture and return to an idle pose.
        if(script=="VisualNovelScript"){
            using var doc=JsonDocument.Parse(json);
            foreach(var row in doc.RootElement.EnumerateObject()){
                if(!storyCast.TryGetValue(row.Name,out var actor))continue;
                foreach(var clip in row.Value.EnumerateObject()){
                    if(clip.Value.TryGetSingle(out var n)&&n>0&&float.IsFinite(n))actor.Child(clip.Name)["length"]=n;
                }
            }
        }
        return "true";
    }
    void ControllerState(Slot s){
        if(weekend){
            var hero=items["HomeYandereScript"];
            s["motion"]=hero.Child("CharacterAnimation").Child("f02_endOfWeek_00").Num("time");
            s["showHero"]=hero.Child("Pajamas").Child("newRenderer").Int("enabled")!=0;
            s["showScreen"]=items["SundayRivalCutsceneScript"].Child("SmartphoneScreen").Int("active")!=0;
            var shrine=items["HomeSenpaiShrineScript"];
            s["shrine"]=Basis(Node(0,23716));
            s["shrineDoors"]=new[]{Coords(shrine.Child("LeftDoor").Child("localEulerAngles")),Coords(shrine.Child("RightDoor").Child("localEulerAngles"))};
            s["shrineItems"]=shrine.ArrayOf("Collectibles").Select(item=>(item as Slot)?.Int("active")!=0).ToArray();
            s["shrineLight"]=items["SundayRivalCutsceneScript"].Child("SenpaiLight").Int("active")!=0;
            s["storyStage"]="HomeScene";
            s["storyPanel"]="WeekendScene";
        }
        if(script=="ThanksForPlayingScript"){
            s["galleryTime"]=galleryTime;
            s["progress"]=root.Child("Yandere").Child("position").Num("z");
            s["ready"]=root.Child("CrowdfundPanel").Num("alpha")>0;
        }
        if(script=="VisualNovelScript"){
            bool sister=Truth(Run("GameGlobals","get_SisterCutscene",null));
            s["novel"]=sister?"sisters":Truth(Run("GameGlobals","get_SenpaiMeetsNewRival",null))?"street":"home";
            s["second"]=root.Child("Backdrop").Child("material").Read("mainTexture")==root.Read("SecondBackground");
            s["choice"]=root.Int("ShowOption")!=0;
            var parents=root.ArrayOf("CharacterParent");
            s["placement"]=parents.Skip(1).OfType<Slot>().Select(t=>Coords(t.Child("localPosition"))).ToArray();
            s["fading"]=root.Int("FadeOut");
        }
    }
}

public static partial class BrowserPlayer{
    [JSInvokable] public static string GalleryInput(float h,float v,bool sprint,int steps)=>live!.GalleryInput(h,v,sprint,steps);
    [JSInvokable] public static string StoryDurations(string durations)=>live!.StoryDurations(durations);
}
