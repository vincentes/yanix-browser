using System.Text.Json;

sealed partial class Player
{
    public void TestSchoolMap(string[] args){
        bool classic=args.Contains("--classic");
        if(args.Contains("week2")){
            fuel=500000;
            Run("DateGlobals","set_Week",null,2);
            Run("DateGlobals","set_Weekday",null,3);
            Load("SchoolScene");Clock(30);
        }
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        JsonElement TickMap(string input="",float h=0,float v=0,float zoom=0,bool pad=false,float elapsed=.033f)
            =>JsonSerializer.Deserialize<JsonElement>(SchoolMap(input,elapsed,h,v,zoom,pad,6,4,-25));
        var before=schoolClock.Num("HourTime");
        var s=TickMap("Space");
        EventRequire(s.GetProperty("shown").GetBoolean()&&phone.Int("Show")!=0,"Space did not enter map");
        EventRequire(s.GetProperty("rect")[2].GetSingle() is >0 and <.8f,"Camera did not open gradually");
        for(int i=0;i<20;i++)s=TickMap();
        var markers=s.GetProperty("icons").EnumerateArray().Select(i=>i.GetProperty("texture").GetString()).ToArray();
        Console.WriteLine("Map markers "+string.Join(", ",markers));
        EventRequire(markers.Contains(classic?"jokichi":"senpai"),"Senpai marker");
        EventRequire(markers.Contains((classic?"EightiesRivalHeads":"RivalHeads")+manager.Int("Week")),"Rival marker");
        EventRequire(s.GetProperty("elevation").GetString()=="Floor 1","Initial floor");
        EventRequire(s.GetProperty("prompts")[1].GetString()=="Exit"&&s.GetProperty("prompts")[3].GetString()=="Higher Floor","Map controls");
        EventRequire(s.GetProperty("names")[0].GetString()==(classic?"Newspaper Club":"Info-chan's Room"),"Map period labels");
        EventRequire(s.GetProperty("icons").EnumerateArray().Any(i=>i.GetProperty("texture").GetString()==(classic?"ryoba":"player")&&i.GetProperty("at")[1].GetSingle()==6),"Player marker");
        EventRequire(Math.Abs(s.GetProperty("labelScale").GetSingle()-3)<.001f,"Label scale");
        foreach(string name in new[]{"Floor 2","Floor 3","The Rooftop","The Rooftop"})
            EventRequire(TickMap("Y").GetProperty("elevation").GetString()==name,"Higher floor");
        foreach(string name in new[]{"Floor 3","Floor 2","Floor 1","Floor 1"})
            EventRequire(TickMap("X").GetProperty("elevation").GetString()==name,"Lower floor");
        s=TickMap("",500,-500,10);
        EventRequire(s.GetProperty("size").GetSingle()==4&&s.GetProperty("camera")[0].GetSingle() is >60 and <65&&s.GetProperty("camera")[2].GetSingle() is >-102 and <-100,"Zoom in / clamp");
        s=TickMap("",-1,1,-1,true);
        EventRequire(s.GetProperty("size").GetSingle()>4&&s.GetProperty("camera")[2].GetSingle()>-100,"Gamepad zoom and pan");
        s=TickMap("",0,0,-10);
        EventRequire(s.GetProperty("size").GetSingle()==40.75f&&s.GetProperty("camera")[0].GetSingle()==0,"Zoom out / clamp");
        s=TickMap("B");
        EventRequire(!s.GetProperty("shown").GetBoolean()&&phone.Int("Show")==0,"Q exit");
        for(int i=0;i<20;i++)s=TickMap();
        EventRequire(!s.GetProperty("enabled").GetBoolean(),"Camera still open");
        s=TickMap("Back",pad:true,elapsed:.1f);
        EventRequire(s.GetProperty("shown").GetBoolean(),"Gamepad back button");
        s=TickMap("Space",elapsed:.1f);
        EventRequire(!s.GetProperty("shown").GetBoolean()&&phone.Int("Show")==0,"Space exit");
        root["CanMove"]=0;
        EventRequire(!TickMap("Space").GetProperty("shown").GetBoolean(),"Map opened without player control");
        root["CanMove"]=1;
        root["YandereVision"]=1;
        EventRequire(!TickMap("Space").GetProperty("shown").GetBoolean(),"Map opened while in vision");
        root["YandereVision"]=0;
        EventRequire(schoolClock.Num("HourTime")==before,"School time advanced while the map was up");
        if(!classic){
            schoolClock["HourTime"]=15.6f;
            var gate=TickMap("Space",elapsed:.1f).GetProperty("icons").EnumerateArray().Single(i=>i.GetProperty("texture").GetString()=="home");
            EventRequire(gate.GetProperty("at")[2].GetSingle()==-75,"Home marker did not move to the gate");
            TickMap("Space",elapsed:.1f);
            var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(2,"[0,0,-75,0,0,3,0,1]"))!;
            SchoolResume(2,file);
            EventRequire(TickMap("Space",elapsed:.1f).GetProperty("shown").GetBoolean(),"Cannot open map after school resume");
            TickMap("Space",elapsed:.1f);
        }
        Console.WriteLine("Passed school map controls, camera, labels and pause checks");
    }
}
