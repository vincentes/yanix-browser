using System.Text.Json;

static class WeekTests
{
    public static void Verify(byte[] bytes,string data,Player player){
        var snapshot=JsonSerializer.Deserialize<JsonElement>(player.Checkpoint());
        var values=snapshot.GetProperty("values");
        var backup=values.EnumerateObject().Where(k=>k.Name.Contains("BrowserWeek_")).ToArray();
        Console.WriteLine("Week start fields "+backup.Length+" of "+values.EnumerateObject().Count());
        foreach(var p in backup.Where(k=>k.Name.EndsWith("Week")||k.Name.EndsWith("Weekday")||k.Name.EndsWith("PassDays")))Console.WriteLine(p);
        if(backup.Length==0)throw new InvalidDataException("No backup");
        var original=JsonSerializer.Deserialize<Dictionary<string,object?>>(values.GetRawText())!;
        original["Profile_1_Weekday"]=3;
        original["Profile_1_Money"]=157f;
        original["Profile_1_Night"]=0;
        original["Profile_1_PassDays"]=0;
        using var restored=new Player(bytes,data);
        restored.Restore(JsonSerializer.Serialize(new Dictionary<string,object>{
            ["1"]=original,
            ["2"]=new {Profile_2_Weekday=4,Profile_2_Week=2,Profile_2_Money=30f}
        }));
        restored.Load("NewTitleScene");
        JsonElement Send(string key,int steps=110){
            var state=JsonSerializer.Deserialize<JsonElement>(restored.Tick(key,steps,1f/30));
            Console.WriteLine(key+" "+string.Join(' ',state.EnumerateObject().Where(p=>new[]{"scene","next","phase","reset","resetError","day","week","money","hour"}.Contains(p.Name))));
            return state;
        }
        Send("");Send("Start");Send("A");Send("A");
        var calendar=Send("A");
        if(calendar.GetProperty("scene").GetString()=="HomeScene"){
            restored.Load("CalendarScene");
            calendar=Send("");
        }
        Send("B");
        var monday=Send("A",180);
        if(monday.GetProperty("scene").GetString()!="CalendarScene"||monday.GetProperty("day").GetInt32()!=1)
            throw new InvalidDataException("Did not restore Monday");
        var home=Send("A");
        var saved=JsonSerializer.Deserialize<JsonElement>(restored.Checkpoint()).GetProperty("values");
        if(saved.GetProperty("Profile_1_Money").GetSingle()==157f)throw new InvalidDataException("Money carried over");
        restored.Load("NewTitleScene");
        var other=Send("").GetProperty("files")[1];
        if(other.GetProperty("week").GetInt32()!=2||other.GetProperty("money").GetSingle()!=30f)
            throw new InvalidDataException("Other slot changed");
        Console.WriteLine("Week reset verified");
    }
}
