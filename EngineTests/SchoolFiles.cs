using System.Text.Json;

sealed partial class Player
{
    public bool FileTestMorning=>MorningDue&&manager.ArrayOf("Students")[1] is Slot lead&&lead.Int("InEvent")!=0;
}

static class SchoolFileTests
{
    static JsonElement Parse(string json)=>JsonSerializer.Deserialize<JsonElement>(json);
    public static void Verify(Player player,JsonElement data){
        var grid=data.TryGetProperty("scan",out var raw)?raw.GetBytesFromBase64():null;
        if(grid!=null){
            player.PrepareRoutes(grid);
            for(int i=0;i<90;i++)player.Advance(1f/30);
        }
        JsonElement Send(params string[] keys){
            string json="";
            foreach(var key in keys)json=player.SchoolPhone(key);
            return Parse(json);
        }
        const string view="[-4.2,0,-61,1.24,-0.32,3.25,1.27,1]";
        player.Move(-4.2f,0,-61,1.24f,0,0,false,.03f);
        player.Clock(77);
        var menu=Send("Open","Down","Right");
        // A morning conversation can legitimately disable slot 9. Confirm
        // that the original Save restriction is enforced, then retry after it.
        if(player.FileTestMorning){
            var denied=Send("A");
            var explanation=denied.GetProperty("description").GetString();
            if(denied.GetProperty("page").GetString()!="Phone"||string.IsNullOrWhiteSpace(explanation))
                throw new Exception("Expected the save restriction during the morning meeting.");
            Console.WriteLine("At the gate "+explanation);
            Send("B");
            for(int n=0;n<900&&player.FileTestMorning;n++){player.Clock(6);player.Advance(.2f);}
            if(player.FileTestMorning)throw new Exception("Morning conversation did not complete.");
            menu=Send("Open");
        }
        if(menu.GetProperty("selected").GetInt32()!=9)throw new Exception("Expected the Save icon.");
        var before=player.Clock(0);
        var bag=player.Carry("List",0);
        var roster=player.Students();
        var save=Send("A","A","A","A");
        var meta=save.GetProperty("files");
        if(meta.ValueKind!=JsonValueKind.Object)throw new Exception("Save menu unavailable: "+save.GetProperty("description"));
        if(meta.GetProperty("action").GetString()!="save")throw new Exception("School save not requested");
        int slot=meta.GetProperty("slot").GetInt32();
        var started=System.Diagnostics.Stopwatch.StartNew();
        var state=Parse(player.SchoolSnapshot(slot,view)).GetString()!;
        Console.WriteLine("School data "+state.Length+" chars in "+started.ElapsedMilliseconds+" ms");
        Send("B","B");
        player.Carry("Take",281834);
        player.Clock(90);
        if(grid!=null)for(int i=0;i<150;i++)player.Advance(1f/30);
        var changed=player.Clock(0);
        if(changed==before)throw new Exception("Expected a changed clock");
        void Reject(int id,string data){
            try{player.SchoolResume(id,data);throw new Exception("Accepted an invalid school file");}
            catch(InvalidDataException){}
            catch(EndOfStreamException){}
            if(player.Clock(0)!=changed)throw new Exception("Failed load changed the clock");
        }
        Reject(slot+1,state);
        Reject(slot,state[..(state.Length/8*4)]);
        var load=Send("Open","Left","Left","A","A","A").GetProperty("files");
        if(load.GetProperty("action").GetString()!="load")throw new Exception("School load not requested");
        for(int pass=0;pass<2;pass++){
            if(pass>0){
                player.Load("SchoolScene");
                if(grid!=null)player.PrepareRoutes(grid);
            }
            started.Restart();
            var restored=Parse(player.SchoolResume(slot,state));
            Console.WriteLine("Restore "+pass+" took "+started.ElapsedMilliseconds+" ms");
            if(!restored.GetProperty("loaded").GetBoolean())throw new Exception("Resume failed.");
            if(player.Clock(0)!=before)throw new Exception("Clock mismatch "+player.Clock(0)+" vs "+before);
            if(player.Carry("List",0)!=bag)throw new Exception("Inventory mismatch");
            if(player.Students()!=roster)throw new Exception("Roster mismatch");
            if(grid!=null)player.Advance(.05f);
            if(Send("Open","B").GetProperty("show").GetBoolean())throw new Exception("Phone could not exit");
            if(Parse(player.ClassChoice("Attend")).GetProperty("points").GetInt32()!=5)throw new Exception("Unable to enter class");
            player.ClassChoice("Right");player.ClassChoice("A");
        }
        Console.WriteLine("School file round trip passed");
    }
}
