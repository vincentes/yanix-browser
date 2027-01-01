using System.Text.Json;

static class SchoolTaskTests
{
    static JsonElement Parse(string s)=>JsonSerializer.Deserialize<JsonElement>(s);
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Check(Player player,bool classic,bool all,bool tutorial){
        int student=11;
        JsonElement Send(string k,string expected=""){
            var state=Parse(player.SchoolDialogue(student,k));
            if(expected!="")Require(expected=="Done"?state.TryGetProperty("done",out _):
                state.GetProperty("page").GetString()==expected,"Student "+student+" expected "+expected+" after "+k);
            return state;
        }
        JsonElement Bag()=>Parse(player.Carry("List",0));
        JsonElement? Charm()=>Bag().GetProperty("props").EnumerateArray()
            .FirstOrDefault(x=>x.GetProperty("id").GetInt32()==277477);
        void DoJob(int id){
            var work=Bag().GetProperty("work").EnumerateArray().Single(v=>v.GetProperty("id").GetInt32()==id);
            var job=Parse(player.SchoolWork(id,0));
            int tick=0;
            while(job.GetProperty("busy").GetBoolean()&&++tick<40)job=Parse(player.SchoolWork(id,6));
            Require(tick<40,"Timed out waiting for "+id);
            Console.WriteLine("Completed "+work.GetProperty("name")+" in "+tick+" batches");
        }
        void Accept(){
            var wheel=Send("Open","Wheel");
            Require(wheel.GetProperty("enabled")[4].GetBoolean(),"Task unavailable");
            Send("Select5","Wheel");
            for(int n=1;n<=3;n++){
                var line=Send("A","Reply");
                Require(line.GetProperty("phase").GetInt32()==n&&!string.IsNullOrWhiteSpace(line.GetProperty("line").GetString()),"Missing line "+n);
            }
            var request=Send("A","Task");
            Require(!string.IsNullOrWhiteSpace(request.GetProperty("line").GetString()),"Missing task description");
            var active=Send("A","Reply");
            Require(active.GetProperty("task").GetInt32()==1,"Task refused");
            Send("A","Done");
        }
        void Complete(){
            Send("Open","Wheel");Send("Select5","Wheel");Send("A","Reply");
            var reply=Send("A","Complete");
            Require(reply.GetProperty("task").GetInt32()==3&&reply.GetProperty("friend").GetBoolean(),"Task did not befriend the student");
            var banner=Parse(player.Panel("Task"));
            for(int n=0;n<30;n++)Send("Tick","Complete");
            Require(player.Panel("Task")!=banner.GetRawText(),"Static task completion letters");
            Send("A","Done");
        }
        if(!classic)Require(!Charm()!.Value.GetProperty("active").GetBoolean(),"Charm exposed without task");
        if(classic&&tutorial){
            player.CheckTutorialWheel();
            Require(!Bag().GetProperty("work").EnumerateArray().Any(w=>w.GetProperty("id").GetInt32() is 277140 or 279995),
                "Tutorial exposed a disabled cloth or sewing prompt.");
            foreach(int id in new[]{277140,279995}){
                bool rejected=false;
                try{player.SchoolWork(id,0);}
                catch(InvalidOperationException){rejected=true;}
                Require(rejected,"Disabled tutorial station accepted a stale interaction.");
            }
            Console.WriteLine("Disabled tutorial workstations stayed hidden.");
            return;
        }
        Accept();
        if(classic){
            DoJob(277140);
            DoJob(279995);
        }else{
            Require(Charm()!.Value.GetProperty("active").GetBoolean(),"Missing quest pickup");
            player.Carry("Take",277477);
            Require(!Charm()!.Value.GetProperty("active").GetBoolean(),"Quest item still present");
        }
        Complete();
        if(classic){
            student=21;
            Accept();
            DoJob(280659);
            Complete();
        }
        if(all){
            int total=0,social=0;
            foreach(var row in Parse(player.Students()).EnumerateArray()){
                student=row.GetProperty("id").GetInt32();
                if(student is <2 or >=90)continue;
                var wheel=Send("Open","Wheel");
                if(wheel.GetProperty("enabled")[1].GetBoolean()){
                    Send("Select2","Wheel");
                    Send("A","Social");
                    Send("B","Wheel");
                    social++;
                }
                Send("B","Reply");Send("A","Reply");Send("A","Done");
                total++;
            }
            Console.WriteLine("Conversations "+total+" including "+social+" social menus");
        }
        Console.WriteLine("School dialogue and tasks passed");
    }
}

sealed partial class Player
{
    public void CheckTutorialWheel(){
        fuel=500000;
        EventRequire(manager.Int("Eighties")==1&&Truth(Run("GameGlobals","get_EightiesTutorial",null))&&
            I(Run("DateGlobals","get_Weekday",null))==6,"Expected Saturday's 1989 tutorial.");
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        ObservePlayer(0,0,-25,0,0,0,false,0,false,[]);
        int id=11;
        JsonElement Press(string input)=>JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(id,input));
        void Locked(JsonElement result,bool witness){
            EventRequire(result.GetProperty("page").GetString()=="Wheel"&&result.GetProperty("prefix").GetString()==""&&
                result.GetProperty("enabled").EnumerateArray().Select(v=>v.GetBoolean()).SequenceEqual(
                    new[]{witness,false,false,false,false,false}),"Wrong tutorial wheel options.");
            EventRequire(result.GetProperty("task").GetInt32()==0&&result.GetProperty("phase").GetInt32()==0,
                "A locked action started a task.");
        }
        PlaceWitness(id,0,1,MathF.PI);
        Locked(Press("Open"),false);
        for(int option=2;option<=6;option++){
            Locked(Press("Select"+option),false);
            Locked(Press("A"),false);
        }
        EventRequire(Press("B").GetProperty("done").GetBoolean()&&root.Int("CanMove")!=0,
            "Back did not release a locked conversation.");

        // TutorialScript phases 54-58 use a witness and require forgiveness.
        id=25;
        PlaceWitness(id,0,1,MathF.PI);
        var student=people[id].Script;
        student["Witnessed"]=DialogueConstant("StudentWitnessType","Tutorial");
        student["Witness"]=student["Indoors"]=1;
        student["PendingRep"]=rep["PendingRep"]=-10f;
        Locked(Press("Open"),true);
        for(int i=0;i<110;i++)Locked(Press("Tick"),true);
        Locked(Press("Select1"),true);
        var apology=Press("A");
        EventRequire(apology.GetProperty("page").GetString()=="Reply"&&
            apology.GetProperty("player").GetInt32()==DialogueConstant("YandereInteractionType","Apologizing"),
            "Tutorial apology did not start.");
        Press("A");
        EventRequire(student.Int("Forgave")!=0&&student.Num("PendingRep")>-10f,"Tutorial witness did not forgive.");
        EventRequire(Press("A").GetProperty("done").GetBoolean()&&root.Int("Talking")==0,
            "Tutorial witness conversation did not finish.");

        // Even a pre-existing request cannot reactivate disabled workstations.
        taskManager.ArrayOf("TaskStatus")[11]=1;
        Run("TaskManagerScript","UpdateTaskStatus",taskManager);
        EventRequire(taskManager.Child("Cloth").Int("PinkSockTask")!=0,"Missing pending cloth request.");
        Console.WriteLine("Saturday task and social actions locked, apology and forgiveness completed.");
    }
}
