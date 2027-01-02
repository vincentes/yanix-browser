using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    readonly Dictionary<int,Prop> homeTalkers=[];
    Slot? homeVideoCamera;
    Slot? homePrisonerManager;
    Slot? homePrisoner;
    Slot? homePantyChanger;

    void PrepareHomeExtras(){
        if(!started.Add("HomeExtras"))return;
        homeTalkers.Clear();homeVideoCamera=null;homePrisonerManager=null;homePrisoner=null;homePantyChanger=null;
        var locations=data.GetProperty("locations").GetProperty("HomeScene");
        var savedFuel=fuel;
        try{
            fuel=2500000;
            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                string kind=meta.GetProperty("type").GetString()!;
                if(kind is not ("HomeTalkScript" or "HomeVideoCameraScript" or "PrisonerManagerScript"
                    or "HomePrisonerScript" or "HomePantyChangerScript" or "HomePrisonerChanScript"))continue;
                int id=int.Parse(entry.Name);
                string label=meta.GetProperty("name").GetString()!;
                long tid=meta.GetProperty("tid").GetInt64();
                var pose=meta.GetProperty("at");
                float yaw=pose[3].GetSingle();
                var worldPos=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
                var s=Node(0,id);
                var t=Node(0,tid);
                var go=s.Child("m_GameObject");
                t["position"]=worldPos;t["rotation"]=Rotation(yaw);t["localScale"]=Vec(1,1,1);
                t["gameObject"]=s["gameObject"]=go;
                go["name"]=label;go["transform"]=s["transform"]=t;go[kind]=s;

                switch(kind){
                    case "HomeTalkScript":{
                        s["HomeYandere"]=resident;
                        s["enabled"]=1;
                        s.Child("DialoguePanel").Child("transform")["localPosition"]=Vec(0,-0.51f,1f);
                        s.Child("DialogueLabel");s.Child("SpeakerLabel");s.Child("Label");s.Child("BG");
                        Run("HomeTalkScript","Start",s);
                        homeTalkers[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "HomeVideoCameraScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=resident;p["enabled"]=1;
                        s["HomeYandere"]=resident;s["HomeCamera"]=room;s["HomeDarkness"]=darkness;
                        s["enabled"]=1;
                        var audio=go.Child("AudioSource");
                        if(audio.Child("clip").Num("length")<=0)audio.Child("clip")["length"]=1f;
                        s.Child("Subtitle");
                        homeVideoCamera=s;
                        break;
                    }
                    case "PrisonerManagerScript":{
                        s["Yandere"]=resident;
                        var json=directory.Child("JSON");
                        if(json.Read("students") is not object?[]{Length:>=101})Run("JsonScript","Start",json);
                        s["JSON"]=json;
                        homePrisonerManager=s;
                        break;
                    }
                    case "HomePrisonerScript":{
                        s["HomeYandere"]=resident;s["HomeCamera"]=room;s["Darkness"]=darkness;
                        homePrisoner=s;
                        break;
                    }
                    case "HomePantyChangerScript":{
                        s["HomeYandere"]=resident;s["HomeCamera"]=room;
                        homePantyChanger=s;
                        break;
                    }
                }
            }
            if(homeVideoCamera!=null){
                if(homePrisoner!=null)homeVideoCamera["HomePrisoner"]=homePrisoner;
                if(homePrisoner?.Read("Prisoner") is Slot pr)homeVideoCamera["HomePrisonerChan"]=pr;
            }
            if(homePrisoner!=null){
                if(homePrisonerManager!=null)homePrisoner["PrisonerManager"]=homePrisonerManager;
                EnsurePrisonerBindings(homePrisoner);
            }
            if(homePantyChanger!=null){
                EnsurePantyBindings(homePantyChanger);
            }
            if(homePrisonerManager!=null)darkness["PrisonerManager"]=homePrisonerManager;
        }finally{fuel=savedFuel;}
    }

    void EnsurePantyBindings(Slot pc){
        pc["HomeYandere"]=resident;pc["HomeCamera"]=room;
        if(pc.Read("HomeWindow")==null&&room.ArrayOf("HomeWindows").Length>7)pc["HomeWindow"]=room.ArrayOf("HomeWindows")[7];
        var parent=pc.Child("PantyParent");
        parent["transform"]=parent;
        parent.Child("gameObject");
        if(parent.Read("localEulerAngles")==null)parent["localEulerAngles"]=Vec(0,0,0);
        if(parent.Read("localPosition")==null)parent["localPosition"]=Vec(0,0,1.8f);
        int total=pc.Int("TotalPanties");
        if(total<=0){total=12;pc["TotalPanties"]=total;}
        if(pc.Read("PantyModels") is not object?[] models||models.Length<total){
            var arr=new object?[total];
            for(int i=0;i<total;i++)arr[i]=new Slot();
            pc["PantyModels"]=arr;
        }
        pc.Child("PantyNameLabel");pc.Child("PantyDescLabel");pc.Child("PantyBuffLabel");pc.Child("ButtonLabel");
    }

    // HomeTrigger 10 is assigned by the basement manager. Its scene node
    // has no bedroom collider. Only real slots from the save enable it.
    (int slot,int id) HomePrisonerSlot(){
        if(I(Run("StudentGlobals","get_Prisoners",null))<=0)return default;
        for(int i=1;i<=10;i++){
            int id=I(Run("StudentGlobals","get_Prisoner"+i,null));
            if(id>0)return (i,id);
        }
        return default;
    }
    void BindHomePrisoner(Slot hp){
        EnsurePrisonerBindings(hp);
        var (slot,id)=HomePrisonerSlot();
        var pm=hp.Child("PrisonerManager");
        pm["StudentID"]=id;
        pm["ChosenPrisoner"]=slot;
        darkness["PrisonerManager"]=pm;
        hp["enabled"]=1;
        hp.Child("ConfirmationWindow")["active"]=0;
        hp.Child("gameObject")["active"]=1;
        hp["ZoomIn"]=hp["PlayedAudio"]=hp["Initialized"]=0;
        hp["Timer"]=0f;
    }

    void EnsurePrisonerBindings(Slot hp){
        hp["HomeYandere"]=resident;hp["HomeCamera"]=room;hp["Darkness"]=darkness;
        if(hp.Read("HomeWindow")==null&&room.ArrayOf("HomeWindows").Length>10)hp["HomeWindow"]=room.ArrayOf("HomeWindows")[10];
        var json=directory.Child("JSON");
        if(json.Read("students") is not object?[]{Length:>=101})Run("JsonScript","Start",json);
        var prisoner=hp.Child("EightiesPrisoner");
        if(hp.Read("Prisoner")==null)hp["Prisoner"]=prisoner;
        prisoner["JSON"]=json;
        prisoner.Child("Character").Child("Animation");
        prisoner.Child("transform");
        prisoner.Child("RightEyeRotOrigin");prisoner.Child("LeftEyeRotOrigin");
        if(hp.Read("Prisoner") is Slot pr&&pr!=prisoner){
            pr["JSON"]=json;pr.Child("Character").Child("Animation");pr.Child("transform");
            pr.Child("RightEyeRotOrigin");pr.Child("LeftEyeRotOrigin");
        }
        var pm=homePrisonerManager??hp.Child("PrisonerManager");
        pm["JSON"]=json;
        if(pm.Read("Prisoners") is not object?[] prs||prs.Length<11){
            var arr=new object?[11];
            for(int i=0;i<11;i++)arr[i]=prisoner;
            pm["Prisoners"]=arr;
        }else for(int i=0;i<prs.Length;i++)if(prs[i]==null)prs[i]=prisoner;
        hp["PrisonerManager"]=pm;
        if(hp.Read("OptionLabels") is not object?[] ols||ols.Length<6){
            var arr=new object?[6];
            for(int i=0;i<6;i++)arr[i]=new Slot{{"alpha",1f},{"color",new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}}}};
            hp["OptionLabels"]=arr;
        }else foreach(var o in ols)if(o is Slot ol&&ol.Read("color")==null)ol["color"]=new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}};
        hp.Child("HealthBar").Child("transform");
        hp.Child("HealthTop").Child("transform");
        hp.Child("HealthBot");
        hp.Child("HealthLabel");hp.Child("SanityLabel");hp.Child("MealsLabel");
        hp.Child("Subtitle");hp.Child("DescLabel");hp.Child("ConfirmationLabel");hp.Child("NoLabel");
        hp.Child("ConfirmationWindow");hp.Child("YesButton");hp.Child("NowLoading");
        hp.Child("Highlight");
        hp.Child("TortureDestination")["localPosition"]=Vec(0,1f,0);
        hp.Child("TortureTarget")["localPosition"]=Vec(0,1f,0);
        hp.Child("Jukebox")["volume"]=1f;
        var go=hp.Child("gameObject");
        var audio=go.Child("AudioSource");
        if(audio.Child("clip").Num("length")<=0)audio.Child("clip")["length"]=1f;
        if(room.Read("Destinations") is object?[] dests&&dests.Length>10&&dests[10]==null)dests[10]=new Slot();
        if(room.Read("Targets") is object?[] tgts&&tgts.Length>10&&tgts[10]==null)tgts[10]=new Slot();
    }

    object HomeExtrasState(string? note=null)=>new{
        note,
        panties=homePantyChanger==null?null:new{
            selected=homePantyChanger.Int("Selected"),
            equipped=I(Run("PlayerGlobals","get_PantiesEquipped",null)),
            total=homePantyChanger.Int("TotalPanties"),
            name=homePantyChanger.Child("PantyNameLabel").Read("text")?.ToString()??"",
            desc=homePantyChanger.Child("PantyDescLabel").Read("text")?.ToString()??"",
            buff=homePantyChanger.Child("PantyBuffLabel").Read("text")?.ToString()??"",
            button=homePantyChanger.Child("ButtonLabel").Read("text")?.ToString()??""
        },
        prisoner=homePrisoner==null?null:new{
            enabled=homePrisoner.Int("enabled")!=0,
            id=homePrisoner.Int("ID"),
            studentId=homePrisoner.Child("PrisonerManager").Int("StudentID"),
            chosenPrisoner=homePrisoner.Child("PrisonerManager").Int("ChosenPrisoner"),
            prisoners=I(Run("StudentGlobals","get_Prisoners",null)),
            sanity=homePrisoner.Int("Sanity"),
            health=homePrisoner.Num("Health"),
            meals=I(Run("PlayerGlobals","get_Meals",null)),
            zoomIn=homePrisoner.Int("ZoomIn")!=0,
            timer=homePrisoner.Num("Timer"),
            confirming=homePrisoner.Child("ConfirmationWindow").Int("active")!=0,
            desc=homePrisoner.Child("DescLabel").Read("text")?.ToString()??"",
            subtitle=homePrisoner.Child("Subtitle").Read("text")?.ToString()??"",
            healthLabel=homePrisoner.Child("HealthLabel").Read("text")?.ToString()??"",
            sanityLabel=homePrisoner.Child("SanityLabel").Read("text")?.ToString()??"",
            disposing=darkness.Int("Disposing")!=0,
            fadeOut=darkness.Int("FadeOut")!=0,
            slave=I(Run("StudentGlobals","get_StudentSlave",null))
        },
        videoCamera=homeVideoCamera==null?null:new{
            cameraId=room.Int("ID"),
            audioPlayed=homeVideoCamera.Int("AudioPlayed")!=0,
            timer=homeVideoCamera.Num("Timer"),
            subtitle=homeVideoCamera.Child("Subtitle").Read("text")?.ToString()??"",
            fadeOut=darkness.Int("FadeOut")!=0,
            fadeSlow=darkness.Int("FadeSlow")!=0
        },
        talkers=homeTalkers.Values.Select(p=>new{
            id=p.Key,name=p.Name,familyMember=p.Script.Int("FamilyMember"),
            talking=p.Script.Int("Talking")!=0,
            lineId=p.Script.Int("ID"),
            lines=p.Script.ArrayOf("Dialogue").Length,
            dialogue=p.Script.Child("DialogueLabel").Read("text")?.ToString()??"",
            speaker=p.Script.Child("SpeakerLabel").Read("text")?.ToString()??"",
            pos=PropXYZ(p.Script)
        }).ToArray(),
        requested
    };

    public string HomeExtra(string cmd,int id,int arg,float val){
        if(script!="HomeClockScript")throw new InvalidOperationException(scene);
        PrepareRoom();
        PrepareHomeExtras();
        var savedFuel=fuel;var savedDelta=delta;
        try{
            fuel=4000000;delta=val>0?val:1f/30f;key="";
            string note=cmd;
            switch(cmd){
                case "State":break;
                case "OpenPanties":{
                    if(homePantyChanger==null)throw new InvalidOperationException("No HomePantyChangerScript");
                    EnsurePantyBindings(homePantyChanger);
                    if(started.Add("HomePantyChangerStart"))Run("HomePantyChangerScript","Start",homePantyChanger);
                    homePantyChanger.Child("HomeWindow")["Show"]=1;
                    homePantyChanger["enabled"]=1;
                    resident["CanMove"]=0;
                    room["ID"]=7;
                    note="Opened panty drawer";
                    break;
                }
                case "PantiesInput":{
                    if(homePantyChanger==null)throw new InvalidOperationException("No HomePantyChangerScript");
                    string inp=arg switch{1=>"Right",2=>"Left",3=>"A",4=>"B",_=>""};
                    Control(homePantyChanger,inp);
                    Run("HomePantyChangerScript","Update",homePantyChanger);
                    key="";
                    note="Panties input "+inp;
                    break;
                }
                case "SetupPrisoner":{
                    if(homePrisoner==null)throw new InvalidOperationException("No HomePrisonerScript");
                    EnsurePrisonerBindings(homePrisoner);
                    int sid=id>0?id:25;
                    int sanity=arg>=0?arg:100;
                    int health=val>=0?(int)val:100;
                    Run("StudentGlobals","set_Prisoners",null,1);
                    Run("StudentGlobals","set_Prisoner1",null,sid);
                    Run("StudentGlobals","SetStudentKidnapped",null,sid,1);
                    Run("StudentGlobals","SetStudentSanity",null,sid,sanity);
                    Run("StudentGlobals","SetStudentHealth",null,sid,health);
                    var pm=homePrisoner.Child("PrisonerManager");
                    pm["ChosenPrisoner"]=1;
                    pm["StudentID"]=sid;
                    homePrisoner["enabled"]=1;
                    homePrisoner["Initialized"]=0;
                    homePrisoner["ZoomIn"]=0;
                    homePrisoner["Timer"]=0f;
                    homePrisoner["PlayedAudio"]=0;
                    homePrisoner.Child("ConfirmationWindow")["active"]=0;
                    homePrisoner.Child("YesButton")["active"]=1;
                    homePrisoner.Child("gameObject")["active"]=1;
                    Run("HomePrisonerScript","Start",homePrisoner);
                    room["ID"]=10;
                    room["Destination"]=room.ArrayOf("Destinations")[10];
                    room["Target"]=room.ArrayOf("Targets")[10];
                    homePrisoner.Child("HomeWindow")["Show"]=1;
                    resident["CanMove"]=0;
                    note="Prepared prisoner "+sid;
                    break;
                }
                case "PrisonerInput":{
                    if(homePrisoner==null)throw new InvalidOperationException("No HomePrisonerScript");
                    string inp=arg switch{1=>"Down",2=>"Up",3=>"A",4=>"B",5=>"X",6=>"Y",_=>""};
                    Control(homePrisoner,inp);
                    Run("HomePrisonerScript","Update",homePrisoner);
                    key="";
                    note="Prisoner input "+inp;
                    break;
                }
                case "PrisonerTick":{
                    if(homePrisoner==null)throw new InvalidOperationException("No HomePrisonerScript");
                    float rem=val>0?val:1f;
                    while(rem>0&&requested==""){
                        float step=Math.Min(0.25f,rem);
                        delta=step;
                        Control(homePrisoner,"");
                        Run("HomePrisonerScript","Update",homePrisoner);
                        if(darkness.Int("FadeOut")!=0)Run("HomeDarknessScript","Update",darkness);
                        rem-=step;
                    }
                    note="Prisoner ticked";
                    break;
                }
                case "RecordVideo":{
                    if(homeVideoCamera==null)throw new InvalidOperationException("No HomeVideoCameraScript");
                    Run("HomeGlobals","set_Night",null,1);
                    if(homePrisoner!=null)homePrisoner["Bantering"]=0;
                    homeVideoCamera["Timer"]=0f;homeVideoCamera["AudioPlayed"]=0;
                    darkness["FadeOut"]=0;darkness["FadeSlow"]=0;
                    Press(homeVideoCamera,"HomeVideoCameraScript",0);
                    float rem=val>0?val:5.5f;
                    while(rem>0&&requested==""){
                        float step=Math.Min(0.25f,rem);
                        delta=step;
                        Run("HomeVideoCameraScript","Update",homeVideoCamera);
                        if(darkness.Int("FadeOut")!=0)Run("HomeDarknessScript","Update",darkness);
                        rem-=step;
                    }
                    note="Recorded basement video";
                    break;
                }
                case "Talk":{
                    if(!homeTalkers.TryGetValue(id,out var tk))throw new ArgumentException("Unknown HomeTalkScript "+id);
                    var s=tk.Script;
                    resident.Child("transform")["position"]=s.Child("transform").Read("position");
                    s.Child("Label")["alpha"]=1f;
                    Control(s,"A");
                    Run("HomeTalkScript","Update",s);
                    key="";
                    note="Talked to "+tk.Name;
                    break;
                }
                default:throw new ArgumentException("Unknown HomeExtra command "+cmd);
            }
            return JsonSerializer.Serialize(HomeExtrasState(note));
        }finally{fuel=savedFuel;delta=savedDelta;key="";}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string HomeExtra(string cmd,int id,int arg,float val)=>live!.HomeExtra(cmd,id,arg,val);
}
