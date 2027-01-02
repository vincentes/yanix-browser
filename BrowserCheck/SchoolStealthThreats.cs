using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot? securitySystem;
    Slot? phoneJammer;
    Slot? sanityPills;
    Slot? delinquentManager;
    Slot? nemesisScript;
    Slot? journalistScript;
    Slot? snappedYandere;
    Slot? lowRepGameOver;
    readonly Dictionary<int,Prop> securityCameras=[];
    readonly Dictionary<int,Prop> metalDetectors=[];
    readonly Dictionary<int,Prop> trespassZones=[];
    readonly Dictionary<int,Prop> hidingSpots=[];
    readonly Dictionary<int,Prop> lightSwitches=[];
    readonly Dictionary<int,Prop> infoBugs=[];
    readonly Dictionary<int,Prop> delinquents=[];

    void PrepareStealthThreats(){
        securitySystem=null;phoneJammer=null;sanityPills=null;delinquentManager=null;
        nemesisScript=null;journalistScript=null;snappedYandere=null;lowRepGameOver=null;
        securityCameras.Clear();metalDetectors.Clear();trespassZones.Clear();
        hidingSpots.Clear();lightSwitches.Clear();infoBugs.Clear();delinquents.Clear();

        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        var savedFuel=fuel;
        try{
            fuel=2500000;
            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                string kind=meta.GetProperty("type").GetString()!;
                if(kind is not ("SecuritySystemScript" or "SecurityCameraScript" or "MetalDetectorScript"
                    or "TrespassScript" or "HidingSpotScript" or "LightSwitchScript" or "BugScript"
                    or "PhoneJammerScript" or "DelinquentManagerScript" or "DelinquentScript"
                    or "NemesisScript" or "JournalistScript" or "SnappedYandereScript"
                    or "LowRepGameOverScript" or "SanityPillsScript"))continue;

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
                    case "SecuritySystemScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        go.Child("AudioSource");
                        s["enabled"]=1;
                        securitySystem=s;
                        break;
                    }
                    case "SecurityCameraScript":{
                        go["active"]=1;
                        s["Yandere"]=root;
                        if(items.TryGetValue("MissionModeScript",out var mm))s["MissionMode"]=mm;
                        var par=new Slot{{"localEulerAngles",Vec(0,0,0)}};
                        var gpar=new Slot();gpar["transform"]=gpar;
                        gpar.Child("gameObject").Child("AudioSource");
                        par["parent"]=gpar;par["transform"]=par;
                        t["parent"]=par;
                        s["enabled"]=1;
                        securityCameras[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "MetalDetectorScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;
                        if(items.TryGetValue("MissionModeScript",out var mm))s["MissionMode"]=mm;
                        s.Child("MyCollider")["enabled"]=1;
                        s.Child("PepperSprayEffect").Child("transform");
                        var audio=go.Child("AudioSource");audio["volume"]=1f;
                        s["MyAudio"]=audio;
                        s["enabled"]=1;
                        metalDetectors[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "TrespassScript":{
                        go["active"]=1;
                        s["enabled"]=1;
                        trespassZones[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "HidingSpotScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["PromptBar"]=socialBar;
                        s.Child("Spot");s.Child("Exit");
                        s["enabled"]=1;
                        hidingSpots[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "LightSwitchScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                        s.Child("BathroomLight")["active"]=1;
                        s.Child("Wires")["localScale"]=Vec(1,1,0);
                        s.Child("Panel")["useGravity"]=0;
                        go.Child("AudioSource");
                        if(s.Read("Flick") is not object?[] fl||fl.Length<3)s["Flick"]=new object?[]{new Slot(),new Slot(),new Slot()};
                        s.Child("ToiletEvent");
                        s["enabled"]=1;
                        lightSwitches[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "BugScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s.Child("MyRenderer")["enabled"]=0;
                        s.Child("MyAudio");
                        if(s.Read("Praise") is not object?[] pr||pr.Length<1)s["Praise"]=new object?[]{new Slot()};
                        s["enabled"]=1;
                        infoBugs[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "PhoneJammerScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s.Child("JammingLines")["active"]=0;
                        s["enabled"]=1;
                        phoneJammer=s;
                        break;
                    }
                    case "SanityPillsScript":{
                        go["active"]=1;
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        sanityPills=s;
                        break;
                    }
                    case "DelinquentManagerScript":{
                        go["active"]=1;
                        s.Child("Delinquents");s.Child("Panel");
                        go.Child("AudioSource");
                        if(items.TryGetValue("ClockScript",out var clk))s["Clock"]=clk;
                        if(s.Read("NextTime") is not object?[] nt||nt.Length<11){
                            var arr=new object?[11];for(int i=0;i<11;i++)arr[i]=0f;s["NextTime"]=arr;
                        }
                        s["enabled"]=1;
                        Run("DelinquentManagerScript","Start",s);
                        delinquentManager=s;
                        break;
                    }
                    case "DelinquentScript":{
                        s["Yandere"]=root;
                        if(s.Read("AggroClips") is not object?[] ac||ac.Length<1)s["AggroClips"]=new object?[]{new Slot()};
                        delinquents[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "NemesisScript":{
                        s["Yandere"]=root;
                        if(items.TryGetValue("MissionModeScript",out var mm))s["MissionMode"]=mm;
                        nemesisScript=s;
                        break;
                    }
                    case "JournalistScript":{
                        s["Yandere"]=root;
                        s.Child("Pathfinding");s.Child("MyAnimation");s.Child("MyController");
                        s.Child("PepperSprayEffect").Child("transform");
                        s.Child("LookTarget")["position"]=worldPos;
                        if(s.Read("Destinations") is not object?[] ds||ds.Length<3){
                            var arr=new object?[3];for(int i=0;i<3;i++)arr[i]=new Slot{{"position",worldPos}};s["Destinations"]=arr;
                        }
                        journalistScript=s;
                        break;
                    }
                    case "SnappedYandereScript":{
                        s["StudentManager"]=manager;
                        snappedYandere=s;
                        break;
                    }
                    case "LowRepGameOverScript":{
                        s["StudentManager"]=manager;s["Yandere"]=root;
                        lowRepGameOver=s;
                        break;
                    }
                }
            }
            if(securitySystem!=null){
                securitySystem["Cameras"]=securityCameras.Values.Select(c=>(object?)c.Script).ToArray();
                securitySystem["Detectors"]=metalDetectors.Values.Select(d=>(object?)d.Script).ToArray();
                foreach(var c in securityCameras.Values)c.Script["SecuritySystem"]=securitySystem;
            }
            if(delinquentManager!=null){
                foreach(var d in delinquents.Values)d.Script["DelinquentManager"]=delinquentManager;
            }
        }finally{fuel=savedFuel;}
    }

    // MissionModeScript.Start handles condition 12 before we bind the
    // scenery. A detector can be installed but sabotaged or switched off.
    bool DetectorsInstalled=>manager.Int("MetalDetectors")!=0;
    public string SchoolDetectors()=>JsonSerializer.Serialize(scene=="SchoolScene"&&DetectorsInstalled);
    void ConfigureDetectors(bool restoring=false){
        bool installed=Truth(Run("SchoolGlobals","get_HighSecurity",null))||
            manager.Int("MissionMode")!=0&&mission.Int("MetalDetectors")!=0;
        manager["MetalDetectors"]=I(installed);
        mission.Child("MetalDetectorGroup")["active"]=I(installed);
        foreach(var detector in metalDetectors.Values){
            var s=detector.Script;
            s.Child("gameObject")["active"]=I(installed);
            if(!restoring||!installed){
                s["enabled"]=s.Child("MyCollider")["enabled"]=I(installed);
                s.Child("Prompt")["enabled"]=0;
            }
        }
    }

    void TickStealthThreats(float dt){
        if(scene!="SchoolScene")return;
        var savedDelta=delta;delta=dt;
        try{
            foreach(var cam in securityCameras.Values)
                if(cam.Script.Int("enabled")!=0&&cam.Script.Child("gameObject").Int("active")!=0)
                    Run("SecurityCameraScript","Update",cam.Script);
            foreach(var det in metalDetectors.Values)
                if(det.Script.Int("enabled")!=0&&det.Script.Int("Spraying")!=0)
                    Run("MetalDetectorScript","Update",det.Script);
        }finally{delta=savedDelta;}
    }

    object StealthThreatsState(string? note=null)=>new{
        note,
        counts=new{
            securitySystem=securitySystem!=null?1:0,
            cameras=securityCameras.Count,
            detectors=metalDetectors.Count,
            trespass=trespassZones.Count,
            hidingSpots=hidingSpots.Count,
            lightSwitches=lightSwitches.Count,
            bugs=infoBugs.Count,
            jammer=phoneJammer!=null?1:0,
            sanityPills=sanityPills!=null?1:0,
            delinquentMgr=delinquentManager!=null?1:0,
            delinquents=delinquents.Count,
            nemesis=nemesisScript!=null?1:0,
            journalist=journalistScript!=null?1:0,
            snapped=snappedYandere!=null?1:0,
            lowRep=lowRepGameOver!=null?1:0
        },
        security=securitySystem==null?null:new{
            shutDown=securitySystem.Int("AlreadyShutDown")!=0,
            evidence=securitySystem.Int("Evidence")!=0,
            masked=securitySystem.Int("Masked")!=0,
            activeCameras=securityCameras.Values.Count(c=>c.Script.Child("gameObject").Int("active")!=0),
            enabledDetectors=metalDetectors.Values.Count(d=>d.Script.Int("enabled")!=0)
        },
        yandere=new{
            trespassing=root.Int("Trespassing")!=0,
            hiding=root.Int("Hiding")!=0,
            sprayed=root.Int("Sprayed")!=0,
            sanityPills=root.Int("SanityPills")!=0,
            pantyShots=root.Child("Inventory").Int("PantyShots"),
            jammed=manager.Int("Jammed")!=0,
            cheats=root.Child("Alphabet").Int("Cheats")
        },
        delinquentMgr=delinquentManager==null?null:new{
            phase=delinquentManager.Int("Phase"),
            aggro=delinquentManager.Int("Aggro")!=0
        },
        journalist=journalistScript==null?null:new{
            active=journalistScript.Child("gameObject").Int("active")!=0,
            freeze=journalistScript.Int("Freeze")!=0,
            chasing=journalistScript.Int("Chasing")!=0,
            hasCorpse=journalistScript.Read("Corpse")!=null
        },
        snapped=snappedYandere==null?null:new{
            attacking=snappedYandere.Int("Attacking")!=0,
            killingSenpai=snappedYandere.Int("KillingSenpai")!=0,
            attacks=snappedYandere.Int("Attacks"),
            attackId=snappedYandere.Int("AttackID")
        },
        lowRep=lowRepGameOver==null?null:new{
            phase=lowRepGameOver.Int("Phase"),
            gigglePhase=lowRepGameOver.Int("GigglePhase")
        }
    };

    public string SchoolStealth(string cmd,int id,int arg,float val){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var savedFuel=fuel;var savedDelta=delta;var savedAction=disposalAction;
        try{
            fuel=4000000;delta=val>0?val:1f/30f;disposalAction=true;key="";
            string note=cmd;
            switch(cmd){
                case "State":break;
                case "CameraDetect":{
                    var cam=id>0&&securityCameras.TryGetValue(id,out var cp)?cp.Script:securityCameras.Values.First().Script;
                    cam.Child("MissionMode")["enabled"]=0;
                    cam.Child("MissionMode")["GameOverID"]=0;
                    if(arg==0)root["Mask"]=null;
                    else root["Mask"]=new Slot();
                    root["bloodiness"]=100f;
                    var ygo=PlayerObject();ygo["layer"]=13;
                    var col=new Slot{{"gameObject",ygo},{"transform",root.Child("transform")}};
                    Run("SecurityCameraScript","Update",cam);
                    Run("SecurityCameraScript","OnTriggerStay",cam,col);
                    note="Security camera checked Yandere";
                    break;
                }
                case "MetalDetect":{
                    var det=id>0&&metalDetectors.TryGetValue(id,out var dp)?dp.Script:metalDetectors.Values.First().Script;
                    if(!DetectorsInstalled||det.Int("enabled")==0)break;
                    det.Child("MissionMode")["enabled"]=0;
                    det.Child("MissionMode")["GameOverID"]=0;
                    root["enabled"]=1;root["Sprayed"]=0;
                    root.Child("Inventory")["IDCard"]=0;
                    root["Container"]=null;root["PickUp"]=null;
                    root.Child("Jukebox");root.Child("Blur");
                    var knife=new Slot{{"Metal",1},{"WeaponID",1}};
                    root.ArrayOf("Weapon")[1]=knife;
                    var ygo=PlayerObject();ygo["layer"]=13;
                    var col=new Slot{{"gameObject",ygo},{"transform",root.Child("transform")}};
                    Run("MetalDetectorScript","OnTriggerStay",det,col);
                    for(int i=0;i<10;i++){delta=0.1f;Run("MetalDetectorScript","Update",det);}
                    note="Metal detector checked Yandere";
                    break;
                }
                case "SabotageDetector":{
                    var det=id>0&&metalDetectors.TryGetValue(id,out var dp)?dp.Script:metalDetectors.Values.First().Script;
                    if(!DetectorsInstalled||det.Int("enabled")==0)break;
                    var screw=new Slot{{"WeaponID",6},{"Metal",1}};
                    root["Armed"]=1;root["Equipped"]=1;root.ArrayOf("Weapon")[1]=screw;root["EquippedWeapon"]=screw;
                    Press(det,"MetalDetectorScript",0);
                    note="Sabotaged metal detector";
                    break;
                }
                case "ShutdownSecurity":{
                    if(securitySystem==null)throw new InvalidOperationException("No SecuritySystemScript");
                    root.Child("Inventory")["IDCard"]=arg;
                    Press(securitySystem,"SecuritySystemScript",0);
                    note=securitySystem.Int("AlreadyShutDown")!=0?"Security shut down":"ID card required";
                    break;
                }
                case "Trespass":{
                    var tz=id>0&&trespassZones.TryGetValue(id,out var tp)?tp.Script:trespassZones.Values.First(z=>z.Script.Int("CookingClub")==0).Script;
                    var ygo=PlayerObject();ygo["layer"]=13;
                    var col=new Slot{{"gameObject",ygo},{"transform",root.Child("transform")}};
                    if(arg!=0)Run("TrespassScript","OnTriggerEnter",tz,col);
                    else Run("TrespassScript","OnTriggerExit",tz,col);
                    note=arg!=0?"Entered trespass zone":"Exited trespass zone";
                    break;
                }
                case "Hide":{
                    var hs=id>0&&hidingSpots.TryGetValue(id,out var hp)?hp.Script:hidingSpots.Values.First().Script;
                    root["Chased"]=0;root["Chasers"]=0;root["Pursuer"]=null;
                    root.Child("MyController")["center"]=Vec(0,1,0);
                    Press(hs,"HidingSpotScript",0);
                    note="Hid in hiding spot";
                    break;
                }
                case "LightSwitch":{
                    var ls=id>0&&lightSwitches.TryGetValue(id,out var lp)?lp.Script:lightSwitches.Values.First().Script;
                    if(arg==0){
                        Press(ls,"LightSwitchScript",0);
                        note="Toggled light switch";
                    }else{
                        var screw=new Slot{{"WeaponID",6}};
                        root["Armed"]=1;root["Equipped"]=1;root.ArrayOf("Weapon")[1]=screw;root["EquippedWeapon"]=screw;
                        Press(ls,"LightSwitchScript",3);
                        note="Sabotaged light switch";
                    }
                    break;
                }
                case "PlaceBug":{
                    var bg=id>0&&infoBugs.TryGetValue(id,out var bp)?bp.Script:infoBugs.Values.First().Script;
                    Press(bg,"BugScript",0);
                    Run("BugScript","RememberIfPlaced",bg);
                    note="Placed bug "+bg.Int("ID");
                    break;
                }
                case "ActivateJammer":{
                    if(phoneJammer==null)throw new InvalidOperationException("No PhoneJammerScript");
                    var alp=root.Child("Alphabet");alp.Child("DifficultyLabel");
                    if(alp.Read("DifficultyText") is not object?[])alp["DifficultyText"]=new object?[]{"Extreme","Hard","Normal","Easy","Very Easy"};
                    Press(phoneJammer,"PhoneJammerScript",0);
                    note="Activated phone jammer";
                    break;
                }
                case "TakeSanityPills":{
                    if(sanityPills==null)throw new InvalidOperationException("No SanityPillsScript");
                    var alp=root.Child("Alphabet");alp.Child("DifficultyLabel");
                    if(alp.Read("DifficultyText") is not object?[])alp["DifficultyText"]=new object?[]{"Extreme","Hard","Normal","Easy","Very Easy"};
                    Press(sanityPills,"SanityPillsScript",0);
                    note="Took sanity pills";
                    break;
                }
                case "DelinquentAggro":{
                    if(delinquentManager==null)throw new InvalidOperationException("No DelinquentManagerScript");
                    var dq=delinquents.Values.First().Script;
                    dq["Attacking"]=0;dq["ExpressedSurprise"]=1;dq["Run"]=1;
                    delinquentManager["Attacker"]=dq;delinquentManager["Aggro"]=0;
                    Run("DelinquentManagerScript","Update",delinquentManager);
                    note="DelinquentManager triggered aggro";
                    break;
                }
                case "NemesisStart":{
                    if(nemesisScript==null)throw new InvalidOperationException("No NemesisScript");
                    var rag=EnsureCorpse(28);
                    var st=rag.Child("Student");
                    EnsureStudentEliminationFields(st);
                    st.Child("ShoeRemoval").Child("RightCasualShoe").Child("gameObject");
                    st.Child("ShoeRemoval").Child("LeftCasualShoe").Child("gameObject");
                    st.Child("FaceCollider");st.Child("LowPoly");
                    if(st.Read("ElectroSteam") is not object?[])st["ElectroSteam"]=Array.Empty<object?>();
                    if(st.Read("CensorSteam") is not object?[])st["CensorSteam"]=Array.Empty<object?>();
                    if(st.Read("LiquidEmitters") is not object?[])st["LiquidEmitters"]=Array.Empty<object?>();
                    if(st.Read("FireEmitters") is not object?[])st["FireEmitters"]=Array.Empty<object?>();
                    if(st.Read("Bones") is not object?[])st["Bones"]=Array.Empty<object?>();
                    if(st.Read("SplashEmitters") is not object?[])st["SplashEmitters"]=Array.Empty<object?>();
                    foreach(var pair in new[]{("ScienceProps",1),("Chopsticks",2),("InstrumentBag",6),("Instruments",6),("Drumsticks",2)}){
                        var arr=st.Read(pair.Item1) as object?[];
                        if(arr==null||arr.Length<pair.Item2){arr=new object?[pair.Item2];st[pair.Item1]=arr;}
                        for(int i=0;i<arr.Length;i++)arr[i]??=new Slot();
                    }
                    if(st.Read("Fingerfood") is not object?[])st["Fingerfood"]=Array.Empty<object?>();
                    var cos=st.Child("Cosmetic");
                    foreach(var arrName in new[]{"FemaleHair","TeacherHair","FemaleAccessories","TeacherAccessories","ClubAccessories",
                        "Kerchiefs","CatGifts","Flowers","EightiesClubAccessories","Masks","Rings","AmaiEyebrows","RightStockings","LeftStockings","PunkAccessories"}){
                        if(cos.Read(arrName) is not object?[] ea)cos[arrName]=Array.Empty<object?>();
                        else for(int i=0;i<ea.Length;i++)if(arrName.EndsWith("Stockings")&&ea[i]==null)ea[i]=new Slot();
                    }
                    foreach(var fn in new[]{"FollowCountdown","DramaticCamera","VomitEmitter","Countdown","Handkerchief","ChaseCamera",
                        "PepperSpray","WateringCan","OccultBook","Cigarette","EventBook","Handcuffs","CandyBar","Scrubber","Lighter",
                        "Octodog","Eraser","Bento","Pen","RetroCamera","WeaponBag"})
                        if(st.Read(fn)==null)st[fn]=new Slot();
                    cos.Child("RightWristband");cos.Child("LeftWristband");cos.Child("ThickBrows");
                    if(cos.Read("FemaleUniforms") is not object?[] fu||fu.Length<6){var a=new object?[6];for(int i=0;i<6;i++)a[i]=new Slot();cos["FemaleUniforms"]=a;}
                    cos.Child("MyRenderer")["materials"]=new object?[]{new Slot(),new Slot(),new Slot()};
                    cos.Child("RightEyeRenderer").Child("material");
                    cos.Child("LeftEyeRenderer").Child("material");
                    nemesisScript["Cosmetic"]=cos;nemesisScript["Student"]=st;
                    nemesisScript.Child("NemesisHair")["active"]=0;
                    nemesisScript.Child("Knife")["active"]=0;
                    Run("NemesisScript","Start",nemesisScript);
                    note="Nemesis initialized";
                    break;
                }
                case "JournalistCheck":{
                    if(journalistScript==null)throw new InvalidOperationException("No JournalistScript");
                    Run("GameGlobals","set_Eighties",null,1);
                    Run("GameGlobals","set_EightiesTutorial",null,0);
                    Run("GameGlobals","set_NoJournalist",null,0);
                    journalistScript.Child("gameObject")["active"]=1;
                    Run("JournalistScript","Start",journalistScript);
                    // Put an unconcealed corpse near school gate (x=0, y=0, z=-40) so Journalist freezes!
                    var rag=EnsureCorpse(24);
                    rag["Concealed"]=0;
                    rag.Child("transform")["position"]=Vec(0,0,-40);
                    police.ArrayOf("CorpseList")[0]=rag;
                    police["Corpses"]=1;
                    journalistScript["Freeze"]=0;journalistScript["Chasing"]=0;journalistScript["AwareOfMurder"]=0;
                    journalistScript["RivalEvent"]=null;
                    journalistScript.Child("transform")["position"]=Vec(0,0,-45);
                    root.Child("transform")["position"]=Vec(0,0,0);
                    delta=6f;Run("JournalistScript","Update",journalistScript);
                    delta=1f/30f;Run("JournalistScript","Update",journalistScript);
                    Run("GameGlobals","set_Eighties",null,0);
                    note="Journalist updated";
                    break;
                }
                case "SnapAttack":{
                    if(snappedYandere==null)throw new InvalidOperationException("No SnappedYandereScript");
                    var sy=snappedYandere;
                    sy["CanMove"]=1;sy["Attacking"]=0;sy["KillingSenpai"]=0;sy["Attacks"]=0;
                    sy["Armed"]=arg==1?1:0;
                    if(sy.Read("AttacksUsed") is not object?[] au||au.Length<6){var a=new object?[6];for(int i=0;i<6;i++)a[i]=0;sy["AttacksUsed"]=a;}
                    if(sy.Read("AttackAnims") is not object?[] aa||aa.Length<6){var a=new object?[6];for(int i=0;i<6;i++)a[i]="f02_snapAttack_"+i;sy["AttackAnims"]=a;}
                    if(sy.Read("AttackSFX") is not object?[] asfx||asfx.Length<6){var a=new object?[6];for(int i=0;i<6;i++)a[i]=new Slot();sy["AttackSFX"]=a;}
                    if(sy.Read("FemaleDeathScreams") is not object?[] fds||fds.Length<1)sy["FemaleDeathScreams"]=new object?[]{new Slot()};
                    if(sy.Read("MaleDeathScreams") is not object?[] mds||mds.Length<1)sy["MaleDeathScreams"]=new object?[]{new Slot()};
                    foreach(var g in new[]{"Glitch1","Glitch2","Glitch3","Glitch4","Glitch5","Glitch6","Glitch7","Glitch8","Glitch9","Glitch10","Glitch11","CompressionFX","Distorted","TiltShift","TiltShiftV","Static"})
                        sy.Child(g);
                    sy.Child("StaticNoise");sy.Child("AttackAudio");sy.Child("SnapStatic");sy.Child("SnapVoice");
                    sy.Child("Jukebox");sy.Child("MyAudio");sy.Child("Rumble");sy.Child("MyAnim");
                    sy.Child("MainCamera").Child("transform");
                    sy.Child("SnapAttackPivot");sy.Child("Knife").Child("transform");
                    sy.Child("transform")["position"]=Vec(0,0,0);sy.Child("transform")["rotation"]=Rotation(0);

                    int targetId=arg>0?arg:22;
                    var st=(Slot)manager.ArrayOf("Students")[targetId]!;
                    EnsureStudentEliminationFields(st);
                    var ss=new Slot{
                        {"Yandere",sy},{"Student",st},{"enabled",1},
                        {"MyAnim",st.Child("CharacterAnimation")},
                        {"AttackAnims",new object?[]{"a0","a1","a2","a3","a4","a5"}},
                        {"transform",new Slot{{"position",Vec(0,0,0.5f)},{"rotation",Rotation(0)}}}
                    };
                    Run("SnapStudentScript","Update",ss);
                    note="SnapStudentScript triggered for student "+targetId;
                    break;
                }
                case "LowRepGameOver":{
                    if(lowRepGameOver==null)throw new InvalidOperationException("No LowRepGameOverScript");
                    var lr=lowRepGameOver;
                    var senpai=(Slot)manager.ArrayOf("Students")[1]!;
                    EnsureStudentEliminationFields(senpai);
                    if(senpai.Read("Chopsticks") is not object?[] cs||cs.Length<2)senpai["Chopsticks"]=new object?[]{new Slot(),new Slot()};
                    foreach(var f in new[]{"OccultBook","SmartPhone","Scrubber","Eraser","Bento","Pen"})senpai.Child(f);
                    senpai.Child("MyController");senpai.Child("Pathfinding");
                    manager.Child("Portal").Child("PortalScript");
                    root.Child("LifeNotePen");root.Child("CameraEffects");
                    if(lr.Read("GossipGroup") is not object?[] gg||gg.Length<6){var a=new object?[6];for(int i=0;i<6;i++)a[i]=new Slot();lr["GossipGroup"]=a;}
                    if(lr.Read("CameraPosition") is not object?[] cp||cp.Length<6){var a=new object?[6];for(int i=0;i<6;i++)a[i]=new Slot{{"position",Vec(0,1,0)},{"eulerAngles",Vec(0,0,0)}};lr["CameraPosition"]=a;}
                    if(lr.Read("Giggles") is not object?[] gl||gl.Length<4){var a=new object?[4];for(int i=0;i<4;i++)a[i]=new Slot();lr["Giggles"]=a;}
                    lr.Child("Darkness").Child("material")["color"]=new Slot{{"r",0f},{"g",0f},{"b",0f},{"a",1f}};
                    lr.Child("MyCamera");
                    lr["Phase"]=0;lr["Timer"]=0f;
                    Run("LowRepGameOverScript","Start",lr);
                    root.Child("CharacterAnimation").Child("f02_LowRepGO_A")["length"]=5f;
                    root.Child("CharacterAnimation").Child("f02_LowRepGO_A")["time"]=5.5f;
                    Run("LowRepGameOverScript","Update",lr);
                    note="LowRepGameOver advanced to phase "+lr.Int("Phase");
                    break;
                }
                default:throw new ArgumentException("Unknown stealth command "+cmd);
            }
            return JsonSerializer.Serialize(StealthThreatsState(note));
        }finally{fuel=savedFuel;delta=savedDelta;disposalAction=savedAction;key="";}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolDetectors()=>live!.SchoolDetectors();
    [JSInvokable] public static string SchoolStealth(string cmd,int id,int arg,float val)=>live!.SchoolStealth(cmd,id,arg,val);
}
