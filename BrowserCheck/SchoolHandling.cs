using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    // Only residents registered by a completed encounter can be manipulated.
    // The test-only SchoolDisposal path can manufacture a body. Never call it here.
    bool handlingInput;
    Slot? handlingSoundPoint;
    readonly Dictionary<int,Prop> handlingStations=[];
    Slot? HeldStudent=>root.Int("Dismembering")==0&&root.Read("Ragdoll") is Slot game&&game.Read("RagdollScript") is Slot rag&&
        rag.Int("handlingBound")!=0?rag:null;
    static bool VisibleBody(Slot rag)=>rag.Int("Dismembered")==0&&rag.Int("Hidden")==0&&rag.Read("Locker")==null&&
        rag.Child("Student").Int("Removed")==0&&rag.Child("gameObject").Int("destroyed")==0;
    static string? BodyClip(Slot rag,string field)=>rag.Read(field) as string;
    static string Caption(Slot p,int index)=>((p.ArrayOf("Label")[index] as Slot)?.Read("text") as string
        ??p.ArrayOf("Text")[index] as string??"").Trim();

    void ReadHandlingPrompt(Slot p,JsonElement fields){
        PreparePrompt(p);
        foreach(var pair in fields.EnumerateObject())p[pair.Name]=Decode(pair.Value);
        p["AcceptingInput"]=new object[]{1,1,1,1};
        p["Yandere"]=root;
        for(int i=0;i<4;i++)((Slot)p.ArrayOf("Label")[i]!)["text"]=p.ArrayOf("Text")[i];
    }

    void PrepareHandling(bool restoring=false){
        handlingStations.Clear();
        if(!SchoolData.TryGetProperty("handling",out var settings))return;
        var anim=root.Child("CharacterAnimation");
        foreach(var clip in SchoolData.GetProperty("templates")[0].GetProperty("handling").GetProperty("player").EnumerateObject())
            anim.Child(clip.Name)["length"]=clip.Value.GetSingle();
        root.Child("RagdollDragger");root.Child("RagdollPK");
        foreach(var row in settings.GetProperty("stations").EnumerateObject()){
            int id=int.Parse(row.Name);
            var entry=facilities.GetValueOrDefault(id)??bodyLockers.GetValueOrDefault(id)??
                chippers.GetValueOrDefault(id)??gardenHoles.GetValueOrDefault(id)??rooftopDrops.GetValueOrDefault(id)??
                dumpsters.GetValueOrDefault(id)??dumpsterHandles.GetValueOrDefault(id)??manholes.GetValueOrDefault(id);
            if(entry==null)continue;
            handlingStations[id]=entry;
            var s=entry.Script;
            if(restoring&&s.Int("handlingBound")!=0)continue;
            s["handlingBound"]=1;
            if(row.Value.TryGetProperty("radius",out var radius))s["holeRadius"]=radius.GetSingle();
            if(entry.Type is "IncineratorScript" or "WoodChipperScript"){
                s.Child("MyAudio")["effectPoint"]=Sum(s.Child("transform").Child("position"),Vec(0,1,0));
                s["enabled"]=1;
            }
            foreach(string field in new[]{"Prompt","BucketPrompt"})
                if(row.Value.TryGetProperty(field,out var prompt))ReadHandlingPrompt(s.Child(field),prompt);
            foreach(var point in row.Value.GetProperty("points").EnumerateObject()){
                var tr=s.Child(point.Name);
                var p=point.Value;
                tr["position"]=Vec(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
                tr["rotation"]=Rotation(p[3].GetSingle());
                tr["forward"]=Facing(p[3].GetSingle());
            }
            if(row.Value.TryGetProperty("bounds",out var bounds)){
                Slot From(JsonElement v)=>Vec(v[0].GetSingle(),v[1].GetSingle(),v[2].GetSingle());
                var box=s.Child("MyCollider").Child("bounds");
                box["lower"]=From(bounds[0]);box["upper"]=From(bounds[1]);
            }
            foreach(var part in row.Value.GetProperty("doors").EnumerateObject()){
                var tr=s.Child(part.Name);
                tr["transform"]=tr;
                var xyz=part.Value.GetProperty("position");
                tr["localPosition"]=Vec(xyz[0].GetSingle(),xyz[1].GetSingle(),xyz[2].GetSingle());
            }
        }
    }

    void BindFallen(Resident p){
        var s=p.Script;var rag=s.Child("Ragdoll");
        if(rag.Int("handlingBound")!=0||!SchoolData.GetProperty("templates")[s.Int("Male")].TryGetProperty("handling",out var template))return;
        rag["handlingBound"]=1;rag["enabled"]=1;
        s.Child("gameObject")["layer"]=11;
        s.Child("Hips")["transform"]=s.Child("Hips");
        rag["Male"]=s.Int("Male");rag["Police"]=police;
        rag["transform"]=p.Transform;rag["gameObject"]=s.Child("gameObject");
        rag["StudentScript"]=s;rag["RagdollScript"]=s.Child("gameObject")["RagdollScript"]=rag;
        rag["CharacterAnimation"]=s.Child("CharacterAnimation");
        s.Child("AlarmDisc");
        foreach(var clip in template.GetProperty("clips").EnumerateObject())
            s.Child("CharacterAnimation").Child(clip.Name)["length"]=clip.Value.GetSingle();
        var prompt=rag.Child("Prompt");
        ReadHandlingPrompt(prompt,template.GetProperty("prompt"));
        prompt["enabled"]=1;prompt.Child("MyCollider")["enabled"]=1;
        if(rag.Int("Tranquil")==0)prompt.ArrayOf("HideButton")[3]=0;
        if(rag.Int("Tutorial")!=0)prompt.ArrayOf("HideButton")[1]=prompt.ArrayOf("HideButton")[3]=1;
        var fires=s.Read("FireEmitters") as object?[]??[];
        if(fires.Length<2)s["FireEmitters"]=fires=new object?[2];
        for(int i=0;i<fires.Length;i++){
            fires[i]??=new Slot();
            ((Slot)fires[i]!).Child("gameObject");
        }
        foreach(var limb in rag.ArrayOf("Limb").OfType<Slot>())limb["position"]=Values(p.Position);
        foreach(var rb in rag.ArrayOf("AllRigidbodies").OfType<Slot>()){
            var parent=rb.Child("transform").Child("parent");
            parent["transform"]=parent;parent.Child("localPosition");
        }
        s.Child("HipCollider");
        var pelvis=rag.Child("PelvisRoot");
        pelvis.Child("localEulerAngles");pelvis.Child("localPosition");
    }

    // The scene solver owns dynamic transforms. Keep the original behaviour's
    // world marker, trigger position and checkpoint graph in the same frame.
    // Header: student id, hip position and floor height. Payload: clock,
    // remainder, sleep state, grip state and 11 poses with linear/angular speed.
    const int MotionValues=7+11*13,MotionPacket=5+MotionValues;
    static bool FreeBody(Slot rag)=>VisibleBody(rag)&&rag.Int("handlingBound")!=0&&
        rag.Int("Carried")==0&&rag.Int("Dumped")==0&&rag.Read("sewer")==null;
    static bool DynamicBody(Slot rag)=>FreeBody(rag)&&(rag.Int("Dragged")!=0||rag.Int("Falling")!=0||
        rag.Read("flight")!=null||rag.Read("motion")!=null);

    void ApplyBodyMotion(float[] frame,int start){
        if(!people.TryGetValue((int)frame[start],out var p)||!fallenStudents.Contains(p))return;
        var rag=p.Script.Child("Ragdoll");
        if(!DynamicBody(rag))return;
        var hip=new Vector3(frame[start+1],frame[start+2],frame[start+3]);
        float floor=frame[start+4];
        if(Vector3.DistanceSquared(p.Position,hip)>16||floor>hip.Y+.2f)return;
        if(rag.Read("motion") is not object?[] data||data.Length!=MotionValues)
            rag["motion"]=data=new object?[MotionValues];
        for(int i=0;i<MotionValues;i++)data[i]=frame[start+5+i];
        SetFallen(p,new(hip.X,MathF.Max(floor,hip.Y-.3f),hip.Z),p.Yaw,hip);
        if(rag.Read("flight")!=null&&(hip.Y<=floor+.3f||frame[start+7]!=0)){
            rag["flight"]=null;
            rag.Child("BloodPoolSpawner")["Falling"]=0;
        }
    }

    void SetFallen(Resident p,Vector3 position,float angle,Vector3? joint=null){
        p.Position=position;p.Yaw=angle;
        p.Transform["position"]=Values(position);
        p.Transform["rotation"]=Rotation(angle);
        var rag=p.Script.Child("Ragdoll");
        if(joint==null)rag.Remove("motion");
        var hip=joint??position+Vector3.UnitY*(rag.Int("Carried")!=0?1.22f:.3f);
        rag.Child("Prompt").Child("transform")["position"]=p.Script.Child("Hips")["position"]=Values(hip);
    }

    static bool Offers(Slot prompt,int index)=>index is >=0 and <4&&prompt.Int("enabled")!=0&&
        I(prompt.ArrayOf("ButtonActive")[index])!=0&&I(prompt.ArrayOf("HideButton")[index])==0;
    string? HandlingPhase=>root.Int("Lifting")!=0&&root.Int("HeavyWeight")==0?"Lifting":
        root.Int("Chipping")!=0?"Chipping":root.Int("Dumping")!=0?"Dumping":
        root.Int("Dropping")!=0?"Dropping":root.Int("Digging")!=0?"Digging":
        root.Int("Burying")!=0?"Burying":null;

    static void Meter(Slot prompt,int index,float value){
        ((Slot)prompt.ArrayOf("Circle")[index]!)["fillAmount"]=value;
    }

    void PressFallen(Resident p,int index,float[] frame){
        var rag=p.Script.Child("Ragdoll");
        var prompt=rag.Child("Prompt");
        if(!VisibleBody(rag)||rag.Int("handlingBound")==0||index is not (1 or 3)||!Offers(prompt,index)||
            rag.Int("Dumped")!=0||rag.Int("Carried")!=0||HandlingPhase!=null)return;
        if(rag.Int("Dragged")==0&&Vector3.Distance(p.Position,playerPosition)>prompt.Num("MinimumDistance")+.02f)return;
        if(frame.Length==16){
            int i=4;
            foreach(var limb in rag.ArrayOf("Limb").OfType<Slot>())limb["position"]=Vec(frame[i++],frame[i++],frame[i++]);
        }
        Meter(prompt,index,0);
        ContactBlock("RagdollScript","Update",rag,0x0bfb,0x124d);
        if(root.Int("Lifting")!=0){
            root.Child("CharacterAnimation").Child("f02_carryLiftA_00")["time"]=0f;
            SetFallen(p,playerPosition,playerYaw);
        }
    }

    static bool StationMoving(Slot s)=>s.Int("Animate")!=0||s.Num("Speed")!=0||
        s.Num("AnimateTimer")>0||s.Num("SewerTimer")>0;

    void RunStation(Prop station){
        var old=handlingSoundPoint;
        try{
            // The locker controller plays at the Unity main camera, a
            // scene placeholder here. Spatialize both strokes at the hinge.
            handlingSoundPoint=Sum(station.Script.Child("transform").Child("position"),Vec(0,1,0));
            Run(station.Type,"Update",station.Script);
        }finally{handlingSoundPoint=old;}
    }

    object? StationInput(Prop station,int index){
        var s=station.Script;
        var prompt=s.Child("Prompt");
        var pos=At(s.Child("transform"));
        float d2=Vector3.DistanceSquared(playerPosition,pos);
        bool stash=station.Type=="BodyHidingLockerScript";
        if(s.Int("enabled")==0||s.Child("gameObject").Int("destroyed")!=0||
            station.Type!="RooftopCorpseDisposalScript"&&d2>MathF.Pow(prompt.Num("MinimumDistance")+.02f,2))return null;
        if(station.Type=="IncineratorScript"&&HeldStudent==null&&!HeldPart&&s.Int("Ready")==0)return null;
        if(stash&&s.Read("Corpse")==null&&HeldStudent==null)return null;
        if(station.Type=="RooftopCorpseDisposalScript"&&root.Int("Carrying")==0)return null;
        if(station.Type=="GardenHoleScript"&&Equipped?.Int("WeaponID")!=10)return null;
        if(station.Type=="ManholeScript"&&(s.Num("SewerTimer")>0||s.Int("Open")==0&&Equipped?.Int("WeaponID") is not (19 or 29)))return null;
        if(station.Type is "DumpsterHandleScript" or "DumpsterLidScript")return null;
        prompt["InView"]=1;prompt["DistanceSqr"]=d2;prompt["Hidden"]=0;
        // Evaluate the original availability rules with a zero clock. The
        // normal campus tick already advances machines that are in motion.
        RunStation(station);
        bool placeBucket=station.Type=="WoodChipperScript"&&s.Int("Acid")==0&&s.Int("Kiln")==0&&
            Offers(s.Child("BucketPrompt"),0);
        if(placeBucket)prompt=s.Child("BucketPrompt");
        bool Allowed(int i)=>Offers(prompt,i)&&station.Type switch{
            "IncineratorScript"=>i==3?HeldStudent!=null||HeldPart:i==0&&s.Int("Ready")!=0&&s.Num("Timer")<=0,
            "WoodChipperScript"=>placeBucket?i==0:i==3?HeldStudent!=null:i==1&&s.Int("Acid")!=0||i==0&&s.Int("Occupied")!=0&&s.Int("Kiln")==0,
            _=>i==0
        };
        var choices=Enumerable.Range(0,4).Where(Allowed).Select(i=>new{index=i,text=Caption(prompt,i)}).ToArray();
        if(index>=0&&Allowed(index)){
            var held=HeldStudent;
            bool carryingPart=HeldPart;
            var stored=s.Read("Corpse") as Slot;
            Meter(prompt,index,0);
            RunStation(station);
            Meter(prompt,index,1);
            if(carryingPart&&!HeldPart){SyncPartColliders();campusRevision++;}
            if(placeBucket&&s.Read("Bucket") is Slot pickup)water?.PlaceStationBucket(pickup,s.Child("BucketPoint"));
            if(station.Type=="ManholeScript"&&s.Num("SewerTimer")>0&&held!=null){
                held["sewer"]=s;
                SetFallen(people[held.Int("StudentID")],pos-Vector3.UnitY*1.3f,playerYaw);
            }
            if(stash&&stored!=null&&s.Read("Corpse")==null&&people.TryGetValue(stored.Int("StudentID"),out var released)){
                var at=At(s.Child("transform"));
                if(s.Int("Locker")!=0)at+=Pos(Facing(Angle(s.Child("transform"))))*.5f;
                else at=playerPosition;
                SetFallen(released,at,Angle(s.Child("transform"))-MathF.PI/2);
                stored.Child("Prompt")["enabled"]=1;
                ContactBlock("RagdollScript","Update",stored,0x17ad,0x180e);
            }
            // IncineratorScript requests the same Pick Up button when a
            // dragging player tries to dump. The second R is still required.
            if(held!=null&&((Slot)held.Child("Prompt").ArrayOf("Circle")[3]!).Num("fillAmount")==0)
                ContactBlock("RagdollScript","Update",held,0x0bfb,0x124d);
        }
        return choices.Length==0?null:new{id=station.Key,at=Coordinates(pos),choices};
    }

    object[] MovingParts()=>handlingStations.Values.Where(station=>station.Type switch{
        "BodyHidingLockerScript"=>station.Script.Num("Rotation")!=(station.Script.Int("Chest")!=0||station.Script.Int("Coffin")!=0?-90f:0f),
        "WoodChipperScript" or "IncineratorScript"=>StationMoving(station.Script),
        _=>false
    }).Select(station=>{
        var s=station.Script;
        var parts=SchoolData.GetProperty("handling").GetProperty("stations").GetProperty(station.Key.ToString()).GetProperty("doors");
        var poses=parts.EnumerateObject().Select(part=>{
            var tr=s.Child(part.Name);
            return new{name=part.Name,rotation=Coords(tr.Child("localEulerAngles")),move=Coords(tr.Child("localPosition"))};
        });
        return (object)new{id=station.Key,poses};
    }).ToArray();

    string HandlingState(object? near=null,bool restore=false){
        var state=HoldingState();
        return JsonSerializer.Serialize(new{
            near,parts=MovingParts(),phase=HandlingPhase,held=HeldStudent?.Int("StudentID")??0,
            covers=manholes.Values.Where(m=>m.Script.Int("Open")!=0).Select(m=>new{id=m.Key,at=Coordinates(At(m.Script.Child("transform")))}),
            holes=gardenHoles.Values.Where(h=>h.Script.Int("Dug")!=0||h.Script.Int("VictimID")>0).Select(h=>new{id=h.Key,dug=h.Script.Int("Dug")!=0}),
            dragging=root.Int("Dragging")!=0,carrying=root.Int("Carrying")!=0,action=state,
            bodies=fallenStudents.Select(p=>{
                var rag=p.Script.Child("Ragdoll");
                var prompt=rag.Child("Prompt");
                bool visible=VisibleBody(rag);
                bool allow=visible&&rag.Int("handlingBound")!=0&&rag.Int("Dumped")==0&&rag.Int("Carried")==0;
                return new{
                    id=p.Id,visible,at=Coordinates(p.Position),yaw=p.Yaw,
                    limb=rag.Int("LimbID"),falling=rag.Int("Falling")!=0,airborne=rag.Read("flight")!=null,
                    physics=DynamicBody(rag),motion=restore?rag.Read("motion"):null,
                    flight=rag.Read("flight") is Slot v?Coordinates(Pos(v)):null,
                    hip=Coordinates(At(p.Script.Child("Hips"))),
                    rest=p.Script.Read("FallMotion"),time=p.Script.Num("FallTime"),
                    drag=allow&&Offers(prompt,1)?Caption(prompt,1):null,
                    lift=allow&&Offers(prompt,3)?Caption(prompt,3):null
                };
            }),message=notification
        });
    }

    object? HoldingState(){
        if(HandlingPhase==null){
            if(manholes.Values.FirstOrDefault(m=>m.Script.Num("SewerTimer")>0) is not Prop sewer)return null;
            return new{position=Coordinates(playerPosition),yaw=playerYaw,clip=root.Read("IdleAnim"),time=5f-sewer.Script.Num("SewerTimer"),sewer=true};
        }
        var t=root.Child("transform");
        var anim=root.Child("CharacterAnimation");
        string? clip=anim.Read("clip") as string;
        return new{position=Coordinates(At(t)),yaw=Angle(t),clip,time=clip==null?0:anim.Child(clip).Num("time")};
    }

    // The endpoint of the authored B animation is below the lip of the
    // roof. Continue from its actual hip velocity through the open air.
    void StartRoofFall(Resident p){
        var info=SchoolData.GetProperty("templates")[p.Script.Int("Male")].GetProperty("handling").GetProperty("release");
        var rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitY,playerYaw);
        Vector3 Rotated(string field){
            var v=info.GetProperty(field);
            return Vector3.Transform(new Vector3(v[0].GetSingle(),v[1].GetSingle(),v[2].GetSingle()),rotation);
        }
        var rag=p.Script.Child("Ragdoll");
        rag["flight"]=Values(Rotated("velocity"));
        SetFallen(p,playerPosition+Rotated("offset")-Vector3.UnitY*.3f,playerYaw);
    }

    void AdvanceFallen(Resident resident){
        var body=resident.Script.Child("Ragdoll");
        if(body.Num("RemoveTimer")>0)ContactBlock("RagdollScript","Update",body,0x1cba,0x1cf5);
        if(!FreeBody(body))body.Remove("motion");
        if(!VisibleBody(body))return;
        if(body.Read("sewer") is Slot sewer&&sewer.Num("SewerTimer")>0){
            var elapsed=5f-sewer.Num("SewerTimer");
            var drop=At(sewer.Child("transform"))-Vector3.UnitY*MathF.Min(5.4f,1.3f+4.905f*elapsed*elapsed);
            if(sewer.Int("ForceDown")!=0)drop.X-=MathF.Max(0,elapsed-.92f)*2;
            SetFallen(resident,drop,resident.Yaw);
        }
        if(body.Read("motion")==null&&body.Read("flight") is Slot velocity){
            var v=Pos(velocity);
            var goal=resident.Position+v*delta-Vector3.UnitY*(4.905f*delta*delta);
            var floor=nav?.Ground(new Vector3(goal.X,0,goal.Z)).Y??0;
            if(goal.Y>floor)body["flight"]=Values(v-Vector3.UnitY*(9.81f*delta));
            else{
                goal.Y=floor;body["flight"]=null;
                body.Child("BloodPoolSpawner")["Falling"]=0;
            }
            SetFallen(resident,goal,resident.Yaw);
        }
        else if(body.Read("motion")==null&&FreeBody(body)&&body.Int("Falling")!=0&&body.Int("DroppedFromRooftop")==0){
            // On the transition tick (and when running without a renderer)
            // the marker otherwise remains at shoulder height after a drop.
            var hip=At(resident.Script.Child("Hips"));
            hip.Y-=4.905f*delta*(2*body.Num("FallTimer")+delta);
            if(hip.Y<=resident.Position.Y+.3f)hip=resident.Position+Vector3.UnitY*.3f;
            SetFallen(resident,resident.Position,resident.Yaw,hip);
        }
        if(body.Int("Falling")!=0)ContactBlock("RagdollScript","Update",body,0x180e,0x18aa);
        if(FreeBody(body)&&body.Int("Settled")==0)
            ContactBlock("RagdollScript","Update",body,0x00a2,0x0131);
    }

    void GardenContacts(){
        if(fallenStudents.Count==0)return;
        foreach(var prop in gardenHoles.Values){
            var s=prop.Script;
            if(s.Int("Dug")==0||s.Int("enabled")==0)continue;
            var center=At(s.Child("transform"));
            float radius=s.Num("holeRadius")+.15f;
            var touching=fallenStudents.FirstOrDefault(p=>Vector3.DistanceSquared(center,p.Position)<radius*radius&&
                VisibleBody(p.Script.Child("Ragdoll"))&&p.Script.Child("Ragdoll").Int("Carried")==0);
            var rag=touching?.Script.Child("Ragdoll");
            if(rag==s.Read("Corpse"))continue;
            Slot Collision(Slot body)=>new Slot{{"gameObject",body["gameObject"]},{"transform",body["transform"]}};
            if(s.Read("Corpse") is Slot previous)Run(prop.Type,"OnTriggerExit",s,Collision(previous));
            if(rag!=null)Run(prop.Type,"OnTriggerEnter",s,Collision(rag));
        }
    }

    sealed partial class ArcadeRuntime
    {
        public void PlaceStationBucket(Slot pickup,Slot point){
            var t=pickup.Child("transform");
            t["position"]=point["position"];t["rotation"]=point["rotation"];
            FromCampus(t);
        }
    }

    void AdvanceHandling(Vector3? carriedHip){
        var rag=HeldStudent;
        var phase=HandlingPhase;
        var anim=root.Child("CharacterAnimation");
        if(phase!=null){
            string clip=phase switch{
                "Lifting"=>"f02_carryLiftA_00","Dropping"=>"f02_rooftopDumping_00",
                "Digging"=>"f02_shovelDig_00","Burying"=>"f02_shovelBury_00",
                _=>"f02_carryDisposeA_00"
            };
            var a=anim.Child(clip);
            if(phase is "Lifting" or "Digging" or "Burying"||root.Num("DumpTimer")>1)
                a["time"]=a.Num("time")+delta*(phase=="Lifting"?a.Num("speed"):1);
            else if(root.Num("DumpTimer")==0)a["time"]=0f;
            PlayerAction(phase);
            playerPosition=At(root.Child("transform"));
            playerYaw=Angle(root.Child("transform"));
            if(phase=="Dropping"&&rag!=null&&HeldStudent==null)StartRoofFall(people[rag.Int("StudentID")]);
            if(rag!=null&&rag.Int("Dumped")!=0){
                var reply=rag.Child("CharacterAnimation").Child(BodyClip(rag,"DumpedAnim")!);
                reply["time"]=a.Num("time");
                ContactBlock("RagdollScript","Update",rag,0x1441,0x17ad);
            }
        }
        if(rag!=null&&people.TryGetValue(rag.Int("StudentID"),out var p)){
            if(rag.Int("Dragged")!=0)ContactBlock("RagdollScript","Update",rag,0x1225,0x124d);
            if(HeldStudent==rag&&rag.Int("Carried")!=0){
                ContactBlock("RagdollScript","LateUpdate",rag,0x018b,0x043e);
                var at=At(p.Transform);
                if(carriedHip.HasValue&&Vector3.DistanceSquared(at,carriedHip.Value)>6)carriedHip=null;
                SetFallen(p,at,playerYaw,carriedHip);
            }
        }
        foreach(var resident in fallenStudents)AdvanceFallen(resident);
        GardenContacts();
    }

    public string Handling(int id,int index,float elapsed,float[] frame){
        // A carried student remains animated. Use the sampled hip rather
        // than a constant offset for their moving marker and release height.
        int prefix=frame.Length%MotionPacket;
        bool motion=id==0&&prefix is 4 or 7&&frame.Length<=prefix+fallenStudents.Count*MotionPacket;
        if(scene!="SchoolScene"||(!motion&&frame.Length is not (4 or 8 or 16))||!float.IsFinite(elapsed)||frame.Any(v=>!float.IsFinite(v)))
            throw new ArgumentException("Invalid school control");
        var saved=(delta,scale,key,fuel,handlingInput);
        try{
            fuel=1200000;delta=Math.Clamp(elapsed,0,.1f);scale=1;key="";notification=null;
            playerPosition=new Vector3(frame[0],frame[1],frame[2]);playerYaw=frame[3];
            var t=root.Child("transform");
            t["position"]=Values(playerPosition);t["rotation"]=Rotation(playerYaw);
            object? near=null;
            if(id>0&&HandlingPhase==null&&root.Int("CanMove")!=0){
                handlingInput=true;
                if(people.TryGetValue(id,out var student)&&fallenStudents.Contains(student))PressFallen(student,index,frame);
                else if(handlingStations.TryGetValue(id,out var station))near=StationInput(station,index);
            }
            if(frame.Length==8&&HeldStudent is Slot held&&held.Int("Dragged")!=0&&people.TryGetValue(held.Int("StudentID"),out var dragged)){
                var to=new Vector3(frame[4],frame[5],frame[6]);
                if(Vector3.DistanceSquared(to,playerPosition)<9)SetFallen(dragged,to,frame[7]);
            }
            if(motion)for(int i=prefix;i<frame.Length;i+=MotionPacket)ApplyBodyMotion(frame,i);
            if(elapsed>0)AdvanceHandling(prefix==7?new Vector3(frame[4],frame[5],frame[6]):null);
            CompactEvidenceList();
            return HandlingState(near,id==0&&elapsed==0);
        }finally{(delta,scale,key,fuel,handlingInput)=saved;}
    }
}

public static partial class BrowserPlayer{
    [JSInvokable]public static string Handling(int id,int index,float elapsed,float[] frame)=>live!.Handling(id,index,elapsed,frame);
}
