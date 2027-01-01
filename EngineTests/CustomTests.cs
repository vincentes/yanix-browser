using System.Text.Json;

static class CustomTests
{
    public static void Verify(Player p,string[] args)
    {
        p.Load("NewTitleScene");
        JsonElement s=default;
        void Tick(string key="",int n=1)=>s=JsonSerializer.Deserialize<JsonElement>(p.Tick(key,n,1f/30));
        string Scene()=>s.GetProperty("scene").GetString()!;
        void At(string scene){
            Console.WriteLine(Scene()+" profile "+s.GetProperty("profile")+" version "+s.GetProperty("customVersion"));
            if(Scene()!=scene+"Scene"||s.GetProperty("next").GetString()!="")throw new InvalidDataException($"Expected {scene}, got {Scene()}");
        }
        void Send(string key,int n=120){Tick(key,2);Tick("",n);}
        Tick("",120);Tick("Start",60);Tick("",120);
        foreach(var k in new[]{"Right","A","A","LB","A"})Send(k);
        At("CustomMode");
        if(s.GetProperty("profile").GetInt32()!=11)throw new InvalidDataException("Wrong profile");
        foreach(var tab in new[]{"ViewingStudents","ViewingRivals","Miscellaneous","Finalizing"}){
            Send("RB",24);
            if(!s.GetProperty("edit").EnumerateArray().Any(t=>t.GetString()==tab))throw new InvalidDataException("Failed to open "+tab);
            if(tab=="ViewingStudents"){
                Send("Down",8);Send("Down",8);Send("A",16);
                p.CustomEdit(2,0,"Test student");
                p.CustomEdit(2,1,"A test of the roster.");
                p.CustomEdit(2,2,"6");
                Send("LB",20);
            }
        }
        if(args.Contains("week")){
            Send("Y");
            At("WeekSelect");
            Send("A",35);Send("A",35);Send("A",35);
        }else Send("A",35);
        At("Portrait");
        if(s.GetProperty("customVersion").GetInt32()==0)throw new InvalidDataException("Forgot automatic save");
        var bundle=JsonSerializer.Deserialize<JsonElement>(p.CustomBundle());
        var student=bundle.GetProperty("Custom.json")[2];
        if(student.GetProperty("Name").GetString()!="Test student"||student.GetProperty("Hairstyle").GetString()!="6"
            ||student.GetProperty("Info").GetString()!="A test of the roster.")throw new InvalidDataException("Lost editor changes "+student.GetProperty("Name"));
        int captured=0;
        for(int i=0;i<320&&Scene()=="PortraitScene";i++){
            Tick();
            if(Scene()!="PortraitScene")break;
            int current=s.GetProperty("portrait").GetInt32();
            if(current>captured+1||current<captured)throw new InvalidDataException("Missing portrait");
            captured=current;
        }
        Console.WriteLine("Captures before scene switch "+captured);
        At("EightiesCutscene");
        for(int j=0;j<80&&Scene()=="EightiesCutsceneScene";j++)Send("A",25);
        At("Calendar");
        Tick("",130);
        Send("A");
        At("Home");
        if(p.Checkpoint()=="null")throw new InvalidDataException("Missing home save");
        s=JsonSerializer.Deserialize<JsonElement>(p.Depart());
        s=Campaign.Travel(p,s);
        At("School");
        var roster=JsonSerializer.Deserialize<JsonElement>(p.Students());
        Console.WriteLine("Campus population "+roster.GetArrayLength());
        if(roster.GetArrayLength()<70)throw new InvalidDataException("Campus did not initialize");
        var edited=roster.EnumerateArray().Single(row=>row.GetProperty("id").GetInt32()==2);
        if(edited.GetProperty("name").GetString()!="Test student"||edited.GetProperty("look").GetProperty("hair").GetInt32()!=6)
            throw new InvalidDataException("Lost custom student on campus");
        Console.WriteLine("Custom Mode verified");
        if(args.Contains("friday"))p.SchoolEventTest(args);
    }
}
