using System.Text.Json;

sealed partial class Player
{
    void JumpHomeTime(){
        PassTime("Open");
        for(int i=0;i<4&&timetable.Int("TargetTime")<1020;i++)PassTime("Up");
        PassTime("Right");
        for(int i=0;i<6&&timetable.Int("TargetTime")>1035;i++)PassTime("Down");
        PassTime("A");
        for(int i=0;i<10&&schoolClock.Int("TimeSkip")!=0;i++)PassTime("Tick");
        Console.WriteLine($"Skipped to {schoolClock.Num("HourTime")} period {schoolClock.Int("Period")}.");
    }

    void LockerTest(string[] args){
        var changed=new HashSet<int>();
        var leaving=new HashSet<int>();
        bool saved=false;
        int peak=0;
        for(int i=0;i<900;i++){
            Clock(6);Advance(.2f);
            var active=order.Where(p=>p.Script.Int("ChangingShoes")!=0).ToArray();
            peak=Math.Max(peak,active.Length);
            foreach(var p in active)changed.Add(p.Id);
            if(active.Length>5&&args.Contains("interrupt"))break;
            if(active.Length>6&&!saved&&args.Contains("files")){
                var before=SchoolEvents();
                var state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{0,0,-30,0,0,3,0,1})))!;
                for(int k=0;k<32;k++)Advance(.2f);
                SchoolResume(1,state);
                EventRequire(before==SchoolEvents(),"Shoe change frame not restored.");
                saved=true;
            }
            if(i%180==0)Console.WriteLine($"Arrival {i} {active.Length} changing, {changed.Count} reached, {order.Count(p=>p.Script.Int("Indoors")!=0)} inside.");
        }
        foreach(var id in new[]{1,10,11,12})if(people.TryGetValue(id,out var p))
            Console.WriteLine($"Morning #{id} phase={p.Phase} {p.Current.Action} {p.Position} inside={p.Script.Int("Indoors")} shoeStep={p.Script.Child("ShoeRemoval").Int("Phase")}");
        EventRequire(peak>4&&(!args.Contains("files")||saved),"Arrival sequence missing.");
        if(!args.Contains("interrupt"))EventRequire(changed.Count>50,"Too few arrivals.");
        EventClass();
        EventRequire(!order.Any(p=>p.Script.Int("ChangingShoes")!=0),"A locker animation continued after class.");
        Clock(6);Advance(.2f);
        EventClass();
        JumpHomeTime();
        var expected=order.Where(p=>p.Plan.Length>1&&p.Plan[^2].Action=="Shoes"&&p.Plan[^1].Place=="Exit").ToArray();
        int count=0;
        for(int i=0;i<3500&&!dayEnded;i++){
            Clock(6);Advance(.2f);
            foreach(var p in order)if(p.Script.Int("Leaving")!=0)leaving.Add(p.Id);
            if(i%300==0){
                var p=people[1];
                Console.WriteLine($"Departure {i} {schoolClock.Num("HourTime")} left {leaving.Count}, finished {order.Count(x=>x.Finished)}, #1 {p.Current.Place} {p.Current.Action} {p.Position}");
            }
            count=order.Count(p=>p.Finished);
            if(expected.All(p=>p.Finished))break;
        }
        Console.WriteLine($"Arrived {changed.Count} peak {peak}, leaving {leaving.Count}, exited {count}.");
        foreach(var p in expected.Where(p=>!p.Finished))Console.WriteLine($"Outstanding {p.Id} {p.Current.Action} {p.Phase} at {p.Position}.");
        EventRequire(expected.Length>0&&expected.All(p=>p.Finished&&leaving.Contains(p.Id))&&people[1].Finished,"Departure sequence missing.");
    }
}
