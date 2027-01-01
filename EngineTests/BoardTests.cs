using System.Text.Json;

static class BoardTests
{
    static JsonElement Read(string data)=>JsonSerializer.Deserialize<JsonElement>(data);
    static void Assert(bool value,string message){
        if(!value)throw new InvalidOperationException(message);
    }
    static void Near(JsonElement value,float expected){
        Assert(MathF.Abs(value.GetSingle()-expected)<.05f,"Unexpected board coordinate");
    }

    public static void Verify(Player player,bool classic){
        player.PhotoSummary("{\"1\":[1,0,0,0,0,0],\"3\":[1,1,0,0,0,0]}");
        JsonElement Bedroom(string key)=>Read(player.Bedroom(key));
        JsonElement Step(string input)=>Bedroom(input).GetProperty("board");
        bool site=Bedroom("Sites").EnumerateArray().Any(pair=>pair.GetProperty("id").GetInt32()==4);
        Assert(site!=classic,"Unexpected corkboard availability");
        if(classic)return;
        Step("Open:4");Step("Right");Step("Right");
        Assert(Step("A").GetProperty("viewing").GetBoolean(),"Missing preview");
        Assert(Step("A").GetProperty("moving").GetBoolean(),"Missing photo");
        Step("Point:-800,-800");Step("Y");Step("Y");Step("LB");Step("A");
        Step("Y");Step("Point:1500,500");Step("A");Step("Point:1500,-500");Step("A");
        Step("B");Assert(Bedroom("B").GetProperty("close").GetBoolean(),"Did not close");
        player.Load("HomeScene");
        var pins=Bedroom("Pins");
        var photo=pins.GetProperty("photographs")[0];
        Assert(photo.GetProperty("slot").GetInt32()==3,"Wrong photograph");
        Near(photo.GetProperty("position")[0],-800);Near(photo.GetProperty("position")[1],-800);
        Near(photo.GetProperty("scale"),1.2f);Near(photo.GetProperty("angle"),10);
        var thread=pins.GetProperty("strings")[0];
        Near(thread.GetProperty("a")[0],1500);Near(thread.GetProperty("b")[1],-500);
        Step("Open:4");Step("Y");Step("Point:-800,-800");Step("X");Step("Point:1500,500");Step("X");
        Step("B");Bedroom("B");
        player.Load("HomeScene");
        pins=Bedroom("Pins");
        Assert(pins.GetProperty("photographs").GetArrayLength()+pins.GetProperty("strings").GetArrayLength()==0,"Board not empty");
        Console.WriteLine("Bedroom pin, string, rotation, resize, restore and removal checked");
    }
}
