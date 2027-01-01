using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestCloudReturn(int id){
        var p=people[id];
        var actor=p.Script;
        var item=props[278513];
        var at=new Vector3(-4,0,-25);
        p.Position=at-Vector3.UnitZ*2;
        p.Yaw=0;p.Next=0;p.Path.Clear();p.Paused=true;
        p.Transform["position"]=Values(p.Position);p.Transform["rotation"]=Rotation(0);
        actor["Indoors"]=1;
        ObservePlayer(at.X,at.Y,at.Z,0,0,0,false,0,false,[]);
        Carry("Take",item.Key);Carry("Drop",0);
        manager["CurrentID"]=p.Id-1;
        float[] player=[25,4,25,0,0,0,0,0,0];
        var blocked=order.Where(q=>q!=p).Select(q=>item.Key*256+q.Id).ToArray();
        int held=0;
        for(int i=0;i<600&&held<140;i++){
            ReactionFrame(.05f,player,blocked);
            if(ToolHolder(item.Script)==p.Id)held++;
        }
        EventRequire(held==140&&actor.Int("ReturningMisplacedWeapon")!=0,"No return in progress");
        var point=p.Position;
        var where=item.Script.Child("transform");
        Console.WriteLine($"Cloud interruption {point} carrying {At(where)}");
        p.Paused=false;
        CreateCloud(9443,SoundPoint(point));
        ReactionFrame(.05f,player,blocked);
        Console.WriteLine($"Cloud release {ToolHolder(item.Script)} at {At(where)} active {Detectable(item)} reserve {item.Script.Read("Returner")!=null}");
        EventRequire(ToolHolder(item.Script)==0&&Detectable(item)&&actor.Int("GoAway")!=0,"Dropped prop");
        EventRequire(Vector3.Distance(point,At(where))<.7f,"Returned prop detached away from student");
    }

    void TestCloud(string[] args,Slot? spawned=null){
        if(args.Contains("return")){TestCloudReturn(args.Contains("teacher")?94:21);return;}
        bool big=args.Contains("room"),smoke=args.Contains("smoke"),amnesia=args.Contains("amnesia");
        var p=people[args.Contains("male")?46:args.Contains("council")?86:args.Contains("teacher")?94:2];
        var actor=p.Script;
        var point=spawned==null?new Vector3(-10,0,-50):At(spawned.Child("transform"));
        var start=nav!.Ground(point)+Vector3.UnitZ;
        void Place(Vector3 at){
            p.Position=at;
            p.Yaw=0;
            p.Transform["position"]=SoundPoint(at);
            p.Transform["rotation"]=Rotation(0);
            Destination(p);
        }
        SetPhase(p,2);
        Place(start);
        void Frame(float dt=.05f)=>ReactionFrame(dt,[-10,0,-30,0,0,0,0,0,0],[]);
        if(args.Contains("investigate")){
            var heard=Giggle(point.X,point.Y,point.Z-2,0);
            for(int n=0;n<12&&actor.Int("Investigating")==0;n++)Advance(.05f);
            EventRequire(actor.Int("Investigating")!=0,"Begin distraction "+heard);
        }
        if(args.Contains("event")||args.Contains("special"))actor["InEvent"]=1;
        if(args.Contains("special"))actor["StinkBombSpecialCase"]=1;
        if(args.Contains("wet"))actor["Wet"]=1;
        if(amnesia){
            actor["Alarmed"]=1;
            actor["WitnessedSomething"]=1;
        }
        if(spawned==null){
            var hit=data.GetProperty("bench").GetProperty("clouds").EnumerateObject().Single(x=>{
                var script=x.Value.GetProperty("script");
                return script.GetProperty("BigStink").GetInt32()==I(big)&&script.GetProperty("Stink").GetInt32()==I(!smoke&&!amnesia)&&
                    script.GetProperty("Amnesia").GetInt32()==I(amnesia);
            });
            CreateCloud(int.Parse(hit.Name),SoundPoint(point));
        }
        var cloud=(Slot)Clouds[0]!;
        EventRequire(cloud.Num("TimeLimit")== (big?65:smoke||amnesia?15:6),"Installed cloud lifetime");
        Frame();
        Console.WriteLine($"Cloud {cloud.Int("particle")} blind {actor.Int("Blind")} smell {actor.Int("SmeltIt")} leave {actor.Int("GoAway")} special {actor.Int("StinkBombSpecialCase")} memory {actor.Num("AmnesiaTimer")} timer {actor.Num("GoAwayTimer")}/{actor.Num("GoAwayLimit")} render {JsonSerializer.Serialize(CloudView())}");
        if(args.Contains("save")){
            var save=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[-10,0,-30,0,0,3,0,1]"))!;
            SchoolResume(1,save);
            p=people[p.Id];actor=p.Script;
            cloud=(Slot)Clouds.Single()!;
            Frame();
            EventRequire(cloud.ArrayOf("contacts")[p.Id]==actor||actor.Int("GoAway")!=0,"Lost cloud lifetime on resume");
        }
        if(args.Contains("event")||args.Contains("special")||args.Contains("wet")){
            EventRequire(actor.Int("GoAway")==0,"Student must stay");
            if(args.Contains("special"))EventRequire(actor.Int("StinkBombSpecialCase")==2,"Special event response");
            if(actor.Int("Wet")==0){
                var line=dialogueSubtitle.Child("Label").Read("text")?.ToString()??"";
                Console.WriteLine($"Cloud response {line}");
                EventRequire(line.Contains("stink",StringComparison.OrdinalIgnoreCase),"Original response");
            }
            return;
        }
        if(smoke||amnesia){
            EventRequire(actor.Int("Blind")!=0&&!SeesPlayer(p),"Cloud blinding");
            if(amnesia)EventRequire(actor.Int("Alarmed")==0&&actor.Int("WitnessedSomething")==0,"Forget alarm");
            Place(start+Vector3.UnitX*4);
            Frame();
            EventRequire(actor.Int("Blind")==I(amnesia),"Exited volume");
            Place(start);Frame();
            EventRequire(actor.Int("Blind")!=0&&cloud.Int("ID")==2,"Second entrance");
            for(int i=0;i<154;i++)Frame(.1f);
            EventRequire(Clouds.Length==0&&actor.Int("Blind")==0,"Released blindness");
            return;
        }
        var limit=big?60:10;
        EventRequire(actor.Int("SmeltIt")!=0&&actor.Int("GoAway")!=0&&actor.Num("GoAwayLimit")==limit,"Withdraw");
        EventRequire(!HearingBusy(p)&&actor.Int("SoundRoute")==0,"Interrupted investigation");
        var dest=manager.Child("GoAwaySpots").ArrayOf("List")[p.Id];
        EventRequire(actor.Read("CurrentDestination")==dest&&actor.Child("Pathfinding").Num("speed")==4,"Native route");
        var motion=actor.Read("SprintAnim")?.ToString()??"";
        Console.WriteLine($"Cloud motion {motion} to {At((Slot)dest!)}");
        EventRequire(motion.EndsWith("runStink_00")&&actor.Child("CharacterAnimation").Child(motion).Num("length")>0,"Installed run");
        for(int i=0;i<25;i++)Frame(.1f);
        EventRequire(Vector3.DistanceSquared(start,p.Position)>2,"Escaping student standing still");
        for(int i=0;i<limit*10-27;i++)Frame(.1f);
        EventRequire(actor.Int("GoAway")!=0,"Withdrawal cut short");
        for(int i=0;i<5;i++)Frame(.1f);
        Console.WriteLine($"Cloud resumed {actor.Int("Routine")} {actor.Int("GoAway")} {actor.Read("SprintAnim")} path {p.Next}/{p.Path.Count} at {p.Position}");
        EventRequire(actor.Int("GoAway")==0&&actor.Int("SmeltIt")==0&&actor.Int("Routine")!=0&&
            actor.Read("SprintAnim")?.ToString()!=motion,"Restore schedule");
        if(big)for(int i=0;i<50;i++)Frame(.1f);
        EventRequire(Clouds.Length==0,"Cloud expiry");
    }
}
