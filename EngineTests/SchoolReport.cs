using System.Text.Json;

sealed partial class Player
{
    public void TestFacultyReport(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        for(int i=0;i<85;i++)Advance(.2f);
        var staff=order.Where(p=>p.Id>89&&p.Script.Int("Teacher")!=0&&!TalkHidden(p)).ToArray();
        EventRequire(staff.Length!=0,"No available faculty");
        var teacher=staff[0];
        var at=teacher.Position;
        root.Child("transform")["position"]=Vec(at.X,at.Y,at.Z-.8f);
        string? Label()=>JsonSerializer.Deserialize<JsonElement>(SchoolFavor(0)).GetProperty("report").GetString();
        bool Report(int id)=>JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(id,"Report")).GetProperty("ended").GetBoolean();
        void Block(string why){
            EventRequire(Label()==null&& !Report(teacher.Id)&&police.Int("SelfReported")==0&&police.Int("DayOver")==0,"Report allowed "+why);
        }
        Block("without evidence");
        string field=args.Contains("clothes")?"BloodyClothing":args.Contains("weapon")?"BloodyWeapons":"Corpses";
        police[field]=1;
        EventRequire(Label()=="Report Blood/Corpse","No prompt for "+field+" with teacher "+teacher.Id+" sanity="+root.Num("sanity"));
        EventRequire(!Report(21),"A student accepted the report");
        Carry("Take",277223);
        Block("while armed");
        Carry("Slot",0);
        root["bloodiness"]=1f;
        Block("while bloody");
        root["bloodiness"]=0f;
        root["sanity"]=60f;
        Block("with low sanity");
        root["sanity"]=100f;
        manager["MurderTakingPlace"]=1;
        Block("during an attack");
        manager["MurderTakingPlace"]=0;
        manager["MissionMode"]=1;
        Block("in mission mode");
        manager["MissionMode"]=0;
        manager.Child("WitnessCamera")["Show"]=1;
        Block("with a live witness camera");
        manager.Child("WitnessCamera")["Show"]=0;
        EventRequire(Label()!=null,"No prompt after restoring normal state");
        police[field]=0;
        EventRequire(!Report(teacher.Id),"Accepted a stale prompt");
        police[field]=1;
        EventRequire(!JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(teacher.Id,"Open")).TryGetProperty("page",out _),"Teacher got a social wheel");
        EventRequire(Report(teacher.Id),"Teacher "+teacher.Id+" did not take the report");
        EventRequire(Label()==null&&police.Int("SelfReported")!=0&&police.Int("DayOver")!=0,"Report did not end the day");
        Console.WriteLine(EndSchool("Results"));
        Console.WriteLine("PASS "+teacher.Id+" "+field);
    }
}
