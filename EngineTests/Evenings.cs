using System.Text.Json;

static class Evenings
{
    public static void Verify(Player game){
        JsonElement Step(string key="",int n=1)=>JsonSerializer.Deserialize<JsonElement>(game.Tick(key,n,1f/30));
        static string Where(JsonElement s)=>s.GetProperty("scene").GetString()!;
        for(int i=1;i<=5;i++){
            game.Load("YancordScene");
            var s=Step("",40);
            if(s.GetProperty("phase").GetInt32()!=i)throw new Exception("Wrong conversation");
            int questions=0;
            for(int j=0;j<175&&Where(s)=="YancordScene";j++){
                var choice=s.GetProperty("choice").GetBoolean();
                var key=choice?new[]{"B","Y","X"}[questions++%3]:"A";
                s=Step(key,45);
            }
            if(Where(s)!="HomeScene"||questions==0)throw new Exception("Could not finish conversation "+i+" "+s.GetRawText());
            Console.WriteLine($"Conversation {i} returned to HomeScene after {questions} replies");
        }
        game.Load("LifeNoteScene");
        var anime=Step("",135);
        int line=0;
        for(int j=0;j<200&&Where(anime)=="LifeNoteScene";j++){
            line=Math.Max(line,anime.GetProperty("id").GetInt32());
            anime=Step("A",59);
        }
        if(line<2||Where(anime)!="HomeScene")throw new Exception("LifeNote transition "+anime.GetRawText());
        Console.WriteLine($"LifeNote ending at line {line} returned to HomeScene");
        game.Load("DiscordScene");
        if(Where(Step("q",1))!="MissionModeScene")throw new Exception("Verification return");
        Console.WriteLine("Verification returned to MissionModeScene");
    }
}
