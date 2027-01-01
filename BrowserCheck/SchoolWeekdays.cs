using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot tuesdayLunch=>items["OsanaTuesdayLunchEventScript"];
    bool BookEvent=>FirstModernWeek&&tuesdayLunch.Int("enabled")!=0&&
        (schoolClock.Int("Period")==3||tuesdayLunch.Int("Phase")>0);
    static Slot BookSpot(Slot item)=>(Slot)item.ArrayOf("Location")[6]!;

    bool SaleScheduled=>manager.Int("Eighties")==0&&manager.Int("Week")==2&&
        manager.Int("MissionMode")==0&&manager.Int("CustomMode")==0&&
        manager.ArrayOf("Students")[12] is Slot student&&student.Int("Slave")==0&&
        !Truth(Run("GameGlobals","get_AlphabetMode",null));

    public string SchoolWeekday(){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        int day=schoolClock.Int("Weekday"),week=manager.Int("Week");
        bool scheduled=week is 1 or 2&&day is >=1 and <=5&&manager.Int("Eighties")==0&&
            manager.Int("MissionMode")==0&&manager.Int("CustomMode")==0;
        return JsonSerializer.Serialize(scheduled?week*10+day:0);
    }

    public string RefreshSchoolGrid(byte[] samples){
        if(scene!="SchoolScene"||nav==null)throw new InvalidOperationException(scene);
        nav=new Navigation(SchoolData.GetProperty("grid"),samples);
        return JsonSerializer.Serialize(nav.Connected);
    }

    public string SchoolSale()=>JsonSerializer.Serialize(scene=="SchoolScene"&&
        manager.Child("BakeSale").Child("gameObject").Int("active")!=0);

    void PrepareWeekdays(JsonElement assets){
        manager.Child("BakeSale").Child("gameObject")["active"]=I(SaleScheduled);
        foreach(var pair in assets.GetProperty("prompts").EnumerateObject()){
            var p=PreparePrompt(Node(0,long.Parse(pair.Name)));
            p["transform"]=Node(0,pair.Value.GetInt64());
            p["gameObject"]=p.Child("m_GameObject");
            p["Yandere"]=root;
            p.Child("gameObject")["PromptScript"]=p;
        }
        foreach(var pair in assets.GetProperty("player").EnumerateObject())
            root.Child("CharacterAnimation").Child(pair.Name)["length"]=pair.Value.GetSingle();
    }

    void TickVoice(string script,Slot item,float elapsed){
        // On the desktop build the temporary voice object disappears at the
        // end of its clip. Reproduce that lifetime for the subtitle controller.
        if(item.Read("VoiceClip") is Slot voice){
            var source=voice.Child("AudioSource");
            source["time"]=source.Num("time")+elapsed;
            if(source.Num("time")>=source.Child("clip").Num("length")){
                source["isPlaying"]=0;
                item["VoiceClip"]=null;
                item["VoiceClipSource"]=null;
            }
        }
        calling=item;
        try{Run(script,"Update",item);}
        finally{calling=null;}
    }

    static void StepClip(Slot animation,float dt){
        if(animation.Read("clip") is string name&&name.Length!=0){
            var state=animation.Child(name);
            state["time"]=state.Num("time")+dt;
        }
    }

    void TickBook(float dt){
        var item=tuesdayLunch;
        var rival=item.Child("Rival");
        var book=rival.Child("AnimatedBook");
        var t=book.Child("transform");
        if(item.Int("Phase")==0){
            book["active"]=0;
            t["parent"]=rival.Child("transform");
        }
        // Animation on the separate book rig continues after the native
        // sequence detaches it from the student and leaves it on the fountain.
        if(t.Read("parent") is Slot owner){
            var at=At(owner);
            t["position"]=Vec(at.X,at.Y,at.Z);
            t["eulerAngles"]=Vec(0,Angle(owner)*180/MathF.PI,0);
        }
        StepClip(book.Child("Animation"),dt);
        var controller=root.Child("MyController");
        bool moving=item.Int("Sabotaging")!=0;
        if(moving)StepClip(root.Child("CharacterAnimation"),dt);
        controller["eventActor"]=root.Child("transform");
        try{TickVoice("OsanaTuesdayLunchEventScript",item,dt);}
        finally{controller.Remove("eventActor");}
        if(item.Int("enabled")==0&&item.Int("Sabotaging")!=0){
            item["Sabotaging"]=0;
            root["CanMove"]=1;
        }
        if(item.Read("Friend") is Slot friend&&people.TryGetValue(friend.Int("StudentID"),out var p)){
            var step=(Slot)friend.ArrayOf("ScheduleBlocks")[4]!;
            if(p.Plan[4].Action!=step.Read("action") as string){
                p.Plan=Schedule(friend);
                foreach(var spot in p.Plan[4].Patrol)
                    if(spot.Read("localEulerAngles") is Slot angles)spot["rotation"]=Rotation(angles.Num("y")*MathF.PI/180);
                SetPhase(p,p.Phase);
            }
        }
    }

    bool CanPushBook=>BookEvent&&tuesdayLunch.Int("Phase") is 5 or 6&&
        tuesdayLunch.Child("PushPrompt").Int("enabled")!=0&&
        tuesdayLunch.Child("PushPrompt").Child("gameObject").Int("active")!=0;

    object? BookView(){
        if(!BookEvent||tuesdayLunch.Int("Phase")==0)return null;
        var book=tuesdayLunch.Child("Rival").Child("AnimatedBook");
        if(book.Int("active")==0)return null;
        var prompt=tuesdayLunch.Child("PushPrompt");
        var anim=book.Child("Animation");
        var t=book.Child("transform");
        var clip=anim.Read("clip") as string??"";
        var hero=root.Child("transform");
        return new{
            at=Coords(t.Child("position")),yaw=t.Child("eulerAngles").Num("y")*MathF.PI/180,
            clip,time=anim.Child(clip).Num("time"),
            prompt=CanPushBook?new{at=PropXYZ(prompt),spot=Coords(BookSpot(tuesdayLunch).Child("position")),
                caption=prompt.ArrayOf("Text")[0],distance=prompt.Num("MinimumDistance")}:null,
            action=tuesdayLunch.Int("Sabotaging")!=0?new{busy=true,position=Coords(hero.Child("position")),
                yaw=Angle(hero),clip=root.Child("CharacterAnimation").Read("clip"),
                time=root.Child("CharacterAnimation").Child("f02_Tuesday_2_PushBook").Num("time")}:null
        };
    }

    public string PushBook(int[] witnesses){
        if(scene!="SchoolScene"||!CanPushBook)return "null";
        var p=tuesdayLunch.Child("PushPrompt");
        float range=p.Num("MinimumDistance");
        if(Vector3.DistanceSquared(At(root.Child("transform")),At(BookSpot(tuesdayLunch)))>range*range)return "null";
        var circle=(Slot)p.ArrayOf("Circle")[0]!;
        circle["fillAmount"]=0f;
        manager["YandereVisible"]=I(witnesses.Any(id=>people.ContainsKey(id)));
        checkingSight=true;
        try{TickSchoolEvents(.001f);}
        finally{circle["fillAmount"]=1f;checkingSight=false;}
        return JsonSerializer.Serialize(BookView());
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolWeekday()=>live!.SchoolWeekday();
    [JSInvokable] public static string RefreshSchoolGrid(byte[] samples)=>live!.RefreshSchoolGrid(samples);
    [JSInvokable] public static string SchoolSale()=>live!.SchoolSale();
    [JSInvokable] public static string PushBook(int[] witnesses)=>live!.PushBook(witnesses);
}
