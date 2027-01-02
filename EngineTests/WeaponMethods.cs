using System.IO.Compression;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // A school-actions packet, as served to desktop or mobile, verifies both
    // rigs and provides the actual lengths passed by the browser.
    static Dictionary<string,float>[]? WeaponTracks(string[] args){
        var path=args.FirstOrDefault(s=>s.StartsWith("actions=",StringComparison.Ordinal));
        if(path==null)return null;
        using var input=File.OpenRead(path[8..]);
        bool compressed=input.ReadByte()==31&&input.ReadByte()==139;
        input.Position=0;
        using var packet=compressed?new GZipStream(input,CompressionMode.Decompress):(Stream)input;
        using var reader=new BinaryReader(packet);
        using var data=JsonDocument.Parse(reader.ReadBytes(reader.ReadInt32()));
        return data.RootElement.GetProperty("poses").EnumerateArray().Select(p=>
            p.GetProperty("clips").EnumerateObject().ToDictionary(c=>c.Name,c=>c.Value[0].GetSingle())).ToArray();
    }

    static readonly (int Site,int[] Contents)[] ExhibitTools=[
        (282660,[275520,282251]),(282457,[275882]),(278650,[279172,281323])
    ];
    void VisitExhibit(int site){
        var at=At(weaponDisplays[site].Script.Child("BreakSpot"));
        Move(at.X,at.Y,at.Z,0,0,0,false,.03f);
    }
    void GetExhibitKey(){
        var at=SoundVector(SchoolData.GetProperty("grid").GetProperty("weaponCase").GetProperty("key").GetProperty("at"));
        Move(at.X,at.Y-.7025f,at.Z,0,0,0,false,.03f);
        Carry("Case",0);
        EventRequire(inventory.Int("CaseKey")==1,"Case key unavailable");
    }
    bool OperateExhibit(int site,bool force){
        var frame=JsonSerializer.Deserialize<JsonElement>(CampusActions(force?"DisplayBreak":"DisplayUnlock",site,0));
        return frame.GetProperty("ok").GetBoolean();
    }
    void CheckWeaponDisplays(bool force,bool save){
        fuel=500000;
        Run("ClassGlobals","set_PhysicalGrade",null,force?1:0);
        Load("SchoolScene");Clock(30);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        EventRequire(weaponDisplays.Count==3,"Missing case controllers");
        void Roundtrip(){
            if(!save)return;
            var h=At(root.Child("transform"));
            var snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new[]{h.X,h.Y,h.Z,0,0,3,0,1})))!;
            SchoolResume(1,snapshot);
        }
        foreach(var (site,contents) in ExhibitTools){
            foreach(int item in contents){
                Carry("Take",item);
                EventRequire(Equipped==null&&LockedExhibit(item),"Accessible through closed display");
            }
            EventRequire(!OperateExhibit(site,force),"Remote display interaction");
            VisitExhibit(site);
            if(force)EventRequire(!OperateExhibit(site,false),"Opened without key");
            else{
                EventRequire(!OperateExhibit(site,true),"Opened without training");
                if(inventory.Int("CaseKey")==0){
                    EventRequire(!OperateExhibit(site,false),"No key");
                    GetExhibitKey();VisitExhibit(site);
                }
            }
            EventRequire(OperateExhibit(site,force),"Case interaction refused "+site);
            EventRequire(!OperateExhibit(site,force),"Repeated display interaction");
            if(force)EventRequire(root.Int("CanMove")==0&&campusPose!=null&&LockedExhibit(contents[0]),"Glass broke before animation");
            AdvanceFrame(.05f);Roundtrip();
            for(int n=0;n<80;n++)AdvanceFrame(.05f);
            var display=weaponDisplays[site];
            var s=display.Script;
            EventRequire(s.Int(force?"Broken":"Open")!=0&&root.Int("CanMove")!=0,"Not released "+site);
            EventRequire(campusProps.TryGetValue((int)display.Tid,out var pose)&&pose[4]==(force?0:1),"Door state not synchronized");
            Roundtrip();
            foreach(int item in contents){
                Carry("Take",item);
                EventRequire(Equipped==props[item].Script&&!LockedExhibit(item),"Pickup remained locked");
                Carry("Drop",0);
            }
            Console.WriteLine($"Display {site} break={force} rotation={s.Num("Rotation")} verified");
        }
    }

    void OrderGarrote(bool save,bool mixed=false){
        var window=items["InfoChanWindowScript"];
        var prop=props[GarroteDelivery];
        var bug=CurrentCampusActions().FirstOrDefault(a=>a.Key=="PlantBug");
        EventRequire(!OnFloor(prop),"Undelivered item on floor");
        if(manager.Int("Eighties")!=0){
            EventRequire(bug==null,"Modern service in classic");
            return;
        }
        if(bug==null)throw new Exception("Missing listening device");
        var near=nav!.Point(nav.Nearest(bug.At));
        Move(near.X,near.Y,near.Z,0,0,0,false,.03f);
        bool Place()=>JsonSerializer.Deserialize<JsonElement>(CampusActions("PlantBug",bug.Site,0)).GetProperty("ok").GetBoolean();
        int points=inventory.Int("PantyShots");
        EventRequire(Place()&&!Place()&&inventory.Int("PantyShots")==points+5,"Incorrect Info Point award");
        int count=mixed?2:1;
        if(mixed){
            var other=CurrentCampusActions().First(a=>a.Key=="PlantBug");
            var next=nav.Point(nav.Nearest(other.At));
            Move(next.X,next.Y,next.Z,0,0,0,false,.03f);
            EventRequire(JsonSerializer.Deserialize<JsonElement>(CampusActions("PlantBug",other.Site,0)).GetProperty("ok").GetBoolean(),"Second point award missing");
            Move(near.X,near.Y,near.Z,0,0,0,false,.03f);
        }
        foreach(string key in new[]{"Open","A","Right","Right","A","Up","A","A"})SchoolPhone(key);
        if(mixed){SchoolPhone("Down");SchoolPhone("A");}
        SchoolPhone("Close");
        EventRequire(window.Int("Orders")==count&&inventory.Int("PantyShots")==points,"Wrong purchase count");
        for(int i=0;i<4;i++)AdvanceFrame(.2f);
        EventRequire(!OnFloor(prop),"Delivery before window opened");
        if(save){
            var state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,
                JsonSerializer.Serialize(new[]{near.X,near.Y,near.Z,0,0,3,0,1})))!;
            SchoolResume(1,state);
            EventRequire(!Place()&&window.Int("Orders")==count,"Order or award changed on load");
        }
        for(int i=0;i<26;i++)AdvanceFrame(.2f);
        var landing=At(prop.Script.Child("transform"));
        EventRequire(window.Int("Orders")==count-1&&OnFloor(prop)&&landing.Y<1,"Missing delivery");
        EventRequire(mixed?I(window.ArrayOf("ItemsToDrop")[1])==1:window.Int("Drop")==0,"Queue changed after delivery");
        Console.WriteLine($"Delivery {prop.Name} at {landing}, saved={save}");
    }

    void InterruptedToolReturn(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var p=people[21];
        var prop=props[275676];
        var s=prop.Script;
        Vector3 mark=new(-4,0,-25);
        p.Position=mark-2*Vector3.UnitZ;p.Yaw=0;p.Path.Clear();p.Next=0;p.Paused=true;
        p.Transform["position"]=Values(p.Position);p.Transform["rotation"]=Rotation(0);
        p.Script["Indoors"]=1;
        ObservePlayer(mark.X,0,mark.Z,0,0,0,false,0,false,[]);
        Carry("Take",prop.Key);Carry("Drop",0);
        manager["CurrentID"]=p.Id-1;
        var blocked=order.Where(q=>q.Id!=p.Id).Select(q=>prop.Key*256+q.Id).ToArray();
        for(int i=0;i<350&&ToolHolder(s)==0;i++)ReactionFrame(.05f,[25,4,25,0,0,0,0,0,0],blocked);
        EventRequire(ToolHolder(s)==p.Id&&!OnFloor(prop),"No return in progress");
        var hero=p.Position-Pos(Facing(p.Yaw));
        ObservePlayer(hero.X,hero.Y,hero.Z,p.Yaw,0,0,false,0,false,[]);
        Carry("Take",277223);
        var hit=JsonSerializer.Deserialize<JsonElement>(Encounter(p.Id,[]));
        EventRequire(p.Finished&&ToolHolder(s)==0&&OnFloor(prop)&&s.Read("Returner")==null,"Carrier did not release the item "+hit);
        EventRequire(Vector3.Distance(At(s.Child("transform")),p.Position)<1.5f,"Returned item teleported to origin");
        Console.WriteLine("Interrupted tool return verified");
    }

    public void TestWeaponMethods(string[] args){
        if(args.Contains("hunter")){TestHunter(args);return;}
        if(args.Contains("mastery")){TestWeaponMastery();return;}
        if(args.Contains("return")){InterruptedToolReturn();return;}
        if(args.Contains("order")){PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());OrderGarrote(args.Contains("save"),args.Contains("mixed"));return;}
        if(args.Contains("displays")){CheckWeaponDisplays(args.Contains("break"),args.Contains("save"));return;}
        bool classic=manager.Int("Eighties")!=0;
        var tracks=WeaponTracks(args);
        var scan=data.GetProperty("scan").GetBytesFromBase64();
        var floor=props.Values.Where(p=>p.Type=="WeaponScript"&&OnFloor(p)).ToArray();
        var hardware=items["HardwareManagerScript"].ArrayOf("Hardware");
        int[] keys=hardware.Select(h=>h==null?0:int.Parse(data.GetProperty("locations").GetProperty("SchoolScene")
            .EnumerateObject().First(k=>k.Value.GetProperty("type").GetString()=="WeaponScript"&&Node(0,int.Parse(k.Name))==h).Name)).ToArray();
        EventRequire(!floor.Any(p=>keys.Contains(p.Key)),"Unselected hardware was active");
        HashSet<string>[] played=[[],[],[]];
        HashSet<int> itemsSeen=[],typesSeen=[],ids=[];
        int cases=0,repeats=0;
        JsonElement Result(string s)=>JsonSerializer.Deserialize<JsonElement>(s);
        void Require(bool ok,string description)=>EventRequire(ok,$"Weapon case {cases} {description}");
        void Check(int item,int sanity,bool rear,bool male,bool loop=false,bool tranq=false,bool breaking=false){
            int slot=Array.IndexOf(keys,item);
            int target=args.Contains("current")?11:male?(tranq?22:21):24;
            cases++;
            fuel=500000;
            Run("PlayerGlobals","set_BringingHardware",null,Math.Max(slot,0));
            // Each computer-controlled matrix case reloads the same day.
            // The listening points are once per week, so later cases use
            // InventoryScript.Start's selected home supply instead.
            bool homeSupply=tranq&&!classic&&(male||!args.Contains("checklist"));
            Run("PlayerGlobals","set_BringingItem",null,homeSupply?9:0);
            Run("ClassGlobals","set_BiologyGrade",null,tranq?1:0);
            Run("DifficultyGlobals","set_WeaponsBreak",null,I(breaking));
            Load("SchoolScene");Clock(30);
            PrepareRoutes(scan);
            var p=people[target];
            var actor=p.Script;
            var prop=props[item];
            var held=prop.Script;
            int type=held.Int("Type"),cause=held.Int("WeaponID");
            Require((actor.Int("Male")!=0)==male,"wrong rig");
            Require(keys.Skip(1).Count(props.ContainsKey)==(slot>0?1:0),"hardware selection leaked");
            void Go(Vector3 pos,float angle){
                Move(pos.X,pos.Y,pos.Z,angle,0,0,false,.03f);
            }
            void Take(int key){
                var pos=At(props[key].Script.Child("transform"));
                var node=nav!.Nearest(pos);
                Require(node>=0,"unreachable pickup "+key);
                // The school scan marks an entire tile as occupied near
                // props. The smaller player capsule fits at these offsets,
                // checked against canOccupy and pickupReach.
                var stand=key switch{
                    275520=>new Vector3(28.624f,8,-6.828f),
                    275538=>new Vector3(-67.94f,0,-24.9f),
                    276474=>new Vector3(-5.605f,8,-31.95f),
                    276906=>new Vector3(-67.94f,0,-23.1f),
                    279575=>new Vector3(-66.922f,0,-25.123f),
                    275882=>new Vector3(27.451f,8,-9.62f),
                    282251=>new Vector3(28.143f,8,-6.826f),
                    280017=>new Vector3(8.495f,0,-94.236f),
                    _=>nav.Point(node)
                };
                var difference=pos-stand;
                float radius=props[key].Script.Child("Prompt").Num("MinimumDistance");
                if(radius<=0)radius=1;
                Require(difference.X*difference.X+difference.Z*difference.Z<radius*radius&&difference.Y<=2.14f&&difference.Y>=-.85f,
                    $"Out of reach {key} at {pos} from {stand} radius {radius}");
                Go(stand,0);
                Carry("Take",key);
            }
            bool Blocked(int id)=>Result(Encounter(id,[],tracks?[0],true)).TryGetProperty("blocked",out var b)&&b.GetBoolean();
            if(item==276474){
                GetExhibitKey();
                var latch=SoundVector(SchoolData.GetProperty("grid").GetProperty("weaponCase").GetProperty("latch").GetProperty("at"));
                Go(new(latch.X+.2f,8,latch.Z+.45f),MathF.PI);
                Carry("Take",item);
                Require(Equipped==null&&LockedExhibit(item),"closed katana case accepted");
                Carry("Case",1);
                Require(!LockedExhibit(item)&&WeaponCase()?.Int("Open")==1,"katana case unavailable");
            }else if(LockedExhibit(item)){
                int site=ExhibitTools.Single(c=>c.Contents.Contains(item)).Site;
                GetExhibitKey();VisitExhibit(site);
                Require(OperateExhibit(site,false),"cannot unlock case");
                for(int i=0;i<15;i++)AdvanceFrame(.05f);
            }
            if(item==GarroteDelivery){
                OrderGarrote(true);
                p=people[target];
                actor=p.Script;
            }
            if(tranq){
                if(homeSupply)Require(inventory.Int("ArrivedWithSedative")==1&&inventory.Int("SedativePoisons")==1,"missing home supply");
                else TakeSchoolSedative();
                for(int i=0;i<640;i++)AdvanceFrame(.2f);
            }
            Require(Blocked(target),"empty hands accepted");
            if(slot==1){
                Require(InHand(held)&&Equipped==null,"screwdriver not concealed");
                Carry("Slot",Array.IndexOf(root.ArrayOf("Weapon"),held));
            }else Take(item);
            Require(Equipped==held&&Grip()!=null,"could not equip "+item);
            if(tracks!=null)Require(tracks[0].ContainsKey(Grip()!),"missing grip "+Grip());
            if(tranq){
                Carry("Menu",1);
                Run("PlayerGlobals","SetStudentFriend",null,target,1);
                manager.ArrayOf("StudentBefriended")[target]=actor["Friend"]=1;
                AskStudent(p,"Open Select6 A Select1 A");
                for(int i=0;i<6&&partner!=null;i++)SayAt(target,"A");
                Require(partner==null&&actor.Int("Following")==1&&root.Int("Followers")==1&&root.Read("Follower")==actor,
                    $"Follow request failed for {target}");
                var center=At(tranqDetector!.Child("transform"));
                center.Y=nav!.FloorBelow(center)??0;
                Go(center,0);
                int ticks=0;
                while(actor.Int("Following")==1&&Vector3.DistanceSquared(p.Position,center)>1.2f&&++ticks<1300)AdvanceFrame(.1f);
                Require(actor.Int("Following")==1&&Vector3.DistanceSquared(p.Position,center)<=1.2f,
                    $"Unexpected follow timeout after {ticks} from {p.Position} to {center}");
                Carry("Slot",Array.IndexOf(root.ArrayOf("Weapon"),held));
                Require(Equipped==held,"missing stowed item");
            }
            var pos=p.Position;
            var facing=Pos(Facing(p.Yaw));
            Go(pos+facing*4,p.Yaw+MathF.PI);
            Require(Blocked(target),"remote start accepted");
            Go(pos+facing,p.Yaw+MathF.PI);
            if(type==8)Require(Blocked(target),"front garrote accepted");
            if(rear)Go(pos-facing,p.Yaw);
            Require(Blocked(1)&&Blocked(0),"protected target accepted");
            Run("YandereScript","set_Sanity",root,(float)sanity);
            var result=Result(Encounter(target,[],tracks?[0],true));
            Require(result.TryGetProperty("motion",out var motion),"blocked "+item+" "+result);
            Require(motion.GetProperty("rear").GetBoolean()==rear,"bad rear approach");
            var clip=motion.GetProperty("clip").GetString()!;
            var reply=motion.GetProperty("reply").GetString()!;
            var prefix=(string)Run("WeaponScript","GetTypePrefix",held)!;
            var suffix=rear?"Stealth":sanity>67?"HighSanity":sanity>33?"MedSanity":"LowSanity";
            Require(clip=="f02_"+(cause==23?"extin":prefix)+suffix+"A_00","unexpected action "+clip);
            Require(reply==(male?"":"f02_")+prefix+suffix+"B_00","unexpected reaction "+reply);
            if(tranq)Require(held.Int("Type")==5&&inventory.Int("SedativePoisons")==0,"syringe checklist not honored");
            var rig=male?2:1;
            if(tracks!=null)Require(tracks[0].GetValueOrDefault(clip)>0&&tracks[rig].GetValueOrDefault(reply)>0,"missing pair "+clip+" "+reply);
            played[0].Add(clip);played[rig].Add(reply);itemsSeen.Add(item);typesSeen.Add(held.Int("Type"));ids.Add(cause);
            Require(liveAttack!=null&&Blocked(target)&&root.Int("CanMove")==0,"overlapping encounter or player unlocked");
            float last=0,maxTurn=0,maxBlade=0,maxOpen=0;
            bool pressed=false,request=false,rewound=false;
            int effects=0;
            for(int i=0;i<1100&&liveAttack!=null;i++){
                var step=Result(EncounterStepInput(.05f,i==0||request));
                var time=step.GetProperty("time").GetSingle();
                var tool=step.GetProperty("tool");
                var canRepeat=step.GetProperty("repeatAvailable").GetBoolean();
                Require(float.IsFinite(time)&&time>=0,"invalid clip time");
                Require(step.GetProperty("impacts").GetInt32()>=effects,"impact count fell");
                effects=step.GetProperty("impacts").GetInt32();
                maxTurn=Math.Max(maxTurn,tool.GetProperty("turn").GetSingle());
                maxBlade=Math.Max(maxBlade,tool.GetProperty("blade").GetSingle());
                maxOpen=Math.Max(maxOpen,tool.GetProperty("open").GetSingle());
                rewound|=time<last;
                last=time;
                if(i==0)Require(attacks.Int("Loop")==0&&attacks.Int("PingPong")==0,"early repeat");
                Require(!canRepeat||!rear&&sanity<33,"repeat offered out of phase");
                request=loop&&!pressed&&canRepeat;
                pressed|=request;
                if(liveAttack==null)Require(step.GetProperty("complete").ValueKind==JsonValueKind.Object&&!canRepeat,"missing completion");
            }
            Require(liveAttack==null&&root.Int("Attacking")==0&&root.Int("CanMove")!=0,"controls did not release");
            Require(loop==pressed&&loop==rewound,"repeat failed "+clip);
            if(loop)repeats++;
            Require(p.Finished&&actor.Int("DeathCause")==cause&&actor.Read("FallMotion") as string==reply,"wrong result");
            if(!tranq){
                Require(actor.Int("DeathType")==8&&root.Int("Kills")==1&&police.Int("Corpses")==1,"wrong weapon outcome");
                Require(police.ArrayOf("CorpseList")[0]==actor.Read("Ragdoll")&&fallenStudents.Count(x=>x==p)==1,"missing evidence");
                Require(held.Int("MurderWeapon")==1&&held.Int("Evidence")==I(type is not (3 or 8)||held.Int("Bloody")!=0),"weapon evidence mismatch "+item);
                Require(Blocked(target),"already finished accepted");
            }else{
                var rag=actor.Child("Ragdoll");
                Require(actor.Int("Following")==0&&root.Int("Followers")==0&&root.Read("Follower")!=actor,"Follow request still active");
                Require(actor.Int("Tranquil")==1&&actor.Int("DeathType")==0&&root.Int("Kills")==0,"nonlethal result lost");
                Require(police.Int("Corpses")==0&&rag.Int("Tranquil")==1&&rag.Int("handlingBound")==1,"nonlethal handling not registered");
                Carry("Menu",1);
                var hero=At(root.Child("transform"));
                float[] frame=[hero.X,hero.Y,hero.Z,p.Yaw];
                var pt=p.Position;
                var limbs=Enumerable.Repeat(new[]{pt.X,.1f,pt.Z},4).SelectMany(x=>x).ToArray();
                var answer=Handling(target,1,0,[..frame,..limbs]);
                Require(HeldStudent==rag&&rag.Int("Dragged")==1,"cannot drag tranquil student");
                for(int i=0;i<12;i++){Handling(0,-1,.05f,frame);AdvanceBlood(.05f);}
                Require(Pools.Length==0&&police.Int("Corpses")==0,"tranquil actor counted as corpse");
                string state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,
                    JsonSerializer.Serialize(new float[]{hero.X,hero.Y,hero.Z,0,0,3,0,1})))!;
                SchoolResume(1,state);
                Require(HeldStudent==people[target].Script.Read("Ragdoll")&&HeldStudent?.Int("Tranquil")==1&&police.Int("Corpses")==0,"lost held student");
                if(args.Contains("storecase"))TestCaseHandOff(target);
            }
            if(type==1&&!tranq)Require(maxTurn>3f,"missing turn");
            if(type is 4 or 9)Require(rear?maxBlade==0:maxBlade>0,"missing blade motion");
            if(type==8)Require(maxOpen>.95f,"missing extension");
            if(breaking){
                var other=people[22];
                Go(other.Position+Pos(Facing(other.Yaw)),other.Yaw+MathF.PI);
                Require(held.Int("Broken")==1&&Blocked(22),"broken tool accepted");
            }
            Console.WriteLine($"Weapon {cases} {item}/{cause} {clip} {reply} effects={effects} repeat={loop}");
        }
        if(args.Contains("current")){
            Check(args.Contains("arrest")?277223:275728,100,true,false);
            Carry("Drop",0);
            return;
        }
        if(args.Contains("checklist")){
            Check(277622,100,true,false,tranq:true);
            if(!args.Contains("storecase")||!args.Contains("nextday"))Check(277622,100,true,true,tranq:true);
            return;
        }
        if(!classic)Check(GarroteDelivery,100,true,true);
        foreach(var tool in floor)Check(tool.Key,100,tool.Script.Int("Type")==8,true);

        foreach(var key in keys.Skip(1))Check(key,100,false,true);
        foreach(int key in new[]{277223,276474,275676,279575,275744,275284,280017,280259}){
            foreach(bool male in new[]{false,true}){
                if(!male)Check(key,100,false,male);
                Check(key,50,false,male);
                Check(key,20,false,male);
                Check(key,100,true,male);
            }
            Check(key,20,false,false,loop:true);
        }
        Check(275728,100,true,false);
        Check(277223,100,false,false,breaking:true);
        Check(277622,100,true,false,tranq:true);
        Check(277622,100,true,true,tranq:true);
        Require(typesSeen.Count==9&&played[0].Count==34&&played[1].Count==30&&played[2].Count==30,"missing weapon type or paired track");
        Console.WriteLine($"Weapons {(classic?1989:2026)} verified {cases} cases, {itemsSeen.Count} props, {ids.Count} weapon IDs, {typesSeen.Count} types, {repeats} repeats, {string.Join("/",played.Select(t=>t.Count))} clips, export={tracks!=null}");
    }
}
