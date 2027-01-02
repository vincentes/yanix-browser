using System.Numerics;

sealed partial class Player
{
    // These are the scene components shared by the carry, water, snack and
    // week-two event controllers. The save graph preserves their references.
    readonly Dictionary<int,Prop> devicePickups=[];
    readonly Dictionary<int,Prop> drinkStations=[];
    readonly Dictionary<int,Prop> deviceSupplies=[];
    Prop? wateringCan,gasTrigger;
    const float BatteryFlight=.72f;
    const string TorchClip="f02_cauterize_00";

    void ResetDeviceActions(){
        devicePickups.Clear();
        drinkStations.Clear();
        deviceSupplies.Clear();
        wateringCan=gasTrigger=null;
        var previous=fuel;
        try{
            fuel=1200000;
            foreach(var entry in data.GetProperty("locations").GetProperty("SchoolScene").EnumerateObject()){
                var row=entry.Value;
                string kind=row.GetProperty("type").GetString()!;
                if(kind is not ("PickUpScript" or "MaskingTapeScript" or "ThreadSpoolScript" or "DrinkingFountainScript"
                    or "GenericPromptScript" or "InstantDeathColliderScript" or "StringTrapScript"))continue;
                if(!row.GetProperty("active").GetBoolean()&&kind!="InstantDeathColliderScript")continue;
                int id=int.Parse(entry.Name);
                var s=Node(0,id);
                var label=row.GetProperty("name").GetString()!;
                if(kind=="PickUpScript"&&id!=CarryBox&&s.Int("Blowtorch")==0&&s.Int("OpenFlame")==0&&s.Int("Electronic")==0&&
                    s.Int("CarBattery")==0&&!waterCoolers.Values.Any(p=>p.Script.Read("PickUp")==s))continue;
                if(kind=="GenericPromptScript"&&s.Int("ID")!=4)continue;
                long tid=row.GetProperty("tid").GetInt64();
                var at=row.GetProperty("at");
                var t=Node(0,tid);
                var go=s.Child("m_GameObject");
                var yaw=at[3].GetSingle();
                t["position"]=Values(SoundVector(at));
                t["rotation"]=Rotation(yaw);
                t["transform"]=s["transform"]=go["transform"]=t;
                s["gameObject"]=t["gameObject"]=go;
                go[kind]=s;go["name"]=label;
                go["active"]=I(row.GetProperty("active").GetBoolean());
                var prop=new Prop(id,kind,label,tid,s);
                if(kind=="InstantDeathColliderScript"){gasTrigger=prop;continue;}
                if(kind=="StringTrapScript"){
                    s["StudentManager"]=manager;
                    t.Child("parent")["gameObject"]=s.Child("WaterCooler").Child("TripwireTrap");
                    continue;
                }
                var prompt=s.Child("Prompt");
                // Amai's rival controls own this same prompt during her week.
                if(kind=="ThreadSpoolScript"&&rivalDay!=null)continue;
                if(!prompt.ContainsKey("DistanceSqr"))PreparePrompt(prompt);
                prompt["Yandere"]=root;prompt["enabled"]=1;
                switch(kind){
                    case "DrinkingFountainScript":{
                        var power=s.Child("PowerSwitch");
                        var puddle=s.Child("Puddle");
                        puddle["gameObject"]=puddle;
                        puddle.Child("transform")["position"]=power.Child("Electricity").Child("transform")["position"];
                        puddle["active"]=s.Child("Leak")["active"]=0;
                        drinkStations[id]=prop;
                        break;
                    }
                    case "PickUpScript":{
                        t["localScale"]=Vec(1,1,1);
                        BindCleanupPickup(s,go,t,prompt,yaw,label);s["DeviceId"]=id;
                        if(id==CarryBox)BindBox(s);
                        if(s.Int("Blowtorch")!=0&&go.Read("BlowtorchScript") is Slot torch){
                            s["BlowtorchScript"]=torch;
                            s["AudioSource"]=torch.Child("AudioSource");
                        }
                        if(s.Int("OpenFlame")!=0){
                            var flame=s.Child("Flame");
                            flame["gameObject"]=flame;
                            flame["active"]=I(s.Int("BunsenBurner")==0);
                            // The burner's active child is nested under the flame.
                            var contact=matchTriggers.Values.MinBy(x=>Vector3.DistanceSquared(At(x.Script.Child("transform")),At(t)));
                            if(contact!=null)s["DeviceTrigger"]=contact.Script;
                        }
                        if(s.Int("CarBattery")!=0)go["tag"]="E";
                        var caption=prompt.ArrayOf("Text")[3]?.ToString()?.Trim();
                        devicePickups[id]=prop with{Name=id==CarryBox?"Cardboard box":label=="WaterCooler"?"Water cooler":caption??label};
                        break;
                    }
                    case "GenericPromptScript":wateringCan=prop;break;
                    case "MaskingTapeScript":s.Child("Box").Child("Prompt");deviceSupplies[id]=prop;break;
                    case "ThreadSpoolScript":deviceSupplies[id]=prop;break;
                }
            }
            if(manager.Int("Eighties")!=0&&manager.Int("CustomMode")==0&&people.TryGetValue(12,out var moeko)){
                // The original classic startup selects her idle and walk,
                // the first fire animation speed and the week-dependent delay.
                ContactBlock("StudentScript","Start",moeko.Script,0x20f5,0x215b);
            }
            manager["DeviceBindings"]=1;
        }finally{fuel=previous;}
    }

    string? SaveDeviceActions()=>root.Int("Cauterizing")!=0?TorchClip:null;
    void RestoreDeviceActions(string? saved){
        if(manager.Int("DeviceBindings")==0)ResetDeviceActions();
        if(saved==TorchClip&&root.Int("Cauterizing")!=0&&root.Read("PickUp") is Slot item&&
            item.Read("BlowtorchScript") is Slot torch&&torch.Int("enabled")!=0){
            root["CanMove"]=0;
            SetCampusPose(TorchClip,torch.Num("Timer"));
        }
    }

    static bool FreeDevice(Slot item)=>item.Int("enabled")!=0&&!Bagged(item)&&item.Int("CannotPickUp")==0&&
        item.Child("gameObject").Int("active")!=0&&item.Child("gameObject").Int("destroyed")==0;
    static bool Lit(Slot item)=>item.Int("OpenFlame")!=0&&item.Child("Flame").Int("active")!=0;
    static bool AvailableContact(Resident p)=>!p.Finished&&p.Script.Int("DeathType")==0&&p.Script.Int("Dying")==0&&
        p.Script.Int("WaterAway")==0&&p.Script.Int("Removed")==0&&p.Script.Int("ContextMotion")==0&&
        p.Script.Int("Attacked")==0&&p.Script.Int("MealReaction")==0&&p.Script.Child("gameObject").Int("active")!=0;
    static bool NearDevice(Vector3 a,Vector3 b,float radius){
        var delta=a-b;
        return Math.Abs(delta.Y)<.55f&&delta.X*delta.X+delta.Z*delta.Z<=radius*radius;
    }
    bool CanFillCooler(Slot? held)=>held!=null&&(held.Read("Bucket") is Slot bucket&&bucket.Int("Full")!=0||
        held.Int("BrownPaint")!=0||held.Int("JerryCan")!=0&&manager.Int("KokonaTutorial")==0);
    bool HasCoolerTools()=>inventory.Int("MaskingTape")!=0&&inventory.Int("String")!=0&&
        (Equipped?.Int("Type")==1||root.ArrayOf("Weapon").Skip(1).Take(2).OfType<Slot>().Any(w=>w.Int("Type")==1));

    void CollectDeviceActions(List<CampusAction> options){
        if(root.Int("CanMove")==0||root.Int("Attacking")!=0||HeldStudent!=null||root.Int("Noticed")!=0||
            root.Int("Dragging")!=0||root.Int("Carrying")!=0||root.Int("Chased")!=0||root.Int("Chasers")!=0||
            root.Int("Lifting")!=0||manager.Int("Stop")!=0||partner!=null)return;
        var held=root.Read("PickUp") as Slot;
        int tool=Equipped is Slot weapon&&weapon.Int("Broken")==0?weapon.Int("WeaponID"):0;
        void Add(Prop prop,string key,string label,float hold=.65f){
            options.Add(new(key,prop.Key,0,At(prop.Script.Child("transform")),label,key=="TakeDevice"?1.6f:1.25f,hold));
        }
        foreach(var outlet in powerOutlets.Values){
            var s=outlet.Script;
            if(s.Int("PluggedIn")==0){
                if(held?.Int("Electronic")==1&&s.Read("PowerStripGameObject")==held.Read("gameObject"))
                    Add(outlet,"PlugOutlet","Plug in power strip");
            }else{
                if(tool==6&&s.Child("PowerSwitch").Int("On")==0){
                    if(s.Int("Sabotaged")==0)Add(outlet,"SabotageOutlet","Sabotage power strip");
                    else Add(outlet,"RepairOutlet","Repair power strip");
                }
                if(s.Int("Sabotaged")==0)Add(outlet,"UnplugOutlet","Unplug power strip");
            }
        }
        if(tool==24)foreach(var fountain in drinkStations.Values){
            var s=fountain.Script;
            if(s.Child("Leak").Int("active")!=0)continue;
            Add(fountain,"LeakFountain","Create leak");
            if(s.Int("Sabotagable")!=0&&s.Int("Sabotaged")==0)Add(fountain,"SabotageFountain","Sabotage drinking fountain");
        }
        if(tool==6)foreach(var machine in vendingSabotages.Values)
            if(machine.Script.Int("enabled")!=0&&machine.Script.Child("VendingMachine").Int("Sabotaged")==0)
                Add(machine,"SabotageVending","Sabotage vending machine");
        if(wateringCan is {} can&&manager.Int("Eighties")!=0&&manager.Int("CustomMode")==0&&
            manager.Int("GasInWateringCan")==0&&can.Script.Int("enabled")!=0&&can.Script.Child("transform").Read("parent")==null&&
            people.TryGetValue(12,out var moeko)&&AvailableContact(moeko)&&
            (held?.Int("JerryCan")==1||held?.Read("Bucket") is Slot pail&&pail.Int("Gasoline")!=0&&pail.Int("Full")!=0))
            Add(can,"FillWateringCan","Fill watering can with gasoline");
        foreach(var cooler in waterCoolers.Values){
            var s=cooler.Script;
            if(s.Read("PickUp")==held||s.Child("gameObject").Int("active")==0)continue;
            if(s.Int("TrapSet")!=0)Add(cooler,"RemoveCoolerTrap","Remove tripwire trap");
            else if(s.Int("Empty")==0){
                if(HasCoolerTools())Add(cooler,"SetCoolerTrap","Create tripwire trap");
            }else if(CanFillCooler(held))Add(cooler,"FillWaterCooler","Add liquid to water cooler");
        }
        if(held?.Int("Blowtorch")==1){
            foreach(var dead in fallenStudents){
                var rag=dead.Script.Child("Ragdoll");
                if(!VisibleBody(rag)||rag.Int("Concealed")!=0||rag.Int("Cauterized")!=0||rag.Int("NeckSnapped")!=0||
                    rag.Child("BloodPoolSpawner").Child("gameObject").Int("active")==0)continue;
                options.Add(new("Cauterize",held.Int("DeviceId"),dead.Id,At(dead.Script.Child("Hips")),"Cauterize",1.25f));
            }
        }
        foreach(var sw in powerSwitches.Values)
            if(sw.Script.Int("On")==0)Add(sw,"PowerOn","Turn switch on",.25f);
            else Add(sw,"PowerOff","Turn switch off",.25f);
        foreach(var supply in deviceSupplies.Values){
            bool tape=supply.Type=="MaskingTapeScript";
            if(supply.Script.Child("gameObject").Int("active")!=0&&inventory.Int(tape?"MaskingTape":"String")==0)
                Add(supply,tape?"TakeTape":"TakeThread",tape?"Take masking tape":"Take spool of thread",.4f);
        }
        foreach(var item in devicePickups.Values){
            var s=item.Script;
            if(s!=held&&FreeDevice(s)&&s.Num("DeviceFlight")==0&&s.Child("transform").Read("parent")==null)
                Add(item,"TakeDevice","Pick up "+item.Name,.4f);
        }
        if(held?.Read("Bucket") is Slot waterBucket&&waterBucket.Int("Full")!=0&&waterBucket.Int("Gasoline")==0&&
            waterBucket.Int("DyedBrown")==0&&waterBucket.Num("Bloodiness")<=50&&waterBucket.Int("Spilling")==0&&
            waterBucket.Int("Dumbbells")==0){
            foreach(var (id,bucket) in cleanupBuckets)
                if(bucket==waterBucket)options.Add(new("SpillWater",id,0,At(root.Child("transform")),"Spill water",1,.4f));
        }
        if(held!=null&&devicePickups.TryGetValue(held.Int("DeviceId"),out var portable)){
            var here=At(root.Child("transform"));
            if(held.Int("BunsenBurner")!=0)
                options.Add(new(Lit(held)?"BurnerOff":"BurnerOn",portable.Key,0,here,Lit(held)?"Turn burner off":"Turn burner on",1,.35f));
            if(held.Int("CarBattery")!=0&&held.Int("Broken")==0)
                options.Add(new("TossBattery",portable.Key,0,here,"Toss car battery",1,.35f));
            if(held.Int("CannotDrop")==0)options.Add(new("DropDevice",portable.Key,0,here,"Drop "+portable.Name,1,.15f));
        }
    }

    bool UseDeviceAction(CampusAction action){
        // CampusActions already resolves the current in-range action. Recheck
        // its full identity if an input is replayed by a different controller.
        List<CampusAction> valid=[];
        CollectDeviceActions(valid);
        if(!valid.Contains(action))return false;
        changedProp=true;
        var s=Node(0,action.Site);
        switch(action.Key){
            case "TakeDevice":
                Run("PickUpScript","BePickedUp",s);
                Run("PickUpScript","LateUpdate",s);
                s["DeviceMoved"]=1;
                if(action.Site==CarryBox){PlaceDevice(devicePickups[CarryBox]);StepBox(0);}
                return root.Read("PickUp")==s;
            case "DropDevice":
                Run("PickUpScript","Drop",s);
                if(action.Site==CarryBox){PlaceDevice(devicePickups[CarryBox]);StepBox(0);}
                return root.Read("PickUp")!=s;
            case "TakeThread":case "TakeTape":
                var part=deviceSupplies[action.Site];
                Press(s,part.Type,0);
                SetCampusProp((int)part.Tid,action.At,Angle(s.Child("transform")),false);
                return s.Child("gameObject").Int("active")==0;
            case "BurnerOff":case "BurnerOn":case "TossBattery":
                ((Slot)s.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=0f;
                Run("PickUpScript","LateUpdate",s);
                if(action.Key!="TossBattery")return Lit(s)==(action.Key=="BurnerOn");
                if(root.Read("PickUp")==s)return false;
                var body=root.Child("transform");
                var forward=Pos(Facing(Angle(body)));
                var start=At(body)+forward*.48f+Vector3.UnitY*.93f;
                s["DeviceStart"]=s.Child("transform")["position"]=Values(start);
                s["DeviceLanding"]=Values(DropLanding(At(body),forward*2.5f));
                s["DeviceFlight"]=BatteryFlight;
                return true;
            case "PowerOn":case "PowerOff":
                Press(s,"PowerSwitchScript",0);
                if(s.Int("On")!=0)DetectLooseWater(s);
                return s.Int("On")==I(action.Key=="PowerOn");
            case "PlugOutlet":case "UnplugOutlet":{
                Press(s,"PowerOutletScript",0);
                var strip=s.Child("PowerStripGameObject");
                if(action.Key=="UnplugOutlet"){
                    var tr=strip.Child("transform");
                    tr["parent"]=null;
                    tr["position"]=Values(action.At+Pos(Facing(Angle(s.Child("transform"))))*.075f);
                    strip.Child("PickUpScript")["enabled"]=1;
                }
                return s.Int("PluggedIn")==I(action.Key=="PlugOutlet");
            }
            case "SabotageOutlet":case "RepairOutlet":
                Press(s,"PowerOutletScript",1);
                return s.Int("Sabotaged")==I(action.Key=="SabotageOutlet");
            case "LeakFountain":case "SabotageFountain":{
                int button=action.Key=="LeakFountain"?1:2;
                Press(s,"DrinkingFountainScript",button);
                ((Slot)s.Child("Prompt").ArrayOf("Circle")[button]!)["fillAmount"]=1f;
                return button==1?s.Child("Leak").Int("active")!=0:s.Int("Sabotaged")!=0;
            }
            case "SabotageVending":
                Press(s,"SabotageVendingMachineScript",0);
                return s.Child("VendingMachine").Int("Sabotaged")!=0;
            case "FillWateringCan":{
                var previous=checkingSight;
                try{
                    checkingSight=true;
                    manager["YandereVisible"]=I(order.Any(p=>p.Script.Int("WaterAway")==0&&SeesPlayer(p)));
                    Press(s,"GenericPromptScript",0);
                    return manager.Int("GasInWateringCan")!=0;
                }finally{checkingSight=previous;}
            }
            case "SpillWater":return BeginDeviceSpill(s);
            case "FillWaterCooler":
                Press(s,"WaterCoolerScript",0);
                return s.Int("Empty")==0;
            case "SetCoolerTrap":return SetCoolerTrap(s);
            case "RemoveCoolerTrap":
                Press(s,"WaterCoolerScript",1);
                return s.Int("TrapSet")==0;
            case "Cauterize":{
                var rag=people[action.Target].Script.Child("Ragdoll");
                // Use the original pickup test and action without re-running
                // RagdollScript's unrelated body movement for a second time.
                var spawner=rag.Child("BloodPoolSpawner");
                spawner.TryAdd("enabled",1);
                ContactBlock("RagdollScript","Update",rag,0x03b1,0x0466);
                if(rag.Int("Cauterizable")==0)return false;
                ContactBlock("RagdollScript","Update",rag,0x085a,0x0bfb);
                spawner.Child("gameObject")["active"]=0;
                SetCampusPose(TorchClip,0);
                return rag.Int("Cauterized")!=0;
            }
            default:return false;
        }
    }

    bool SetCoolerTrap(Slot cooler){
        var tr=cooler.Child("transform");
        var origin=At(tr);
        if(origin.Y>.1f&&Math.Abs(origin.Y-4)>.1f&&Math.Abs(origin.Y-8)>.1f&&Math.Abs(origin.Y-12)>.1f){
            notification="Set it on the ground!";
            return false;
        }
        // WaterCoolerScript.CheckForWallInFront scales the trigger to one
        // of four lengths. Sample the actual floor, including closed gaps.
        var direction=Pos(Facing(Angle(tr)));
        float size=0;
        for(int i=0;i<4;i++){
            if(!nav!.CanWalk(origin,origin+direction*(i+.5f)))break;
            size+=.25f;
        }
        if(size==0){notification="Too close to wall!";return false;}
        cooler["StripTrapParentSize"]=size;
        Run("WaterCoolerScript","RememberStringLength",cooler);
        var trigger=cooler.Child("Tripwire");
        trigger.Child("transform")["position"]=Values(origin+direction*(1.7f*size)+Vector3.UnitY*.2f);
        trigger.Child("Spawn")["position"]=Values(origin+direction*.11f+Vector3.UnitY*1.31f);
        var points=trigger.ArrayOf("PuddleSpawn");
        for(int i=1;i<points.Length;i++)
            ((Slot)points[i]!)["position"]=Values(origin+direction*(.85f*i*size));
        ContactBlock("WaterCoolerScript","Update",cooler,0x0541,0x0629);
        root["CreatingTripwireTrap"]=0;
        return cooler.Int("TrapSet")!=0;
    }

    sealed partial class ArcadeRuntime
    {
        // Reuse the water bridge's real LiquidColliderScript, including its
        // immunity rules, dodge animation and wash-up route.
        public void DeviceSplash(Resident student,bool gas,bool blood,bool paint){
            var point=new Slot();
            CampusTransform(point,null,Point(student.Position+Vector3.UnitY*.9f),Quat(Quaternion.Identity));
            var go=new Slot{{"active",1},{"transform",point}};
            var hit=new Slot{{"gameObject",go},{"transform",point},{"Gas",I(gas)},{"Blood",I(blood)},
                {"Brown",I(paint)},{"Static",1},{"Splash",new Slot()}};
            WetContact(new Slot(),hit,student);
        }
    }

    void SplashFromDevice(Resident p,bool gas=false,bool blood=false,bool paint=false){
        if(water==null||!AvailableContact(p))return;
        var previous=(arcade,inSchoolEvent,disposalAction);
        try{
            arcade=water;inSchoolEvent=true;disposalAction=false;
            water.DeviceSplash(p,gas,blood,paint);
        }finally{(arcade,inSchoolEvent,disposalAction)=previous;}
    }

    static Slot DeviceCollider(Resident p){
        var go=p.Script.Child("gameObject");
        go["StudentScript"]=p.Script;go["layer"]=9;
        return new Slot{{"gameObject",go},{"transform",p.Transform}};
    }

    void StepCooler(Slot cooler){
        if(cooler.Num("Timer")>0)Run("WaterCoolerScript","Update",cooler);
        if(cooler.Int("TrapSet")==0||root.Int("InClass")!=0)return;
        var wire=cooler.Child("Tripwire");
        Run("StringTrapScript","Update",wire);
        if(cooler.Int("TrapSet")==0){changedProp=true;return;}
        var center=At(wire.Child("transform"));
        var forward=Pos(Facing(Angle(cooler.Child("transform"))));
        float half=2f*cooler.Num("StripTrapParentSize");
        foreach(var p in order){
            if(!AvailableContact(p)||p.Paused||p.Script.Int("WaterRoute")!=0||p.Script.Int("DeviceMotion")!=0)continue;
            var offset=p.Position-center;
            if(Math.Abs(offset.Y)>.45f||Math.Abs(Vector3.Dot(offset,forward))>half+.18f||
                Math.Abs(offset.X*forward.Z-offset.Z*forward.X)>.43f)continue;
            var path=p.Script.Child("Pathfinding");
            // Browser residents are moved on the school grid. Bind their
            // locomotion here only if no event has explicitly paused it.
            if(path.Int("canMove")==0&&p.Pose is not (1 or 2 or 34)&&p.FrameStart==p.Position)continue;
            bool gas=cooler.Int("Gasoline")!=0,blood=cooler.Int("Blood")!=0,paint=cooler.Int("BrownPaint")!=0;
            var prior=path.Read("canMove");
            try{
                path["canMove"]=1;
                Run("StringTrapScript","OnTriggerStay",wire,DeviceCollider(p));
            }finally{path["canMove"]=prior;}
            if(cooler.Int("TrapSet")!=0)continue;
            changedProp=true;
            if(cooler.Int("Empty")!=0){
                if(!gas&&!blood&&!paint)
                    foreach(var point in wire.ArrayOf("PuddleSpawn").OfType<Slot>())AddDevicePuddle(At(point));
                SplashFromDevice(p,gas,blood,paint);
            }
            break;
        }
    }

    bool SpillGround(){
        var tr=root.Child("transform");
        var at=At(tr);
        var ahead=at+Pos(Facing(Angle(tr)));
        return nav?.FloorBelow(ahead+Vector3.UnitY) is float floor&&Math.Abs(floor-at.Y)<.35f&&nav.CanWalk(at,Vector3.Lerp(at,ahead,.5f));
    }

    bool BeginDeviceSpill(Slot bucket){
        if(!SpillGround()){notification="Not here!";return false;}
        var previous=bucket.Read("NewestPuddle");
        // Spill still tests the game's forbidden locations. Keep the bucket
        // full if it rejects the action rather than running a phantom timer.
        Run("BucketScript","Spill",bucket);
        if(bucket.Read("NewestPuddle") is not Slot puddle||puddle==previous)return false;
        AddDevicePuddle(At(puddle.Child("transform")));
        ContactBlock("BucketScript","Update",bucket,0x0b24,0x0b5d);
        // The browser calls BucketScript.Update separately to draw the fluid.
        // Handle its missing ground-raycast branch on the school grid here.
        bucket["EmptySlowly"]=0;
        bucket["DeviceSpillTime"]=0f;
        manager["DeviceSpill"]=bucket;
        return true;
    }

    void StepDeviceSpill(float dt){
        if(manager.Read("DeviceSpill") is not Slot bucket)return;
        float elapsed=bucket.Num("DeviceSpillTime")+dt;
        bucket["DeviceSpillTime"]=elapsed;
        if(bucket.Int("Spilling")==0||bucket.Int("Full")!=0||root.Read("PickUp")!=bucket.Read("PickUp")||elapsed>=5f){
            if(bucket.Int("Spilling")!=0&&bucket.Int("Full")==0)Run("BucketScript","Empty",bucket);
            manager["DeviceSpill"]=null;
            return;
        }
        if(bucket.Int("Puddles")>=9)return;
        float timer=bucket.Num("SpillTimer")+dt;
        bucket["SpillTimer"]=timer;
        if(timer<=.5f&&Vector3.Distance(At(root.Child("transform")),Pos(bucket.Child("LastSpillPosition")))<=.75f||!SpillGround())return;
        var previous=bucket.Read("NewestPuddle");
        ContactBlock("BucketScript","Update",bucket,0x0fb6,0x0fdf);
        if(bucket.Read("NewestPuddle") is Slot puddle&&puddle!=previous)AddDevicePuddle(At(puddle.Child("transform")));
    }

    void DetectLooseWater(Slot power){
        var outlet=power.Child("PowerOutlet");
        if(outlet.Int("Sabotaged")==0||power.Read("NewPuddleDetector") is not Slot detector)return;
        var point=At(outlet.Child("transform"));
        foreach(var p in DevicePuddles.OfType<Slot>()){
            var water=p.Child("gameObject");
            if(p.Int("DeviceStation")!=0||!NearDevice(At(p.Child("transform")),point,.68f))continue;
            var script=detector.Child("PuddleDetectorScript");
            script["PowerSwitch"]=power;
            Run("PuddleDetectorScript","OnTriggerEnter",script,new Slot{{"gameObject",water}});
            if(power.Read("NewPuddle")==water)p["DevicePower"]=power;
            break;
        }
    }

    // Keep water separate from the evidence pool list. Never let a water
    // spill increase the police blood count or be mistaken for a footprint.
    object?[] DevicePuddles=>manager.Read("DevicePuddles") as object?[]??[];
    Slot AddDevicePuddle(Vector3 at,int station=0){
        var existing=DevicePuddles;
        foreach(var water in existing.OfType<Slot>())
            if(NearDevice(at,At(water.Child("transform")),.3f))return water;
        var tr=new Slot{{"position",Values(at)}};
        var go=new Slot{{"transform",tr},{"active",1},{"tag","Puddle"}};
        var puddle=go.Child("BloodPoolScript");
        puddle["Water"]=1;puddle["transform"]=tr;puddle["gameObject"]=go;puddle["DeviceStation"]=station;
        puddle.Child("Electricity");
        manager["DevicePuddles"]=existing.TakeLast(63).Append(puddle).ToArray();
        changedProp=true;
        return puddle;
    }

    object[] DeviceView(){
        List<object> entries=[];
        void Add(int site,string kind,Vector3 at,float radius,bool live=false,float yaw=0){
            entries.Add(new{site,at=Coordinates(at),kind,radius,wet=kind=="water",live,yaw});
        }
        foreach(var outlet in powerOutlets.Values){
            var s=outlet.Script;
            if(s.Int("PluggedIn")==0)continue;
            var t=s.Child("transform");
            Add(outlet.Key,s.Int("Sabotaged")==0?"strip":"damaged",At(t),.25f,s.Child("PowerSwitch").Int("On")!=0,Angle(t));
        }
        foreach(var cooler in waterCoolers.Values){
            var s=cooler.Script;
            if(s.Int("TrapSet")!=0)
                Add(cooler.Key,"wire",At(s.Child("Tripwire").Child("transform")),2f*s.Num("StripTrapParentSize"),yaw:Angle(s.Child("transform")));
        }
        foreach(var station in drinkStations.Values){
            var s=station.Script;
            if(s.Child("Puddle").Int("active")==0)continue;
            var power=s.Child("PowerSwitch");
            var at=At(s.Child("Puddle").Child("transform"));
            bool live=power.Int("On")!=0&&power.Child("Electricity").Int("active")!=0&&NearDevice(at,At(power.Child("Electricity").Child("transform")),.3f);
            Add(station.Key,"water",at,.65f,live||s.Read("DevicePuddle") is Slot water&&water.Num("ElectroTimer")>0);
        }
        if(IdolWeek&&StageObject(StagePower,2).Int("active")!=0)Add(StageTrigger,"water",stagePool,.65f,StageLive);
        int index=0;
        foreach(var p in DevicePuddles.OfType<Slot>()){
            if(p.Int("DeviceStation")!=0)continue;
            bool active=p.Read("DevicePower") is Slot power&&power.Int("On")!=0&&power.Read("NewPuddle")==p.Read("gameObject");
            Add(--index,"water",At(p.Child("transform")),.65f,active||p.Num("ElectroTimer")>0);
        }
        return entries.ToArray();
    }

    void BeginDeviceReaction(Resident p,int type){
        var actor=p.Script;
        if(actor.Int("Dying")==0)return;
        if(actor.Read("DrinkingFountain") is Slot station){
            station["Occupied"]=0;
            station.Child("WaterStream")["isPlaying"]=0;
        }
        actor["WaterRoute"]=actor["WaterMotion"]=actor["Splashed"]=0;
        actor["DeviceMotion"]=type;
        var clip=(string)actor[type==5?"ElectroAnim":"BurningAnim"]!;
        var anim=actor.Child("CharacterAnimation");
        anim["clip"]=clip;
        var track=anim.Child(clip);
        track["speed"]=type==5?.85f:1f;
        track["time"]=type==5?2f:0f;
        track["length"]=type==5?10.416667f:9.966667f;
        p.Pose=20;
    }

    void StepDeviceReaction(Resident p,float dt){
        var actor=p.Script;
        int type=actor.Int("DeviceMotion");
        var clip=(string)actor[type==5?"ElectroAnim":"BurningAnim"]!;
        var anim=actor.Child("CharacterAnimation");
        anim["clip"]=clip;
        var track=anim.Child(clip);
        float time=track.Num("time")+dt*track.Num("speed");
        track["time"]=time;
        if(time<track.Num("length"))return;
        if(type==5)actor["Electrocuted"]=1;
        FinishCampusIncident(p.Id,type,fallMotion:clip);
    }

    void StepCurrent(Vector3 center,Slot trigger,Slot? power){
        if(NearDevice(At(root.Child("transform")),center,.7f)&&root.Int("CanMove")!=0&&
            root.Int("WearingRaincoat")==0&&police.Num("Timer")>1f)SetCampusLoss("Comatose");
        foreach(var p in order){
            if(!AvailableContact(p)||!NearDevice(p.Position,center,.72f)||p.Script.Int("Dodging")!=0)continue;
            EnsureStudentEliminationFields(p.Script);
            Run("ElectrifiedPuddleScript","OnTriggerEnter",trigger,DeviceCollider(p));
            if(p.Script.Int("Electrified")!=0)BeginDeviceReaction(p,5);
            else if(p.Script.Int("Dodging")!=0){
                p.Script["WaterRoute"]=p.Script["WaterMotion"]=1;
                var dodge=p.Script.Child("CharacterAnimation").Child((string)p.Script["DodgeAnim"]!);
                dodge["speed"]=1f;dodge["time"]=0f;
                if(dodge.Num("length")==0)dodge["length"]=1f;
            }
            if(power!=null&&power.Int("On")==0){power.Child("Electricity")["active"]=0;changedProp=true;break;}
        }
    }

    void StepElectrical(){
        foreach(var ep in electricPuddles.Values){
            var trigger=ep.Script;
            if(trigger.Read("PowerSwitch") is not Slot power||trigger.Read("gameObject")!=power.Read("Electricity")||power.Int("On")==0||
                power.Child("Electricity").Int("active")==0||power.Child("PowerOutlet").Int("Sabotaged")==0)continue;
            StepCurrent(At(power.Child("Electricity").Child("transform")),trigger,power);
        }
        foreach(var puddle in DevicePuddles.OfType<Slot>()){
            if(puddle.Num("ElectroTimer")<=0)continue;
            StepCurrent(At(puddle.Child("transform")),puddle.Child("DeviceTrigger"),null);
            Run("BloodPoolScript","Update",puddle);
            if(puddle.Num("ElectroTimer")==0)changedProp=true;
        }
    }

    static void StepBatteryFlight(Slot item,float dt){
        // The rigid body was released by PickUpScript. The browser uses
        // the same school collision grid as a dropped tool for its landing.
        float remaining=Math.Max(0,item.Num("DeviceFlight")-dt);
        item["DeviceFlight"]=remaining;
        var point=Vector3.Lerp(Pos(item.Child("DeviceStart")),Pos(item.Child("DeviceLanding")),1-remaining/BatteryFlight);
        point.Y+=4.905f*remaining*(BatteryFlight-remaining);
        item.Child("transform")["position"]=Values(point);
    }

    void StepBattery(Slot item,Vector3 at){
        if(item.Num("DeviceFlight")>0||item.Int("Broken")!=0||item.Int("placed")==0||root.Read("PickUp")==item||!FreeDevice(item))return;
        foreach(var station in drinkStations.Values){
            var puddle=station.Script.Child("Puddle");
            if(puddle.Int("active")!=0&&NearDevice(at,At(puddle.Child("transform")),.68f))
                station.Script["DevicePuddle"]=AddDevicePuddle(At(puddle.Child("transform")),station.Key);
        }
        foreach(var puddle in DevicePuddles.OfType<Slot>()){
            if(!NearDevice(at,At(puddle.Child("transform")),.68f))continue;
            Run("BloodPoolScript","OnTriggerEnter",puddle,item.Child("MyCollider"));
            changedProp=true;
            if(item.Int("Broken")!=0)break;
        }
    }

    void StepOpenFlame(Slot item,Vector3 point){
        if(!Lit(item)||item.Read("DeviceTrigger") is not Slot trigger)return;
        foreach(var p in order){
            if(!AvailableContact(p)||p.Id<=1||p.Script.Int("Gas")==0||p.Script.Int("Wet")==0||
                !NearDevice(p.Position,point,.48f))continue;
            EnsureStudentEliminationFields(p.Script);
            Run("MatchTriggerScript","OnTriggerEnter",trigger,DeviceCollider(p));
            if(p.Script.Int("Burning")!=0)BeginDeviceReaction(p,1);
        }
    }

    void StepGasLeak(Slot leak){
        if(leak.Int("DeviceTriggered")!=0||gasTrigger==null)return;
        var where=At(gasTrigger.Script.Child("transform"));
        var explosion=leak.Child("GasExplosion");
        if(leak.Int("enabled")!=0&&leak.Child("gameObject").Int("active")!=0&&root.Read("PickUp") is Slot held&&Lit(held))
            Run("GasLeakScript","Update",leak);
        if(explosion.Int("active")==0)return;
        leak["DeviceTriggered"]=1;
        foreach(var p in order){
            if(!AvailableContact(p)||p.Id<=1||Vector3.DistanceSquared(p.Position+Vector3.UnitY,where)>4f)continue;
            EnsureStudentEliminationFields(p.Script);
            Run("InstantDeathColliderScript","OnTriggerEnter",gasTrigger.Script,DeviceCollider(p));
            if(p.Script.Int("DeathType")==11)FinishCampusIncident(p.Id,11,fallMotion:p.Script.Read("BurningAnim") as string);
        }
        gasTrigger.Script.Child("ScorchMarks")["active"]=1;
        if(root.Int("Struggling")==0&&root.Int("Attacking")==0&&
            Vector3.DistanceSquared(At(root.Child("transform"))+Vector3.UnitY,where)<=4f)SetCampusLoss("Dead");
    }

    void StepWateringCan(Resident moeko){
        var s=moeko.Script;
        if(s.Int("PyroUrge")==0||!moeko.Arrived||!AvailableContact(moeko)||moeko.Paused||
            s.Int("WaterRoute")!=0||s.Int("InEvent")!=0||s.Int("Following")!=0||s.Int("Alarmed")!=0||s.Int("Fleeing")!=0)return;
        var current=moeko.Current.Action;
        if(current is "Socialize" or "Gaming"){
            Run("StudentScript","UpdatePyroUrge",s);
            if(s.Int("PyroPhase")!=1||s.Read("CurrentDestination")!=manager.Read("PyroSpot"))return;
        }else if(current=="LightFire"){
            if(s.Int("PyroPhase")==4)EnsureStudentEliminationFields(s);
            s["DistanceToPlayer"]=Vector3.Distance(moeko.Position,At(root.Child("transform")));
            var anim=s.Child("CharacterAnimation");
            anim.Child("f02_startFire_00")["length"]=16f;
            anim.Child("f02_waterPlant_00")["length"]=5f;
            var previous=inSchoolEvent;
            try{
                inSchoolEvent=true;
                ContactBlock("StudentScript","UpdateRoutine",s,0xc2a7,0xe8cd);
            }finally{inSchoolEvent=previous;}
            if(s.Int("Burning")!=0){BeginDeviceReaction(moeko,1);return;}
            if(s.Read("CurrentDestination")==manager.Read("PyroSpot")){
                s["DeviceMotion"]=42;
                if(anim.Read("clip") is string clip)anim.Child(clip)["time"]=s.Num("PyroTimer");
                return;
            }
            s["DeviceMotion"]=0;
        }else return;
        moeko.Plan=Schedule(s);
        SetPhase(moeko,moeko.Phase);
    }

    bool NeedsDeviceSteps=>schoolRobot?.Script.Int("Hunting")==1||root.Int("Cauterizing")!=0||root.Int("TranquilHiding")!=0||manager.Read("DeviceSpill")!=null||
        order.Any(p=>!p.Finished&&(p.Script.Int("DeviceMotion")!=0||p.Script.Int("IndirectMotion")!=0||
            p.Id==12&&p.Script.Int("PyroUrge")!=0&&(manager.Int("GasInWateringCan")!=0||p.Current.Action=="LightFire")))||
        waterCoolers.Values.Any(p=>p.Script.Int("TrapSet")!=0||p.Script.Num("Timer")>0)||
        gasLeaks.Values.Any(p=>p.Script.Int("DeviceTriggered")==0&&p.Script.Child("gameObject").Int("active")!=0)||
        powerSwitches.Values.Any(p=>p.Script.Child("Electricity").Int("active")!=0)||
        devicePickups.Values.Any(p=>p.Script.Num("DeviceFlight")>0||p.Script.Int("DeviceMoved")!=0&&Lit(p.Script))||
        DevicePuddles.OfType<Slot>().Any(p=>p.Num("ElectroTimer")>0);

    (Vector3 Floor,bool Visible) PlaceDevice(Prop p){
        var player=root.Child("transform");
        var s=p.Script;
        var t=s.Child("transform");
        bool carried=root.Read("PickUp")==s;
        var yaw=Angle(carried?player:t);
        var floor=carried?At(player)+Pos(Facing(yaw))*.48f:At(t);
        bool visible=s.Child("gameObject").Int("active")!=0&&!Bagged(s);
        SetCampusProp((int)p.Tid,carried?floor+Vector3.UnitY*(p.Name=="Water cooler"?.25f:.93f):floor,yaw,visible);
        return (floor,visible);
    }

    void StepDeviceActions(float dt){
        foreach(var p in order){
            if(!p.Finished&&p.Script.Int("DeviceMotion") is 1 or 5)StepDeviceReaction(p,dt);
        }
        if(manager.Int("Eighties")!=0&&people.TryGetValue(12,out var moeko))StepWateringCan(moeko);
        if(root.Int("Cauterizing")!=0&&root.Read("PickUp") is Slot held&&held.Read("BlowtorchScript") is Slot torch)
            SetCampusPose(TorchClip,torch.Num("Timer"));
        StepDeviceSpill(dt);
        foreach(var p in waterCoolers.Values)StepCooler(p.Script);
        foreach(var p in devicePickups.Values){
            var s=p.Script;
            if(s.Int("DeviceMoved")==0)continue;
            if(s.Num("DeviceFlight")>0)StepBatteryFlight(s,dt);
            var (floor,visible)=PlaceDevice(p);
            if(!visible)continue;
            if(s.Int("OpenFlame")!=0)StepOpenFlame(s,floor);
            if(s.Int("CarBattery")!=0)StepBattery(s,floor);
        }
        foreach(var p in gasLeaks.Values)StepGasLeak(p.Script);
        StepElectrical();
    }
}
