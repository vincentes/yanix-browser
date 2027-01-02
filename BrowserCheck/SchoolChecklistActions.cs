using System.Numerics;

sealed partial class Player
{
    const string SawClip="f02_dismember_00",ChainClip="f02_chainsawDismember_00";
    static string ChecklistClip(Slot weapon)=>weapon.Int("Chainsaw")!=0?ChainClip:SawClip;
    static bool ActiveChecklistPart(Slot item)=>item.Int("Dumped")==0&&item.Child("gameObject").Int("destroyed")==0;
    Slot? ChecklistRagdoll=>root.Int("Dismembering")!=0?root.Child("Ragdoll").Read("RagdollScript") as Slot:null;
    bool HeldPart=>root.Read("PickUp") is Slot part&&spawnedBodyParts.Contains(part);

    object[] ChecklistPartsView(){
        if(spawnedBodyParts.Count==0)return [];
        string profile="Profile_"+SchoolProfile+"_";
        bool filter=preferences.Int("Profile__CensorBlood")!=0||preferences.Int("Profile__BlurKillingAnims")!=0||
            preferences.Int(profile+"HideKillingAnims")!=0||preferences.Int(profile+"TVHeads")!=0||
            preferences.Int(profile+"CensorCorpses")!=0;
        return spawnedBodyParts.Where(ActiveChecklistPart).Select(item=>{
            var part=item.Child("BodyPart");
            int id=part.Int("StudentID");
            var tr=item.Child("transform");
            return (object)new{id,sight=item.Child("gameObject").Int("partSight"),male=people[id].Script.Int("Male")!=0,type=part.Int("Type"),
                at=Coordinates(At(tr)),yaw=Angle(tr),held=root.Read("PickUp")==item,censored=filter};
        }).ToArray();
    }

    // Both the exit warning and the normal line-of-sight pass enumerate
    // the original scene parent. Keep its colliders current across pickup,
    // drop, inventory swaps, disposal and restoration.
    Slot? trackedPart;
    void SyncPartColliders(){
        trackedPart=HeldPart?root.Read("PickUp") as Slot:null;
        var floor=police.Child("LimbParent");
        var items=new List<Slot>();
        foreach(var part in spawnedBodyParts){
            if(part==trackedPart||!ActiveChecklistPart(part))continue;
            var go=part.Child("gameObject");
            var t=part.Child("transform");
            var data=part.Child("BodyPart");
            go["partSight"]=3_000_000+10*data.Int("StudentID")+data.Int("Type");
            go["active"]=1;
            t["parent"]=floor;t["transform"]=t;t["gameObject"]=go;
            t["BodyPartScript"]=data;
            items.Add(t);
        }
        floor["children"]=items.ToArray<object>();
        Array.Clear(manager.ArrayOf("Limbs"));
        if(items.Count>0)Run("StudentManagerScript","UpdateBlood",manager);
    }

    void BindPartPickup(Slot go,Slot part){
        var tr=go.Child("transform");
        var prompt=PreparePrompt(part.Child("Prompt"));
        prompt["Yandere"]=root;prompt["enabled"]=1;
        part["gameObject"]=go;part["transform"]=tr;
        var pick=go.Child("PickUpScript");
        // Other pickup attachments are null on the original prefabs. Leaving
        // Bucket implicit would route a station's Drop to the water controller.
        pick["Bucket"]=pick["Mop"]=pick["TaskKitten"]=pick["TrashCan"]=pick["BloodCleaner"]=null;
        pick["BodyPart"]=pick["BodyPartScript"]=part;
        pick["ConcealedBodyPart"]=pick["Evidence"]=1;
        int kind=part.Int("Type");
        pick["CarryAnimID"]=kind switch{1=>4,2=>5,_=>3};
        BindCleanupPickup(pick,go,tr,prompt,Angle(tr),$"BodyPart_{part.Int("StudentID")}_{kind}");
        spawnedBodyParts.Add(pick);
    }

    void RegisterRobotPart(Slot bot,Resident p){
        var part=bot.Child("BodyPart");
        if(part.Int("StudentID")!=p.Id||part.Child("Prompt").Int("enabled")==0||
            spawnedBodyParts.Any(item=>item.Read("BodyPart")==part))return;
        var heart=bot.Child("Heart");
        var go=heart.Child("gameObject");
        go["BodyPartScript"]=part;
        var tr=heart.Child("transform");
        go["transform"]=tr;
        tr["position"]=Values(DropLanding(p.Position,Pos(Facing(p.Yaw))*.4f));
        tr["rotation"]=Rotation(p.Yaw);
        part["Type"]=7;
        BindPartPickup(go,part);
        ContextScene["parts"]=spawnedBodyParts.Cast<object>().ToArray();
        SyncPartColliders();
        campusRevision++;
    }

    void RestoreChecklistActions(){
        spawnedBodyParts.Clear();
        trackedPart=null;
        if(ContextScene.Read("parts") is object?[] items){
            spawnedBodyParts.AddRange(items.OfType<Slot>());
            SyncPartColliders();
        }
        if(root.Int("Dismembering")!=0&&Equipped!=null){root["CanMove"]=0;StepChecklistActions(0);}
    }

    void CollectChecklistActions(List<CampusAction> options){
        if(!ContextPlayerReady)return;
        if(root.Read("PickUp") is Slot pickup){
            if(HeldPart){
                var part=pickup.Child("BodyPart");
                options.Add(new("DropPart",part.Int("Type"),part.Int("StudentID"),At(root.Child("transform")),"Drop",1,.25f));
            }
            return;
        }
        if(Equipped is Slot tool){
            if(tool.Int("WeaponID")!=7&&tool.Int("Chainsaw")==0)return;
            foreach(var p in fallenStudents){
                var rag=p.Script.Child("Ragdoll");
                if(!FreeBody(rag)||rag.Int("Dragged")!=0||rag.Int("Tranquil")!=0||rag.Int("Concealed")!=0||
                    rag.Int("Falling")!=0||rag.Int("Disposed")!=0||p.Script.Int("Nemesis")!=0||p.Script.Int("DeathType")==0)continue;
                options.Add(new("Dismember",tool.Int("WeaponID"),p.Id,At(p.Script.Child("Hips")),
                    "Dismember",rag.Child("Prompt").Num("MinimumDistance")));
            }
            return;
        }
        foreach(var part in spawnedBodyParts){
            if(!ActiveChecklistPart(part))continue;
            var data=part.Child("BodyPart");
            options.Add(new("TakePart",data.Int("Type"),data.Int("StudentID"),At(part.Child("transform")),"Pick Up",1,.35f));
        }
    }

    bool UseChecklistAction(CampusAction action){
        if(action.Key=="Dismember"){
            var rag=people[action.Target].Script.Child("Ragdoll");
            var tool=Equipped!;
            // The two trigger boxes are in the school scene at (+/-12,.5,-36).
            foreach(int x in new[]{12,-12}){
                var box=manager.Child(x>0?"EastGazebo":"WestGazebo").Child("bounds");
                box["lower"]=Vec(x-6,0,-42);box["upper"]=Vec(x+6,1,-30);
            }
            ContactBlock("RagdollScript","Update",rag,0x08f3,0x0bfb);
            if(root.Int("Dismembering")==0)return false;
            // The native Transform.LookAt call targets the horizontal offset.
            var body=root.Child("transform");
            var to=action.At-At(body);
            if(to.X*to.X+to.Z*to.Z>1e-6f){
                float yaw=MathF.Atan2(to.X,to.Z);
                body["rotation"]=Rotation(yaw);body["forward"]=Facing(yaw);
            }
            string clip=ChecklistClip(tool);
            var anim=root.Child("CharacterAnimation").Child(clip);
            anim["time"]=0f;anim["length"]=10.000001f;
            SetCampusPose(clip,0);
            return true;
        }
        if(action.Key=="TakePart"){
            var part=spawnedBodyParts.Single(p=>ActiveChecklistPart(p)&&p.Child("BodyPart").Int("Type")==action.Site&&
                p.Child("BodyPart").Int("StudentID")==action.Target);
            Run("PickUpScript","BePickedUp",part);
            Run("PickUpScript","LateUpdate",part);
            SyncPartColliders();
            return root.Read("PickUp")==part;
        }
        if(action.Key=="DropPart"&&root.Read("PickUp") is Slot item){
            var body=root.Child("transform");
            Run("PickUpScript","Drop",item);
            item.Child("transform")["position"]=Values(DropLanding(At(body),Pos(Facing(Angle(body)))*.55f));
            SyncPartColliders();
            return root.Read("PickUp")==null;
        }
        return false;
    }

    void StepChecklistActions(float dt){
        if(trackedPart!=null&&root.Read("PickUp")!=trackedPart){
            SyncPartColliders();
            campusRevision++;
        }
        foreach(var part in spawnedBodyParts)
            if(part.Int("Dumped")!=0&&part.Child("gameObject").Int("active")!=0){
                // IncineratorScript already booked type 7 on deposit.
                if(part.Child("BodyPart").Int("Type")==7)part.Child("gameObject")["active"]=0;
                else Run("PickUpScript","LateUpdate",part);
            }
        if(ChecklistRagdoll is not Slot rag||Equipped is not Slot weapon)return;
        string clip=ChecklistClip(weapon);
        var anim=root.Child("CharacterAnimation").Child(clip);
        float time=anim.Num("time")+dt;
        anim["time"]=time;
        var audio=weapon.Child("MyAudio");
        float duration=clip==ChainClip?9.346145f:10.033311f;
        audio["time"]=time;
        audio["isPlaying"]=I(time<duration&&time<anim.Num("length"));
        if(dt>0&&weapon.Int("Dismembering")!=0)ContactBlock("WeaponScript","Update",weapon,0,0x0457);
        if(time<anim.Num("length")){
            SetCampusPose(clip,time);
            return;
        }
        FinishChecklistAction(rag);
    }

    void FinishChecklistAction(Slot rag){
        // The original student-council intervention can also call
        // StopDismembering before the player reaches the end of the clip.
        if(Equipped is Slot weapon&&weapon.Int("Dismembering")!=0){
            weapon["DismemberPhase"]=4;
            weapon.Child("MyAudio")["isPlaying"]=0;
            ContactBlock("WeaponScript","Update",weapon,0,0x0457);
        }
        PerformPartAction(people[rag.Int("StudentID")],()=>Run("YandereScript","StopDismembering",root));
        SetCampusPose(null,0);
    }

    void PerformPartAction(Resident p,Action action){
        var rag=p.Script.Child("Ragdoll");
        var first=spawnedBodyParts.Count;
        int priorParts=police.Int("BodyParts");
        int nearby=Math.Max(0,root.Int("NearBodies")-I(rag.Int("AddingToCount")!=0));
        var prior=activeSpawner;
        activeSpawner=rag.Child("BloodPoolSpawner");
        activeDismemberRagdoll=rag;
        try{
            PrepareChecklistParts(p);
            action();
        }finally{activeDismemberRagdoll=null;activeSpawner=prior;}
        if(rag.Int("Dismembered")==0)return;
        // Fan and gate contacts omit prefab zero. The supplied controller
        // still adds six, so match the browser count to the active pickups.
        if(spawnedBodyParts.Count-first==5&&police.Int("BodyParts")==priorParts+6)
            police["BodyParts"]=priorParts+5;
        root["NearBodies"]=nearby;
        var points=rag.ArrayOf("SpawnPoints");
        foreach(var item in spawnedBodyParts.Skip(first)){
            int index=item.Child("BodyPart").Int("Type")-1;
            var pos=At((Slot)points[index]!);
            var tr=item.Child("transform");
            tr["position"]=Values(pos);tr["rotation"]=Rotation(p.Yaw);
        }
        ContextScene["parts"]=spawnedBodyParts.Cast<object>().ToArray();
        SyncPartColliders();
        CompactEvidenceList();
        campusRevision++;
    }

    void PrepareChecklistParts(Resident p){
        var rag=p.Script.Child("Ragdoll");
        // Most accessory objects are normally used only on the graphics side.
        // Resolve the handful of prefab links consumed by this controller on demand.
        var cosmetic=p.Script.Child("Cosmetic");
        var template=SchoolData.GetProperty("templates")[p.Script.Int("Male")].GetProperty("CosmeticScript");
        foreach(string field in new[]{"FemaleAccessories","ClubAccessories","TeacherHair","TeacherAccessories","Roses"}){
            if(cosmetic.Read(field)!=null)continue;
            cosmetic[field]=template.GetProperty(field).EnumerateArray().Select(refValue=>
                refValue.GetProperty("m_PathID").GetInt64()==0?null:new Slot()).ToArray<object?>();
        }
        var points=rag.ArrayOf("SpawnPoints");
        // The two exported rig orders differ in the leg slots. Use the pose
        // packet from the scene solver when one is available.
        bool male=p.Script.Int("Male")!=0;
        int[] joints=[10,5,9,7,4,male?2:3];
        Vector2[] offsets=[new(0,.7f),new(0,.33f),new(.41f,.3f),new(-.41f,.3f),new(.18f,-.45f),new(-.18f,-.45f)];
        var forward=Pos(Facing(p.Yaw));
        var right=Vector3.Cross(Vector3.UnitY,forward);
        for(int i=0;i<points.Length;i++){
            var at=p.Position+forward*offsets[i].Y+right*offsets[i].X;
            if(rag.Read("motion") is object?[] motion&&motion.Length==MotionValues){
                int start=7+13*joints[i];
                at=new((float)motion[start]!,p.Position.Y,(float)motion[start+2]!);
            }
            var point=(Slot)points[i]!;
            point["position"]=Values(at);
            point["eulerAngles"]=Vec(0,p.Yaw*180/MathF.PI,0);
        }
    }
}
