using System.Text.Json;

sealed partial class Player
{
    public void SchoolPracticeTest(string[] args){
        int id=args.Contains("fight")?76:51;
        var original=root;
        float hour=schoolClock.Num("HourTime");
        var actor=(Slot)manager.ArrayOf("Students")[id]!;
        string state="";
        void Send(string key){
            state=SchoolDialogue(id,key);
            var report=JsonSerializer.Deserialize<JsonElement>(state);
            Console.WriteLine(key+" -> "+(report.TryGetProperty("page",out var page)?page:scene));
        }
        foreach(var input in "Club Select2 A A A A Club Select6 A A".Split(' '))Send(input);
        for(int i=2;i<=5;i++)if(args.Contains("tier"+i))for(int n=1;n<i;n++)Send("Down");
        Send("A");Send("A");
        Console.WriteLine("Game "+scene+" selected "+Run("GameGlobals","get_BeatEmUpDifficulty",null));
        bool play=!args.Contains("idle");
        switch(scene){
            case "RhythmMinigameScene":arcade!.PerformPractice(play);break;
            case "BeatEmUpScene":arcade!.PerformFight(play);break;
            default:throw new Exception("Expected practice scene");
        }
        if(requested!="SchoolScene")throw new InvalidOperationException("Game did not return to school");
        float bonus=preferences.Num("TempReputation");
        bool defeated=root.Int("Defeated")!=0;
        SettleTransition();
        Console.WriteLine("Returned bonus "+bonus+" pending "+rep.Num("PendingRep")+" hour "+schoolClock.Num("HourTime"));
        if(scene!="SchoolScene"||root!=original||manager.ArrayOf("Students")[id]!=actor||hour!=schoolClock.Num("HourTime")||
            practice.Int("FadeIn")!=0||practice.Int("FadeOut")!=0||!practiceResumed||
            id==51&&(rep.Num("PendingRep")!=bonus||preferences.Num("TempReputation")!=0)||
            id==76&&Truth(Run("GameGlobals","get_BeatEmUpSuccess",null))==defeated)
            throw new InvalidOperationException("The active school day was lost");
        if(SchoolReturn("[0,0,-70,0,0,4,0,1]")=="null")throw new InvalidOperationException("No campus view");
        Clock(2);Move(0,0,-70,0,0,1,false,.03f);Send("Open");Send("B");Send("A");

    }
}
