using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    Resident PrepareRivalWalk(bool classic){
        var person=EarnFirstRivalTrust();
        var actor=person.Script;
        // Wait for the rival to finish changing shoes and visiting her desk.
        bool Ready()=>actor.Int("Indoors")!=0&&actor.Read("CurrentDestination")!=actor.Read("Seat")&&
            actor.Int("InEvent")==0&&actor.Int("Talking")==0&&person.Position.Y<.4f;
        for(int i=0;i<1800&&!Ready();i++){Clock(6);AdvanceFrame(.2f);}
        EventRequire(Ready(),"rival did not finish her morning routine");
        if(!classic){
            // The modern rival declines a favor while her companion follows.
            var vendor=facilities[278288];
            var at=At(vendor.Script.Child("transform"));
            IndirectStand(nav!.Point(nav.Nearest(at)));
            var purchase=IndirectRead(Facility(vendor.Key,0,[]));
            EventRequire(purchase.GetProperty("purchases").GetArrayLength()==1,"missing snack sale");
            EventRequire(IndirectRead(Carry("Take",-1)).GetProperty("snack").GetBoolean(),"snack pickup failed");
            var companion=people[10];
            AskStudent(companion,"Open A A");
            EventRequire(companion.Script.Int("EatingSnack")==1&&!OfferingSnack,"companion did not take the snack");
        }
        return person;
    }

    void TestStationWalk(string[] args){
        bool classic=manager.Int("Eighties")!=0;
        EventRequire(args.Contains("freezer")!=args.Contains("exhibit"),"choose freezer or exhibit");
        string key=args.Contains("freezer")?"Freezer":"Exhibit";
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        for(int period=0;period<8&&lesson.Int("PhysicalGrade")==0;period++){
            if(schoolClock.Num("HourTime")>=15.5f)TestFollowingMorning();
            StudyForOutcome(3);
        }
        EventRequire(lesson.Int("PhysicalGrade")>0,"grade not earned");
        TestFollowingMorning();
        EventRequire(root.Child("Class").Int("PhysicalGrade")>0,"grade reset");
        Resident person;
        if(args.Contains("current"))person=PrepareRivalWalk(classic);
        else{
            person=people[classic?22:4];
            for(int i=0;i<610;i++){Clock(6);AdvanceFrame(.2f);}
            CompleteFriendTask(person);
        }
        int id=person.Id;
        var actor=person.Script;
        // Start the favor on a walkable tile. From this point on both actors
        // use the normal movement controllers, including stairs and doorways.
        var start=new[]{Vector3.UnitZ,-Vector3.UnitZ,Vector3.UnitX,-Vector3.UnitX}
            .Select(d=>person.Position+d).First(at=>nav!.CanWalk(person.Position,at,true)&&!ShutDoorBetween(person.Position,at));
        IndirectStand(start);
        foreach(var press in "Open Select6 A Select1 A".Split())SayAt(id,press);
        for(int i=0;i<6&&partner!=null;i++)SayAt(id,"A");
        EventRequire(actor.Int("Following")!=0&&root.Read("Follower")==actor,"no follow favor");
        SaveIndirectTest();
        person=people[id];
        actor=person.Script;
        EventRequire(actor.Int("Following")!=0&&root.Read("Follower")==actor,"lost favor on restore");
        bool iron=key=="Exhibit";
        var entry=(iron?ironMaidens:freezers).Values.Single();
        var station=actionStations[entry.Key].Script;
        var spot=At(station.Child("YandereSpot"));
        var from=At(root.Child("transform"));
        var target=nav!.Point(nav.Nearest(Vector3.Lerp(spot,At(station.Child("transform")),.32f)));
        var path=nav.Route(from,target);
        EventRequire(path.Count>0&&target.Y>from.Y,"missing upstairs route");
        const float dt=.1f;
        var pos=from;
        int n=0;
        float distance=0;
        void Step(Vector3 goal){
            var delta=goal-pos;
            delta.Y=0;
            bool walk=delta.LengthSquared()>.001f;
            float yaw=walk?MathF.Atan2(delta.X,delta.Z):Angle(root.Child("transform"));
            bool sprint=walk&&MathF.Cos(yaw-Angle(root.Child("transform")))>.97f;
            var r=IndirectRead(Move(pos.X,pos.Y,pos.Z,yaw,0,walk?1:0,sprint,dt,0));
            var shift=new Vector3(r[0].GetSingle(),0,r[1].GetSingle());
            var advance=walk?shift*Math.Min(1,delta.Length()/shift.Length()):Vector3.Zero;
            var next=nav.Ground(pos+advance);
            EventRequire(nav.CanWalk(pos,next,true),$"Walk blocked {pos} to {next} goal {goal}");
            if(ShutDoorBetween(pos,next)){
                var door=entrances.Where(d=>d.Door.Int("Open")==0).MinBy(d=>Vector3.DistanceSquared(pos,d.Center));
                var i=doors.First(p=>p.Value==door.Door).Key;
                Door(i,0,pos.X,pos.Y,pos.Z);
                EventRequire(!ShutDoorBetween(pos,next),"door locked");
                for(int f=0;f<20&&animating.ContainsKey(i);f++){
                    Panels(dt);
                    Step(pos);
                }
                EventRequire(!animating.ContainsKey(i),"door opening stalled");
                return;
            }
            distance+=Vector3.Distance(pos,next);
            pos=next;
            Clock(3);
            float[] frame=[pos.X,pos.Y,pos.Z,r[2].GetSingle(),advance.Length()/dt,0,0,0,I(sprint),0,pos.X,pos.Y+1.6f,pos.Z,0];
            var before=person.Position;
            ReactionFrame(dt,frame,[]);
            EventRequire(Vector3.Distance(before,person.Position)<1,"follower jumped");
            n++;
            EventRequire(!SchoolLost&&actor.Int("Following")!=0&&n<800,"follow failed at frame "+n);
        }
        foreach(var waypoint in path){
            while(Vector2.Distance(new(pos.X,pos.Z),new(waypoint.X,waypoint.Z))>.04f)Step(waypoint);
        }
        EventRequire(distance>60&&Vector3.Distance(pos,target)<.1f,"wrong station approach");
        for(int i=0;i<420&&Vector3.Distance(pos,person.Position)>=1;i++)Step(pos);
        JsonElement Prompt()=>IndirectCall("Nearby").GetProperty("options").EnumerateArray()
            .SingleOrDefault(a=>a.GetProperty("key").GetString()==key&&a.GetProperty("site").GetInt32()==entry.Key&&a.GetProperty("target").GetInt32()==id);
        var action=Prompt();
        EventRequire(action.ValueKind==JsonValueKind.Object,"missing option");
        var offset=At(station.Child("transform"))-pos;
        EventRequire(new Vector2(offset.X,offset.Z).Length()<=action.GetProperty("range").GetSingle(),"prompt out of reach");
        for(float elapsed=0;elapsed<action.GetProperty("hold").GetSingle();elapsed+=dt){
            Step(pos);
            EventRequire(Prompt().ValueKind==JsonValueKind.Object,"prompt expired");
        }
        EventRequire(IndirectCall(key,entry.Key,id).GetProperty("ok").GetBoolean(),"hold failed");
        EventRequire(!IndirectCall(key,entry.Key,id).GetProperty("ok").GetBoolean(),"station reused");
        for(int i=0;i<340&&(!person.Finished||root.Int("CanMove")==0);i++){Clock(3);AdvanceFrame(dt);}
        EventRequire(root.Int("CanMove")==1&&campusPose==null,"player locked");
        EventRequire(person.Finished&&actor.Int("DeathType")== (iron?10:12),"wrong result");
        EventRequire(actor.Int("Following")==0&&root.Read("Follower")!=actor&&root.Int("Followers")==0,"follow not cleared");
        EventRequire(police.Int("Deaths")==1&&police.Int("Corpses")==1,"wrong incident count");
        Console.WriteLine($"Walk {key} student={id} classic={classic} distance={distance:F1} m passed");
    }

    public void TestCampusActions(string[] args,int? missionGuest=null){
        if(args.Contains("walk")){TestStationWalk(args);return;}
        bool classic=manager.Int("Eighties")!=0;
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        void Start(){
            fuel=800000;
            Run("DateGlobals","set_Weekday",null,1);
            Run("GameGlobals","set_EightiesTutorial",null,0);
            Load("SchoolScene");Clock(30);PrepareRoutes(grid);
        }
        JsonElement Request(string command,int site=0,int target=0)=>
            JsonSerializer.Deserialize<JsonElement>(CampusActions(command,site,target));
        bool Use(string command,int site,int id)=>Request(command,site,id).GetProperty("ok").GetBoolean();
        void Save(){
            if(manager.Int("MissionMode")!=0)return; // Mission mode has no save slots.
            var pos=At(root.Child("transform"));
            var snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new[]{pos.X,pos.Y,pos.Z,0,0,3,0,1})))!;
            SchoolResume(1,snapshot);
        }
        void Stand(Vector3 v)=>ObservePlayer(v.X,v.Y,v.Z,0,0,0,false,0,false,[]);
        void Tick(){
            Clock(3);
            AdvanceFrame(.1f);
        }
        Start();
        Stand(new(0,0,-75));
        EventRequire(!Use("Pillow",0,0)&&!Use("Unknown",0,0),"Inactive option accepted");
        var list=Request("List").GetProperty("options");
        EventRequire(list.GetArrayLength()>0&&Request("Nearby").GetProperty("options").GetArrayLength()<list.GetArrayLength(),"No campus actions or missing distance filter");
        var sample=list.EnumerateArray().First();
        EventRequire(!Use(sample.GetProperty("key").GetString()!,sample.GetProperty("site").GetInt32(),sample.GetProperty("target").GetInt32()),"Remote option accepted");
        Save();
        Console.WriteLine($"Initial campus options {list.GetArrayLength()} classic={classic}");
        foreach(string key in new[]{"Freezer","Exhibit"}){
            if(args.Contains("short"))break;
            if(args.Contains("exhibit")&&key!="Exhibit"||args.Contains("freezer")&&key!="Freezer")continue;
            // A no-collateral mission must be able to test someone other than the assigned target.
            int[] guests=args.Contains("current")?[manager.Int("RivalID")]:
                manager.Int("MissionMode")!=0?[missionGuest??mission.Int("TargetID")]:
                new[]{0,1}.Select(gender=>order.First(p=>p.Id>11&&p.Id<75&&p.Script.Int("Male")==gender).Id).ToArray();
            foreach(int id in guests){
                Start();
                bool iron=key=="Exhibit";
                var entry=(iron?ironMaidens:freezers).Values.Single();
                Slot Station()=>actionStations[entry.Key].Script;
                Resident Guest()=>people[id];
                var point=At(Station().Child("YandereSpot"));
                var player=nav!.Point(nav.Nearest(Vector3.Lerp(point,At(Station().Child("transform")),.32f)));
                Stand(player);
                void Place(Vector3 at){
                    Guest().Position=at;
                    Guest().Transform["position"]=Values(at);
                }
                Place(player+new Vector3(.52f,0,0));
                root.Child("Class")["PhysicalGrade"]=0;
                EventRequire(!Use(key,entry.Key,id),"Grade lock ignored");
                root.Child("Class")["PhysicalGrade"]=1;
                EventRequire(CurrentCampusActions().Any(p=>p.Key==key&&p.Target==id),"No prompt at "+key+" "+player+" student "+id);
                Place(player+Vector3.UnitX*2);
                EventRequire(!Use(key,entry.Key,id),"Student walked away during hold");
                Place(player+new Vector3(.52f,0,0));
                EventRequire(Use(key,entry.Key,id)&&!Use(key,entry.Key,id),"Station did not activate once");
                for(int i=0;i<340;i++){
                    Tick();
                    if(i==16){
                        EventRequire(campusPose!=null&&root.Int("CanMove")==0&&Guest().Pose==20,"Paired motion missing");
                        if(args.Contains("save")){
                            Save();
                            EventRequire(campusPose!=null&&root.Int("CanMove")==0,"Lost pending motion");
                        }
                    }
                    if(Guest().Finished&&root.Int("CanMove")==1)break;
                }
                EventRequire(root.Int("CanMove")==1&&campusPose==null,"Player locked at "+key);
                EventRequire(Guest().Script.Int("DeathType")== (iron?10:12)&&Guest().Finished,"Wrong outcome "+key);
                EventRequire(police.Int("Corpses")==1&&police.Int("Deaths")==1&&fallenStudents.Count==1,"Duplicate or missing outcome "+key);
                if(args.Contains("save"))Save();
                EventRequire(Use("Open"+key,entry.Key,0),"Missing reopen "+key+" at "+At(root.Child("transform")));
                for(int i=0;i<60;i++)Tick();
                EventRequire(Station().Int("Shut")==0&&Station().Int("Open")==0,"Station stuck");
                EventRequire(fallenStudents.Count==1&&Guest().Script.Child("Ragdoll").Int("Hidden")==0&&police.Int("HiddenCorpses")==0,"Lost guest on reopen");
                if(iron&&args.Contains("save")&&!args.Contains("current")){
                    bool CanClean()=>CurrentCampusActions().Any(a=>a.Key=="CleanExhibit");
                    EventRequire(Station().Int("Bloody")!=0&&!CanClean(),"premature exhibit prompt");
                    int bucket=cleanupBuckets.Keys.First();
                    cleanupBuckets[bucket]["Full"]=1;
                    SchoolCleanup("Take",additives.Values.First(a=>a.Script.Int("Bleach")==1).Key);
                    SchoolCleanup("Pour",bucket);
                    SchoolCleanup("Drop");
                    SchoolCleanup("Take",mops.Keys.First());
                    EventRequire(!CanClean(),"unprepared mop accepted");
                    SchoolCleanup("Dip",bucket);
                    Stand(player);
                    EventRequire(CanClean()&&Use("CleanExhibit",entry.Key,0),"missing exhibit cleanup");
                    EventRequire(root.Int("CanMove")==0&&!CanClean(),"repeated exhibit cleanup");
                    for(int i=0;i<35;i++){
                        if(i==4||i==14){
                            Save();
                            EventRequire(campusPose!=null&&root.Int("CanMove")==0,"exhibit cleanup lost its pose");
                            EventRequire(campusDarkness is >0 and <1,"missing exhibit fade");
                        }
                        Tick();
                    }
                    EventRequire(Station().Int("Bloody")==0&&campusPose==null&&root.Int("CanMove")==1&&!CanClean(),"exhibit cleanup stuck");
                    EventRequire(root.Child("Mop").Num("Bloodiness")==100f,"mop state lost");
                    EventRequire(fallenStudents.Count==1&&police.Int("Deaths")==1,"exhibit cleanup duplicated outcome");
                }
                Console.WriteLine($"{key} student={id} male={Guest().Script.Int("Male")} passed");
            }
        }
    }
}
