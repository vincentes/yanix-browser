using System.Text.Json;

sealed partial class Player
{
    public void TestVision(){
        JsonElement State(bool active=true,bool toggle=true)=>
            JsonSerializer.Deserialize<JsonElement>(SchoolVision(active,toggle));
        bool classic=manager.Int("Eighties")!=0;
        EventRequire(State(false).ValueKind==JsonValueKind.Null,"Vision open before hold");
        var first=State();
        EventRequire(first.GetProperty("free").GetBoolean()&&first.GetProperty("ready").GetBoolean()==classic
            &&first.GetProperty("gaze").GetBoolean()==classic,"Wrong initial vision speed eligibility");
        EventRequire(first.GetProperty("colors").GetProperty("1").GetInt32()==0xff00ff,"Missing pink Senpai outline");
        int rival=manager.Int("RivalID");
        EventRequire(first.GetProperty("colors").GetProperty(rival.ToString()).GetInt32()==0xff0000,"Missing rival outline");
        root.Child("Inventory")["SenpaiShots"]=1;
        manager.ArrayOf("StudentPhotographed")[6]=1;
        var unlocked=State();
        EventRequire(unlocked.GetProperty("gaze").GetBoolean()&&unlocked.GetProperty("colors").GetProperty("6").GetInt32()==0x00ff00,
            "Photograph did not unlock time acceleration or outline");
        Carry("Take",277223);
        var armed=State();
        EventRequire(!armed.GetProperty("free").GetBoolean()&&!armed.GetProperty("gaze").GetBoolean(),"Accelerated while armed");
        Carry("Menu",1);
        EventRequire(State().GetProperty("gaze").GetBoolean(),"Failed to resume after stowing");
        root["Chased"]=1;
        EventRequire(State().ValueKind==JsonValueKind.Null&&root.Int("YandereVision")==0&&root.Int("SenpaiGazing")==0,
            "Vision active during chase");
        root["Chased"]=0;
        EventRequire(State(false).ValueKind==JsonValueKind.Null,"Vision active on release");
        Console.WriteLine("VISION passed era, photos, outlines, equipment, chase and release");
    }
}
