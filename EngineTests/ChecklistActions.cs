using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestHunter(string[] args){
        bool chain=args.Contains("chain"),acid=args.Contains("acid"),save=args.Contains("save");
        bool debug=args.Contains("debug"),gate=args.Contains("gate"),robot=args.Contains("robot"),drain=args.Contains("manhole");
        bool fan=args.Contains("fan");
        int expected=robot?1:gate||fan?5:6;
        int item=chain?280259:279575;
        // Home hardware is optional. Supply the selected slot in the same
        // format as HardwareMenuScript, then take the tool on campus.
        if(chain||debug){
            if(chain)Run("PlayerGlobals","set_BringingHardware",null,10);
            if(debug)Run("GameGlobals","set_Debug",null,1);
            Load("SchoolScene");Clock(30);
        }
        if(gate)TestGateActions(args);
        else if(fan){
            TestContextActions(["contextactions","fan","save"]);
            Carry("Drop",0);
        }
        else if(robot)TestRobotActions();
        else PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if((robot||gate||fan)&&manager.Int("Eighties")!=0){
            EventRequire(!HeldPart&&spawnedBodyParts.Count==0,"Modern-only guard");
            return;
        }
        if(acid){
            int science=DialogueConstant("ClubType","Science");
            var leader=people.Values.Single(v=>v.Script.Int("Club")==science&&v.Script.Int("ClubLeader")!=0);
            EventRequire(chippers.Values.Where(p=>p.Script.Int("Acid")!=0).All(p=>p.Script.Child("Prompt").Int("enabled")==0),
                "Club-only station available at startup");
            foreach(string op in "Club Select2 A A A A".Split(' '))SchoolDialogue(leader.Id,op);
            EventRequire(root.Int("Club")==science,"Club membership");
        }
        void Go(Vector3 pos,float yaw=0)=>Move(pos.X,pos.Y,pos.Z,yaw,0,0,false,.03f);
        bool Use(CampusAction a)=>IndirectCall(a.Key,a.Site,a.Target).GetProperty("ok").GetBoolean();
        if(!robot){
            var tool=props[item];
            var where=At(tool.Script.Child("transform"));
            var stand=chain?nav!.Point(nav.Nearest(where)):new Vector3(-66.922f,0,-25.123f);
            var d=stand-where;
            EventRequire(d.X*d.X+d.Z*d.Z<1&&d.Y is >=-2.14f and <=.85f,"Unreachable pickup");
            Go(stand);
            EventRequire(!CurrentCampusActions().Any(a=>a.Key=="Dismember"),"Empty floor target");
            Carry("Take",item);
            EventRequire(Equipped==tool.Script,"Missing tool");
            int[] subjects=gate?[7]:fan?[11]:args.Contains("award")?[24,21,25,26,27,32,35,40,42,44]:[args.Contains("male")?21:24];
            int count=0;
            foreach(int target in subjects){
                var p=people[target];
                if(!gate&&!fan){
                    Go(p.Position+Pos(Facing(p.Yaw)),p.Yaw+MathF.PI);
                    EventRequire(IndirectRead(Encounter(target,[],null,true)).TryGetProperty("motion",out _),"Blocked encounter "+target);
                    for(int i=0;i<900&&liveAttack!=null;i++)EncounterStepInput(.05f,false);
                }
                EventRequire(fallenStudents.Contains(p)&&police.Int("Corpses")==1,"Missing registered resident "+target);
                var action=CurrentCampusActions().Single(a=>a.Key=="Dismember"&&a.Target==target);
                Go(action.At-Vector3.UnitZ*4);
                EventRequire(!Use(action),"Out-of-range hold");
                Go(action.At-Vector3.UnitZ*.6f,.9f);
                if(args.Contains("guards")){
                    var rag=p.Script.Child("Ragdoll");
                    foreach(string flag in new[]{"Dragged","Carried","Concealed","Tranquil","Falling","Disposed"}){
                        rag[flag]=1;
                        EventRequire(!Use(action),"Accepted "+flag+" status");
                        rag[flag]=0;
                    }
                    var at=p.Position;
                    var gazebo=new Vector3(12,0,-36);
                    SetFallen(p,gazebo,p.Yaw);
                    Go(gazebo-Vector3.UnitZ*.6f);
                    EventRequire(!Use(action)&&root.Int("CanMove")==1,"Accepted restricted set");
                    SetFallen(p,at,p.Yaw);
                    Go(action.At-Vector3.UnitZ*.6f,.9f);
                    int original=manager.Int("OriginalUniforms"),extra=manager.Int("NewUniforms");
                    manager["OriginalUniforms"]=manager["NewUniforms"]=0;
                    EventRequire(!Use(action)&&root.Int("ClothingWarning")==1&&root.Int("CanMove")==1,"Ignored clothing availability");
                    manager["OriginalUniforms"]=original;manager["NewUniforms"]=extra;
                }
                EventRequire(Use(action)&&!Use(action)&&root.Int("CanMove")==0,"Action start and overlap");
                EventRequire(campusPose==(chain?ChainClip:SawClip)&&Math.Abs(Angle(root.Child("transform")))<.001f,"Wrong animation or yaw");
                Carry("Drop",0);
                EventRequire(HeldStudent==null&&Equipped?.Int("WeaponID")==action.Site,"Carried target or dropped active item");
                if(args.Contains("intercept")){
                    var start=At(root.Child("transform"));
                    var witness=people[90];
                    PlaceWitness(90,start.X,start.Z-WitnessOrigin.Z-2,0);
                    var visible=IndirectRead(SchoolWitnesses(start.X,start.Y,start.Z,0,[]));
                    EventRequire(visible.EnumerateArray().Any(v=>v.GetInt32()==90),"Missing witness");
                    var blocked=people.Keys.Where(k=>k!=90).ToArray();
                    for(int f=0;f<100&&root.Int("Dismembering")!=0;f++)
                        ReactionFrame(.06f,[start.X,start.Y,start.Z,0,0,0,0,0,0],blocked);
                    EventRequire(witness.Script.Int("WitnessedMurder")!=0&&root.Int("Dismembering")==0&&
                        spawnedBodyParts.Count==expected&&preferences.Int("HeadsHunted")==1,"Intervention not processed");
                    return;
                }
                for(int i=0;i<220&&root.Int("Dismembering")!=0;i++){
                    AdvanceFrame(.05f);
                    if(i==80&&save&&count==0){
                        float elapsed=campusTime;
                        SaveIndirectTest();
                        EventRequire(root.Int("CanMove")==0&&root.Int("Dismembering")==1&&Math.Abs(campusTime-elapsed)<.001f,
                            "Mid-clip resume");
                    }
                }
                count++;
                EventRequire(Equipped?.Int("Dismembering")==0&&Equipped.Int("DismemberPhase")==0&&root.Int("CanMove")!=0,
                    "Stuck item or player");
                EventRequire(!Use(action)&&!VisibleBody(people[target].Script.Child("Ragdoll"))&&police.Int("Corpses")==0,"Stale body");
                EventRequire(spawnedBodyParts.Count==count*expected&&police.Int("BodyParts")==count*expected,"Unexpected evidence count");
                EventRequire(preferences.Int("HeadsHunted")== (debug?0:count)&&preferences.Int("HeadHunter")==I(!debug&&count>=10),
                    "Incorrect award threshold "+count);
                Console.WriteLine($"Checklist action {count}, award {preferences.Int("HeadHunter")}, items {police.Int("BodyParts")}");
            }
            if(save)SaveIndirectTest();
            EventRequire(ChecklistPartsView().Length==count*expected&&preferences.Int("HeadsHunted")== (debug?0:count),"Lost items or score");
            if(subjects.Length>1){
                var prefs=IndirectRead(Options());
                EventRequire(prefs.GetProperty(ChecklistPrefix+"HeadHunter").GetInt32()==1&&
                    prefs.GetProperty(ChecklistPrefix+"HeadsHunted").GetInt32()==10,"Missing persistent award");
                return;
            }
        }else{
            EventRequire(ChecklistPartsView().Length==1&&police.Int("BodyParts")==1&&preferences.Int("HeadsHunted")==0,
                "Robot evidence missing");
            if(save)SaveIndirectTest();
        }
        for(int i=0;i<2;i++){
            Run("GameGlobals","set_CensorCorpses",null,1-i);
            var rows=IndirectCall().GetProperty("frame").GetProperty("parts");
            EventRequire(rows.EnumerateArray().Select(row=>row.GetProperty("sight").GetInt32()).Distinct().Count()==expected,
                "Duplicate sight key");
            EventRequire(rows.GetArrayLength()==expected&&rows.EnumerateArray().All(row=>
                row.GetProperty("censored").GetBoolean()==(i==0)&&!row.GetProperty("held").GetBoolean()),"Incorrect content filter");
        }
        int FloorCount()=>police.Child("LimbParent").ArrayOf("children").Length;
        EventRequire(FloorCount()==expected,"Missing parent items");
        if(args.Contains("observer")){
            Carry("Drop",0);
            var transfer=CurrentCampusActions().First(a=>a.Key=="TakePart");
            Go(transfer.At);
            EventRequire(Use(transfer),"No pickup for observer");
            Go(WitnessOrigin);
            EventRequire(Use(transfer with{Key="DropPart"}),"No release for observer");
            var row=IndirectCall().GetProperty("frame").GetProperty("parts");
            var point=At(spawnedBodyParts[0].Child("transform"));
            var person=people[22];
            PlaceWitness(22,point.X,point.Z-WitnessOrigin.Z-2,0);
            var hidden=people.Keys.Concat(row.EnumerateArray().Select(r=>r.GetProperty("sight").GetInt32()*256+22))
                .Concat(Pools.OfType<Slot>().Select(pool=>pool.Int("poolId")*256+22)).ToArray();
            float[] view=[0,0,-88,0,0,0,0,0,0];
            manager["CurrentID"]=21;
            ReactionFrame(.05f,view,hidden);
            EventRequire(groundObserver==22&&person.Script.Int("WitnessedLimb")==0,"Saw item through wall");
            manager["CurrentID"]=21;
            ReactionFrame(.05f,view,people.Keys.ToArray());
            EventRequire(groundObserver==22&&person.Script.Int("WitnessedLimb")!=0,"No visible item recognition");
            for(int i=0;i<24;i++)ReactionFrame(.05f,view,hidden);
            Console.WriteLine("Verified the normal sight and occlusion pass");
            return;
        }
        if(args.Contains("results")){
            if(args.Contains("day")){
                if(Equipped is Slot weapon){
                    var furnace=facilities.Values.Single(q=>q.Type=="IncineratorScript");
                    Go(At(furnace.Script.Child("transform")));
                    if(weapon.Int("Bloody")!=0||weapon.Int("MurderWeapon")!=0){
                        Facility(furnace.Key,3,[]);
                        Facility(furnace.Key,0,[]);
                    }else Carry("Drop",0);
                }
                if(root.Num("bloodiness")>0){
                    var shower=facilities.Values.First(q=>q.Type=="YandereShowerScript");
                    Go(At(shower.Script.Child("transform")));
                    Facility(shower.Key,0,[]);Facility(shower.Key,0,[]);
                }
                if(root.Num("sanity")<40){
                    Giggle(3,0,-56,1);
                    for(int i=0;i<260&&root.Int("Laughing")!=0;i++)LaughStep(root.Num("sanity")<54&&i%2==0,.05f);
                }
            }
            WaitForCampusTime(16,0,allowDayEnd:true);
            var prompt=IndirectRead(EndSchool("Gate"));
            Console.WriteLine("evidence "+prompt);
            EventRequire(prompt.GetProperty("text")[4].GetString()=="Body Parts: "+expected,"Exit evidence count");
            if(args.Contains("day")){
                EndSchool("Confirm");
                var result=ConcludeSchool();
                int discovered=I(Run("PlayerGlobals","get_CorpsesDiscovered",null));
                int dead=I(Run("StudentGlobals","get_MemorialStudents",null));
                int first=I(Run("StudentGlobals","get_MemorialStudent1",null));
                int outcome=I(Run("GameGlobals","get_RivalEliminationID",null));
                Console.WriteLine($"day {result.GetProperty("scene")} discovered={discovered}, memorial={dead}/{first}, outcome={outcome}");
                EventRequire(discovered==1&&dead==1&&first==(robot||fan?11:gate?7:24),"Misattributed follow-on");
            }else EndSchool("Stay");
            return;
        }
        Carry("Drop",0);
        int site=handlingStations.Values.Single(p=>drain?p.Type=="ManholeScript":acid?p.Script.Int("Acid")!=0:p.Type=="IncineratorScript").Key;
        int button=drain?0:acid?1:3;
        JsonElement AtStation(int index){
            var loc=At(handlingStations[site].Script.Child("transform"));
            var foot=nav!.Point(nav.Nearest(loc));
            EventRequire(Vector3.Distance(loc,foot)<=handlingStations[site].Script.Child("Prompt").Num("MinimumDistance")+.02f,
                $"Unreachable station {site}, closest {foot} to {loc}");
            Go(foot);
            return IndirectRead(Handling(site,index,0,[foot.X,foot.Y,foot.Z,0])).GetProperty("near");
        }
        bool OffersButton(int index)=>AtStation(-1).GetProperty("choices").EnumerateArray().Any(c=>c.GetProperty("index").GetInt32()==index);
        if(drain){
            EventRequire(AtStation(-1).ValueKind==JsonValueKind.Null,"Unlocked without tool");
            var opener=props.Values.Where(p=>p.Script.Int("WeaponID") is 19 or 29&&OnFloor(p)&&!LockedExhibit(p.Key)).First(p=>{
                var here=At(p.Script.Child("transform"));
                return Vector3.DistanceSquared(nav!.Point(nav.Nearest(here)),here)<1.8f;
            });
            Go(nav!.Point(nav.Nearest(At(opener.Script.Child("transform")))));
            Carry("Take",opener.Key);
            EventRequire(Equipped==opener.Script&&OffersButton(0),"Missing opener "+opener.Key);
            AtStation(0);
            Carry("Drop",0);
            for(int i=0;i<15;i++)AdvanceFrame(.1f);
            if(save)SaveIndirectTest();
            EventRequire(handlingStations[site].Script.Int("Open")==1,"Lost station state");
        }
        var seen=new HashSet<int>();
        for(int i=0;i<expected;i++){
            var take=CurrentCampusActions().First(a=>a.Key=="TakePart");
            var tile=nav!.Point(nav.Nearest(take.At));
            EventRequire(Vector3.Distance(tile,take.At)<take.Range,$"Unreachable item {take.Site}, {tile} to {take.At}");
            Go(tile);
            EventRequire((expected!=5||take.Site!=1)&&(!robot||take.Site==7)&&seen.Add(take.Site)&&Use(take)&&!Use(take),"Duplicate pickup");
            if(i==0){
                if(save)SaveIndirectTest();
                EventRequire(HeldPart&&FloorCount()==expected-1,"Lost held item");
                EventRequire(Use(take with{Key="DropPart"})&&Use(take),"Drop and recover");
            }
            EventRequire(OffersButton(button),"No station prompt");
            AtStation(button);
            EventRequire(!HeldPart,"Deposit blocked");
            for(int t=0;t<52;t++){
                AdvanceFrame(.1f);
                if(save&&i==2&&t==5)SaveIndirectTest();
            }
            EventRequire(ChecklistPartsView().Length==expected-1-i&&FloorCount()==expected-1-i&&
                manager.ArrayOf("Limbs").Count(o=>o!=null)==expected-1-i,"World item or collider count");
            EventRequire(police.Int("BodyParts")== (acid||drain?expected-1-i:expected),"Running evidence count");
        }
        if(!acid&&!drain){
            EventRequire(OffersButton(0),"Station did not become ready");
            AtStation(0);
        }
        if(save)SaveIndirectTest();
        EventRequire(police.Int("BodyParts")==0&&ChecklistPartsView().Length==0&&!CurrentCampusActions().Any(a=>a.Key=="TakePart"),
            "Partial cleanup");
        Console.WriteLine($"Verified checklist action with {expected} items at station {site}");
    }
}
