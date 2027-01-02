using System.Text.Json;

sealed partial class Player
{
    public void TestHomeRoutes(string[] args){
        bool hardware=args.Contains("hardware"),natural=args.Contains("natural"),real=natural||args.Contains("day");
        int student=24;
        if(real){
            if(natural)student=TestNaturalCase();
            else TestCaseDay();
            for(int n=0;n<6&&scene=="CalendarScene";n++)Tick(n==0?"":"A",150,1f/30);
        }else{
            if(hardware){
                Run("CollectibleGlobals","SetHardwarePurchased",null,2,1);
            }else{
                Run("StudentGlobals","set_Prisoners",null,1);
                Run("StudentGlobals","set_Prisoner1",null,24);
                Run("StudentGlobals","SetStudentKidnapped",null,24,1);
                Run("StudentGlobals","SetStudentHealth",null,24,100);
                Run("StudentGlobals","SetStudentSanity",null,24,0);
            }
            Load("HomeScene");
        }
        EventRequire(scene=="HomeScene","home "+scene);
        JsonElement Input(string command){
            return JsonSerializer.Deserialize<JsonElement>(Bedroom(command));
        }
        var sites=JsonSerializer.Deserialize<JsonElement>(Bedroom("Sites"));
        EventRequire(sites.EnumerateArray().All(row=>row.GetProperty("meta").TryGetProperty("center",out _)),"missing position");
        Input("Intro");
        Input("Open:1");
        if(hardware){
            Input("A");Input("Y");
            Input("Down");Input("A");Input("A");
            EventRequire(scene=="SchoolScene"&&I(Run("PlayerGlobals","get_BringingHardware",null))==2,"hardware not packed");
            Clock(6);PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            var tool=items["HardwareManagerScript"].ArrayOf("Hardware")[2] as Slot;
            EventRequire(tool!=null&&props.Values.Count(p=>p.Script==tool)==1,"wrong hardware in inventory");
            Console.WriteLine("Home hardware ok");
            return;
        }
        Input("Down");Input("Down");var window=Input("A");
        EventRequire(window.GetProperty("tag").GetString()=="Prisoner"&&roomId==10,"basement");
        var hp=room.Child("HomePrisoner");
        EventRequire(hp.Int("Sanity")==(real?100:0)&&hp.Num("Health")>0,"wrong stored home state");
        EventRequire(hp.Child("PrisonerManager").Int("StudentID")==student,"missing id");
        EventRequire(Input("B").GetProperty("close").GetBoolean(),"back");
        EventRequire(Input("Open:1").GetProperty("selected").GetInt32()==3,"remember destination");
        EventRequire(Input("A").GetProperty("tag").GetString()=="Prisoner","reopen");
        if(!real)Input("Up");
        var next=Input("A");
        for(int i=0;i<520&&next.TryGetProperty("playing",out var playing)&&playing.GetBoolean();i++)next=Input("");
        EventRequire(scene=="SchoolScene","no school transition "+scene);
        if(real){
            EventRequire(I(Run("StudentGlobals","GetStudentSanity",null,student))==98,"home action not saved");
        }else{
            EventRequire(I(Run("StudentGlobals","get_StudentSlave",null))==24,"lost across school transition");
            Clock(6);PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            TestSchoolAssignment(24);
        }
        Console.WriteLine($"Home route passed for {student} ({(natural?"full route":real?"day transition":"assignment")})");
    }
}
