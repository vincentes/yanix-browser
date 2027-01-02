using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    readonly Dictionary<int,Prop> chippers=[];
    readonly Dictionary<int,Prop> gardenHoles=[];
    readonly Dictionary<int,Prop> bodyLockers=[];
    readonly Dictionary<int,Prop> dumpsters=[];
    readonly Dictionary<int,Prop> dumpsterHandles=[];
    readonly Dictionary<int,Prop> fallCheckers=[];
    readonly Dictionary<int,Prop> rooftopDrops=[];
    readonly Dictionary<int,Prop> manholes=[];
    readonly Dictionary<int,Prop> ironMaidens=[];
    readonly Dictionary<int,Prop> freezers=[];
    readonly Dictionary<int,Prop> tarps=[];
    readonly List<Slot> spawnedBodyParts=[];
    bool disposalAction;
    Slot? activeDismemberRagdoll;

    bool IsDisposalPrefab(Slot fx){
        if(activeDismemberRagdoll is Slot rag&&rag.ArrayOf("BodyParts").Contains(fx))return true;
        if(manholes.Values.Any(m=>m.Script.Read("BigSewerWaterSplash")==fx))return true;
        if(ironMaidens.Values.Any(m=>m.Script.Read("AlarmDisc")==fx))return true;
        if(pupils.Any(p=>p.Read("AlarmDisc")==fx))return true;
        return false;
    }

    Slot SpawnDisposalObject(Slot fx,Slot? pos,Slot? rot){
        if(ironMaidens.Values.Any(m=>m.Script.Read("AlarmDisc")==fx)||pupils.Any(p=>p.Read("AlarmDisc")==fx)){
            var disc=nav!=null&&pos!=null?QueueActionAlarm(pos):(Slot)SpawnDisplay(fx,pos,rot)!;
            disc.Child("AlarmDiscScript");
            return disc;
        }
        var created=(Slot)SpawnDisplay(fx,pos,rot)!;
        if(activeDismemberRagdoll is Slot rag){
            var parts=rag.ArrayOf("BodyParts");
            int idx=Array.IndexOf(parts,fx);
            if(idx>=0){
                var tr=created.Child("transform");
                var p=PreparePrompt(new Slot());
                p["Yandere"]=root;p["enabled"]=1;
                var bp=created.Child("BodyPartScript");
                bp["StudentID"]=rag.Int("StudentID");
                bp["Type"]=idx+1;
                bp["gameObject"]=created;bp["transform"]=tr;
                var pick=created.Child("PickUpScript");
                pick["BodyPart"]=bp;
                pick["ConcealedBodyPart"]=1;
                pick["Evidence"]=1;
                pick["BodyPartScript"]=bp;
                BindCleanupPickup(pick,created,tr,p,0f,$"BodyPart_{rag.Int("StudentID")}_{idx}");
                spawnedBodyParts.Add(pick);
            }
        }
        return created;
    }

    void PrepareDisposal(){
        chippers.Clear();gardenHoles.Clear();bodyLockers.Clear();dumpsters.Clear();
        dumpsterHandles.Clear();fallCheckers.Clear();rooftopDrops.Clear();
        manholes.Clear();ironMaidens.Clear();freezers.Clear();tarps.Clear();
        spawnedBodyParts.Clear();
        disposalAction=false;
        activeDismemberRagdoll=null;

        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        var savedFuel=fuel;
        try{
            fuel=2500000;
            // Ensure Yandere digging/dumping helper objects exist.
            var shovel=root.Child("FloatingShovel");
            var shovelAnim=shovel.Child("Animation");
            shovelAnim.Child("Dig")["length"]=6.5f;
            shovelAnim.Child("Bury")["length"]=6f;
            root.Child("DigSpot")["position"]=Vec(0,0,0);
            root.Child("DigSpot")["eulerAngles"]=Vec(0,0,0);
            root.Child("RPGCamera").Child("transform");
            root.Child("Character")["Animation"]=root.Child("CharacterAnimation");
            var ca=root.Child("CharacterAnimation");
            ca.Child("f02_shovelDig_00")["length"]=6.5f;
            ca.Child("f02_shovelBury_00")["length"]=6f;
            ca.Child("f02_carryDisposeA_00")["length"]=5.5f;
            ca.Child("f02_pushIntoIronMaiden_00_A")["length"]=4f;
            root.Child("MainCamera").Child("transform")["position"]=Vec(0,1.5f,-75);
            root.Child("Zoom");
            root.Child("LimbParent");
            police.Child("GarbageParent");

            foreach(var entry in locations.EnumerateObject()){
                var meta=entry.Value;
                bool active=meta.GetProperty("active").GetBoolean();
                string kind=meta.GetProperty("type").GetString()!;
                if(kind=="WoodChipperScript"&&SchoolData.TryGetProperty("handling",out var settings)&&
                    settings.GetProperty("stations").TryGetProperty(entry.Name,out var row)&&row.TryGetProperty("classic",out var era))
                    active=manager.Int("Eighties")==era.GetInt32();
                if(!active)continue;
                if(kind is not ("WoodChipperScript" or "GardenHoleScript" or "BodyHidingLockerScript"
                    or "DumpsterLidScript" or "DumpsterHandleScript" or "FallCheckerScript"
                    or "RooftopCorpseDisposalScript" or "ManholeScript" or "IronMaidenScript"
                    or "FreezerKillScript" or "TarpScript" or "MechaScript"))continue;

                int id=int.Parse(entry.Name);
                string label=meta.GetProperty("name").GetString()!;
                long tid=meta.GetProperty("tid").GetInt64();
                var pose=meta.GetProperty("at");
                float yaw=pose[3].GetSingle();
                var worldPos=Vec(pose[0].GetSingle(),pose[1].GetSingle(),pose[2].GetSingle());
                var s=Node(0,id);
                var t=Node(0,tid);
                var go=s.Child("m_GameObject");
                t["position"]=worldPos;
                t["rotation"]=Rotation(yaw);
                t["localScale"]=Vec(1,1,1);
                t["gameObject"]=s["gameObject"]=go;
                go["active"]=1;go["name"]=label;go["transform"]=s["transform"]=t;go[kind]=s;

                if(kind=="WoodChipperScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                    var bp=PreparePrompt(s.Child("BucketPrompt"));
                    bp["Yandere"]=root;bp["enabled"]=1;
                    s["enabled"]=1;
                    s.Child("BloodSpray").Child("AudioSource");
                    s.Child("BloodSpray").Child("ParticleSystemRenderer").Child("material");
                    s.Child("BucketPoint")["position"]=worldPos;
                    s.Child("DumpPoint")["position"]=worldPos;
                    s.Child("DumpPoint")["rotation"]=Rotation(yaw);
                    s.Child("Slab")["localPosition"]=Vec(0,0,0);
                    var lid=s.Child("Lid");lid["transform"]=lid;lid["localEulerAngles"]=Vec(0,0,0);
                    s.Child("TimeLabel");
                    s.Child("Panel")["active"]=0;
                    s.Child("Circle");
                    s.Child("MyAudio");
                    if(s.ArrayOf("VictimList").Length<101)s["VictimList"]=new object?[101];
                    if(s.ArrayOf("LimbList").Length<101)s["LimbList"]=new object?[101];
                    Run("WoodChipperScript","Start",s);
                    chippers[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="GardenHoleScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=s["Yandere"]=root;p["enabled"]=1;
                    s["enabled"]=1;
                    s.Child("MyCollider")["gameObject"]=go;
                    s.Child("MyMesh");
                    s.Child("Carrots")["active"]=1;
                    s.Child("Pile")["active"]=0;
                    Run("GardenHoleScript","Start",s);
                    gardenHoles[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="BodyHidingLockerScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["StudentManager"]=manager;
                    s["enabled"]=1;
                    var door=s.Child("Door");door["transform"]=door;door["localEulerAngles"]=Vec(0,0,0);
                    var o=s.Child("Outline");o.Child("h");
                    bodyLockers[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="DumpsterLidScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["enabled"]=1;
                    s.Child("SlideLocation")["position"]=worldPos;
                    s.Child("SlideLocation")["eulerAngles"]=Vec(0,0,0);
                    s.Child("GarbageDebris")["localPosition"]=Vec(0,0,0);
                    s.Child("Hinge")["localEulerAngles"]=Vec(0,0,0);
                    s.Child("FallChecker")["active"]=0;
                    s.Child("GarbageBag")["active"]=1;
                    var drags=s.ArrayOf("DragPrompts");
                    if(drags.Length<2){drags=new object?[2];s["DragPrompts"]=drags;}
                    for(int i=0;i<drags.Length;i++)drags[i]??=PreparePrompt(new Slot());
                    Run("DumpsterLidScript","Start",s);
                    dumpsters[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="DumpsterHandleScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["enabled"]=1;
                    s["PromptBar"]=items["PromptBarScript"];
                    s.Child("GrabSpot")["position"]=worldPos;
                    s.Child("GrabSpot")["rotation"]=Rotation(yaw);
                    s.Child("Panel")["active"]=0;
                    Run("DumpsterHandleScript","Start",s);
                    dumpsterHandles[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="FallCheckerScript"){
                    s["enabled"]=1;
                    s.Child("MyCollider")["gameObject"]=go;
                    s.Child("AudioSource");
                    fallCheckers[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="RooftopCorpseDisposalScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=s["Yandere"]=root;p["enabled"]=0;
                    s["enabled"]=1;
                    var col=s.Child("MyCollider");
                    var b=col.Child("bounds");
                    b["lower"]=Vec(worldPos.Num("x")-2f,worldPos.Num("y")-1.5f,worldPos.Num("z")-2f);
                    b["upper"]=Vec(worldPos.Num("x")+2f,worldPos.Num("y")+2.5f,worldPos.Num("z")+2f);
                    var drop=s.Child("DropSpot");
                    drop["position"]=worldPos;drop["forward"]=Vec(0,0,1);
                    Run("RooftopCorpseDisposalScript","Start",s);
                    rooftopDrops[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="ManholeScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["enabled"]=1;
                    s.Child("BigSewerWaterSplash");
                    s.Child("SewerCamera")["active"]=0;
                    if(s.ArrayOf("VictimList").Length<101)s["VictimList"]=new object?[101];
                    if(s.ArrayOf("LimbList").Length<101)s["LimbList"]=new object?[101];
                    manholes[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="IronMaidenScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["StudentManager"]=manager;
                    s["enabled"]=1;
                    s.Child("KeepInsideCollider")["active"]=0;
                    s.Child("ExteriorColliders")["active"]=1;
                    s.Child("InteriorColliders")["active"]=1;
                    s.Child("AlarmDisc");
                    s.Child("BloodParent");
                    s.Child("YandereSpot")["position"]=worldPos;
                    s.Child("YandereSpot")["rotation"]=Rotation(yaw);
                    s.Child("VictimSpot")["position"]=worldPos;
                    s.Child("MyAudio");
                    s.Child("CleanUpDarkness")["mColor"]=new Slot{{"r",0f},{"g",0f},{"b",0f},{"a",0f}};
                    var bloodArr=s.ArrayOf("Blood");
                    if(bloodArr.Length<3){bloodArr=new object?[3];s["Blood"]=bloodArr;}
                    for(int i=0;i<3;i++){
                        var bg=bloodArr[i] as Slot??new Slot();
                        bg["active"]=0;bg.Child("transform");bg.Child("Renderer");
                        bloodArr[i]=bg;
                    }
                    var doorArr=s.ArrayOf("Door");
                    if(doorArr.Length<2){doorArr=new object?[2];s["Door"]=doorArr;}
                    for(int i=0;i<2;i++){
                        var d=doorArr[i] as Slot??new Slot();
                        d["transform"]=d;d["localEulerAngles"]=Vec(0,0,0);
                        doorArr[i]=d;
                    }
                    s["Rotation"]=new object[]{-45f,45f};
                    Run("IronMaidenScript","Start",s);
                    ironMaidens[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="FreezerKillScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["StudentManager"]=manager;
                    s["enabled"]=1;
                    var fcol=s.Child("FreezerRoomCollider").Child("bounds");
                    fcol["lower"]=Vec(worldPos.Num("x")-2f,worldPos.Num("y")-1f,worldPos.Num("z")-2f);
                    fcol["upper"]=Vec(worldPos.Num("x")+2f,worldPos.Num("y")+3f,worldPos.Num("z")+2f);
                    s.Child("ControlPanelAnim").Child("freezerMurderPanel");
                    var frost=s.ArrayOf("FrostOverlay");
                    if(frost.Length<3){frost=new object?[3];s["FrostOverlay"]=frost;}
                    for(int i=0;i<3;i++){
                        var r=frost[i] as Slot??new Slot();
                        r["materials"]=new object[]{new Slot(),new Slot()};
                        frost[i]=r;
                    }
                    s.Child("RoomBlocker")["active"]=0;
                    s.Child("YandereSpot")["position"]=worldPos;
                    s.Child("YandereSpot")["rotation"]=Rotation(yaw);
                    var vspot=s.Child("VictimSpot");vspot["transform"]=vspot;vspot["position"]=worldPos;
                    var fdoor=s.Child("Door");fdoor["transform"]=fdoor;fdoor["localPosition"]=Vec(0,0,0);
                    s.Child("MyAudio");
                    s.Child("Fog");
                    Run("FreezerKillScript","Start",s);
                    freezers[id]=new Prop(id,kind,label,tid,s);
                }else if(kind=="TarpScript"){
                    var p=PreparePrompt(s.Child("Prompt"));
                    p["Yandere"]=root;p["enabled"]=1;
                    s["enabled"]=1;
                    var mecha=s.Child("Mecha");
                    mecha["enabled"]=0;
                    PreparePrompt(mecha.Child("Prompt"))["enabled"]=0;
                    Run("TarpScript","Start",s);
                    tarps[id]=new Prop(id,kind,label,tid,s);
                }
            }
            // Link DumpsterHandles and FallChecker to DumpsterLidScript transform.
            foreach(var h in dumpsterHandles.Values){
                if(h.Script.Read("DumpsterLid") is Slot dl){
                    h.Script.Child("transform")["parent"]=dl.Child("transform");
                }
            }
            foreach(var fc in fallCheckers.Values){
                if(fc.Script.Read("Dumpster") is Slot dl){
                    dl["FallChecker"]=fc.Script.Child("gameObject");
                }
            }
        }finally{fuel=savedFuel;}
    }

    Slot EnsureCorpse(int studentId){
        var students=manager.ArrayOf("Students");
        if(studentId<2||studentId>=students.Length||students[studentId] is not Slot st)
            throw new ArgumentException("Unknown student "+studentId);
        var rag=st.Child("Ragdoll");
        var stGo=st.Child("gameObject");
        var stTr=st.Child("transform");
        stGo["layer"]=11;stGo["active"]=1;stGo["RagdollScript"]=rag;stGo["StudentScript"]=st;
        stTr["gameObject"]=stGo;stTr["transform"]=stTr;
        rag["gameObject"]=stGo;rag["transform"]=stTr;
        rag["Student"]=st;rag["StudentID"]=studentId;rag["Police"]=police;rag["Yandere"]=root;
        rag["Male"]=st.Int("Male");
        rag["CharacterAnimation"]=st.Child("CharacterAnimation");
        rag["StudentScript"]=st;rag["RagdollScript"]=rag;
        var rp=PreparePrompt(rag.Child("Prompt"));
        rp["Yandere"]=root;rp["transform"]=stTr;rp.Child("MyCollider")["enabled"]=1;
        rag.Child("BloodPoolSpawner")["enabled"]=1;
        rag.Child("BloodSpawnerCollider")["enabled"]=1;
        rag.Child("Head").Child("transform")["localScale"]=Vec(1,1,1);
        var rbs=rag.Read("AllRigidbodies") as object?[];
        if(rbs==null||rbs.Length<1){
            rbs=new object?[12];
            for(int i=0;i<12;i++){
                var rb=new Slot{{"useGravity",1},{"isKinematic",0}};
                rb.Child("gameObject");rb.Child("transform");
                rbs[i]=rb;
            }
            rag["AllRigidbodies"]=rbs;
        }
        var cols=rag.Read("AllColliders") as object?[];
        if(cols==null||cols.Length<12){
            cols=new object?[12];
            for(int i=0;i<12;i++){
                var c=new Slot{{"enabled",1},{"gameObject",stGo},{"transform",stTr}};
                cols[i]=c;
            }
            rag["AllColliders"]=cols;
        }
        if(rag.Read("BodyParts") is not object?[] bpArr||bpArr.Length<6){
            var bp=new object?[6];
            for(int i=0;i<6;i++)bp[i]=new Slot{{"name",$"BodyPartPrefab_{i}"}};
            rag["BodyParts"]=bp;
        }
        if(rag.Read("SpawnPoints") is not object?[] spArr||spArr.Length<6){
            var sp=new object?[6];
            for(int i=0;i<6;i++)sp[i]=new Slot{{"position",stTr.Child("position")},{"eulerAngles",Vec(0,0,0)}};
            rag["SpawnPoints"]=sp;
        }
        var hips=st.Child("Hips");
        hips["transform"]=hips;
        if(hips.Read("position")==null)hips["position"]=stTr.Child("position");
        st.Child("LiquidProjector");
        st.Child("FrostProjector").Child("material");
        st.Child("FollowCountdown").Child("gameObject");
        st.Child("MyRenderer");
        st.Child("MyController");
        st.Child("SmartPhone");
        st.Child("Hearts");
        st.Child("AlarmDisc");
        if(st.Read("FireEmitters") is not object?[])st["FireEmitters"]=Array.Empty<object?>();
        var cos=st.Child("Cosmetic");
        if(cos.Read("Roses") is not object?[])cos["Roses"]=Array.Empty<object?>();
        if(cos.Read("Rings") is not object?[])cos["Rings"]=Array.Empty<object?>();
        int hs=cos.Int("Hairstyle"),acc=cos.Int("Accessory"),clubId=st.Int("Club");
        if(cos.Read("MaleHair") is not object?[] mhArr||mhArr.Length<=hs){
            var mh=new object?[Math.Max(hs+1,2)];
            for(int i=0;i<mh.Length;i++){var h=new Slot{{"active",1}};var ht=h.Child("transform");ht["transform"]=ht;ht["localScale"]=Vec(1,1,1);mh[i]=h;}
            cos["MaleHair"]=mh;
        }
        if(cos.Read("FemaleHair") is not object?[] fhArr||fhArr.Length<=hs){
            var fh=new object?[Math.Max(hs+1,2)];
            for(int i=0;i<fh.Length;i++){var h=new Slot{{"active",1}};var ht=h.Child("transform");ht["transform"]=ht;ht["localScale"]=Vec(1,1,1);fh[i]=h;}
            cos["FemaleHair"]=fh;
        }
        if(cos.Read("FemaleAccessories") is not object?[] fa||fa.Length<=acc)cos["FemaleAccessories"]=new object?[Math.Max(acc+1,12)];
        if(cos.Read("MaleAccessories") is not object?[] ma||ma.Length<=acc)cos["MaleAccessories"]=new object?[Math.Max(acc+1,12)];
        if(cos.Read("TeacherAccessories") is not object?[] ta||ta.Length<=acc)cos["TeacherAccessories"]=new object?[Math.Max(acc+1,12)];
        if(cos.Read("ClubAccessories") is not object?[] caArr||caArr.Length<=clubId)cos["ClubAccessories"]=new object?[Math.Max(clubId+1,20)];
        if(cos.Read("Eyewear") is not object?[] ew||ew.Length<10)cos["Eyewear"]=new object?[10];
        if(cos.Read("RightStockings") is not object?[])cos["RightStockings"]=new object?[10];
        if(cos.Read("LeftStockings") is not object?[])cos["LeftStockings"]=new object?[10];
        if(st.Int("Alive")!=0){
            st["Alive"]=0;st["Dying"]=0;st["Ragdoll"]=rag;
            police["Corpses"]=police.Int("Corpses")+1;
        }
        if(people.TryGetValue(studentId,out var resident))StartBlood(resident);
        var spawner=rag.Child("BloodPoolSpawner");
        if(spawner.Read("Positions") is not object?[])spawner["Positions"]=new object?[]{Vec(0,0,0),Vec(0.5f,0,0),Vec(-0.5f,0,0),Vec(0,0,0.5f),Vec(0,0,-0.5f)};
        spawner["BloodParent"]=BloodFloor;
        spawner["Hips"]=hips;
        if(spawner.Read("BloodPool")==null)spawner["BloodPool"]=new Slot();
        return rag;
    }

    // A station decrements Corpses without moving the remaining entries.
    // The next incident appends at that index, so keep live entries together
    // even when an earlier victim was cleared ahead of a later one.
    void CompactEvidenceList(){
        int count=police.Int("Corpses");
        if(dayEnded||police.Read("CorpseList") is not object?[] list||(uint)count>=(uint)list.Length||list[count]==null)return;
        int kept=0,drowned=0;
        foreach(var row in list){
            if(row is not Slot body||body.Int("Disposed")!=0||body.Int("Dismembered")!=0)continue;
            int student=body.Int("StudentID");
            if(student>0&&dumpsters.Values.Any(d=>d.Script.Int("StudentToGoMissing")==student))continue;
            list[kept++]=body;
            if(body.Int("Drowned")!=0)drowned++;
        }
        Array.Clear(list,kept,list.Length-kept);
        if(kept==count)police["DrownVictims"]=Math.Clamp(police.Int("DrownVictims"),0,drowned);
    }

    void TickDisposal(float dt){
        if(dt<=0)return;
        var saved=(delta,scale,fuel,disposalAction);
        try{
            delta=dt;scale=1;fuel=1200000;disposalAction=true;
            foreach(var c in chippers.Values){
                var s=c.Script;
                // A school update does not run the cutscene playback clock.
                // Allow the door stroke to finish before testing isPlaying
                // for the acid splash in UpdateMovement.
                var audio=s.Child("MyAudio");
                if(audio.Int("isPlaying")!=0&&audio.Read("clip") is Slot clip&&clip.Num("length")>0){
                    audio["time"]=audio.Num("time")+dt;
                    if(audio.Num("time")>=clip.Num("length"))audio["isPlaying"]=0;
                }
                if(s.Int("Animate")!=0||s.Int("Shredding")!=0||s.Num("BurnTimer")>0||(s.Int("Occupied")!=0&&s.Int("VictimID")>0&&(s.Int("Acid")!=0||s.Int("Kiln")!=0))){
                    Run("WoodChipperScript","Update",s);
                }
            }
            foreach(var l in bodyLockers.Values){
                var s=l.Script;
                bool moving=s.Int("Locker")!=0?s.Num("Rotation")!=0f:
                    s.Int("Freezer")!=0?s.Num("Rotation")<0f:
                    s.Num("Rotation")!=-90f;
                if(moving)RunStation(l);
            }
            foreach(var d in dumpsters.Values){
                var s=d.Script;
                if(s.Int("Open")!=0||s.Num("Rotation")<-0.001f||s.Int("Slide")!=0||s.Int("Fill")!=0){
                    Run("DumpsterLidScript","Update",s);
                }
            }
            foreach(var fc in fallCheckers.Values){
                if(fc.Script.Read("Ragdoll")!=null)Run("FallCheckerScript","Update",fc.Script);
            }
            foreach(var m in manholes.Values){
                var s=m.Script;
                if(s.Num("AnimateTimer")>0||s.Num("SewerTimer")>0)Run("ManholeScript","Update",s);
            }
            foreach(var im in ironMaidens.Values){
                var s=im.Script;
                if(s.Int("ShovePhase")>0||s.Int("Open")!=0||s.Int("FadeOut")!=0||s.Int("FadeIn")!=0){
                    if(s.Int("ShovePhase")==4){
                        var a=root.Child("CharacterAnimation").Child("f02_pushIntoIronMaiden_00_A");
                        a["time"]=a.Num("time")+dt;
                    }
                    Run("IronMaidenScript","Update",s);
                }
            }
            foreach(var f in freezers.Values){
                var s=f.Script;
                if(s.Int("ShovePhase")>0||s.Int("Open")!=0){
                    Run("FreezerKillScript","Update",s);
                }
            }
            foreach(var tp in tarps.Values){
                if(tp.Script.Int("Unwrap")!=0)Run("TarpScript","Update",tp.Script);
            }
            foreach(var fac in facilities.Values){
                if(fac.Type=="IncineratorScript"){
                    var inc=fac.Script;
                    if(inc.Int("Animate")!=0||inc.Num("Timer")>0||inc.Num("OpenTimer")>0)
                        Run("IncineratorScript","Update",inc);
                }
            }
            CompactEvidenceList();
            TickEliminations(dt);
            TickKidnapping(dt);
            TickSocialFrame(dt);
            TickStealthThreats(dt);
        }finally{(delta,scale,fuel,disposalAction)=saved;}
    }

    object DisposalView(string? note=null)=>new{
        note,
        corpses=police.Int("Corpses"),
        hiddenCorpses=police.Int("HiddenCorpses"),
        bodyParts=police.Int("BodyParts"),
        murderWeapons=police.Int("MurderWeapons"),
        bloodyWeapons=police.Int("BloodyWeapons"),
        bloodyClothing=police.Int("BloodyClothing"),
        carrying=root.Int("Carrying")!=0,
        dragging=root.Int("Dragging")!=0,
        spawnedParts=spawnedBodyParts.Count(p=>p.Child("gameObject").Int("destroyed")==0),
        chippers=chippers.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            acid=p.Script.Int("Acid")!=0,kiln=p.Script.Int("Kiln")!=0,
            occupied=p.Script.Int("Occupied")!=0,shredding=p.Script.Int("Shredding")!=0,
            burnTimer=p.Script.Num("BurnTimer"),victims=p.Script.Int("Victims"),
            limbs=p.Script.Int("Limbs"),hasBucket=p.Script.Read("Bucket")!=null
        }),
        holes=gardenHoles.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            dug=p.Script.Int("Dug")!=0,bury=p.Script.Int("Bury")!=0,
            victimId=p.Script.Int("VictimID"),enabled=p.Script.Int("enabled")!=0
        }),
        lockers=bodyLockers.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            kind=p.Script.Int("Freezer")!=0?"freezer":p.Script.Int("Coffin")!=0?"coffin":p.Script.Int("Chest")!=0?"chest":"locker",
            occupied=p.Script.Read("Corpse")!=null,
            studentId=p.Script.Int("StudentID"),
            rotation=p.Script.Num("Rotation")
        }),
        dumpsters=dumpsters.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            open=p.Script.Int("Open")!=0,slide=p.Script.Int("Slide")!=0,
            fill=p.Script.Int("Fill")!=0,hasCorpse=p.Script.Read("Corpse")!=null,
            missing=p.Script.Int("StudentToGoMissing")
        }),
        handles=dumpsterHandles.Values.Select(p=>new{id=p.Key,name=p.Name,grabbed=p.Script.Int("Grabbed")!=0}),
        rooftops=rooftopDrops.Values.Select(p=>new{id=p.Key,name=p.Name,at=PropXYZ(p.Script)}),
        manholes=manholes.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            open=p.Script.Int("Open")!=0,sewerTimer=p.Script.Num("SewerTimer"),
            victims=p.Script.Int("Victims"),limbs=p.Script.Int("Limbs")
        }),
        ironMaidens=ironMaidens.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            shut=p.Script.Int("Shut")!=0,open=p.Script.Int("Open")!=0,
            bloody=p.Script.Int("Bloody")!=0,phase=p.Script.Int("ShovePhase"),
            hasCorpse=p.Script.Read("Corpse")!=null
        }),
        freezers=freezers.Values.Select(p=>new{
            id=p.Key,name=p.Name,at=PropXYZ(p.Script),
            shut=p.Script.Int("Shut")!=0,open=p.Script.Int("Open")!=0,
            phase=p.Script.Int("ShovePhase"),alpha=p.Script.Num("Alpha"),
            killedRival=p.Script.Int("KilledRival")!=0
        }),
        tarps=tarps.Values.Select(p=>new{
            id=p.Key,name=p.Name,unwrap=p.Script.Int("Unwrap")!=0,
            mechaEnabled=p.Script.Child("Mecha").Int("enabled")!=0
        })
    };

    public string SchoolDisposal(string cmd,int id=0,int arg=0,float dt=1f/30){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var saved=(delta,scale,fuel,key,horizontal,disposalAction,activeDismemberRagdoll);
        try{
            delta=Math.Clamp(dt>0?dt:1f/30,1f/120,0.1f);scale=1;fuel=2500000;key="";horizontal=0;
            disposalAction=true;notification=null;
            string? note=null;

            switch(cmd){
                case "List":break;
                case "Carry":{
                    var rag=EnsureCorpse(id);
                    root["Carrying"]=1;root["Dragging"]=0;
                    root["Ragdoll"]=rag.Child("gameObject");
                    root["CurrentRagdoll"]=rag;
                    note="Carrying student "+id;
                    break;
                }
                case "Drag":{
                    var rag=EnsureCorpse(id);
                    root["Carrying"]=0;root["Dragging"]=1;
                    root["Ragdoll"]=rag.Child("gameObject");
                    root["CurrentRagdoll"]=rag;
                    note="Dragging student "+id;
                    break;
                }
                case "Release":{
                    root["Carrying"]=0;root["Dragging"]=0;
                    root["Ragdoll"]=null;root["CurrentRagdoll"]=null;
                    note="Released corpse";
                    break;
                }
                case "Dismember":{
                    var rag=EnsureCorpse(id);
                    var prevSpawner=activeSpawner;
                    activeDismemberRagdoll=rag;
                    activeSpawner=rag.Child("BloodPoolSpawner");
                    try{Run("RagdollScript","Dismember",rag);}
                    finally{activeDismemberRagdoll=null;activeSpawner=prevSpawner;}
                    note="Dismembered student "+id;
                    break;
                }
                case "TakeBodyPart":{
                    var part=spawnedBodyParts.FirstOrDefault(p=>p.Child("gameObject").Int("destroyed")==0&&
                        (id==0||p.Child("BodyPart").Int("StudentID")==id));
                    if(part==null)throw new ArgumentException("No body part available");
                    if(root.Read("PickUp") is Slot prior&&prior!=part)Run("PickUpScript","Drop",prior);
                    Run("PickUpScript","BePickedUp",part);
                    Run("PickUpScript","LateUpdate",part);
                    note="Picked up body part";
                    break;
                }
                case "PlaceBucket":{
                    if(!chippers.TryGetValue(id,out var c))throw new ArgumentException("Unknown chipper");
                    var bp=c.Script.Child("BucketPrompt");
                    bp["InView"]=1;bp["Hidden"]=0;bp["DistanceSqr"]=0.3f;
                    ((Slot)bp.ArrayOf("Circle")[0]!)["fillAmount"]=0f;
                    Run("WoodChipperScript","Update",c.Script);
                    note="Placed bucket under woodchipper";
                    break;
                }
                case "DumpChipper":{
                    if(!chippers.TryGetValue(id,out var c))throw new ArgumentException("Unknown chipper");
                    var s=c.Script;
                    var dumpedRag=(root.Read("CurrentRagdoll") as Slot)??(root.Read("Ragdoll") as Slot)?.Read("RagdollScript") as Slot;
                    Press(s,"WoodChipperScript",3);
                    if(root.Int("Chipping")!=0){
                        var anim=root.Child("CharacterAnimation").Child("f02_carryDisposeA_00");
                        anim["length"]=5.5f;anim["time"]=0f;root["DumpTimer"]=0f;
                        for(int i=0;i<140&&root.Int("Chipping")!=0;i++){
                            delta=0.1f;
                            if(root.Num("DumpTimer")>1f)anim["time"]=anim.Num("time")+0.1f;
                            PlayerAction("Chipping");
                            Run("WoodChipperScript","Update",s);
                        }
                        if(dumpedRag!=null){
                            if(dumpedRag.Int("Concealed")!=0){
                                s["HiddenCorpses"]=s.Int("HiddenCorpses")+1;
                                dumpedRag["InsideWoodchipper"]=1;
                            }
                            s["VictimID"]=dumpedRag.Int("StudentID");
                            if(s.Int("Kiln")==0){
                                Run("RagdollScript","Remove",dumpedRag);
                                dumpedRag["enabled"]=0;
                            }
                        }
                        if(s.Int("Acid")!=0){
                            Run("WoodChipperScript","Update",s);
                        }
                    }
                    note="Dumped corpse into "+c.Name;
                    break;
                }
                case "ActivateChipper":{
                    if(!chippers.TryGetValue(id,out var c))throw new ArgumentException("Unknown chipper");
                    Press(c.Script,"WoodChipperScript",0);
                    ((Slot)c.Script.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=1f;
                    note="Activated "+c.Name;
                    break;
                }
                case "Dissolve":{
                    if(!chippers.TryGetValue(id,out var c))throw new ArgumentException("Unknown acid vat");
                    Press(c.Script,"WoodChipperScript",1);
                    note="Dissolved evidence in "+c.Name;
                    break;
                }
                case "DigHole":{
                    if(!gardenHoles.TryGetValue(id,out var h))throw new ArgumentException("Unknown garden hole");
                    var s=h.Script;
                    Press(s,"GardenHoleScript",0);
                    if(root.Int("Digging")!=0){
                        var anim=root.Child("CharacterAnimation").Child("f02_shovelDig_00");
                        for(int i=0;i<80&&root.Int("Digging")!=0;i++){
                            delta=0.1f;anim["time"]=anim.Num("time")+0.1f;
                            PlayerAction("Digging");
                        }
                    }else if(root.Int("Burying")!=0){
                        var anim=root.Child("CharacterAnimation").Child("f02_shovelBury_00");
                        for(int i=0;i<80&&root.Int("Burying")!=0;i++){
                            delta=0.1f;anim["time"]=anim.Num("time")+0.1f;
                            PlayerAction("Burying");
                        }
                    }
                    note=s.Int("Dug")!=0?"Dug hole":"Filled hole";
                    break;
                }
                case "DropInHole":{
                    if(!gardenHoles.TryGetValue(id,out var h))throw new ArgumentException("Unknown garden hole");
                    var rag=EnsureCorpse(arg);
                    root["Carrying"]=0;root["Dragging"]=0;root["Ragdoll"]=null;root["CurrentRagdoll"]=null;
                    rag.Child("transform")["position"]=h.Script.Child("transform")["position"];
                    var col=rag.ArrayOf("AllColliders")[0] as Slot??new Slot{{"gameObject",rag.Child("gameObject")},{"transform",rag.Child("transform")}};
                    Run("GardenHoleScript","OnTriggerEnter",h.Script,col);
                    note="Placed corpse in hole";
                    break;
                }
                case "HideLocker":{
                    if(!bodyLockers.TryGetValue(id,out var l))throw new ArgumentException("Unknown body locker");
                    Press(l.Script,"BodyHidingLockerScript",0);
                    note="Used "+l.Name;
                    break;
                }
                case "ToggleDumpster":{
                    if(!dumpsters.TryGetValue(id,out var d))throw new ArgumentException("Unknown dumpster");
                    Press(d.Script,"DumpsterLidScript",0);
                    note=d.Script.Int("Open")!=0?"Opened dumpster":"Closed dumpster";
                    break;
                }
                case "SlideDumpster":{
                    if(!dumpsterHandles.TryGetValue(id,out var h))throw new ArgumentException("Unknown dumpster handle");
                    var s=h.Script;
                    Press(s,"DumpsterHandleScript",3);
                    horizontal=arg>=0?1f:-1f;
                    float rem=Math.Max(dt,0.2f);
                    while(rem>0.001f){
                        delta=MathF.Min(rem,0.1f);
                        Run("DumpsterHandleScript","Update",s);
                        rem-=delta;
                    }
                    horizontal=0;key="B";
                    Run("DumpsterHandleScript","Update",s);
                    key="";
                    note="Slid dumpster";
                    break;
                }
                case "RooftopDrop":{
                    if(!rooftopDrops.TryGetValue(id,out var r))throw new ArgumentException("Unknown rooftop spot");
                    var s=r.Script;
                    var spotPos=At(s.Child("transform"));
                    root.Child("transform")["position"]=Values(spotPos);
                    var rag=(root.Read("CurrentRagdoll") as Slot)??(root.Read("Ragdoll") as Slot)?.Read("RagdollScript") as Slot;
                    Run("RooftopCorpseDisposalScript","Update",s);
                    Press(s,"RooftopCorpseDisposalScript",0);
                    if(root.Int("Dropping")!=0&&rag!=null){
                        root["Dropping"]=0;root["Carrying"]=0;root["CanMove"]=1;
                        root["Ragdoll"]=null;root["CurrentRagdoll"]=null;
                        if(dumpsters.Values.FirstOrDefault() is Prop d&&d.Script.Int("Open")!=0&&fallCheckers.Values.FirstOrDefault() is Prop fc){
                            var col=rag.ArrayOf("AllColliders")[0] as Slot??new Slot{{"gameObject",rag.Child("gameObject")},{"transform",rag.Child("transform")}};
                            Run("FallCheckerScript","OnTriggerEnter",fc.Script,col);
                            rag.Child("Prompt").Child("transform")["localPosition"]=Vec(0,-11f,0);
                            Run("FallCheckerScript","Update",fc.Script);
                        }
                    }
                    note="Dropped corpse from rooftop";
                    break;
                }
                case "FillDumpster":{
                    if(!dumpsters.TryGetValue(id,out var d))throw new ArgumentException("Unknown dumpster");
                    Press(d.Script,"DumpsterLidScript",3);
                    note="Filled dumpster";
                    break;
                }
                case "OpenManhole":{
                    if(!manholes.TryGetValue(id,out var m))throw new ArgumentException("Unknown manhole");
                    Press(m.Script,"ManholeScript",0);
                    note=m.Script.Int("Open")!=0?"Opened manhole":"Need crowbar or manhole tool";
                    break;
                }
                case "DumpManhole":{
                    if(!manholes.TryGetValue(id,out var m))throw new ArgumentException("Unknown manhole");
                    Press(m.Script,"ManholeScript",0);
                    note="Dumped into manhole";
                    break;
                }
                case "Incinerate":{
                    var incProp=id!=0&&facilities.TryGetValue(id,out var f)?f:facilities.Values.First(x=>x.Type=="IncineratorScript");
                    var inc=incProp.Script;
                    if(arg==0){
                        Press(inc,"IncineratorScript",0);
                        note="Started incinerator";
                    }else{
                        Press(inc,"IncineratorScript",3);
                        if(root.Int("Dumping")!=0){
                            // Complete the corpse dump into the incinerator.
                            if(root.Read("Ragdoll") is Slot rgo&&rgo.Read("RagdollScript") is Slot rag){
                                Run("YandereScript","DumpRagdoll",root,1); // RagdollDumpType.Incinerator = 1
                                rag["InsideIncinerator"]=1;
                                inc["Corpses"]=inc.Int("Corpses")+1;
                                inc["Ready"]=1;
                                root["Dumping"]=0;root["Carrying"]=0;root["Dragging"]=0;
                                root["Ragdoll"]=null;root["CurrentRagdoll"]=null;root["CanMove"]=1;
                            }
                        }
                        note="Loaded incinerator";
                    }
                    break;
                }
                case "ShoveIronMaiden":{
                    if(!ironMaidens.TryGetValue(id,out var im))throw new ArgumentException("Unknown iron maiden");
                    var s=im.Script;
                    var pos=At(s.Child("transform"));
                    root.Child("transform")["position"]=Values(pos);
                    var st=(Slot)manager.ArrayOf("Students")[arg]!;
                    st.Child("transform")["position"]=Values(pos);
                    EnsureStudentTrapFields(st);
                    Press(s,"IronMaidenScript",2);
                    note="Shoved student into iron maiden";
                    break;
                }
                case "OpenIronMaiden":{
                    if(!ironMaidens.TryGetValue(id,out var im))throw new ArgumentException("Unknown iron maiden");
                    Press(im.Script,"IronMaidenScript",2);
                    note="Opened iron maiden";
                    break;
                }
                case "CleanIronMaiden":{
                    if(!ironMaidens.TryGetValue(id,out var im))throw new ArgumentException("Unknown iron maiden");
                    Press(im.Script,"IronMaidenScript",0);
                    ((Slot)im.Script.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=1f;
                    note="Cleaning iron maiden";
                    break;
                }
                case "ShoveFreezer":{
                    if(!freezers.TryGetValue(id,out var f))throw new ArgumentException("Unknown freezer");
                    var s=f.Script;
                    var pos=At(s.Child("transform"));
                    root.Child("transform")["position"]=Values(pos);
                    var st=(Slot)manager.ArrayOf("Students")[arg]!;
                    st.Child("transform")["position"]=Values(pos);
                    EnsureStudentTrapFields(st);
                    Press(s,"FreezerKillScript",2);
                    note="Shoved student into walk-in freezer";
                    break;
                }
                case "OpenFreezer":{
                    if(!freezers.TryGetValue(id,out var f))throw new ArgumentException("Unknown freezer");
                    Press(f.Script,"FreezerKillScript",2);
                    note="Opened walk-in freezer";
                    break;
                }
                case "UnwrapTarp":{
                    if(!tarps.TryGetValue(id,out var tp))throw new ArgumentException("Unknown tarp");
                    Press(tp.Script,"TarpScript",0);
                    note="Unwrapped tarp";
                    break;
                }
                case "Tick":{
                    float rem=Math.Max(dt,1f/30);
                    while(rem>0.0001f){
                        float step=MathF.Min(rem,0.1f);
                        TickDisposal(step);
                        rem-=step;
                    }
                    break;
                }
                default:throw new ArgumentException("Unknown disposal command: "+cmd);
            }
            CompactEvidenceList();
            return JsonSerializer.Serialize(DisposalView(note??notification));
        }finally{(delta,scale,fuel,key,horizontal,disposalAction,activeDismemberRagdoll)=saved;}
    }

    void EnsureStudentTrapFields(Slot st){
        var rag=st.Child("Ragdoll");
        var stGo=st.Child("gameObject");
        var stTr=st.Child("transform");
        stGo["RagdollScript"]=rag;stGo["StudentScript"]=st;
        rag["gameObject"]=stGo;rag["transform"]=stTr;rag["Student"]=st;rag["StudentID"]=st.Int("StudentID");
        rag["Police"]=police;rag["Yandere"]=root;rag["CharacterAnimation"]=st.Child("CharacterAnimation");
        rag.Child("BloodPoolSpawner");rag.Child("BloodSpawnerCollider");
        var rp=PreparePrompt(rag.Child("Prompt"));rp["Yandere"]=root;rp.Child("MyCollider");
        if(rag.Read("AllRigidbodies") is not object?[] rbArr||rbArr.Length<1){
            var rbs=new object?[4];
            for(int i=0;i<4;i++){var r=new Slot();r.Child("gameObject");r.Child("transform");rbs[i]=r;}
            rag["AllRigidbodies"]=rbs;
        }
        if(rag.Read("AllColliders") is not object?[] colArr||colArr.Length<4){
            var cols=new object?[4];
            for(int i=0;i<4;i++)cols[i]=new Slot{{"gameObject",stGo},{"transform",stTr}};
            rag["AllColliders"]=cols;
        }
        rag.Child("Head").Child("transform")["localScale"]=Vec(1,1,1);
        st.Child("FrostProjector").Child("material");
        st.Child("FollowCountdown").Child("gameObject");
        st.Child("MyRenderer");
        st.Child("MyController");
        st.Child("SmartPhone");
        st.Child("Hearts");
        st.Child("AlarmDisc");
        st.Child("Pathfinding");
        if(st.Read("FireEmitters") is not object?[])st["FireEmitters"]=Array.Empty<object?>();
        var cos=st.Child("Cosmetic");
        int hs=cos.Int("Hairstyle");
        if(cos.Read("MaleHair") is not object?[] mhArr||mhArr.Length<=hs){
            var mh=new object?[Math.Max(hs+1,2)];
            for(int i=0;i<mh.Length;i++)mh[i]=new Slot{{"active",1}};
            cos["MaleHair"]=mh;
        }
        if(cos.Read("FemaleHair") is not object?[] fhArr||fhArr.Length<=hs){
            var fh=new object?[Math.Max(hs+1,2)];
            for(int i=0;i<fh.Length;i++)fh[i]=new Slot{{"active",1}};
            cos["FemaleHair"]=fh;
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolDisposal(string cmd,int id,int arg,float dt)=>live!.SchoolDisposal(cmd,id,arg,dt);
}
