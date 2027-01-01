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
        Accept();
        if(classic&&tutorial){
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
