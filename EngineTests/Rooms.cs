using System.Text.Json;

static class Rooms
{
    static void VerifyDirectory(Player game,byte[] bytes,string data){
        static JsonElement Json(string input)=>JsonSerializer.Deserialize<JsonElement>(input);
        JsonElement Input(string command)=>Json(game.Bedroom(command));
        static void Require(bool ok,string context){
            if(!ok)throw new InvalidDataException("Home computer "+context);
        }
        static string Tag(JsonElement row)=>row.GetProperty("tag").GetString()!;
        Require(Tag(Input("Open:3"))=="Internet","was closed");
        var grid=Input("Y");
        var portraits=grid.GetProperty("portraits");
        Require(portraits.GetArrayLength()==100&&portraits[0].GetProperty("texture").GetString()=="portrait/Live/1","portrait missing");
        Input("Down");
        Require(Input("Down").GetProperty("selected").GetInt32()==11,"row navigation");
        Require(Input("A").GetProperty("page").GetString()=="Student","student details");
        Require(Input("Y").GetProperty("prompts")[3].GetString()=="Basic Info","interests");
        Input("Y");
        Require(Tag(Input("A"))=="Cyberstalk","confirmation missing");
        Require(Tag(Input("B"))=="Internet","cancel");
        Require(Input("B").GetProperty("close").GetBoolean(),"movement lock");
        Require(!Json(game.Checkpoint()).GetProperty("values").TryGetProperty("Profile_1_TopicLearnedByStudent_1_11",out var learned)||learned.GetInt32()==0,"cancel changed opinions");
        Input("Open:3");
        Require(Input("Y").GetProperty("selected").GetInt32()==11,"selection after reopening");
        Input("A");
        Require(Tag(Input("A"))=="Cyberstalk","second attempt");
        Require(Input("A").GetProperty("scene").GetString()=="CalendarScene","evening advance");
        var state=Json(game.Tick("",135,1f/30));
        for(int i=0;i<4&&state.GetProperty("scene").GetString()=="CalendarScene";i++)
            state=Json(game.Tick("A",135,1f/30));
        Require(state.GetProperty("scene").GetString()=="HomeScene","morning return "+state.GetRawText());
        var saved=Json(game.Checkpoint()).GetProperty("values");
        using var reloaded=new Player(bytes,data);
        reloaded.Restore(JsonSerializer.Serialize(new Dictionary<string,JsonElement>{{"1",saved}}));
        reloaded.Load("NewTitleScene");
        foreach(var key in new[]{"","Start","A","A","A",""})reloaded.Tick(key,120,1f/30);
        var loaded=Json(reloaded.Tick("",120,1f/30));
        if(loaded.GetProperty("scene").GetString()=="CalendarScene")reloaded.Tick("A",135,1f/30);
        var restored=Json(reloaded.Checkpoint()).GetProperty("values");
        for(int i=1;i<=25;i++){
            Require(restored.GetProperty($"Profile_1_TopicDiscovered_{i}").GetInt32()==1,"topic "+i);
            Require(restored.GetProperty($"Profile_1_TopicLearnedByStudent_{i}_11").GetInt32()==1,"opinion "+i);
        }
        Console.WriteLine("Home computer navigation, cancel and 25 restored interests passed");
    }
    public static void Verify(byte[] bytes,string data,Player original,string[] args){
        var checkpoint=JsonSerializer.Deserialize<JsonElement>(original.Checkpoint()).GetProperty("values");
        var values=JsonSerializer.Deserialize<Dictionary<string,object?>>(checkpoint.GetRawText())!;
        bool night=args.Contains("night"),retro=args.Contains("retro");
        int slot=retro?11:1;
        values["Profile_1_Night"]=night?1:0;
        values["Profile_1_Money"]=125.4f;
        values["Profile_1_CorkboardScene"]=args.Contains("scheme")?0:1;
        if(args.Contains("scheme"))values["Profile_1_Weekday"]=0;
        values["Profile_1_DayPassed"]=1;
        var save=JsonSerializer.Serialize(new Dictionary<string,object>{{slot.ToString(),values}}).Replace("Profile_1_","Profile_"+slot+"_");
        using var game=new Player(bytes,data);
        game.Restore(save);
        game.Load("NewTitleScene");
        string Tick(string key="")=>game.Tick(key,120,1f/30);
        Tick(); Tick("Start");if(retro)Tick("Right");Tick("A");Tick("A");Tick("A");
        var state=JsonSerializer.Deserialize<JsonElement>(Tick());
        if(state.GetProperty("scene").GetString()=="CalendarScene")Tick("A");
        Console.WriteLine("Room "+Tick());
        string sites=game.Bedroom("Sites");
        Console.WriteLine("Sites "+sites);
        if(args.Contains("directory")){VerifyDirectory(game,bytes,data);return;}
        foreach(string action in args.Skip(1)){
            if(action is "night" or "retro" or "scheme")continue;
            if(action=="Save"){Console.WriteLine("Save "+game.Checkpoint());continue;}
            if(action.StartsWith("Panel:")){Console.WriteLine("Panel "+game.Panel(action[6..]));continue;}
            string result=game.Bedroom(int.TryParse(action,out _)?"Open:"+action:action);
            Console.WriteLine("Action "+action+" "+result);
            if(result.StartsWith("{\"scene\""))break;
        }
    }
}
