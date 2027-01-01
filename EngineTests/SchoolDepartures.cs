using System.Text.Json;
sealed partial class Player
{
    void AfternoonTest(string[] args){
        var gate=GateAfter??throw new InvalidOperationException("Missing departure meeting.");
        int day=gate.Int("EventDay");
        bool changed=args.Contains("alternate"),fast=args.Contains("fast");
        if(day==2)BookTest(args);
        else EventClass();
        Clock(6);Advance(.2f);
        EventClass();
        var center=At(gate.Child("Epicenter"));
        var location=Vec(center.X,center.Y,center.Z-1.6f);
        root.Child("transform")["position"]=location;
        int previous=manager.Int("SabotageProgress");
        if(fast){
            PassTime("Open");PassTime("Up");PassTime("Up");PassTime("A");
            for(int k=0;k<20&&schoolClock.Int("TimeSkip")!=0;k++)PassTime("Tick");
            Console.WriteLine($"Skipped to {schoolClock.Num("HourTime")}, departure phase {gate.Int("Phase")}.");
        }else JumpHomeTime();
        bool witnessed=false,returned=false,restored=false,observed=false;
        var heard=new HashSet<string>();
        var a=people[11];
        var b=people[1];
        string Status(Resident p)=>$"{p.Id} at {p.Position} {p.Phase} {p.Current.Action} leaving={p.Script.Int("Leaving")}, event={p.Script.Int("InEvent")}, pose={p.Pose} {p.Script.Child("CharacterAnimation").Read("clip")}";
        for(int i=0;!fast&&i<2500&&gate.Int("enabled")!=0&&!dayEnded;i++){
            Clock(6);Advance(.2f);
            if(i%100==0)Console.WriteLine($"At {schoolClock.Num("HourTime")} phase {gate.Int("Phase")} timer {gate.Num("Timer")} {Status(a)} {Status(b)}.");
            if(gate.Int("Phase")!=2)continue;
            var label=gate.Child("EventSubtitle");
            if(label.Read("text") is string line&&line.Length>0&&label.Child("transform").Child("localScale").Num("x")>0)heard.Add(line);
            if(day==2){
                witnessed|=a.Script.Child("EventBook").Int("active")!=0;
                returned|=b.Script.Child("EventBook").Int("active")!=0;
            }
            if(args.Contains("files")&&!restored&&gate.Num("Timer")>3){
                var before=SchoolEvents();
                var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{5,0,-57,0,0,3,0,1})))!;
                for(int k=0;k<37;k++)Advance(.2f);
                SchoolResume(1,file);
                EventRequire(before==SchoolEvents(),"Departure changed on restore.");
                a=people[11];b=people[1];gate=GateAfter!;
                restored=true;
            }
            if(args.Contains("spy")&&!observed){
                var spy=CurrentObserver()??throw new InvalidOperationException("Missing gate observation.");
                root.Child("transform")["position"]=spy.Child("SpySpot").Child("position");
                Observe("Start",.05f,0,0,0);
                for(int k=0;k<29;k++)Observe("",.05f,0,0,0);
                EventRequire(spy.Int("Phase")==2&&root.Int("CanMove")==0,"Gate camera did not activate.");
                Observe("B",.05f,0,0,0);
                root.Child("transform")["position"]=location;
                observed=true;
            }
        }
        Console.WriteLine($"Departure {day} finished={gate.Int("NaturalEnd")} phase={gate.Int("Phase")} heard={heard.Count}, witnessed={witnessed} returned={returned}, saved={restored}, camera={observed}, progress={manager.Int("SabotageProgress")}.");
        EventRequire(gate.Int("NaturalEnd")==1&&gate.Int("enabled")==0,"Departure never finished.");
        EventRequire(fast||heard.Count>=1,"Missing conversation.");
        EventRequire(fast||day!=2||witnessed&&returned,"Book never transferred.");
        EventRequire(a.Script.Int("InEvent")==0&&b.Script.Int("InEvent")==0&&people[10].Script.Int("InEvent")==0,"Movement not restored.");
        EventRequire(gate.Int("Sabotaged")==I(changed)&&manager.Int("SabotageProgress")==previous+I(changed),"Incorrect outcome.");
    }
}
