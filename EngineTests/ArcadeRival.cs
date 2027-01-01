using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    int CheckEpisodeVoice(IEnumerable<Slot> episodes,HashSet<int> heard){
        foreach(var episode in episodes){
            if(episode.Read("VoiceClip") is not Slot owner||owner.Int("destroyed")!=0)continue;
            var source=owner.Child("AudioSource");
            int number=source.Child("clip").Int("recording");
            if(source.Num("time")<.35f||number==0||!heard.Add(number))continue;
            var lines=JsonSerializer.Deserialize<JsonElement>(Dialogue());
            EventRequire(lines.ValueKind==JsonValueKind.Array,"No episode voice in player");
            var line=lines.EnumerateArray().Single(v=>v.GetProperty("id").GetInt32()==number);
            Console.WriteLine("Rival speech "+line);
            EventRequire(line.GetProperty("clock").GetBoolean()&&line.GetProperty("gain").GetSingle()>0&&
                line.GetProperty("point").GetArrayLength()==3&&line.GetProperty("time").GetSingle()==source.Num("time")&&
                line.GetProperty("near").GetSingle()==5&&line.GetProperty("far").GetSingle()==10,"Episode speech timing");
            return number;
        }
        return 0;
    }

    public void TestRival(string[] args)
    {
        int day=int.Parse(args[1]);fuel=500000;
        Run("DateGlobals","set_Week",null,2);
        Run("DateGlobals","set_Weekday",null,day);
        if(args.Contains("apology"))Run("GameGlobals","set_BakeSalePoisoned",null,1);
        Load("SchoolScene");Clock(30);
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(args.Contains("wardrobe")){
            var current=JsonDocument.Parse(SchoolEvents()).RootElement.GetProperty("kitchen");
            Console.WriteLine("Kitchen "+current);
            bool classic=manager.Int("Eighties")!=0;
            EventRequire(current.GetArrayLength()==(classic?5:6),"Cooking club attire");
            foreach(var row in current.EnumerateArray()){
                int n=row.GetProperty("id").GetInt32();
                var member=(Slot)manager.ArrayOf("Students")[n]!;
                var fields=SchoolData.GetProperty("templates")[member.Int("Male")].GetProperty("CosmeticScript");
                var source=n==12?fields.GetProperty("AmaiApron"):fields.GetProperty(classic?"EightiesApronTextures":"ApronTextures")[n-20];
                EventRequire(row.GetProperty("pattern").GetInt32()==source.GetProperty("m_PathID").GetInt32(),"Cooking apron "+n);
            }
            return;
        }
        if(args.Contains("immediate")){
            EventClass();Console.WriteLine("Immediate class completed "+schoolClock.Num("HourTime"));
            EventRequire(schoolClock.Num("HourTime")>=13,"Not released for lunch");
            EventClass();Console.WriteLine("Afternoon class completed "+schoolClock.Num("HourTime"));
            return;
        }
        if(args.Contains("--classic")){
            EventRequire(rivalDay==null,"Unexpected rival event in classic school");return;
        }
        string Status(Resident p)=>$"{p.Id} {p.Position} {p.Phase}/{p.Current.Action} {p.Pose} {p.Script.Int("InEvent")} {p.Script.Child("CharacterAnimation").Read("clip")}";
        string Sequence()=>string.Join(",",rivalEvents.Select(e=>e.Int("Done")!=0?"ok":e.Int("enabled")==0?"off":
            e.Child("gameObject").Int("active")==0?"-":e.Int("Phase").ToString()));
        var previous="";
        Console.WriteLine($"Rival day {day} week {manager.Int("Week")} sale {SchoolSale()} events {Sequence()}");
        EventRequire(rivalDay!=null||day==5&&args.Contains("sale"),"Missing rival controller");
        bool changed=args.Contains("changed");
        HashSet<int> heard=[];
        bool voices=args.Contains("voices"),resumed=false;
        JsonElement Step(int id,string button="",bool seen=false){
            var row=data.GetProperty("locations").GetProperty(scene).GetProperty(id.ToString()).GetProperty("at");
            return JsonSerializer.Deserialize<JsonElement>(SchoolRival(button,.05f,row[0].GetSingle(),MathF.Floor(row[1].GetSingle()/4)*4,row[2].GetSingle(),0,seen));
        }
        void Hold(int id,bool seen=false){
            var st=Step(id);
            Console.WriteLine($"Rival action {id} {st}");
            EventRequire(st.GetProperty("available").GetBoolean()&&st.GetProperty("id").GetInt32()==id,"Rival prompt unavailable "+id);
            string button=st.GetProperty("key").GetString()=="E"?"A":"B";
            for(int frame=0;frame<20&&st.GetProperty("available").GetBoolean();frame++)st=Step(id,button,seen);
            EventRequire(!st.GetProperty("available").GetBoolean(),"Rival hold did not finish "+id);
        }
        if(changed){
            if(day==1||args.Contains("sale")){
                Carry("Take",281834);
                EventRequire(inventory.Int("EmeticPoisons")>0,"Bottle not picked up");
                Hold(276316,true);
                EventRequire(manager.Child("BakeSale").Int("Poisoned")==0,"Witness ignored");
                Hold(276316);
                EventRequire(manager.Child("BakeSale").Int("Poisoned")!=0,"Missing ingredients");
            }else if(day==2){
                Hold(277677);
                EventRequire(inventory.Int("PinkCloth")!=0,"Fabric missing");
            }else if(day==4){
                Hold(274997);Hold(275815);Hold(276396);Hold(279416);
                Carry("Take",281312);
                Hold(279719);
                EventRequire(inventory.Int("FakeRat")!=0,"Workshop missing item");
                if(args.Contains("afternoon")){
                    Carry("Take",278513);Hold(276242);
                    Carry("Take",278707);Hold(276242);
                    Hold(278490);
                    var vent=items["VentilationSystemScript"];
                    EventRequire(vent.Int("Show")!=0,"Missing ventilation");
                    foreach(var button in new[]{"X","X","X","Down","Down","Down","Y"}){
                        Step(278490);Step(278490,button);
                    }
                    Console.WriteLine($"Rival menu {vent.Int("RoomID")} floor {vent.Int("Floor")} criteria {string.Join(",",vent.Child("Stove").ArrayOf("SabotageCriteria"))}");
                    EventRequire(vent.Child("Stove").Int("Sabotaged")!=0,"Missing afternoon branch");
                    Step(278490);Step(278490,"B");
                    EventRequire(vent.Int("Show")==0&&root.Int("CanMove")!=0,"Menu did not close");
                }
            }
        }
        Carry("Slot",0);
        if(args.Contains("sale")){TestBakeSale(args);return;}
        void SaveResume(){
            string before=SchoolEvents();
            var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(2,"[0,0,-75,0,0,3,0,1]"))!;
            Clock(6);Advance(.2f);
            SchoolResume(2,file);
            EventRequire(SchoolEvents()==before,"Rival state changed on save");
        }
        bool colors=false,placed=false,recipe=false,park=false;
        int progress=manager.Int("SabotageProgress");
        void AdvanceScene(int steps){
            for(int j=0;j<steps;j++){
                var target=people[12];
                string current=Sequence();
                if(j%200==0||previous!=current){
                    Console.WriteLine($"Rival {schoolClock.Num("HourTime"):0.000} [{current}] {Status(target)} {Status(people[1])}");
                    previous=current;
                }
                if(args.Contains("near")){
                    var at=target.Position;
                    root.Child("transform")["position"]=Vec(at.X+1.7f,at.Y,at.Z+1f);
                }
                Clock(6);Advance(.2f);
                if(voices){
                    int n=CheckEpisodeVoice(rivalEvents,heard);
                    if(n>0&&!resumed&&args.Contains("save")){
                        SaveResume();resumed=true;
                        EventRequire(CheckEpisodeVoice(rivalEvents,[])==n,"Voice lost during restore");
                    }
                }
                if(args.Contains("save")&&(j==593||j==1077))SaveResume();
                if(!changed)continue;
                if(day==2&&Node(0,86109).Int("active")!=0&&!colors){
                    Hold(276968);colors=true;
                }
                if(day==2&&Node(0,280241).Int("Phase")==12&&!placed){Hold(276008);placed=true;}
                if(day==3&&Node(0,280276).Int("Phase")==2&&!recipe){Hold(279558);recipe=true;}
                if(day==4&&Node(0,68213).Int("active")!=0&&!park){Hold(279278);park=true;}
            }
        }
        AdvanceScene(day==1?4100:day==2?3200:1600);
        Console.WriteLine($"Rival morning {Sequence()} bag {manager.Int("BagPlaced")}");
        if(args.Contains("morning"))return;
        EventClass();
        AdvanceScene(day==3?3750:1350);
        Console.WriteLine($"Rival lunch {Sequence()} score {manager.Int("SabotageProgress")-progress}");
        EventRequire(manager.Int("SabotageProgress")==progress+I(changed),"Unexpected rival outcome");
        if(voices)EventRequire(heard.Count>0,"No Week 2 conversation heard");
        if(args.Contains("afternoon")){
            EventClass();AdvanceScene(day==4?3950:1880);
            Console.WriteLine($"Rival after {Sequence()}");
            EventRequire(Node(0,day==1?281155:changed?280504:276476).Int("Done")!=0,"After-school event incomplete");
        }
    }
}
