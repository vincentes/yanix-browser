using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // Reference paths for running browser collision tests against a real scan.
    public void DumpCampusRoutes(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var start=new Vector3(0,0,-75);
        void Test(string label,Vector3 from,Vector3 to){
            Console.WriteLine("TRACK "+JsonSerializer.Serialize(new{label,from=Coordinates(from),to=Coordinates(to),points=nav!.Route(from,to).Select(Coordinates)}));
        }
        var anchor=SchoolData.GetProperty("anchors").GetProperty("PortalScript").GetInt32();
        var store=SchoolData.GetProperty("points").GetProperty(anchor.ToString());
        var desk=new Vector3(store[0].GetSingle(),store[1].GetSingle()-1,store[2].GetSingle());
        Test("class",start,desk);
        Test("home",desk,start);
        foreach(var door in SchoolData.GetProperty("doors").EnumerateArray()){
            var at=door.GetProperty("at");
            var goal=new Vector3(at[0].GetSingle(),at[1].GetSingle(),at[2].GetSingle());
            Test(door.GetProperty("key").GetInt32().ToString(),start,goal);
        }
    }
}
