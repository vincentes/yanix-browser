using System.Text.Json;

sealed partial class Player
{
    public void SchoolComputerTest(int choice){
        if(data.TryGetProperty("scan",out var grid))PrepareRoutes(grid.GetBytesFromBase64());
        JsonElement Send(string k)=>JsonSerializer.Deserialize<JsonElement>(SchoolComputer(k,.05f));
        Console.WriteLine("Console "+Send("Info"));
        if(CanUseComputer()||!Send("Open").GetProperty("blocked").GetBoolean())throw new InvalidOperationException("Non-member access.");
        foreach(string command in "Club Select2 A A A A".Split(' '))SchoolDialogue(36,command);
        if(manager.Int("Eighties")!=0){
            if(CanUseComputer()||!CanWriteArticle())throw new InvalidOperationException("Incorrect newspaper club access.");
            if(!Send("Open").GetProperty("show").GetBoolean()||!Send("B").GetProperty("done").GetBoolean()||!CanWriteArticle())
                throw new InvalidOperationException("Cancelling an article did not return control.");
            Send("Open");
            Console.WriteLine("Typewriter "+Panel("Typewriter"));
            var result=Send(choice==0?"B":choice==1?"A":choice==2?"X":"Y");
            Console.WriteLine("Article "+result);
            if(result.GetProperty("article").GetInt32()!=choice||CanWriteArticle()!=(choice==0)||scale!=1||root.Int("CanMove")==0)
                throw new InvalidOperationException("The article did not reach the report.");
            Run("SchoolGlobals","set_SchoolAtmosphere",null,.45f);
            int rival=manager.Int("RivalID");
            PassTime("Open");
            for(int n=0;n<10;n++)PassTime("Up");
            PassTime("A");
            for(int n=0;n<70&&schoolClock.Int("TimeSkip")!=0;n++)PassTime("Tick");
            EndSchool("Gate");
            for(int n=0;n<60&&scene=="SchoolScene";n++)EndSchool("Continue");
            if(scene!="HomeScene")throw new InvalidOperationException("No return from newspaper club.");
            var own=Convert.ToSingle(Run("PlayerGlobals","get_Reputation",null));
            var rivalScore=I(Run("StudentGlobals","GetStudentReputation",null,rival));
            var air=Convert.ToSingle(Run("SchoolGlobals","get_SchoolAtmosphere",null));
            Console.WriteLine($"News {choice} rep {own} rival {rivalScore} atmosphere {air}");
            if(own!=(choice==1?20:0)||rivalScore!=(choice==2?-10:10)||MathF.Abs(air-(choice==3?.65f:.45f))>.001f)
                throw new InvalidOperationException("Article outcome differs from the first-day report.");
            return;
        }
        var at=gamePrompt.Child("transform").Child("position");
        root.Child("transform")["position"]=Vec(at.Num("x")+.45f,4,at.Num("z")+.5f);
        Console.WriteLine("Open "+Send("Open"));
        if(Send("Up").GetProperty("selected").GetInt32()!=11)throw new InvalidOperationException("Subject does not wrap.");
        Send("Down");
        if(!Send("B").GetProperty("done").GetBoolean())throw new InvalidOperationException("Cancel failed.");
        Send("Open");
        for(int n=1;n<choice;n++)Send("Down");
        Console.WriteLine("Panel "+Panel("Gaming,Controls"));
        var state=Send("A");
        Console.WriteLine("Playing "+state);
        for(int n=0;n<160&&!state.GetProperty("done").GetBoolean();n++){
            if(n==15&&nav!=null){
                var door=doors.First(t=>t.Value.Int("Locked")==0);
                var p=people[66];
                var playerPosition=At(root.Child("transform"));
                Door(door.Key,p.Id,p.Position.X,p.Position.Y,p.Position.Z);
                if(At(root.Child("transform"))!=playerPosition)throw new InvalidOperationException("Student door trigger moved the player.");
            }
            state=Send("Tick");
            if(n%20==0)Console.WriteLine("Frame "+state);
        }
        string[] bonus=["Biology","Chemistry","Language","Psychology","Physical","Seduction","Numbness","Social","Stealth","Speed","Enlightenment"];
        for(int i=0;i<bonus.Length;i++){
            if(lesson.Int(bonus[i]+"Bonus")!=(i+1==choice?1:0))throw new InvalidOperationException("Wrong game bonus "+bonus[i]);
        }
        if(!state.GetProperty("done").GetBoolean()||CanUseComputer()||root.Int("CanMove")==0)
            throw new InvalidOperationException("The one-use game did not finish.");
        Console.WriteLine("Computer bonus "+bonus[choice-1]+" passed");
    }
}
