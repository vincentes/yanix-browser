using System.Text.Json;

sealed partial class Player
{
    void TestCounselor(string[] args){
        var actor=items["CounselorScript"];
        EventRequire(actor.Int("Interrogating")==1,"Authority handoff");
        BeginCounselor();
        bool seen=false;
        int answer=int.TryParse(args.LastOrDefault(),out var n)?n:1;
        int last=-1;
        for(int i=0;i<1800;i++){
            bool deciding=actor.Int("InterrogationPhase")==4;
            int pick=deciding&&!args.Contains("cursor")?answer:0;
            string buttons=deciding?args.Contains("cursor")?(actor.Num("Timer")<.32f?"Up":"A"):"":
                !args.Contains("wait")&&i%6==3?"A":"";
            var state=JsonDocument.Parse(SchoolCounselor(buttons,.05f,pick)).RootElement;
            int phase=state.GetProperty("phase").GetInt32();
            if(phase==4)seen=true;
            if(phase!=last){
                Console.WriteLine($"Counselor {phase} frame={i} visit={actor.Int("CounselorVisits")} crime={actor.Int("CrimeID")} answer={actor.Int("Answer")} patience={actor.Int("Patience")} camera={state.GetProperty("camera")} {state.GetProperty("message")}");
                last=phase;
            }
            if(state.GetProperty("active").GetBoolean())continue;
            var suspended=state.GetProperty("suspended").GetBoolean();
            var days=state.GetProperty("days").GetInt32();
            Console.WriteLine($"Counselor result suspended={suspended} days={days} expelled={state.GetProperty("expelled")} position={state.GetProperty("position")} rep={rep.Num("Reputation")}");
            EventRequire(seen,"Missing counselor choices");
            if(answer!=0&&answer!=4)EventRequire(actor.Int("Answer")==answer,"Response ignored");
            EventRequire(suspended?days>0:root.Int("CanMove")==1&&root.Int("Noticed")==0,"Exit controls");
            if(!suspended)foreach(var p in order.Where(p=>p.Script.Int("Teacher")!=0)){
                var student=p.Script;
                EventRequire(student.Int("Alarmed")==0&&student.Int("Stop")==0&&student.Num("IgnoreTimer")>0,$"Teacher #{p.Id} still reacting");
            }
            if(args.Contains("repeat")){
                EventRequire(!suspended&&actor.Int("CounselorVisits")==1,"First referral did not release the player");
                actor["Interrogating"]=1;
                actor["Timer"]=0f;
                TestCounselor(args.Where(a=>a!="repeat").ToArray());
                EventRequire(actor.Int("CounselorVisits")==2&&actor.Int("Patience")<0,"Reused excuse accepted");
                return;
            }
            if(args.Contains("end"))VerifyCounselorReport(actor,suspended,days);
            return;
        }
        throw new Exception("Interrogation timed out");
    }

    void VerifyCounselorReport(Slot actor,bool suspended,int days){
        string[] counters=["CounselorVisits","CounselorPunishments","ApologiesUsed","TheftVisits",
                           "TheftExcuseUsed","WeaponVisits","WeaponExcuseUsed","BloodVisits","InsanityVisits"];
        var expected=counters.ToDictionary(k=>k,k=>actor.Int(k));
        EventRequire(expected["CounselorVisits"]>0,"No visit registered");
        var expelled=actor.Int("Expelled")!=0||expected["CounselorPunishments"]>5;
        // A successful excuse at the office does not change what the gate
        // inspector and police find if the player immediately leaves school.
        bool evidence=!suspended&&root.Num("bloodiness")>0&&root.Int("RedPaint")==0;
        if(!suspended){
            schoolClock["HourTime"]=16f;
            schoolClock["PresentTime"]=960f;
        }
        var result=JsonSerializer.Deserialize<JsonElement>(EndSchool(suspended?"Results":"Gate"));
        if(result.TryGetProperty("evidence",out _))result=JsonSerializer.Deserialize<JsonElement>(EndSchool("Confirm"));
        EventRequire(!result.TryGetProperty("blocked",out _),"School report blocked");
        Console.WriteLine($"Counselor report {result}");
        for(int n=0;n<60&&scene=="SchoolScene";n++){
            result=JsonSerializer.Deserialize<JsonElement>(EndSchool("Continue"));
            if(!result.TryGetProperty("end",out var ended)||!ended.GetBoolean())continue;
            var cause=result.GetProperty("cause").GetString();
            EventRequire(expelled?cause=="Expelled":evidence&&cause=="EndOfDay",$"Wrong game over {cause}");
            Console.WriteLine($"Counselor {cause} {result}");
            return;
        }
        EventRequire(!expelled&&!evidence&&scene=="HomeScene","Wrong return home");
        foreach(var (name,value) in expected){
            int saved=I(Run("CounselorGlobals","get_"+name,null));
            EventRequire(value==saved,$"{name} changed from {value} to {saved}");
        }
        int pass=I(Run("DateGlobals","get_PassDays",null));
        EventRequire(pass==(suspended?days:1),"Lost suspension length");
        Console.WriteLine($"Counselor persistent {JsonSerializer.Serialize(expected)} days={pass}");
    }
}
