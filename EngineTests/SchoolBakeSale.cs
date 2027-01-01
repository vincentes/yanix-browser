using System.Text.Json;

sealed partial class Player{
    void TestBakeSale(string[] args){
        bool lunch=args.Contains("lunch"),fast=args.Contains("fast");
        bool changed=args.Contains("changed");
        JsonElement View()=>JsonSerializer.Deserialize<JsonElement>(SchoolEvents()).GetProperty("sale");
        EventRequire(people[1].Plan[2].Action=="Patrol"&&people[1].Plan[7].Action=="Patrol","Senpai still reading at the stall");
        var initial=View();
        EventRequire(initial.GetProperty("profit").GetString()=="$0.00"&&initial.GetProperty("trays").GetArrayLength()==0,"Premature tray placement");
        var signs=initial.GetProperty("posters").EnumerateArray().Select(n=>n.GetInt32()).ToArray();
        Console.WriteLine("Signs "+string.Join(",",signs));
        if(args.Contains("apology"))EventRequire(signs.Length>0&&signs.All(n=>n==2),"Apology posters missing");
        else EventRequire(signs[0]==1,"Non-member sale poster missing");
        if(lunch)EventClass();
        var sale=bakeSale;
        if(changed&&lunch){
            EventRequire(sale.Int("ShutDown")!=0&&sale.Int("enabled")==0,"Class did not close the sale");
            for(int i=0;i<900;i++){Clock(6);Advance(.2f);}
            EventRequire(sale.Int("Money")==0&&sale.Read("CurrentCustomer")==null,"The closed sale accepted a shopper");
            foreach(int id in new[]{21,22,23,24,25}){
                var actor=people[id].Script;
                EventRequire(people[id].Destination==manager.ArrayOf("BakeSalePonderSpots")[id],"Missing reflection spot");
                EventRequire(actor.Child("CharacterAnimation").Read("clip") as string==actor.Read("ThinkAnim") as string,"Missing reaction to closure");
            }
            Console.WriteLine("Closed sale sent the club to its assigned spots");
            return;
        }
        if(fast){
            PassTime("Open");
            timetable["TargetTime"]=lunch?814:490;
            PassTime("A");
            for(int i=0;i<8&&schoolClock.Int("TimeSkip")!=0;i++)PassTime("Tick");
            Console.WriteLine($"Skipped to {schoolClock.Num("HourTime")} balance {sale.Int("Money")} active {sale.Int("enabled")}");
            EventRequire(sale.Int("Money")>0,"No sales during time skip");
            return;
        }
        int[] cooks=[12,21,22,23,24,25];
        var animations=new HashSet<string>();
        var visits=new HashSet<int>();
        var upset=new HashSet<int>();
        var restored=new HashSet<int>();
        bool carried=false,placed=false,saved=false,queued=false,held=false,paired=false;
        var reputation=manager.ArrayOf("StudentReps");
        var before=I(reputation[12]);
        for(int i=0;i<9000;i++){
            Clock(6);Advance(.2f);
            var buyer=sale.Read("CurrentCustomer") as Slot;
            foreach(var p in order){
                if(p.Script.Int("Vomiting")!=0)upset.Add(p.Id);
                else if(upset.Contains(p.Id))restored.Add(p.Id);
                if(p.Script.Int("BakeSale")==0)continue;
                visits.Add(p.Id);
                if(p.Script.Read("CurrentDestination")==sale.Read("WaitSpot"))queued=true;
                if(!held&&p.Script.ArrayOf("Fingerfood")[12] is Slot cake&&cake.Int("active")!=0){
                    var busy=JsonSerializer.Deserialize<JsonElement>(SchoolFavor(0)).GetProperty("busy");
                    EventRequire(busy.EnumerateArray().Any(n=>n.GetInt32()==p.Id),"Purchase still offered a conversation");
                    var props=JsonSerializer.Deserialize<JsonElement>(SchoolEvents()).GetProperty("heldProps");
                    held=props.EnumerateArray().Any(row=>row.GetProperty("id").GetInt32()==p.Id&&row.GetProperty("parts")[0].GetString()=="SaleCake");
                }
            }
            if(!carried&&cooks.Any(id=>people[id].Script.Int("BakeSalePhase")==1))
                carried=View().GetProperty("trays").EnumerateArray().Any(item=>item.TryGetProperty("angles",out var angles)&&angles[1].GetSingle()==-90);
            if(!placed&&cooks.All(id=>people[id].Script.Int("BakeSalePhase")==2)){
                var trays=View().GetProperty("trays").EnumerateArray().ToArray();
                placed=trays.Length==6&&trays.All(t=>t.GetProperty("at")[1].GetSingle()>.86f&&t.TryGetProperty("yaw",out _));
            }
            if(buyer!=null){
                string Gesture(Slot student)=>student.Child("CharacterAnimation").Read("clip") as string??"";
                string seller=Gesture(people[12].Script),guest=Gesture(buyer);
                animations.UnionWith([guest,seller,Gesture(people[24].Script)]);
                if(seller.Contains("bakeSaleAmai")&&seller.Replace("Amai","Student").EndsWith(guest))paired=true;
                if(!saved&&buyer.Int("BakeSalePhase")==6&&args.Contains("resume")){
                    string status=SchoolEvents();
                    var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(2,"[0,0,-75,0,0,3,0,1]"))!;
                    Clock(6);Advance(.2f);
                    SchoolResume(2,file);
                    sale=bakeSale;
                    EventRequire(SchoolEvents()==status,"Sale changed during resume");
                    saved=true;
                }
            }
            if(schoolClock.Num("HourTime")>(lunch?13.8:8.55))break;
        }
        int count=sale.Int("Money");
        Console.WriteLine($"Sale count {count} label {sale.Child("ProfitLabel").Read("text")} queued {queued} paired {paired} held {held} carried {carried} placed {placed} saved {saved} customers {visits.Count} sick {upset.Count} recovered {restored.Count} rep {before} to {manager.ArrayOf("StudentReps")[12]} left {sale.Int("RepToSubtract")}");
        EventRequire(count>0&&visits.Count>=count&&queued&&held&&placed,"Incomplete sale");
        var final=View();
        EventRequire(final.GetProperty("profit").GetString()=="$"+count+".00"&&
            Math.Abs(final.GetProperty("weight").GetSingle()-(94.7f-count))<.001f,"Profit counter");
        if(!lunch)EventRequire(carried&&paired,"Missing tray walk or paired gestures");
        if(args.Contains("resume"))EventRequire(saved,"No sale at save time");
        EventRequire(animations.Any(m=>m.Contains(changed?"EatSick":"EatEnjoy")),"Missing food response");
        if(changed){
            EventRequire(sale.Int("ShutDown")!=0&&sale.Int("enabled")==0,"The sale continued after the bell");
            EventRequire(upset.Count>=count&&restored.SetEquals(upset),"Sick customer did not recover");
            EventRequire(before-I(manager.ArrayOf("StudentReps")[12])==Math.Min(17,upset.Count),"Sale reputation adjustment");
        }else EventRequire(upset.Count==0,"Unexpected illness");
    }
}
