using System.Text.Json;

static class SchoolClubTests
{
    static JsonElement Parse(string s)=>JsonSerializer.Deserialize<JsonElement>(s);
    static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
    public static void Verify(Player player,bool classic){
        var roster=Parse(player.Students()).EnumerateArray().ToDictionary(i=>i.GetProperty("id").GetInt32());
        int student=0;
        JsonElement Send(string key,string expected){
            var state=Parse(player.SchoolDialogue(student,key));
            Require(expected=="Done"?state.TryGetProperty("done",out _):state.GetProperty("page").GetString()==expected,
                "Student "+student+" expected "+expected+" after "+key);
            return state;
        }
        void Select(string pick){
            Send("Club","Wheel");
            Send("Select"+pick,"Wheel");
            Send("A","Reply");
        }
        for(student=21;student<=71;student+=5){
            int club=roster[student].GetProperty("club").GetInt32();
            Console.WriteLine("Club "+club+" student "+student);
            Select("1");Send("A","Reply");Send("A","Reply");Send("A","Wheel");
            Send("Select2","Wheel");Send("A","Reply");
            var offer=Send("A","Club");
            Require(!string.IsNullOrWhiteSpace(offer.GetProperty("line").GetString()),"Missing club description");
            Send("X","Club");Send("X","Club");
            Require(Send("A","Reply").GetProperty("club").GetInt32()==club,"Membership did not change");
            Send("A","Done");
            if(classic&&student==56)Require(Parse(player.PhotoSummary("")).GetProperty("available").GetBoolean(),"Camera unavailable");
            if(student is 46 or 51 or 71){
                Select("6");Send("A","Practice");Send("Down","Practice");Send("Up","Practice");
                Send("B","Reply");Send("A","Done");
            }
            Select("5");Send("A","Done");
            Select("3");Send("A","Club");
            Require(Send("A","Reply").GetProperty("club").GetInt32()==0,"Club still active");
            Send("A","Done");
            Select("2");Send("A","Done");
        }
        Console.WriteLine("Club offers, practice menus, early activity, quitting and re-entry checked");
    }
}
