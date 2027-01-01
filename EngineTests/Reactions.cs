using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void VerifyPerception(Resident p){
        var a=p.Script;
        var at=p.Position+Vector3.UnitZ*2;
        bool Witness()=>JsonSerializer.Deserialize<int[]>(SchoolWitnesses(at.X,at.Y,at.Z,0,[]))!.Contains(p.Id);
        void Watch(int stance,bool blocked=false,float floor=0){
            ObservePlayer(at.X,at.Y+floor,at.Z,MathF.PI,0,stance,false,0,false,blocked?[p.Id]:[]);
        }
        void Step(int frames){
            for(int i=0;i<frames;i++){
                BeginObservation(.05f);
                TickReaction(p,.05f);
                ReactionUI(.05f);
            }
        }
        Watch(0);
        EventRequire(Witness(),"Missing unobstructed witness.");
        ReadEyes([at.X,at.Y,at.Z,0,0,0,0,0,0,p.Id,0,0,-1,1.5f]);
        EventRequire(!Witness(),"Witness saw behind the animated head.");
        ReadEyes([at.X,at.Y,at.Z,0,0,0,0,0,0]);
        EventRequire(Witness(),"Offscreen witness kept a stale head orientation.");
        Watch(0,true);
        EventRequire(!SeesPlayer(p),"Occluded student saw the player.");
        var game=a.Child("gameObject");
        foreach(var (actor,field,value) in new[]{(a,"Blind",1),(a,"TemporarilyBlind",1),(a,"WaterAway",1),
                (game,"active",0),(a,"DeathType",1),(root,"Invisible",1)}){
            var prior=actor.Read(field);
            actor[field]=value;
            EventRequire(!Witness(),$"Invalid witness with {field}={value}.");
            actor[field]=prior;
        }

        float reputation=a.Num("PendingRep");
        Watch(1,false,4);
        Step(44);
        Watch(1,true);
        Step(44);
        EventRequire(a.Int("Alarmed")==0&&a.Num("Alarm")==0&&a.Num("PendingRep")==reputation,
            "Occluded or upstairs suspicion changed reputation.");
        Watch(1);
        Step(12);
        float rise=.6f*50*a.Num("Paranoia")*a.Num("Perception");
        EventRequire(MathF.Abs(a.Num("Alarm")-rise)<.01f&&a.Int("YandereVisible")!=0,"Unexpected alarm buildup.");
        Watch(1,true);
        Step(1);
        EventRequire(MathF.Abs(a.Num("Alarm")-(rise-5/a.Num("Paranoia")))<.01f&&a.Int("YandereVisible")==0,
            "Alarm did not fall on the first occluded frame.");
        Step(20);
        EventRequire(a.Num("Alarm")==0&&a.Num("PendingRep")==reputation,"Brief suspicion lasted behind cover.");

        // Hearing can populate the visibility flag even without alarm buildup.
        Watch(0,true);
        a["YandereVisible"]=1;
        Step(1);
        EventRequire(a.Int("YandereVisible")==0,"Idle student retained stale sight after cover.");
        Watch(2);
        Step(46);
        EventRequire(a.Int("Alarmed")!=0&&a.Int("Witness")!=0,"Sustained crawling did not trigger a reaction.");
        Watch(0,true);
        Step(150);
        EventRequire(a.Int("Alarmed")==0&&a.Num("Alarm")==0&&a.Int("YandereVisible")==0,
            "Student never recovered from seeing a suspicious action.");
        Console.WriteLine($"Student {p.Id} passed sight, separation, alarm and recovery checks.");
    }

    public void TestReactions(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        int number=args.Length>1&&int.TryParse(args[1],out int arg)?arg:21;
        var p=people[number];var a=p.Script;
        if(args.Contains("inside"))a["Indoors"]=1;
        var at=new Vector3(0,0,-25);
        p.Position=at;p.Yaw=0;
        p.Transform["position"]=Vec(at.X,0,at.Z);
        p.Transform["rotation"]=Rotation(0);
        if(args.Contains("perception")){VerifyPerception(p);return;}
        var where=at+new Vector3(0,0,args.Contains("behind")?-2f:args.Contains("far")?5f:2f);
        int stance=args.Contains("crouch")?1:args.Contains("crawl")?2:0;
        ObservePlayer(where.X,where.Y,where.Z,MathF.PI,0,stance,false,0,false,args.Contains("wall")?[number]:[]);
        Console.WriteLine($"Vision student {number} {a.Read("Name")} persona {a.Int("Persona")} range {a.Num("VisionDistance")} para {a.Num("Paranoia")} perception {a.Num("Perception")} alarm {a.Num("Alarm")} sees {SeesPlayer(p)}");
        if(args.Contains("weapon"))Console.WriteLine("Weapon "+Carry("Take",277223));
        if(args.Contains("laugh")){root["Laughing"]=1;root["LaughIntensity"]=20f;}
        if(args.Contains("blood"))root["bloodiness"]=50f;
        if(args.Contains("low"))root["sanity"]=20f;
        if(args.Contains("poison"))root["Poisoning"]=1;
        if(args.Contains("attack")){
            root["Attacking"]=1;
            root["TargetStudent"]=people[22].Script;
        }
        if(args.Contains("incident")){
            var target=people[22];
            target.Position=where+new Vector3(0,0,.65f);
            target.Transform["position"]=Vec(target.Position.X,target.Position.Y,target.Position.Z);
            Carry("Take",277223);
            Console.WriteLine("Incident "+Encounter(22,args.Contains("direct")?[number]:[]));
            Carry("Slot",0);
            root["bloodiness"]=root["WeaponTimer"]=0f;
            ObservePlayer(0,0,15,MathF.PI,0,0,false,0,false,args.Contains("wall")?[22*256+number,number]:[number]);
        }
        Console.WriteLine("Stimulus "+ReactionStimulus());
        for(int frame=0;frame<(args.Contains("long")?1100:350);frame++){
            if(frame==25&&args.Contains("blink"))ObservePlayer(where.X,where.Y,where.Z,MathF.PI,0,0,false,0,false,[number]);
            if(frame==78){
                root["Attacking"]=root["Laughing"]=root["Poisoning"]=0;
                root["bloodiness"]=0f;root["sanity"]=100f;
                if(args.Contains("weapon"))Carry("Slot",0);
            }
            if(frame==7&&args.Contains("brief"))root["bloodiness"]=0f;
            BeginObservation(.05f);
            TickReaction(p,.05f);
            ReactionUI(.05f);
            if(frame==115)Console.WriteLine($"Goal {a.Child("Pathfinding").Int("canMove")} {a.Child("Pathfinding").Num("speed")} {At(a.Child("Pathfinding").Child("target"))} current {At(a.Child("CurrentDestination"))}");
            if(frame%10==0||frame==1)Console.WriteLine($"See {frame}: {a.Num("Alarm"):F2} {p.Position} alarmed={a.Int("Alarmed")} vis={a.Int("YandereVisible")} witness={a.Int("Witness")} murder={a.Int("WitnessedMurder")} body={a.Int("WitnessedCorpse")} timer={a.Num("AlarmTimer"):F2} flee={a.Int("Fleeing")} react={a.Int("Reacted")} role={a.Int("Persona")} {reactions.GetValueOrDefault(number).Clip}");
        }
        Console.WriteLine("Reactions route completed");
    }
}
