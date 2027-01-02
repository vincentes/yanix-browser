using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    readonly Dictionary<int,Prop> powerSwitches=[];
    readonly Dictionary<int,Prop> powerOutlets=[];
    readonly Dictionary<int,Prop> electricPuddles=[];
    readonly Dictionary<int,Prop> waterCoolers=[];
    readonly Dictionary<int,Prop> vendingSabotages=[];
    readonly Dictionary<int,Prop> matchTriggers=[];
    readonly Dictionary<int,Prop> blowtorches=[];
    readonly Dictionary<int,Prop> gasLeaks=[];
    readonly Dictionary<int,Prop> barrels=[];
    readonly Dictionary<int,Prop> fallingObjects=[];
    readonly Dictionary<int,Prop> crushers=[];
    readonly Dictionary<int,Prop> fanCovers=[];
    readonly Dictionary<int,Prop> cutRopes=[];
    readonly Dictionary<int,Prop> drainPools=[];
    readonly Dictionary<int,Prop> poolSigns=[];
    readonly Dictionary<int,Prop> fountains=[];
    readonly Dictionary<int,Prop> emergencyShowers=[];

    bool IsEliminationPrefab(Slot fx){
        if(manager.Read("RobotChan") is Slot bot&&(bot.Read("Blood")==fx||bot.Read("Explosion")==fx))return true;
        if(powerSwitches.Values.Any(p=>p.Script.Child("DrinkingFountain").Read("WaterCollider")==fx))return true;
        if(powerSwitches.Values.Any(p=>p.Script.Read("PuddleDetector")==fx))return true;
        if(vendingSabotages.Values.Any(p=>p.Script.Read("SabotageSparks")==fx))return true;
        if(fanCovers.Values.Any(p=>p.Script.Read("GiggleDisc")==fx))return true;
        if(pupils.Any(p=>p.Read("BloodyScream")==fx||p.Read("ElectrocutionEffect")==fx))return true;
        if(root.Read("GazerEyes") is Slot ge&&ge.Read("ElectrocutionEffect")==fx)return true;
        return false;
    }

    void PrepareEliminations(){
        powerSwitches.Clear();powerOutlets.Clear();electricPuddles.Clear();waterCoolers.Clear();
        vendingSabotages.Clear();matchTriggers.Clear();blowtorches.Clear();gasLeaks.Clear();
        barrels.Clear();fallingObjects.Clear();crushers.Clear();fanCovers.Clear();cutRopes.Clear();
        drainPools.Clear();poolSigns.Clear();fountains.Clear();emergencyShowers.Clear();

        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        var savedFuel=fuel;
        try{
            fuel=2500000;
            var sm=items.TryGetValue("SchemeManagerScript",out var smFound)?smFound:root.Child("SchemeManager");
            root["SchemeManager"]=sm;
            if(sm.Read("SchemeStage") is not object?[] ss||ss.Length<1001){
                var arr=new object?[1001];
                for(int si=0;si<arr.Length;si++)arr[si]=0;
                if(sm.Read("SchemeStage") is object?[] oldSs)
                    for(int si=0;si<Math.Min(oldSs.Length,arr.Length);si++)if(oldSs[si]!=null)arr[si]=oldSs[si];
                sm["SchemeStage"]=arr;
            }else for(int si=0;si<ss.Length;si++)if(ss[si]==null)ss[si]=0;
            root.Child("GazerEyes")["Yandere"]=root;
            root.Child("GazerEyes")["StudentManager"]=manager;
            var ls=manager.Child("LightSwitch");
            ls.Child("Electricity");
            if(ls.Read("Flick") is not object?[] lsf||lsf.Length<3)ls["Flick"]=new object?[]{new Slot(),new Slot(),new Slot()};
            root.Child("Blur");
            var ca=root.Child("CharacterAnimation");
            ca.Child("f02_fanMurderA_00")["length"]=10f;

            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                if(!meta.GetProperty("active").GetBoolean())continue;
                string kind=meta.GetProperty("type").GetString()!;
                if(kind is not ("PowerSwitchScript" or "PowerOutletScript" or "ElectrifiedPuddleScript"
                    or "WaterCoolerScript" or "SabotageVendingMachineScript" or "MatchTriggerScript"
                    or "BlowtorchScript" or "GasLeakScript" or "BarrelScript" or "FallingObjectScript"
                    or "StudentCrusherScript" or "FanCoverScript" or "CutRopeScript"
                    or "DrainPoolScript" or "PoolSignScript" or "FountainScript" or "EmergencyShowerScript"))continue;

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
                go["active"]=1;go["name"]=label;go["transform"]=s["transform"]=t;go[kind]=s;

                switch(kind){
                    case "PowerSwitchScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        s.Child("PuddleDetector");
                        var elec=s.Child("Electricity");elec["active"]=0;elec.Child("transform")["position"]=worldPos;
                        s.Child("MyAudio");
                        if(s.Read("Flick") is not object?[] fl||fl.Length<2)s["Flick"]=new object?[]{new Slot(),new Slot()};
                        s.Child("PowerOutlet").Child("SabotagedOutlet").Child("transform")["position"]=worldPos;
                        s.Child("DrinkingFountain");
                        Run("PowerSwitchScript","Start",s);
                        powerSwitches[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "PowerOutletScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        var strip=s.Child("PowerStripGameObject");strip.Child("transform");
                        s.Child("PluggedOutlet")["active"]=0;
                        var sab=s.Child("SabotagedOutlet");sab["active"]=0;sab.Child("transform")["position"]=worldPos;
                        powerOutlets[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "ElectrifiedPuddleScript":
                        s["enabled"]=1;
                        electricPuddles[id]=new Prop(id,kind,label,tid,s);
                        break;
                    case "WaterCoolerScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        s.Child("Cylinder")["localScale"]=Vec(1,0,1);
                        s.Child("CylinderRenderer").Child("material");
                        s.Child("TripwireTrap")["active"]=0;
                        if(s.Read("OriginalColor") is not object?[] oc||oc.Length<2)
                            s["OriginalColor"]=new object?[]{new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}},new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",1f}}};
                        Run("WaterCoolerScript","Start",s);
                        waterCoolers[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "SabotageVendingMachineScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        s.Child("SabotageSparks");
                        s.Child("VendingMachine");
                        Run("SabotageVendingMachineScript","Start",s);
                        vendingSabotages[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "MatchTriggerScript":
                        s["enabled"]=1;
                        matchTriggers[id]=new Prop(id,kind,label,tid,s);
                        break;
                    case "BlowtorchScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                        s.Child("Flame")["localScale"]=Vec(0,0,0);
                        s.Child("AudioSource");
                        Run("BlowtorchScript","Start",s);
                        blowtorches[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "GasLeakScript":
                        s["Yandere"]=root;s["enabled"]=1;
                        s.Child("GasExplosion")["active"]=0;
                        gasLeaks[id]=new Prop(id,kind,label,tid,s);
                        break;
                    case "BarrelScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        barrels[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "FallingObjectScript":
                        s["enabled"]=0;
                        s.Child("MyRigidbody")["linearVelocity"]=Vec(0,0,0);
                        s.Child("AudioSource");
                        fallingObjects[id]=new Prop(id,kind,label,tid,s);
                        break;
                    case "StudentCrusherScript":
                        s["enabled"]=1;
                        s.Child("Mecha");
                        crushers[id]=new Prop(id,kind,label,tid,s);
                        break;
                    case "FanCoverScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                        s["StudentManager"]=manager;s["enabled"]=1;
                        s.Child("AudioSource");s.Child("Rigidbody");s.Child("MyCollider");
                        s.Child("Fan")["enabled"]=1;s.Child("FanSFX")["enabled"]=1;
                        s.Child("MurderSpot")["position"]=worldPos;s.Child("MurderSpot")["rotation"]=Rotation(yaw);
                        s.Child("BloodEffects").Child("transform");
                        var bp=s.Child("BloodProjector");bp.Child("gameObject")["active"]=0;bp.Child("transform");bp.Child("material");
                        s.Child("BloodParent");s.Child("GiggleDisc");s.Child("Explosion")["active"]=0;
                        s.Child("OfferHelp")["active"]=1;s.Child("Smoke")["active"]=0;
                        if(s.Read("BloodTexture") is not object?[] bt||bt.Length<6){
                            var arr=new object?[6];for(int i=0;i<6;i++)arr[i]=new Slot();s["BloodTexture"]=arr;
                        }
                        if(s.Read("YandereBloodTextures") is not object?[] yt||yt.Length<6){
                            var arr=new object?[6];for(int i=0;i<6;i++)arr[i]=new Slot();s["YandereBloodTextures"]=arr;
                        }
                        if(s.Read("Particles") is not object?[] pa||pa.Length<4){
                            var arr=new object?[4];for(int i=0;i<4;i++){var ps=new Slot();ps.Child("gameObject").Child("ParticleSystemRenderer").Child("material");arr[i]=ps;}
                            s["Particles"]=arr;
                        }
                        Run("FanCoverScript","Start",s);
                        fanCovers[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "CutRopeScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        cutRopes[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "DrainPoolScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;
                        s["SM"]=manager;s["enabled"]=1;
                        s.Child("SubDarkness")["mColor"]=new Slot{{"r",0f},{"g",0f},{"b",0f},{"a",0f}};
                        s.Child("MyAudio")["isPlaying"]=0;
                        drainPools[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                    case "PoolSignScript":
                        s["StudentManager"]=manager;
                        poolSigns[id]=new Prop(id,kind,label,tid,s);
                        break;
                    case "FountainScript":
                        s["enabled"]=1;
                        s.Child("Splashes");
                        var es=s.Child("EventSubtitle");es.Child("transform")["localScale"]=Vec(0,0,0);
                        s.Child("SpraySFX").Child("gameObject")["active"]=0;
                        s.Child("DropsSFX").Child("gameObject")["active"]=0;
                        s.Child("AudioSource");
                        Run("FountainScript","Start",s);
                        fountains[id]=new Prop(id,kind,label,tid,s);
                        break;
                    case "EmergencyShowerScript":{
                        var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                        s["enabled"]=1;
                        s.Child("Curtain");s.Child("VisionBlocker");s.Child("CensorSteam");
                        s.Child("BatheSpot")["position"]=worldPos;s.Child("BatheSpot")["rotation"]=Rotation(yaw);
                        s.Child("MyAudio");
                        Run("EmergencyShowerScript","Start",s);
                        emergencyShowers[id]=new Prop(id,kind,label,tid,s);
                        break;
                    }
                }
            }
            // Also register inactive trigger/trap controllers (activated during gameplay).
            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                if(meta.GetProperty("active").GetBoolean())continue;
                string kind=meta.GetProperty("type").GetString()!;
                if(kind is not ("ElectrifiedPuddleScript" or "MatchTriggerScript" or "FallingObjectScript"
                    or "GasLeakScript" or "StudentCrusherScript" or "PoolSignScript" or "BarrelScript"))continue;
                int id=int.Parse(entry.Name);
                string label=meta.GetProperty("name").GetString()!;
                long tid=meta.GetProperty("tid").GetInt64();
                var pose=meta.GetProperty("at");
                var s=Node(0,id);var t=Node(0,tid);var go=s.Child("m_GameObject");
                t["position"]=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
                t["rotation"]=Rotation(pose[3].GetSingle());t["localScale"]=Vec(1,1,1);
                t["gameObject"]=s["gameObject"]=go;go["transform"]=s["transform"]=t;go[kind]=s;go["name"]=label;
                if(kind=="ElectrifiedPuddleScript")electricPuddles[id]=new Prop(id,kind,label,tid,s);
                else if(kind=="MatchTriggerScript")matchTriggers[id]=new Prop(id,kind,label,tid,s);
                else if(kind=="FallingObjectScript"){s.Child("MyRigidbody")["linearVelocity"]=Vec(0,0,0);s.Child("AudioSource");fallingObjects[id]=new Prop(id,kind,label,tid,s);}
                else if(kind=="GasLeakScript"){s["Yandere"]=root;s["enabled"]=1;s.Child("GasExplosion")["active"]=0;gasLeaks[id]=new Prop(id,kind,label,tid,s);}
                else if(kind=="StudentCrusherScript"){s["enabled"]=1;s.Child("Mecha");crushers[id]=new Prop(id,kind,label,tid,s);}
                else if(kind=="PoolSignScript"){s["StudentManager"]=manager;poolSigns[id]=new Prop(id,kind,label,tid,s);}
                else if(kind=="BarrelScript"){var p=PreparePrompt(s.Child("Prompt"));p["Yandere"]=root;p["enabled"]=1;s["enabled"]=1;barrels[id]=new Prop(id,kind,label,tid,s);}
            }
        }finally{fuel=savedFuel;}
    }

    void EnsureStudentEliminationFields(Slot st){
        EnsureStudentTrapFields(st);
        var stGo=st.Child("gameObject");
        stGo["layer"]=9;stGo["StudentScript"]=st;
        st["Yandere"]=root;st["Police"]=police;st["StudentManager"]=manager;
        st.Child("MapMarker").Child("gameObject");
        st.Child("LiquidProjector");
        st.Child("Subtitle");
        st.Child("BloodyScream");
        st.Child("ElectrocutionEffect");
        st.Child("Head")["transform"]=st.Child("Head");
        var bs=st.Child("BoneSets");
        bs.Child("RightArm");bs.Child("LeftArm");bs.Child("RightLeg");bs.Child("LeftLeg");bs.Child("Head");
        st.Child("HipCollider");st.Child("HorudaCollider").Child("transform");
        if(st.Read("ElectroAnim")==null)st["ElectroAnim"]="f02_electro_00";
        if(st.Read("ShyAnim")==null)st["ShyAnim"]="f02_shy_00";
        if(st.Read("BurningAnim")==null)st["BurningAnim"]="f02_burn_00";
        if(st.Read("WetAnim")==null)st["WetAnim"]="f02_wet_00";
        if(st.Read("DodgeAnim")==null)st["DodgeAnim"]="f02_dodge_00";
        if(st.Read("IdleAnim")==null)st["IdleAnim"]="f02_idleShort_00";
        st.Child("CharacterAnimation").Child("f02_fanMurderB_00")["length"]=8f;
        st.Child("CharacterAnimation").Child("f02_knifeHighSanityB_00")["length"]=4f;
        var oh=st.Child("OsanaHair");oh.Child("transform");oh["active"]=1;
        st.Child("OsanaHairAnim");
        if(st.Read("OsanaHairPhysics") is not object?[] ohp||ohp.Length<4){
            var arr=new object?[4];
            var parentTr=new Slot();
            for(int i=0;i<4;i++){var p=new Slot{{"enabled",1}};p.Child("transform")["parent"]=parentTr;arr[i]=p;}
            st["OsanaHairPhysics"]=arr;
        }
        if(police.Read("CorpseList") is not object?[] cl||cl.Length<101)police["CorpseList"]=new object?[101];
        if(st.Read("Destinations") is not object?[] dests||dests.Length<=st.Int("Phase")){
            var d=new object?[Math.Max(st.Int("Phase")+2,12)];
            for(int i=0;i<d.Length;i++)d[i]=st.Child("transform");
            st["Destinations"]=d;
        }
        if(st.Read("Actions") is not object?[] acts||acts.Length<=st.Int("Phase")){
            st["Actions"]=new object?[Math.Max(st.Int("Phase")+2,12)];
        }
    }

    void TickEliminations(float dt){
        if(dt<=0)return;
        var saved=(delta,scale,fuel,disposalAction);
        try{
            delta=dt;scale=1;fuel=1200000;disposalAction=true;
            foreach(var bt in blowtorches.Values)if(bt.Script.Int("enabled")!=0)Run("BlowtorchScript","Update",bt.Script);
            foreach(var b in barrels.Values)if(b.Script.Int("Fall")!=0)Run("BarrelScript","Update",b.Script);
            foreach(var fo in fallingObjects.Values)if(fo.Script.Int("enabled")!=0)Run("FallingObjectScript","Update",fo.Script);
            foreach(var fc in fanCovers.Values){
                var s=fc.Script;
                if(s.Int("Phase")>0&&s.Int("enabled")!=0){
                    var ya=root.Child("CharacterAnimation").Child("f02_fanMurderA_00");
                    ya["time"]=ya.Num("time")+dt;
                    if(s.Read("Rival") is Slot rv){
                        var ra=rv.Child("CharacterAnimation").Child("f02_fanMurderB_00");
                        ra["time"]=ra.Num("time")+dt;
                    }
                    Run("FanCoverScript","Update",s);
                }
            }
            foreach(var dp in drainPools.Values)if(dp.Script.Int("Fade")!=0){
                var ma=dp.Script.Child("MyAudio");
                if(ma.Int("isPlaying")!=0){
                    float t=ma.Num("time")+dt,len=Math.Max(0.2f,ma.Child("clip").Num("length"));
                    ma["time"]=t;if(t>=len)ma["isPlaying"]=0;
                }
                Run("DrainPoolScript","Update",dp.Script);
            }
            foreach(var f in fountains.Values)if(f.Script.Int("Drowning")!=0||f.Script.Num("StartTimer")<1f)Run("FountainScript","Update",f.Script);
            foreach(var es in emergencyShowers.Values)if(es.Script.Int("Bathing")!=0)Run("EmergencyShowerScript","Update",es.Script);
        }finally{(delta,scale,fuel,disposalAction)=saved;}
    }

    object EliminationView(string? note=null)=>new{
        note,
        bloodiness=root.Num("bloodiness"),
        corpses=police.Int("Corpses"),
        switches=powerSwitches.Values.Select(p=>new{
            id=p.Key,name=p.Name,on=p.Script.Int("On")!=0,
            electricity=p.Script.Child("Electricity").Int("active")!=0
        }),
        outlets=powerOutlets.Values.Select(p=>new{
            id=p.Key,name=p.Name,pluggedIn=p.Script.Int("PluggedIn")!=0,
            sabotaged=p.Script.Int("Sabotaged")!=0
        }),
        puddles=electricPuddles.Count,
        coolers=waterCoolers.Values.Select(p=>new{
            id=p.Key,name=p.Name,empty=p.Script.Int("Empty")!=0,
            water=p.Script.Int("Water")!=0,gasoline=p.Script.Int("Gasoline")!=0,
            brown=p.Script.Int("BrownPaint")!=0,blood=p.Script.Int("Blood")!=0
        }),
        vendingSabotage=vendingSabotages.Values.Select(p=>new{
            id=p.Key,sabotaged=p.Script.Child("VendingMachine").Int("Sabotaged")!=0
        }),
        matches=matchTriggers.Count,
        blowtorches=blowtorches.Values.Select(p=>new{
            id=p.Key,enabled=p.Script.Int("enabled")!=0,timer=p.Script.Num("Timer")
        }),
        gasLeaks=gasLeaks.Values.Select(p=>new{
            id=p.Key,exploded=p.Script.Child("GasExplosion").Int("active")!=0,enabled=p.Script.Int("enabled")!=0
        }),
        barrels=barrels.Values.Select(p=>new{
            id=p.Key,hasCorpse=p.Script.Read("Corpse")!=null,fall=p.Script.Int("Fall")!=0
        }),
        fallingObjects=fallingObjects.Values.Select(p=>new{
            id=p.Key,name=p.Name,enabled=p.Script.Int("enabled")!=0,nonlethal=p.Script.Int("Nonlethal")!=0
        }),
        crushers=crushers.Count,
        fanCovers=fanCovers.Values.Select(p=>new{
            id=p.Key,phase=p.Script.Int("Phase"),enabled=p.Script.Int("enabled")!=0,
            explosion=p.Script.Child("Explosion").Int("active")!=0
        }),
        cutRopes=cutRopes.Values.Select(p=>new{id=p.Key,enabled=p.Script.Int("enabled")!=0}),
        drainPools=drainPools.Values.Select(p=>new{
            id=p.Key,fade=p.Script.Int("Fade")!=0,phase=p.Script.Int("Phase"),enabled=p.Script.Int("enabled")!=0
        }),
        poolSigns=poolSigns.Count,
        fountains=fountains.Values.Select(p=>new{
            id=p.Key,drowning=p.Script.Int("Drowning")!=0,timer=p.Script.Num("Timer"),
            subtitle=p.Script.Child("EventSubtitle").Read("text")
        }),
        emergencyShowers=emergencyShowers.Values.Select(p=>new{
            id=p.Key,bathing=p.Script.Int("Bathing")!=0,phase=p.Script.Int("Phase")
        })
    };

    public string SchoolElimination(string cmd,int id=0,int arg=0,float val=0f){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var saved=(delta,scale,fuel,key,disposalAction);
        try{
            delta=1f/30;scale=1;fuel=2500000;key="";disposalAction=true;notification=null;
            string? note=null;
            switch(cmd){
                case "List":break;
                case "PlugOutlet":{
                    if(!powerOutlets.TryGetValue(id,out var o))throw new ArgumentException("Unknown outlet");
                    Press(o.Script,"PowerOutletScript",0);
                    note="Toggled power strip";
                    break;
                }
                case "SabotageOutlet":{
                    if(!powerOutlets.TryGetValue(id,out var o))throw new ArgumentException("Unknown outlet");
                    Press(o.Script,"PowerOutletScript",1);
                    note="Sabotaged outlet";
                    break;
                }
                case "ToggleSwitch":{
                    if(!powerSwitches.TryGetValue(id,out var sw))throw new ArgumentException("Unknown power switch");
                    Press(sw.Script,"PowerSwitchScript",0);
                    note=sw.Script.Int("On")!=0?"Switch ON":"Switch OFF";
                    break;
                }
                case "Electrocute":{
                    if(!electricPuddles.TryGetValue(id,out var ep))throw new ArgumentException("Unknown electrified puddle");
                    var st=(Slot)manager.ArrayOf("Students")[arg]!;
                    EnsureStudentEliminationFields(st);
                    var col=new Slot{{"gameObject",st.Child("gameObject")},{"transform",st.Child("transform")}};
                    Run("ElectrifiedPuddleScript","OnTriggerEnter",ep.Script,col);
                    note="Electrocuted student "+arg;
                    break;
                }
                case "SabotageVending":{
                    if(!vendingSabotages.TryGetValue(id,out var vs))throw new ArgumentException("Unknown vending sabotage");
                    Press(vs.Script,"SabotageVendingMachineScript",0);
                    note="Sabotaged vending machine";
                    break;
                }
                case "FillWaterCooler":{
                    if(!waterCoolers.TryGetValue(id,out var wc))throw new ArgumentException("Unknown water cooler");
                    Press(wc.Script,"WaterCoolerScript",0);
                    note="Filled water cooler";
                    break;
                }
                case "IgniteStudent":{
                    if(!matchTriggers.TryGetValue(id,out var mt))throw new ArgumentException("Unknown match trigger");
                    var st=(Slot)manager.ArrayOf("Students")[arg]!;
                    EnsureStudentEliminationFields(st);
                    st["Gas"]=1;
                    var col=new Slot{{"gameObject",st.Child("gameObject")},{"transform",st.Child("transform")}};
                    Run("MatchTriggerScript","OnTriggerEnter",mt.Script,col);
                    note="Ignited student "+arg;
                    break;
                }
                case "Cauterize":{
                    if(!blowtorches.TryGetValue(id,out var bt))throw new ArgumentException("Unknown blowtorch");
                    bt.Script["enabled"]=1;bt.Script["Timer"]=0f;
                    root["Cauterizing"]=1;root["CanMove"]=0;
                    note="Started blowtorch cauterization";
                    break;
                }
                case "TriggerGasLeak":{
                    if(!gasLeaks.TryGetValue(id,out var gl))throw new ArgumentException("Unknown gas leak");
                    root.Child("transform")["position"]=gl.Script.Child("transform")["position"];
                    Run("GasLeakScript","Update",gl.Script);
                    note="Checked gas leak";
                    break;
                }
                case "LoadBarrel":{
                    if(!barrels.TryGetValue(id,out var b))throw new ArgumentException("Unknown barrel");
                    Press(b.Script,"BarrelScript",0);
                    note="Loaded barrel";
                    break;
                }
                case "CutRope":{
                    if(!cutRopes.TryGetValue(id,out var cr))throw new ArgumentException("Unknown rope");
                    Press(cr.Script,"CutRopeScript",0);
                    note="Cut rope";
                    break;
                }
                case "CrushStudent":{
                    if(!fallingObjects.TryGetValue(id,out var fo))throw new ArgumentException("Unknown falling object");
                    var st=(Slot)manager.ArrayOf("Students")[arg]!;
                    EnsureStudentEliminationFields(st);
                    fo.Script["PreviousVelocity"]=12f;fo.Script["Nonlethal"]=0;
                    var collision=new Slot{{"gameObject",st.Child("gameObject")}};
                    Run("FallingObjectScript","OnCollisionEnter",fo.Script,collision);
                    note="Falling object struck student "+arg;
                    break;
                }
                case "MechaCrush":{
                    if(!crushers.TryGetValue(id,out var cr))throw new ArgumentException("Unknown student crusher");
                    var st=(Slot)manager.ArrayOf("Students")[arg]!;
                    EnsureCorpse(arg);
                    st.Child("gameObject")["layer"]=9;
                    EnsureStudentEliminationFields(st);
                    cr.Script.Child("Mecha")["Speed"]=val>0?val:6f;
                    var col=new Slot{{"gameObject",st.Child("gameObject")},{"transform",st.Child("transform")}};
                    var prevSpawner=activeSpawner;
                    activeDismemberRagdoll=st.Child("Ragdoll");
                    activeSpawner=st.Child("Ragdoll").Child("BloodPoolSpawner");
                    try{Run("StudentCrusherScript","OnTriggerEnter",cr.Script,col);}
                    finally{activeDismemberRagdoll=null;activeSpawner=prevSpawner;}
                    note="Mecha crushed student "+arg;
                    break;
                }
                case "FanMurder":{
                    if(!fanCovers.TryGetValue(id,out var fc))throw new ArgumentException("Unknown fan cover");
                    var s=fc.Script;
                    if(s.Int("enabled")==0||s.Read("Rival")==null){note="Unavailable";break;}
                    var pos=At(s.Child("transform"));
                    root.Child("transform")["position"]=Values(pos);
                    if(s.Read("Rival") is Slot rv){
                        EnsureStudentEliminationFields(rv);
                        rv["Meeting"]=1;rv["DistanceToDestination"]=0f;
                    }
                    s.Child("NoteWindow")["MeetID"]=9;
                    Press(s,"FanCoverScript",0);
                    ((Slot)s.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=1f;
                    note="Started fan elimination";
                    break;
                }
                case "DrainPool":{
                    if(!drainPools.TryGetValue(id,out var dp))throw new ArgumentException("Unknown pool drain");
                    var s=dp.Script;
                    var rival=manager.ArrayOf("Students")[manager.Int("RivalID")] as Slot;
                    if(rival!=null){
                        EnsureStudentEliminationFields(rival);
                        rival.Child("CharacterAnimation").Child("f02_knifeHighSanityB_00")["length"]=2f;
                    }
                    s.Child("OsanaPoolEvent");
                    Press(s,"DrainPoolScript",0);
                    note="Draining pool";
                    break;
                }
                case "FountainDrown":{
                    if(!fountains.TryGetValue(id,out var f))throw new ArgumentException("Unknown fountain");
                    f.Script["Drowning"]=1;f.Script["Timer"]=0f;
                    Run("FountainScript","Update",f.Script);
                    note="Started fountain drowning";
                    break;
                }
                case "EmergencyShower":{
                    if(!emergencyShowers.TryGetValue(id,out var es))throw new ArgumentException("Unknown emergency shower");
                    Press(es.Script,"EmergencyShowerScript",0);
                    note="Used emergency shower";
                    break;
                }
                case "Tick":{
                    float rem=Math.Max(val>0?val:1f/30,1f/30);
                    while(rem>0.0001f){
                        float step=MathF.Min(rem,0.1f);
                        TickEliminations(step);
                        // Normal gameplay ticks the placed sign in Routines.
                        TickPoolSign(step);
                        rem-=step;
                    }
                    break;
                }
                default:throw new ArgumentException("Unknown elimination command: "+cmd);
            }
            return JsonSerializer.Serialize(EliminationView(note??notification));
        }finally{(delta,scale,fuel,key,disposalAction)=saved;}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolElimination(string cmd,int id,int arg,float val)=>live!.SchoolElimination(cmd,id,arg,val);
}
