using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void VerifySoundAlarm(Resident source,bool water){
        var p=people[3];
        var actor=p.Script;
        SetPhase(p,2);
        var at=source.Position;
        p.Position=at+Vector3.UnitX*2f;
        p.Transform["position"]=SoundPoint(p.Position);
        p.Transform["rotation"]=Rotation(0);
        Destination(p);
        var wave=actionAlarms.LastOrDefault(w=>w.Int("NoScream")!=0)
            ??throw new Exception("Sound trigger not queued");
        if(water)EventRequire(wave.Read("Originator")==source.Script&&wave.Int("Shocking")!=0,"Missing splash origin");
        EventRequire(Vector3.DistanceSquared(At(wave.Child("transform")),at+Vector3.UnitY)<2f,"Alarm location mismatch");
        ReactionFrame(.05f,[at.X,at.Y,at.Z+22,0,0,0,0,0,0],[]);
        Console.WriteLine($"Hearing alarm at {at} shocked {wave.Int("Shocking")} alert {actor.Int("Alarmed")} alarm {actor.Num("Alarm")} clip {actor.Child("CharacterAnimation").Read("clip")}");
        EventRequire(actor.Int("Alarmed")!=0&&actor.Int("HeardScream")==0,"Activity alarm not received");
    }

    public void TestHearing(string[] args)
    {
        if(args.Contains("invalid"))Run("GameGlobals","set_AnswerSheetUnavailable",null,1);
        if(args.Contains("bench"))Run("GameGlobals","set_EightiesTutorial",null,I(args.Contains("tutorial")));
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(args.Contains("desk")){TestRummage(args);return;}
        if(args.Contains("bench")){TestBench(args);return;}
        if(args.Contains("vent")){TestVent(args);return;}
        if(args.Contains("cloud")){TestCloud(args);return;}
        if(args.Contains("audio")){VerifyHearingAudio();return;}
        var p=people[args.Contains("male")?46:2];
        var actor=p.Script;
        var next=people[3];
        var point=new Vector3(-10,0,-50);
        void Place(Resident who,Vector3 at,float yaw=0){
            SetPhase(who,2);
            who.Position=at;who.Yaw=yaw;
            who.Transform["position"]=SoundPoint(at);
            who.Transform["rotation"]=Rotation(yaw);
            Destination(who);
        }
        Place(p,point+Vector3.UnitZ*3.5f);
        Place(next,point+Vector3.UnitZ*4.9f);
        if(args.Contains("ignore"))actor["Following"]=1;
        if(args.Contains("seen")||args.Contains("covered"))p.Yaw=MathF.PI;
        if(args.Contains("covered"))ObservePlayer(point.X,point.Y,point.Z,0,0,0,false,0,false,[p.Id]);
        if(args.Contains("floor"))Place(p,point+Vector3.UnitY*4);
        string status(Resident who){
            var s=who.Script;
            return $"{who.Id} at {who.Position} facing {who.Yaw:0.00} moving {s.Child("Pathfinding").Int("canMove")} phase {s.Int("InvestigationPhase")}/{s.Int("RadioPhase")} search {s.Int("Investigating")} time {s.Num("InvestigationTimer"):0.00} clip {s.Child("CharacterAnimation").Read("clip")}";
        }
        Console.WriteLine($"Hearing {status(p)} ready {actor.Int("Routine")} vision {actor.Num("VisionDistance")} phase {p.Phase} action {p.Current.Action}");
        void Save(){
            var snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[-10,0,-20,0,0,3,0,1]"))!;
            Advance(.05f);
            SchoolResume(1,snapshot);
            p=people[p.Id];actor=p.Script;next=people[next.Id];
            Console.WriteLine($"Hearing restored {status(p)}");
        }
        void Interrupt(){
            var where=p.Position+new Vector3(MathF.Sin(p.Yaw),0,MathF.Cos(p.Yaw))*2f;
            root["Attacking"]=1;root["TargetStudent"]=people[22].Script;
            bool saw=false;
            for(int i=0;i<80;i++){
                ReactionFrame(.05f,[where.X,where.Y,where.Z,p.Yaw+MathF.PI,0,0,0,0,0],[]);
                if(i%12==0)Console.WriteLine($"Hearing urgent {i} crime {actor.Int("WitnessedMurder")} alarm {actor.Int("Alarmed")} {status(p)}");
                saw|=actor.Int("WitnessedMurder")!=0;
                if(saw&&!HearingBusy(p))break;
            }
            EventRequire(saw&&!HearingBusy(p),"Urgent crime did not interrupt the investigation");
            Advance(.05f);
            EventRequire(RadioControl.Read("Victim")!=actor,"Listener not released");
            Console.WriteLine("Hearing urgent passed");
        }
        if(args.Contains("radio")){
            var radio=RadioControl;
            var t=radio.Child("transform");
            var shelf=At(t);
            shelf.Y=MathF.Floor(shelf.Y/4)*4;
            JsonElement Step(Vector3 at,string input="")=>JsonSerializer.Deserialize<JsonElement>(
                SchoolRadio(input,.05f,at.X,at.Y,at.Z,0));
            void Hold(Vector3 at,string input){
                var st=Step(at);
                Console.WriteLine($"Hearing radio {input} {st}");
                EventRequire(st.GetProperty("available").GetBoolean(),"Radio prompt unavailable");
                for(int n=0;n<17&&st.GetProperty("available").GetBoolean();n++)st=Step(at,input);
                EventRequire(!st.GetProperty("available").GetBoolean(),"Radio hold ignored");
            }
            if(args.Contains("carry")){
                Hold(shelf,"Y");
                EventRequire(root.Read("PickUp")!=null,"Radio not picked up");
                if(args.Contains("save")){
                    Save();
                    EventRequire(Step(point).GetProperty("carrying").GetBoolean(),"Radio lost on reload");
                }
                if(args.Contains("switch")){
                    Carry("Take",277223);
                    EventRequire(root.Read("PickUp")==null,"Radio still carried");
                    Hold(shelf,"Y");
                }
                if(args.Contains("keys")){
                    Step(point);
                    EventRequire(!string.IsNullOrEmpty(Grip()),"Missing radio hand animation");
                    Carry("Menu",1);
                    EventRequire(Grip()==null,"1 did not release the radio");
                }else Step(point,"Drop");
                EventRequire(root.Read("PickUp")==null,"Radio not dropped");
            }else{
                point=shelf;
                Place(p,point+Vector3.UnitZ*2.5f);
                Place(next,point+Vector3.UnitZ*4f);
            }
            Hold(point,"A");
            EventRequire(radio.Int("On")==1,"Radio not playing");
            bool walking=false,stopped=false,playing=false;
            int prev=0;
            for(int j=0;j<500;j++){
                Clock(1);Advance(.05f);Step(point);
                int radioPhase=actor.Int("RadioPhase");
                if(radioPhase!=prev||j%50==0)Console.WriteLine($"Hearing radio {j} device {At(t)} active {radio.Int("On")} {status(p)}");
                prev=radioPhase;
                if(j==0)EventRequire(radio.Read("Victim")==actor&&actor.Int("TurnOffRadio")!=0,"No radio listener");
                if(j==16&&args.Contains("save")){
                    Save();radio=RadioControl;t=radio.Child("transform");
                    EventRequire(radio.Read("Victim")==actor,"Missing radio listener on reload");
                }
                if(j==15&&args.Contains("urgent")){Interrupt();return;}
                if(j==15&&args.Contains("interrupt"))Hold(point,"A");
                walking|=radioPhase==2;playing|=radioPhase==3;
                stopped|=radio.Int("On")==0;
                if(stopped&&actor.Int("TurnOffRadio")==0)break;
            }
            EventRequire(stopped&&actor.Int("TurnOffRadio")==0&&actor.Int("Routine")!=0,"Radio did not release actor");
            if(!args.Contains("interrupt"))EventRequire(walking&&playing,"Radio walk missing");
            Console.WriteLine("Hearing radio passed");return;
        }
        if(args.Contains("scream")){
            var source=people[48];
            Place(source,point);
            var go=SoundObject(SoundPoint(point+Vector3.UnitY));
            var disc=go.Child("AlarmDiscScript");
            disc["transform"]=go["transform"];disc["gameObject"]=go;disc["Originator"]=source.Script;
            EmitReactionDisc(disc,source);
            playerPosition=point+Vector3.UnitZ*30;
            root.Child("transform")["position"]=SoundPoint(playerPosition);
            Advance(.05f);
            Console.WriteLine($"Hearing scream first {status(p)} second {status(next)}");
            EventRequire(actor.Int("HeardScream")==1&&next.Script.Int("HeardScream")==1,"Scream not investigated");
            Console.WriteLine("Hearing scream passed");return;
        }
        int period=schoolClock.Int("Period");
        if(args.Contains("busy")){
            schoolClock["Period"]=3;
            actor["BusyAtLunch"]=1;
            next.Script["BusyAtLunch"]=0;
        }
        var first=Giggle(point.X,point.Y,point.Z,0);
        schoolClock["Period"]=period;
        Console.WriteLine("Hearing begin "+first);
        var owner=args.Any(opt=>opt is "ignore" or "seen" or "floor" or "busy")?next:p;
        if(!HearingBusy(owner)||HearingBusy(next)&&HearingBusy(p))throw new InvalidOperationException("Expected one eligible listener");
        if(!args.Contains("turn")&&!args.Contains("loud")){
            playerPosition=point+Vector3.UnitZ*30;
            root.Child("transform")["position"]=SoundPoint(playerPosition);
        }
        int phase=-1;
        bool search=false,walk=false,caught=false;
        for(int i=0;i<360;i++){
            if(root.Int("Laughing")!=0){
                bool press=args.Contains("loud")&&i%2==0&&i<40;
                var frame=LaughStep(press,.05f);
                if(press)Console.WriteLine("Hearing laugh "+frame);
            }
            Advance(.05f);Clock(1);
            if(owner.Script.Int("InvestigationPhase")!=phase||i%50==0){
                Console.WriteLine($"Hearing frame {i} {status(owner)}");
                phase=owner.Script.Int("InvestigationPhase");
            }
            if(i==27&&args.Contains("save")){
                Save();owner=people[owner.Id];
                EventRequire(owner.Script.Int("Investigating")!=0,"Missing investigation on reload");
            }
            if(i==25&&args.Contains("urgent")){Interrupt();return;}
            if(HearingBusy(owner))EventRequire(owner.Script.Int("InEvent")==0,"An ambient scene interrupted the investigation.");
            walk|=phase==1;
            search|=phase==2;
            caught|=phase==100;
            if(!HearingBusy(owner)&&root.Int("Laughing")==0)break;
        }
        if(args.Contains("loud")){
            Console.WriteLine($"Hearing alarm {actor.Num("Alarm")} {next.Script.Num("Alarm")} flag {actor.Int("DiscCheck")}");
            EventRequire(actor.Int("DiscCheck")!=0||actor.Int("Alarmed")!=0,"Loud laugh did not alarm");
        }else{
            EventRequire(args.Contains("turn")?caught:search&&walk,"Investigation not played");
            EventRequire(owner.Script.Int("Routine")!=0&&!HearingBusy(owner)&&owner.Script.Read("Giggle")==null,"Investigation not finished");
        }
        EventRequire(root.Int("Laughing")==0&&root.Int("CanMove")!=0,"Laughter never stopped");
        Console.WriteLine("Hearing passed");
    }
}
