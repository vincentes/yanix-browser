using System.Text.Json;
using System.Numerics;
sealed partial class Player
{
    void CrossDayTest(){
        string View()=>JsonSerializer.Serialize(new float[]{7,0,-68,0,0,3,0,1});
        string Capture()=>JsonSerializer.Deserialize<string>(SchoolSnapshot(1,View()))!;
        void Change(int week,int day){
            fuel=400000;
            Run("DateGlobals","set_Week",null,week);
            Run("DateGlobals","set_Weekday",null,day);
            Load("SchoolScene");
            Clock(30);
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            for(int i=0;i<43;i++)Advance(.2f);
        }
        Change(1,2);
        EventRequire(SchoolWeekday()=="12"&&SchoolSale()=="false","Tuesday track selection missing.");
        var tuesday=Capture();
        var before=SchoolEvents();
        Change(2,5);
        EventRequire(SchoolWeekday()=="25"&&SchoolSale()=="true","Friday track selection missing.");
        var friday=Capture();
        SchoolResume(1,tuesday);
        RefreshSchoolGrid(data.GetProperty("scan").GetBytesFromBase64());
        EventRequire(SchoolWeekday()=="12"&&SchoolSale()=="false"&&SchoolEvents()==before,"Tuesday did not restore.");
        for(int i=0;i<62;i++)Advance(.2f);
        EventRequire(MorningDue&&GateMorning!.Int("EventDay")==2,"Tuesday did not resume.");
        SchoolResume(1,friday);
        EventRequire(SchoolWeekday()=="25"&&SchoolSale()=="true"&&!MorningDue,"Friday did not restore.");
        Console.WriteLine("Cross-day saved activity, sale and weekday restored.");
    }

    void MorningTest(string[] args){
        var gate=GateMorning??throw new InvalidOperationException("Morning manager not linked.");
        int day=gate.Int("EventDay"),id=gate.Int("RivalID");
        bool tookNotes=false;
        var epicenter=At(gate.Child("Epicenter"));
        var center=Vec(epicenter.X+1.6f,epicenter.Y,epicenter.Z);
        bool far=args.Contains("far");
        root.Child("transform")["position"]=far?Vec(4,0,-20):center;
        var lines=new HashSet<string>();
        bool seen=false,handed=false,restored=false,viewed=false;
        Console.WriteLine($"Gate starts {day} near {epicenter}, period={schoolClock.Int("Period")} enabled={gate.Int("enabled")}.");
        for(int i=0;i<900&&MorningDue;i++){
            Clock(6);Advance(.2f);
            if(i%100==0||i==10)Console.WriteLine($"Gate {gate.Int("Phase")} at {people[id].Position}, speech {gate.Int("SpeechPhase")}, time {gate.Num("Timer")}.");
            var label=gate.Child("EventSubtitle");
            if(label.Read("text") is string line&&line.Length>0&&label.Child("transform").Child("localScale").Num("x")>0)lines.Add(line);
            if(gate.Int("Phase")<1)continue;
            if(day==2&&id==12){
                var s=people[id].Script;
                tookNotes|=s.Child("Pencil").Int("active")!=0&&s.Child("Notebook").Int("active")!=0;
            }
            if(day==2&&id==11){
                seen|=people[1].Script.Child("EventBook").Int("active")!=0;
                handed|=people[11].Script.Child("EventBook").Int("active")!=0;
            }
            if(gate.Int("Phase")==2&&gate.Num("Timer")>3&&args.Contains("files")&&!restored){
                var state=SchoolEvents();
                var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{0,0,-65,0,0,3,0,1})))!;
                for(int k=0;k<73;k++)Advance(.2f);
                SchoolResume(1,file);
                EventRequire(SchoolEvents()==state,"Morning changed on restore.");
                restored=true;
            }
            if(gate.Int("Phase")==2&&args.Contains("spy")&&!viewed){
                var spy=CurrentObserver()??throw new InvalidOperationException("Missing gate observation.");
                root.Child("transform")["position"]=spy.Child("SpySpot").Child("position");
                Observe("Start",.05f,0,0,0);
                for(int k=0;k<29;k++)Observe("",.05f,0,0,0);
                EventRequire(spy.Int("Phase")==2&&root.Int("CanMove")==0,"Gate camera did not activate.");
                Observe("B",.05f,0,0,0);
                root.Child("transform")["position"]=center;
                viewed=true;
            }
        }
        Console.WriteLine($"Gate {day} finished={gate.Int("Finished")} phase={gate.Int("Phase")} heard={lines.Count} seen={seen} transferred={handed} saved={restored} camera={viewed}.");
        EventRequire(gate.Int("NaturalEnd")==1&&gate.Int("enabled")==0&&gate.Int("Finished")==1,"Morning did not finish.");
        EventRequire(far?lines.Count==0:lines.Count>2,"Morning dialogue missing.");
        EventRequire(day!=2||id!=11||seen&&handed,"Missing book.");
        EventRequire(day!=2||id!=12||tookNotes&&people[id].Script.Child("Pencil").Int("active")==0,"Missing notebook.");
        EventRequire(people[1].Script.Int("InEvent")==0&&people[id].Script.Int("InEvent")==0&&
            (id!=11||people[10].Script.Int("InEvent")==0),"Movement not restored.");
    }
}
