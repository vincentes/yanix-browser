using System.Text.Json;
static class ArcadeTests
{
    public static void Play(Player player,string[] args)
    {
        player.TestArcadeFlags(args);
        if(args.Contains("practice")){player.PracticeTest(args[0],args);return;}
        player.Load(args[0]);
        if(args.Contains("dance")||args.Contains("retro")){player.TestCabinet(args);return;}
        if(args.Contains("arena")){player.ArenaTest(args);return;}
        if(args.Contains("journey")){player.JourneyTest(args);return;}
        if(args.Contains("flight")){player.TestFlight();return;}
        foreach(string button in args.Skip(1)){
            if(button is "1989" or "easy")continue;
            if(button=="trace"){Console.WriteLine(player.Trace());continue;}
            var tokens=button.Split('/');
            var raw=player.PlayArcade(tokens[0],tokens.Length>1?int.Parse(tokens[1]):1);
            var state=JsonSerializer.Deserialize<JsonElement>(raw);
            Console.Write(button+" "+state.GetProperty("scene")+" "+state.GetProperty("phase")+" ");
            if(!state.TryGetProperty("arcade",out var info)){
                Console.WriteLine(state.GetProperty("next"));
                break;
            }
            foreach(var prop in info.EnumerateObject()){
                string val=prop.Value.ValueKind==JsonValueKind.Array?prop.Value.GetArrayLength().ToString():prop.Value.ToString();
                Console.Write(prop.Name+" "+val+" ");
            }
            Console.WriteLine();
        }
    }
}
