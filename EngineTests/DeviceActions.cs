using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    static int RivalTestDay(string[] args,int fallback) =>
        args.Contains("monday")?1:args.Contains("tuesday")?2:args.Contains("wednesday")?3:
        args.Contains("thursday")?4:args.Contains("friday")?5:fallback;
    public void TestDeviceActions(string[] args){
        bool classic=manager.Int("Eighties")!=0,current=args.Contains("current");
        void Check(bool valid,string step){
            if(!valid)throw new Exception($"Device action {step} (classic={classic}, week={manager.Int("Week")}, hour={schoolClock.Num("HourTime")})");
        }
        void Day(int week=1,int day=1){
            fuel=500000;
            if(!classic&&current&&args.Contains("cooler")&&!args.Contains("intervene"))
                Run("StudentGlobals","SetStudentExpelled",null,10,1);
            Run("DateGlobals","set_Week",null,week);
            Run("DateGlobals","set_Weekday",null,day);
            Load("SchoolScene");Clock(30);
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            Check(manager.Int("Eighties")==I(classic)&&manager.Int("Week")==week,"wrong school calendar");
        }
        void Stand(Vector3 at,float angle=0)=>ObservePlayer(at.X,at.Y,at.Z,angle,0,0,false,0,false,[]);
        void Save(){
            if(manager.Int("MissionMode")!=0)return; // Mission mode has no save slots.
            var at=At(root.Child("transform"));
            var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new[]{at.X,at.Y,at.Z,0,0,3,0,1})))!;
            SchoolResume(1,file);
        }
        void Student(int id,Vector3 at){
            var p=people[id];
            SetPhase(p,2);
            p.Position=at;p.Transform["position"]=Values(at);
        }
        JsonElement Call(string cmd="List",int site=0,int target=0)=>JsonSerializer.Deserialize<JsonElement>(CampusActions(cmd,site,target));
        JsonElement Option(string cmd,int site,int target=0)=>Call().GetProperty("options").EnumerateArray()
            .SingleOrDefault(a=>a.GetProperty("key").GetString()==cmd&&a.GetProperty("site").GetInt32()==site&&a.GetProperty("target").GetInt32()==target);
        void Missing(string cmd,int site,int target=0){
            Check(Option(cmd,site,target).ValueKind==JsonValueKind.Undefined&&!Call(cmd,site,target).GetProperty("ok").GetBoolean(),"unexpected "+cmd);
        }
        void Use(string cmd,int site,int target=0){
            var prompt=Option(cmd,site,target);
            Check(prompt.ValueKind==JsonValueKind.Object,"missing "+cmd+" "+site);
            var at=SoundVector(prompt.GetProperty("at"));
            if(cmd is not ("DropDevice" or "TossBattery" or "BurnerOn" or "BurnerOff")){
                int tile=nav!.Nearest(at);
                Check(tile>=0,"outside school "+cmd);
                Stand(nav.Point(tile));
            }
            var answer=Call(cmd,site,target);
            Console.WriteLine($"  {cmd} {site} {target} {answer.GetProperty("message")}");
            Check(answer.GetProperty("ok").GetBoolean(),"failed "+cmd+" "+site+" at "+at+" from "+playerPosition);
        }
        void Equip(int id){
            var item=props[id].Script;
            var at=At(item.Child("transform"));
            Stand(nav!.Point(nav.Nearest(at)));
            int slot=Array.IndexOf(root.ArrayOf("Weapon"),item);
            if(slot<0)Carry("Take",id);else if(Equipped!=item)Carry("Slot",slot);
            Check(Equipped==item,"equip "+id);
        }
        void Can(){
            var at=At(additives[276330].Script.Child("transform"));
            var spot=new Vector3(at.X,0,at.Z+.3f);
            Stand(spot);
            WaterAction(spot,"Y","Jerry Can");
            Check(root.Read("PickUp")==additives[276330].Script,"missing jerry can");
        }
        void Step(float duration){
            for(int i=0;i<duration*10;i++)StepCampusActions(.1f);
        }
        void Finished(int id,int type){
            var p=people[id];
            Check(p.Finished&&p.Script.Int("DeathType")==type&&p.Script.Int("Dying")==0&&
                p.Script.Int("DeviceMotion")==0&&fallenStudents.Contains(p),"missing completed incident "+id);
            Check(police.ArrayOf("CorpseList").Take(police.Int("Corpses")).Count(s=>s==p.Script.Read("Ragdoll"))==1,"duplicate evidence");
        }
        bool HasView(int site,string kind,bool live=false)=>JsonSerializer.SerializeToElement(DeviceView()).EnumerateArray().Any(o=>
            o.GetProperty("site").GetInt32()==site&&o.GetProperty("kind").GetString()==kind&&o.GetProperty("live").GetBoolean()==live);
        void Power(){
            int guest=current?11:23;
            Day();
            Missing("LeakFountain",282112);Missing("PlugOutlet",281801);
            Check(!Call("TakeDevice",276298).GetProperty("ok").GetBoolean(),"remote pickup");
            Use("TakeDevice",276298);
            Check(root.Child("PickUp").Int("Electronic")==1,"missing power strip");
            Use("PlugOutlet",281801);Missing("PlugOutlet",281801);Missing("TakeDevice",276298);
            Equip(278513);Missing("SabotageOutlet",281801);
            Use("PowerOff",281711);Use("SabotageOutlet",281801);Missing("UnplugOutlet",281801);
            Use("PowerOn",281711);
            var power=powerSwitches[281711].Script;
            Check(power.Child("Electricity").Int("active")==0,"dry outlet caused a shock");
            Use("PowerOff",281711);
            Use("RepairOutlet",281801);Use("UnplugOutlet",281801);
            Use("TakeDevice",276298);Use("PlugOutlet",281801);
            Equip(278513);Use("SabotageOutlet",281801);
            Equip(278707);Use("LeakFountain",282112);
            Missing("LeakFountain",282112);
            Save();
            Check(power.Child("DrinkingFountain").Child("Puddle").Int("active")==1,"lost puddle");
            var hit=At(power.Child("Electricity").Child("transform"));
            Check(HasView(281801,"damaged")&&HasView(282112,"water"),"lost device visuals");
            Student(guest,hit);
            Step(.1f);
            Check(people[guest].Script.Int("Dying")==0,"unpowered contact");
            Student(guest,hit+Vector3.UnitX*3);
            Student(1,hit);
            Use("PowerOn",281711);
            Stand(hit+2*Vector3.UnitZ);
            Step(.1f);
            Check(power.Int("On")==0&&people[1].Script.Int("Dodging")==1&&police.Int("Corpses")==0,"Senpai did not dodge");
            for(int i=0;i<50&&people[1].Script.Int("Dodging")==1;i++)TickWater(people[1],.1f);
            Check(people[1].Script.Int("Dodging")==0&&people[1].Script.Int("Dying")==0,"dodge did not end");
            Student(1,hit+Vector3.UnitX*3);Student(guest,hit);
            Use("PowerOn",281711);
            Check(HasView(282112,"water",true),"missing powered visual");
            Stand(hit+2*Vector3.UnitZ);
            Step(.1f);
            Check(power.Int("On")==0&&people[guest].Script.Int("Electrified")!=0&&people[guest].Script.Int("DeathType")==0,"missing contact");
            Check(HasView(282112,"water"),"visual did not reset");
            Step(3);Save();Step(7.5f);Finished(guest,5);
            Step(2);Check(police.Int("Corpses")==1&&campusLoss==null,"repeated contact");
            if(args.Contains("results"))return; // Stop before the separate player-contact check.
            Use("PowerOn",281711);
            Stand(hit);Step(.1f);
            Check(campusLoss=="Comatose","missing player contact");
        }
        void Vending(){
            Day(1,4);
            Missing("SabotageVending",276108);
            Equip(278513);Use("SabotageVending",276108);Missing("SabotageVending",276108);
            Save();
            if(people.TryGetValue(11,out var rival))Check(rival.Script.Int("Hungry")==1&&rival.Script.Int("Fed")==0,"Thursday vending event");
            var price=facilities[278952].Script.Int("Price");
            float money=inventory.Num("Money");
            Facility(278952,0,[]);
            Check(inventory.Num("Money")==money-price&&Purchases.Length==0&&drinks==0,"sabotaged machine dispensed");
            Facility(278288,0,[]);
            Check(Purchases.Length==1,"other machine disabled");
            if(classic)return;
            // The stocked vending route is a vandalism scene. It requires
            // the Thursday snack conditions in addition to sabotage.
            Carry("Slot",0);
            Stand(new(0,0,-72));
            for(int i=0;i<2700&&!BagAvailable;i++){Clock(6);AdvanceFrame(.2f);}
            Check(BagAvailable,"bag never reached the desk");
            Stand(At(schoolbag.Child("transform")));
            foreach(string button in new[]{"Open","Down","A","Up","Up","A","Up","A"})InspectRivalBag(button,[]);
            Check(schoolbag.Int("BentoStolen")!=0&&root.Int("CanMove")!=0,"lunch not removed");
            EventClass();EventClass();
            Stand(At(facilities[278288].Script.Child("transform")));
            Carry("Take",-1);
            Check(OfferingSnack,"chips unavailable");
            var p=people[11];
            Stand(p.Position-Vector3.UnitZ);
            foreach(string button in new[]{"Open","A","A"})SchoolDialogue(11,button);
            Check(p.Script.Int("EatingSnack")!=0,"rival refused Thursday snack");
            var machine=items["OsanaVendingMachineEventScript"];
            int peak=0;bool vandalism=false;
            Stand(new(0,4,-28));
            for(int i=0;i<2200&&machine.Int("enabled")!=0;i++){
                Clock(3);AdvanceFrame(.1f);
                peak=Math.Max(peak,machine.Int("Phase"));
                vandalism|=machine.Child("OsanaVandalismCollider").Int("active")!=0;
            }
            Check(peak==6&&vandalism&&machine.Int("enabled")==0&&!p.Finished&&p.Script.Int("InEvent")==0,"missing vandalism scene");
        }
        void Cooler(){
            int guest=current?11:24;
            Day();
            Missing("SetCoolerTrap",278595);Missing("FillWaterCooler",278595);
            Can();Use("FillWaterCooler",278595);
            Check(waterCoolers[278595].Script.Int("Gasoline")==1,"wrong liquid");
            Missing("FillWaterCooler",278595);
            Use("TakeThread",276396);Missing("SetCoolerTrap",278595);
            Use("TakeTape",281190);Missing("SetCoolerTrap",278595);
            Equip(277223);
            Use("TakeDevice",278594);
            Stand(new(0,0,-38));Use("DropDevice",278594);
            Use("SetCoolerTrap",278595);Missing("TakeDevice",278594);
            Use("RemoveCoolerTrap",278595);Use("SetCoolerTrap",278595);
            Save();
            Check(HasView(278595,"wire"),"missing wire visual");
            var cooler=waterCoolers[278595].Script;
            var center=At(cooler.Child("Tripwire").Child("transform"));center.Y=0;
            Use("TakeDevice",277182);
            Student(guest,center);
            var p=people[guest];p.Pose=1;
            Step(.1f);
            if(args.Contains("intervene")){
                Check(cooler.Int("TrapSet")==0&&!HasView(278595,"wire")&&p.Script.Int("Wet")==0&&
                    p.Script.Int("Gas")==0&&AvailableContact(p)&&police.Int("Deaths")==0,
                    "Companion did not interrupt the event");
                return;
            }
            Check(cooler.Int("Empty")==1&&cooler.Int("TrapSet")==0&&p.Script.Int("Gas")==1&&p.Script.Int("Wet")==1,"cooler trip");
            Check(!HasView(278595,"wire"),"wire still visible");
            Stand(center-.5f*Vector3.UnitZ);
            Step(.1f);
            Check(p.Script.Int("Burning")==0,"unlit burner");
            Use("BurnerOn",277182);Step(.1f);
            Check(p.Script.Int("Burning")==1&&p.Script.Int("Dying")==1&&p.Script.Int("WaterRoute")==0,"fire contact");
            Use("BurnerOff",277182);Step(2);Save();Step(8.5f);Finished(guest,1);
        }
        void LooseCircuit(){
            int guest=current?11:23;
            Day();
            Use("TakeDevice",276298);Use("PlugOutlet",281816);
            Equip(278513);Use("SabotageOutlet",281816);
            WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
            WaterAction(new(24.9f,0,-30.8f),"A","Fill Bucket");
            var outlet=At(powerOutlets[281816].Script.Child("transform"));outlet.Y=0;
            Stand(outlet-Vector3.UnitX*1.28f,MathF.PI/2);
            Check(Call("SpillWater",274975).GetProperty("ok").GetBoolean(),"could not spill near outlet");
            Carry("Menu",1);Step(.1f);
            var hit=At(((Slot)DevicePuddles.Single()!).Child("transform"));
            Use("PowerOn",281709);
            Check(HasView(-1,"water",true),"puddle detector");
            Student(guest,hit);
            Stand(hit+Vector3.UnitZ*3);Step(.1f);
            Check(people[guest].Script.Int("Electrified")==1&&!HasView(-1,"water",true),"loose water switch did not trip");
            Step(10);Finished(guest,5);
        }
        void Controls(){
            Day();
            void Expect(string key,int site){
                var options=Call("Nearby").GetProperty("options");
                var choice=options.EnumerateArray().Single(o=>o.GetProperty("key").GetString()==key&&o.GetProperty("site").GetInt32()==site);
                if(key!="TakeDevice")Check(Vector3.Distance(playerPosition,SoundVector(choice.GetProperty("at")))<.01f,"stale portable prompt");
                Check(Call(key,site).GetProperty("ok").GetBoolean(),"control "+key);
                Step(.1f);
            }
            foreach(int id in new[]{280816,277182}){
                var t=devicePickups[id].Script.Child("transform");
                Stand(nav!.Point(nav.Nearest(At(t))));
                for(int i=0;i<2;i++){
                    Expect("TakeDevice",id);Missing("TakeDevice",id);
                    Stand(new(0,0,-38+i*2));
                    if(id==277182){Expect("BurnerOn",id);Expect("BurnerOff",id);}
                    Expect("DropDevice",id);Missing("DropDevice",id);
                    Check(root.Read("PickUp")==null&&FreeDevice(Node(0,id))&&root.Int("CanMove")!=0,"drop did not release");
                }
            }
        }
        void Spill(){
            int guest=current?11:25;
            Day();Missing("SpillWater",274975);
            WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
            Missing("SpillWater",274975);
            WaterAction(new(24.9f,0,-30.8f),"A","Fill Bucket");
            var center=new Vector3(0,0,-38);
            Stand(center);
            Check(Call("SpillWater",274975).GetProperty("ok").GetBoolean(),"could not spill");
            Missing("SpillWater",274975);
            Check(DevicePuddles.Length==1&&HasView(-1,"water"),"missing ground water");
            Stand(center+Vector3.UnitX);
            Step(.1f);WaterStep(center+Vector3.UnitX);
            Check(DevicePuddles.Length==2,"missing water trail");
            Save();
            for(int i=0;i<55;i++){WaterStep(center+Vector3.UnitX,"",.1f);Step(.1f);}
            Check(DevicePuddles.Length==2&&Node(0,274975).Int("Full")==0&&Node(0,274975).Int("Spilling")==0,"spill did not empty");
            Carry("Menu",1);
            Use("TakeDevice",280816);
            var hit=At(((Slot)DevicePuddles[0]!).Child("transform"));
            Student(guest,hit);
            Stand(hit-Vector3.UnitZ*2.5f);
            Use("TossBattery",280816);Step(.8f);
            Check(people[guest].Script.Int("Electrified")!=0&&HasView(-1,"water",true),"no battery water contact");
            Step(10);Finished(guest,5);
        }
        void WaterCooler(){
            int guest=current?11:24;
            Day();
            WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
            WaterAction(new(24.9f,0,-30.8f),"A","Fill Bucket");
            Use("FillWaterCooler",278595);
            var cooler=waterCoolers[278595].Script;
            Check(cooler.Int("Water")!=0&&cooler.Int("Empty")==0,"no water");
            Carry("Menu",1);
            Use("TakeThread",276396);Use("TakeTape",281190);
            Equip(277223);Use("TakeDevice",278594);
            Stand(new(0,0,-38));Use("DropDevice",278594);
            Use("SetCoolerTrap",278595);
            var center=At(cooler.Child("Tripwire").Child("transform"));center.Y=0;
            Student(86,center);people[86].Pose=1;
            Step(.1f);
            Check(cooler.Int("Empty")==0&&cooler.Int("TrapSet")==0&&people[86].Script.Int("Wet")==0,"guard failed to disarm");
            Student(86,center+Vector3.UnitX*3);
            Use("SetCoolerTrap",278595);
            Student(guest,center);people[guest].Pose=1;
            Step(.1f);
            var p=people[guest].Script;
            Check(p.Int("Wet")==1&&p.Int("Gas")==0&&DevicePuddles.Length==3,"wrong water splash");
            Use("TakeDevice",276963);
            Stand(center-.5f*Vector3.UnitZ);
            Step(.1f);
            Check(p.Int("Dying")==0,"water caused fire");
            Use("TakeDevice",280816);
            var hit=At(((Slot)DevicePuddles[1]!).Child("transform"));
            Stand(hit-Vector3.UnitZ*2.5f);
            Use("TossBattery",280816);Step(.8f);
            Check(p.Int("Electrified")!=0,"cooler water contact");
            Step(10);Finished(guest,5);
        }
        void SnackRoute(bool shock){
            Day();
            const int station=282096,student=21;
            var fountain=drinkStations[station].Script;
            if(shock){
                Use("TakeDevice",276298);Use("PlugOutlet",281816);
                Equip(278513);
                if(fountain.Child("PowerSwitch").Int("On")!=0)Use("PowerOff",281709);
                Use("SabotageOutlet",281816);
            }
            Equip(278707);
            if(shock){
                Use("LeakFountain",station);Use("PowerOn",281709);
                Missing("SabotageFountain",station);
            }else{
                Use("SabotageFountain",station);Missing("SabotageFountain",station);
            }
            Carry("Slot",0);
            Stand(At(facilities[278288].Script.Child("transform")));
            Facility(278288,0,[]);
            Carry("Take",-1);
            Check(OfferingSnack,"missing chips");
            var p=people[student];
            SetPhase(p,2);
            PlaceWitness(student,-19.5f,12,MathF.PI);
            Stand(p.Position-Vector3.UnitZ);
            SchoolDialogue(student,"Open");SchoolDialogue(student,"A");SchoolDialogue(student,"A");
            Check(p.Script.Int("EatingSnack")!=0,"snack refused");
            Stand(new(0,0,-55));
            Save();
            p=people[student];
            for(int i=0;i<800&&p.Script.Int("Dying")==0&&p.Script.Int("WaterRoute")==0;i++){
                TickResident(p,.05f,7);
                StepCampusActions(.05f);
            }
            if(shock){
                Check(p.Script.Int("Electrified")!=0&&fountain.Int("Occupied")==0,"snack route missed contact");
                Step(10);Finished(student,5);
            }else{
                Check(p.Script.Int("Wet")!=0&&p.Script.Int("WaterRoute")!=0&&p.Script.Int("Gas")==0,"sabotaged fountain splash");
                Check(p.Script.Int("EatingSnack")==0&&fountain.Int("Occupied")==0,"did not leave fountain");
            }
        }
        void DoorBucket(){
            int guest=current?11:46;
            Day();
            var floor=new Vector3(0,0,5);
            var gate=new Vector3(0,0,-18.65f);
            WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
            var bucket=root.Child("PickUp").Child("Bucket");
            WaterStep(floor,"Drop");
            Can();
            for(int i=0;i<15&&bucket.Int("Gasoline")==0;i++)WaterStep(floor,"A");
            Check(bucket.Int("Gasoline")!=0,"missing bucket contents");
            Carry("Menu",1);
            WaterAction(floor,"Y","Carry");
            WaterAction(gate,"B","Set Trap");
            Use("TakeDevice",276963);
            Save();
            Student(guest,gate);
            Door(278994,guest,0,0,0);
            var student=people[guest].Script;
            Check(student.Int("Wet")!=0&&student.Int("Gas")!=0&&student.Int("WaterRoute")!=0,"door bucket splash");
            Stand(gate-.48f*Vector3.UnitZ);
            Step(.1f);
            Check(student.Int("Burning")!=0&&student.Int("WaterRoute")==0,"candle contact");
            Step(10);Finished(guest,1);
        }
        void Battery(){
            int guest=current?11:25;
            Day();
            Equip(278707);Use("LeakFountain",282112);
            var hit=At(drinkStations[282112].Script.Child("Puddle").Child("transform"));
            Use("TakeDevice",280816);
            Student(guest,hit);
            Stand(hit-Vector3.UnitX*2.5f,MathF.PI/2);Use("TossBattery",280816);
            Step(.3f);Missing("TakeDevice",280816);
            Check(Node(0,280816).Int("Broken")==0&&people[guest].Script.Int("Dying")==0,"contact before landing");
            Save();Step(.5f);
            Check(Node(0,280816).Int("Broken")!=0&&people[guest].Script.Int("Electrified")!=0,"battery contact");
            Check(HasView(282112,"water",true),"temporary current missing");
            Step(10);Finished(guest,5);
            Check(HasView(282112,"water"),"temporary current did not expire");
            Use("TakeDevice",280816);Missing("TossBattery",280816);
        }
        void Torch(){
            Day();PlaceWitness(81,0,.8f,MathF.PI);
            var where=WitnessOrigin;
            Equip(277223);Stand(where);Encounter(81,[]);
            Check(fallenStudents.Count==1,"no encounter");
            Use("TakeDevice",274327);
            Missing("Cauterize",274327,22);
            Use("Cauterize",274327,81);
            Check(root.Int("Cauterizing")!=0&&root.Int("CanMove")==0,"torch did not start");
            for(int i=0;i<20;i++)Advance(.1f);
            Save();
            for(int i=0;i<33;i++)Advance(.1f);
            Check(root.Int("Cauterizing")==0&&root.Int("CanMove")!=0&&people[81].Script.Child("Ragdoll").Int("Cauterized")!=0,"torch did not finish");
            Missing("Cauterize",274327,81);
        }
        void Rival(){
            int day=RivalTestDay(args,4);
            Day(2,day);
            if(classic){
                Can();Use("FillWateringCan",281266);
                Missing("FillWateringCan",281266);Carry("Menu",1);Save();
                Stand(new(0,0,-60));
                var owner=people[12];
                int peak=0;
                for(int i=0;i<2900&&!owner.Finished;i++){
                    Clock(6);AdvanceFrame(.2f);
                    if(peak==1&&owner.Script.Int("PyroPhase")==2){
                        Save();owner=people[12];
                    }
                    peak=Math.Max(peak,owner.Script.Int("PyroPhase"));
                }
                Check(peak==4,"no watering can event");Finished(12,1);
                return;
            }
            void Hold(int id){
                var at=SoundVector(data.GetProperty("locations").GetProperty(scene).GetProperty(id.ToString()).GetProperty("at"));
                JsonElement Input(string b="")=>JsonSerializer.Deserialize<JsonElement>(SchoolRival(b,.05f,at.X,MathF.Floor(at.Y/4)*4,at.Z,0,false));
                var state=Input();
                Check(state.GetProperty("available").GetBoolean()&&state.GetProperty("id").GetInt32()==id,"missing rival prompt "+id);
                string key=state.GetProperty("key").GetString()=="E"?"A":"B";
                for(int i=0;i<25&&state.GetProperty("available").GetBoolean();i++)state=Input(key);
                Check(!state.GetProperty("available").GetBoolean(),"unfinished rival prompt "+id);
                if(id!=278490)return;
                foreach(var k in new[]{"X","X","X","Down","Down","Down","Y","B"}){Input();Input(k);}
            }
            var leak=gasLeaks.Values.Single().Script;
            Check(leak.Child("gameObject").Int("active")==0,"premature leak");
            Equip(278513);Hold(276242);Equip(278707);Hold(276242);
            Check(leak.Child("gameObject").Int("active")==0,"incomplete stove triggered leak");
            Hold(278490);
            Check(leak.Child("gameObject").Int("active")!=0,"no gas leak");
            Carry("Slot",0);Save();
            var restore=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[0,0,-62,0,0,3,0,1]"))!;
            Use("TakeDevice",276963);
            Step(.1f);
            Check(campusLoss==null,"remote gas explosion");
            var here=At(leak.Child("transform"));here.Y=0;
            Stand(here);
            Step(.1f);
            Check(campusLoss=="Dead","missing player explosion");
            SchoolResume(1,restore);
            Check(campusLoss==null&&gasLeaks.Values.Single().Script.Child("gameObject").Int("active")!=0,"lost leak on reload");
            if(day!=4)return; // The rival's scheduled baking event only runs on Thursday.
            EventClass();EventClass();
            for(int i=0;i<3900&&!people[12].Finished;i++){
                Clock(6);Advance(.2f);
            }
            Finished(12,11);
            Check(manager.Int("RivalEliminated")==1&&police.Child("EndOfDay").Int("RivalEliminationMethod")==12,"wrong gas incident outcome");
        }
        foreach(var (name,test) in new (string Name,Action Test)[]{("power",Power),("vending",Vending),("cooler",Cooler),("battery",Battery),("door",DoorBucket),("water",WaterCooler),("spill",Spill),("loose",LooseCircuit),("controls",Controls),("fountain",()=>SnackRoute(false)),("shock",()=>SnackRoute(true)),("torch",Torch),("rival",Rival)}){
            if(args.Skip(1).Any(a=>a!="--classic")&&!args.Contains(name))continue;
            Console.WriteLine($"Testing {name}");test();Console.WriteLine($"OK {name}");
        }
    }
}
