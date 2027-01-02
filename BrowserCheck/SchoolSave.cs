using System.Text.Json;
using Microsoft.JSInterop;
using System.Numerics;

sealed partial class Player
{
    const int SchoolBindings=9;
    Slot fileMenu=>phone.Child("SaveLoadMenu");
    string fileAction="";
    int SchoolProfile=>preferences.Int("Profile");
    int SchoolOwner=>preferences.Int("Profile_"+SchoolProfile+"_PlaythroughID");
    string SlotKey(int slot)=>"Profile_"+SchoolProfile+"_Slot_"+slot+"_DateTime";
    void CheckSchoolFile(int n){
        if(script!="YandereScript"||scene!="SchoolScene"||manager.Int("MissionMode")!=0
            ||!ValidSlot(SchoolProfile)||n is <1 or >10)throw new InvalidOperationException("School slot unavailable.");
    }
    public string SchoolFiles(string summary){
        if(script is not ("YandereScript" or "HomeClockScript"))throw new InvalidOperationException(scene);
        if(summary.Length!=0){
            var slots=JsonSerializer.Deserialize<JsonElement>(summary);
            for(int n=1;n<=10;n++){
                var key=n.ToString();
                bool valid=slots.TryGetProperty(key,out var record)&&record.ValueKind==JsonValueKind.Object
                    &&record.TryGetProperty("owner",out _);
                preferences[SlotKey(n)]=valid?record.GetProperty("label").GetString():"";
                preferences["SaveSlot_"+n+"_PlaythroughID"]=valid?record.GetProperty("owner").GetInt32():0;
            }
        }
        return JsonSerializer.Serialize(new{profile=SchoolProfile,owner=SchoolOwner});
    }
    object SaveMenuState(){
        int slot=fileMenu.Int("Selected");
        return new{
            action=fileAction,slot,profile=SchoolProfile,owner=SchoolOwner,
            label=preferences.Read(SlotKey(slot))??"",
            warning=fileMenu.Child("WarningWindow").Int("active")!=0,
            confirm=fileMenu.Child("ConfirmWindow").Int("active")!=0,
            saving=fileMenu.Int("Saving")!=0
        };
    }
    static Slot ResidentState(Resident p)=>new(){
        ["id"]=p.Id,["phase"]=p.Phase,["next"]=p.Next,["waypoint"]=p.Waypoint,["pose"]=p.Pose,
        ["leader"]=p.Leader,["yaw"]=p.Yaw,["speed"]=p.Speed,["wait"]=p.Wait,["steer"]=p.SteerTimer,
        ["at"]=Vec(p.Position.X,p.Position.Y,p.Position.Z),["paused"]=p.Paused,["arrived"]=p.Arrived,["finished"]=p.Finished,
        ["path"]=p.Path.Select(v=>Vec(v.X,v.Y,v.Z)).ToArray()
    };
    static Resident ReadResident(Slot item,Slot actor){
        var plan=Schedule(actor);
        int phase=item.Int("phase"),waypoint=item.Int("waypoint");
        if(phase<0||phase>=plan.Length||waypoint<0||waypoint>=Math.Max(1,plan[phase].Patrol.Length))
            throw new InvalidDataException("Invalid student schedule.");
        return new Resident{
            Id=item.Int("id"),Script=actor,Transform=actor.Child("transform"),Plan=plan,
            Phase=phase,Next=item.Int("next"),Waypoint=waypoint,Pose=item.Int("pose"),Leader=item.Int("leader"),
            Yaw=item.Num("yaw"),Speed=item.Num("speed"),Wait=item.Num("wait"),SteerTimer=item.Num("steer"),
            Position=Pos(item.Child("at")),Paused=item.Int("paused")!=0,Arrived=item.Int("arrived")!=0,Finished=item.Int("finished")!=0,
            Path=item.ArrayOf("path").Cast<Slot>().Select(Pos).ToList()
        };
    }
    bool IsSchoolPreference(string key){
        string prefix="Profile_"+SchoolProfile+"_";
        return key.StartsWith(prefix,StringComparison.Ordinal)&&!key.StartsWith(prefix+"Slot_",StringComparison.Ordinal);
    }

    // View = x, y, z, camera yaw, pitch, zoom, actor heading, third person.
    // Store the browser's collision-resolved pose alongside the managed graph.
    public string SchoolSnapshot(int slot,string cameraState){
        CheckSchoolFile(slot);
        var view=JsonSerializer.Deserialize<float[]>(cameraState);
        if(view is not {Length:8}||view.Any(f=>!float.IsFinite(f)))throw new ArgumentException("Invalid camera.");
        var prefs=new Slot();
        foreach(var (key,value) in preferences)if(IsSchoolPreference(key))prefs[key]=value;
        var links=new object[pointers.Count*3];int i=0;
        foreach(var ((file,id),target) in pointers){
            links[i++]=file;links[i++]=id;links[i++]=target;
        }
        var resources=new object[guiResources.Count*2];i=0;
        foreach(var pair in guiResources){resources[i++]=pair.Key;resources[i++]=pair.Value;}
        var state=new Slot{
            ["bindings"]=SchoolBindings,["build"]=RuntimeCheck.Expected,["profile"]=SchoolProfile,["owner"]=SchoolOwner,["slot"]=slot,
            ["view"]=view.Cast<object>().ToArray(),["links"]=links,["prefs"]=prefs,
            ["started"]=started.Cast<object>().ToArray(),["images"]=resources,
            ["actors"]=pupils.ToArray(),["residents"]=order.Select(ResidentState).ToArray(),
            ["cans"]=cans.ToArray(),["notices"]=notifications.ToArray(),
            ["campusActions"]=SaveCampusActions(),
            ["doors"]=animating.Keys.Cast<object>().ToArray(),["snacks"]=snacks,["drinks"]=drinks,
        };
        return JsonSerializer.Serialize(SchoolState.Pack(state));
    }

    public string SchoolResume(int slot,string encoded){
        CheckSchoolFile(slot);
        var nodes=SchoolState.Unpack(encoded);
        var state=(Slot)nodes[0];
        static InvalidDataException Invalid()=>new("This school file is incompatible with the current playthrough.");
        if(state.Int("profile")!=SchoolProfile||state.Int("owner")!=SchoolOwner||state.Int("slot")!=slot
            ||state.Read("build") as string!=RuntimeCheck.Expected)throw Invalid();
        var view=state.ArrayOf("view").Cast<float>().ToArray();
        if(view.Length!=8||view.Any(n=>!float.IsFinite(n))||Math.Abs(view[0])>500||Math.Abs(view[1])>150||Math.Abs(view[2])>500)throw Invalid();

        var links=state.ArrayOf("links");
        var targets=new Dictionary<Slot,Slot>();
        var addresses=new Dictionary<(int,long),Slot>();
        for(int i=0;i<links.Length;i+=3){
            var address=((int)links[i]!, (long)links[i+1]!);
            var value=(Slot)links[i+2]!;
            if(pointers.TryGetValue(address,out var live))targets.Add(value,live);
            addresses.Add(address,value);
        }
        // Verify the scene bindings and field types before touching live objects.
        var backed=targets.Values.ToHashSet();
        // The first browser release didn't bind these controllers and panels.
        // Its graph may contain an empty pointer for a newly loaded component.
        bool legacy=!state.ContainsKey("bindings");
        int bindingVersion=legacy?1:state.Int("bindings");
        if(!legacy&&(bindingVersion<2||bindingVersion>SchoolBindings))throw Invalid();
        // Two releases used version 3. One added the scheme HUD and the
        // other added campus equipment. Both can have empty component links.
        bool upgrade=bindingVersion<4;
        var optional=new HashSet<Slot>();
        if(legacy){
            foreach(var (name,node) in items){
                if(name is AmbientType or "SisterScriptsScript" or "GenericRivalEventScript"
                    or "TrailWindowScript" or "OsanaVendingMachineEventScript" or "HeadmasterScript"
                    or "DelinquentVoicesScript" or "ConvoManagerScript" or "MaskScript"
                    or "CardboardBoxScript" or "OsanaPoolEventScript")optional.Add(node);
            }
        }
        if(bindingVersion<9){
            foreach(var (name,node) in items)
                if(name is "ConsoleLogScript" or "DebugEnablerScript" or "ChainScript")optional.Add(node);
            if(pointers.TryGetValue((0,273754),out var prompt))optional.Add(prompt);
        }
        if(bindingVersion<8){
            foreach(var (name,node) in items)
                if(name is "CarryableCardboardBoxScript")optional.Add(node);
        }
        if(bindingVersion<7){
            foreach(var (name,node) in items)
                if(name is "RobotChanScript" or "CabinetDoorScript")optional.Add(node);
        }
        if(bindingVersion<6){
            foreach(var (name,node) in items)
                if(name is "MaskingTapeScript" or "GenericPromptScript" or "StringTrapScript" or "SabotageAirUnitScript" or "InstantDeathColliderScript"
                    or "BucketPourScript" or "DeathColliderScript" or "PillowScript" or "DisplayCaseScript")optional.Add(node);
        }
        if(upgrade){
            // Last PromptScript in the new table belongs to the added props.
            if(pointers.TryGetValue((0,274196),out var prompt))optional.Add(prompt);
            foreach(var (name,node) in items){
                if(name is "MopScript" or "MopHeadScript" or "ManholeScript" or "DumpsterHandleScript"
                    or "FallCheckerScript" or "TarpScript" or "MechaScript"
                    or "PowerSwitchScript" or "PowerOutletScript" or "ElectrifiedPuddleScript" or "WaterCoolerScript"
                    or "MatchTriggerScript" or "BlowtorchScript" or "GasLeakScript" or "BarrelScript"
                    or "FallingObjectScript" or "StudentCrusherScript" or "FanCoverScript" or "CutRopeScript"
                    or "RooftopScript" or "DrainPoolScript" or "PoolSwitchScript" or "PoolSignScript"
                    or "ToiletEventScript" or "BatheEventScript"
                    or "TranqDetectorScript" or "HomePrisonerScript" or "HomePrisonerChanScript"
                    or "PrisonerManagerScript" or "PrisonerBanterScript" or "HomePantyChangerScript"
                    or "HomePantiesScript" or "HomeVideoCameraScript" or "HomeYandereDetectorScript"
                    or "MatchmakingResultsWindowScript" or "SuitorBoostScript" or "RoseBushScript"
                    or "RingScript" or "RingEventScript" or "RingTheftScript" or "IDCardScript"
                    or "AnswerSheetScript" or "SafeScript" or "LockpickScript" or "CigsScript"
                    or "SakeScript"
                    or "MetalDetectorScript" or "TrespassScript" or "HidingSpotScript"
                    or "LightSwitchScript" or "BugScript" or "PhoneJammerScript"
                    or "DelinquentScript" or "JournalistScript" or "SnappedYandereScript"
                    or "LowRepGameOverScript" or "SanityPillsScript" or "AlphabetScript")optional.Add(node);
            }
        }
        // Only panels introduced after this save are allowed to be absent.
        // Keep validating every original control before rebinding live state.
        foreach(var n in guiTree){
            bool added=n.Tag switch{
                "Vision" or "VisionTag" or "Trail" or "Office"=>legacy,
                "SchemeHud"=>upgrade,
                "Note"=>bindingVersion<5,
                "Snap"=>bindingVersion<9,
                "Loss"=>bindingVersion<9&&n.Id is 143332 or 164095 or 146001 or 165070 or 185498
                    or 153942 or 183848 or 129165 or 154423 or 132157 or 141596 or 108175 or 182248
                    or 188293 or 132914 or 146100 or 186968 or 147282 or 170368 or 154019 or 171336 or 108822,
                _=>false
            };
            if(!added)continue;
            optional.Add(n.Go);optional.Add(n.Transform);
            foreach(var w in n.Widgets)optional.Add(w.Value);
        }
        bool Missing(Slot slot)=>!backed.Contains(slot)&&!optional.Contains(slot);
        if(items.Any(p=>Missing(p.Value))||guiTree.Any(n=>Missing(n.Go)||Missing(n.Transform)
             ||n.Widgets.Any(w=>Missing(w.Value))))throw Invalid();
        var prefs=state.Child("prefs");
        if(prefs.Count>35000||prefs.Any(p=>!IsSchoolPreference(p.Key)||p.Value is not (string or int or long or float or double)))throw Invalid();
        if(prefs.Int("Profile_"+SchoolProfile+"_PlaythroughID")!=SchoolOwner)throw Invalid();
        var actors=state.ArrayOf("actors").Cast<Slot>().ToDictionary(p=>p.Int("StudentID"));
        if(actors.Count>100||actors.Keys.Any(n=>n is <1 or >100))throw Invalid();
        var residents=state.ArrayOf("residents").Cast<Slot>().ToArray();
        if(residents.Length!=0&&residents.Length!=actors.Count||nav!=null&&residents.Length==0)throw Invalid();
        if(residents.Select(r=>r.Int("id")).Distinct().Count()!=residents.Length)throw Invalid();
        foreach(var row in residents)_=ReadResident(row,actors[row.Int("id")]);
        var doorIds=state.ArrayOf("doors").Cast<int>().ToArray();
        if(doorIds.Any(id=>!doors.ContainsKey(id)))throw Invalid();
        var images=state.ArrayOf("images");
        var available=guiResources.Values.ToHashSet();
        for(int i=0;i<images.Length;i+=2){
            if(images[i] is not Slot||images[i+1] is not string key)throw Invalid();
            // The portrait taken during customization is a single in-memory
            // handle. player.js falls back to the installed first portrait.
            if(key!="portrait/Live/1"&&!available.Contains(key)&&!System.Text.RegularExpressions.Regex.IsMatch(key,@"^(portrait/(1989|2026|Custom)/[0-9]{1,3}|school-thumb/[0-9]{1,2}|photo/(?:[1-9]|1[0-9]|2[0-5]))$"))throw Invalid();
        }
        var titles=state.ArrayOf("started").Cast<string>().ToArray();
        foreach(var k in new[]{"notices","cans"})if(state.ArrayOf(k).Any(v=>v is not Slot))throw Invalid();

        if(bindingVersion<SchoolBindings){
            // Fill new bindings before redirecting slots. A legacy graph can
            // already reference a newly bound controller via its prompt,
            // collider, transform or pickup. Preserve all saved field values.
            foreach(var (record,live) in targets)
                foreach(var (name,value) in live)record.TryAdd(name,value);
        }
        SchoolState.Rebind(nodes,targets);
        foreach(var (address,value) in addresses)pointers.TryAdd(address,value);
        foreach(var k in preferences.Keys.Where(IsSchoolPreference).ToArray())preferences.Remove(k);
        foreach(var pair in prefs)preferences[pair.Key]=pair.Value;
        started.Clear();started.UnionWith(titles);
        if(bindingVersion>=5)guiResources.Clear();
        for(int i=0;i<images.Length;i+=2)guiResources[(Slot)images[i]!]=(string)images[i+1]!;
        notifications.Clear();notifications.AddRange(state.ArrayOf("notices").Cast<Slot>());
        cans.Clear();cans.UnionWith(state.ArrayOf("cans").Cast<Slot>());
        snacks=state.Int("snacks");drinks=state.Int("drinks");
        animating.Clear();
        foreach(int id in doorIds)animating[id]=doors[id];
        pupils.Clear();pupils.AddRange(state.ArrayOf("actors").Cast<Slot>());
        order.Clear();people.Clear();
        foreach(var row in residents){
            var resident=ReadResident(row,actors[row.Int("id")]);
            order.Add(resident);people.Add(resident.Id,resident);
        }
        crowdState=new float[order.Count*6];
        ResetReactions(true);
        ResetHearing();
        scale=1f;delta=1f/30;fuel=1500000;key="";horizontal=vertical=0;requested="";fileAction="";
        partner=null;
        preferences["LoadingSave"]=0;preferences["SaveSlot"]=slot;
        root.Child("transform")["position"]=Vec(view[0],view[1],view[2]);
        Run("PauseScreenScript","DisableEverything",phone);
        Run("PauseScreenScript","ExitPhone",phone);
        phone["CorrectingTime"]=0;phone["Sideways"]=0;phone["PressedB"]=0;
        // ExitPhone may change movement. Keep control with the conversation
        // or the group intervention until its original controller releases it.
        if(liveHelp!=null)root["CanMove"]=0;
        else if(manager.Int("PinningDown")==0&&!OverheadShot)root["CanMove"]=1;
        root["CanMoveTimer"]=0f;
        toolState.Clear();
        if(legacy){PrepareVending();RestoreWearables();}
        else if(bindingVersion<4&&Heavy.Read("Yandere")==null)PrepareWeight();
        if(upgrade)PrepareSchemeGuide();
        if(PoolNotice.Read("Yandere")==null)PreparePoolSign();
        if(upgrade)RestoreRoomPeriod();
        RestoreCampusActivities();
        PrepareHandling(true);
        // Slots can come from a different weekday of the playthrough.
        PrepareAmbient(SchoolData.GetProperty("events"),true);
        PrepareClassicMeetings(true);
        RestoreDialogue();
        RestoreOffice();
        ConfigureDetectors(restoring:true);
        ClassicLine(ClassicMeetingAt(schoolClock.Num("HourTime")));
        RestoreCampusActions(state.Read("campusActions") as Slot);
        ApplySchoolStance(root.Child("Stance").Int("current"));
        return CampusView(view);
    }
    string CampusView(float[] view){
        return JsonSerializer.Serialize(new{
            loaded=true,view,stance=playerStance,standingHeight=root.Child("MyController").Num("height"),hour=schoolClock.Num("HourTime"),
            fallen=fallenStudents.Select(p=>new{
                id=p.Id,position=Coordinates(p.Position),yaw=p.Yaw,
                clip=p.Script.Read("FallMotion"),time=p.Script.Num("FallTime")
            }),
            doors=doors.Select(kv=>new object[]{
                kv.Key,kv.Value.Int("Open"),kv.Value.Int("Locked"),
                kv.Value.ArrayOf("Doors").OfType<Slot>().SelectMany(t=>new[]{
                    t.Child("localPosition").Num("x"),t.Child("localPosition").Num("z"),t.Child("localEulerAngles").Num("y")
                }).ToArray(),animating.ContainsKey(kv.Key)
            })
        });
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolFiles(string summary)=>live!.SchoolFiles(summary);
    [JSInvokable] public static string SchoolSnapshot(int slot,string view)=>live!.SchoolSnapshot(slot,view);
    [JSInvokable] public static string SchoolResume(int slot,string state)=>live!.SchoolResume(slot,state);
}
