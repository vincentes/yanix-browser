using System.Text.Json;
sealed partial class Player
{
    internal void CheckOpeners(){
        int count=0;
        foreach(var who in pupils){
            int id=who.Int("StudentID");
            if(id is <2 or >=90)continue;
            var wheel=JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(id,"Open"));
            if(wheel.GetProperty("enabled")[1].GetBoolean()){
                SchoolDialogue(id,"Select2");
                SchoolDialogue(id,"A");
                var beat=JsonSerializer.Deserialize<JsonElement>(Conversation(id,0));
                if(beat.GetProperty("options").GetArrayLength() is <2 or >4||
                    string.IsNullOrWhiteSpace(beat.GetProperty("line").GetString()))
                    throw new Exception("Invalid opening for "+id);
                Conversation(id,1);
                count++;
            }
            SchoolDialogue(id,"Cancel");
        }
        if(count<30)throw new Exception("Not enough eligible students");
        Console.WriteLine("Passed conversation openings for "+count+" students");
    }
    internal void CheckSmallTalk(){
        static JsonElement Parse(string raw)=>JsonSerializer.Deserialize<JsonElement>(raw);
        static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
        int id=2;
        JsonElement Say(int i)=>Parse(Conversation(id,i));
        JsonElement Start(int n){
            id=n;
            SchoolDialogue(n,"Open");
            SchoolDialogue(n,"Select2");
            Require(Parse(SchoolDialogue(n,"A")).GetProperty("page").GetString()=="Social","No Socialize page");
            return Say(0);
        }
        void Leave()=>SchoolDialogue(id,"Cancel");
        void Tomorrow(){schoolClock["Weekday"]=schoolClock.Int("Weekday")+1;}
        int Choices(JsonElement beat)=>beat.GetProperty("options").GetArrayLength();
        var greeting=Parse(PassingLine(id,"hello"));
        Require(greeting.GetProperty("mood").GetString()=="happy","greeting");
        int before=Affinity(id);
        PassingLine(id,"hello");
        Require(Affinity(id)==before,"repeat farming");
        Console.WriteLine(Start(2));
        var disclosure=Say(1);
        // The wary 1989 student asks who sent us before confiding.
        if(Choices(disclosure)==2&&disclosure.GetProperty("mood").GetString()=="doubt")
            disclosure=Say(1);
        Require(Choices(disclosure)==3,"Missing confidence choices.");
        Console.WriteLine(disclosure);
        Console.WriteLine(Say(1));
        Leave();
        Require(Remember(2).Promise,"no promise");
        Tomorrow();
        Require(Choices(Start(2))==3,"missing next-day callback");
        Console.WriteLine(Say(1));
        Leave();
        Require(Remember(2).CheckedIn&&Affinity(2)>before,"missing follow-up reward");
        int old=Affinity(2);
        Require(Choices(Start(3))==4,"missing disclosure");
        Console.WriteLine(Say(4));
        Leave();
        Require(Remember(2).Betrayed&&Affinity(2)<old,"confidence penalty");
        Require(Start(2).GetProperty("mood").GetString()=="upset","missing confrontation");
        Say(1);Leave();
        Require(Remember(2).Apologized&&Remember(2).Betrayed,"apology erased betrayal");
        Start(3);Console.WriteLine(Say(3));Say(1);Leave();
        Start(3);Say(3);
        Require(Say(2).GetProperty("mood").GetString()=="doubt","contradiction missed");
        Say(3);Say(1);Leave();
        Require(!Remember(3).Hurt,"repair");
        for(int i=0;i<3;i++)PassingLine(4,"praise");
        Require(Remember(4).Hurt,"empty praise");
        Require(Start(4).GetProperty("mood").GetString()=="upset","missed hurt");
        Say(1);Leave();
        for(int i=0;i<15;i++){Start(3);Say(3);Say(3);Leave();}
        Require(Remember(3).Earned<=15,"daily limit");
        Require(I(Run("StudentGlobals","GetStudentFriendship",null,3))==Affinity(3),"affinity not saved");
        var save=Parse(SchoolSnapshot(1,"[0,0,0,0,0,0,0,1]")).GetString()!;
        preferences.Remove(MemoryKey(2));
        SchoolResume(1,save);
        Require(Remember(2).Apologized,"lost memory on save/load");
        Console.WriteLine("Passed social choices, trust, repair, callbacks and school save");
    }
}
