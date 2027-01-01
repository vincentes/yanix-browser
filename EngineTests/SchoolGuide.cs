using System.Text.Json;

sealed partial class Player
{
    public void GuideTest(string[] args){
        if(args[1]=="menu"){
            string file=$"Profile_{SchoolProfile}_";
            preferences[file+"SchemeUnlocked_406"]=1;
            preferences[file+"SchemeStage_406"]=3;
            Load("SchoolScene");
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            foreach(var command in new[]{"Open","A","A","Right","A","Down","Down","Down","Down","Down","A"}){
                var p=JsonSerializer.Deserialize<JsonElement>(SchoolPhone(command));
                Console.WriteLine($"{command} {p.GetProperty("page")} {p.GetProperty("index")}");
            }
            if(schemeManager.Int("CurrentScheme")!=6)throw new Exception("Scheme was not selected");
            foreach(int target in new[]{0,6}){
                SchoolPhone("A");
                if(schemeManager.Int("CurrentScheme")!=target)throw new Exception("Scheme switch failed");
            }
            for(int n=0;n<4&&PhonePage()!="";n++)SchoolPhone("B");
            var selected=JsonSerializer.Deserialize<JsonElement>(SchoolTrail("Route"));
            if(selected.GetProperty("id").GetInt32()!=manager.Int("RivalID"))throw new Exception("Lost student route after reselect");
            schemeManager.ArrayOf("SchemeStage")[406]=1;
            if(JsonSerializer.Deserialize<JsonElement>(SchoolTrail("Route")).GetProperty("point").ValueKind!=JsonValueKind.Array)
                throw new Exception("Lost fixed route after reselect");
            return;
        }
        int category=int.Parse(args[1]),index=int.Parse(args[2]),stage=int.Parse(args[3]);
        int type=category*100+index;
        string prefix=$"Profile_{SchoolProfile}_";
        preferences[prefix+"CurrentScheme"]=index;
        preferences[prefix+"SchemeCategory"]=category;
        preferences[prefix+"SchemeUnlocked_"+type]=1;
        preferences[prefix+"SchemeStage_"+type]=stage;
        Load("SchoolScene");
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var task=schemeManager;
        if(args.Contains("invalid")){
            if(task.Int("CurrentScheme")!=0||schemes.Child("HUDIcon").Int("active")!=0||
               preferences.Int(prefix+"SchemeUnlocked_"+type)!=1)
                throw new Exception($"Stale scheme {task.Int("CurrentScheme")}, HUD {schemes.Child("HUDIcon").Int("active")} remaining {preferences.Int(prefix+"SchemeUnlocked_"+type)}");
            return;
        }
        if(task.Int("SchemeID")!=type||task.Int("CurrentScheme")!=index)
            throw new Exception($"Expected {type} at {index}, got {task.Int("SchemeID")} at {task.Int("CurrentScheme")}");
        var hud=schemes.Child("HUDInstructions");
        if(string.IsNullOrWhiteSpace(hud.Read("text") as string)||schemes.Child("HUDIcon").Int("active")==0)
            throw new Exception("Missing scheme instructions");
        string route=SchoolTrail("Route");
        Console.WriteLine(route);
        var result=JsonSerializer.Deserialize<JsonElement>(route);
        if(!result.GetProperty("scheme").GetBoolean())throw new Exception("No scheme");
        if(category==4){
            bool live=(index,stage) is (6,3) or (6,7) or (7,3) or (9,5) or (9,6) or (10,3);
            int expected=live?(index==7?2:index==10?97:manager.Int("RivalID")):0;
            if(result.GetProperty("id").GetInt32()!=expected)throw new Exception("Wrong actor");
            if(result.GetProperty("point").ValueKind!=JsonValueKind.Array)throw new Exception("Missing route");
            if(live){
                var actor=people[expected].Transform;
                var saved=actor.Read("position");
                actor["position"]=Vec(10,2,12);
                if(SchoolTrail("Route")==route)throw new Exception("Static route to a moving student");
                actor["position"]=saved;
            }
            if(SchemeStep(true))throw new Exception("Reached gated manual controls");
        }else{
            if(result.GetProperty("point").ValueKind!=JsonValueKind.Null)throw new Exception("Stale destinations");
            var moved=SchemeStep(true);
            Console.WriteLine($"Manual advance {moved} step {I(task.ArrayOf("SchemeStage")[type])} active {schemes.Child("NextStepInput").Int("active")}");
            if(!moved||I(task.ArrayOf("SchemeStage")[type])!=stage+1||
               !SchemeStep(false)||I(task.ArrayOf("SchemeStage")[type])!=stage)
                throw new Exception("Cannot change steps with A and bumpers");
        }
        if(args.Contains("reload")){
            var encoded=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[0,0,-63,0,0,2,0,1]"))!;
            Load("SchoolScene");
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            SchoolResume(1,encoded);
            if(SchoolTrail("Route")!=route)throw new Exception("Trail changed on reload");
        }
        if(args.Contains("late")){
            schoolClock["HourTime"]=15.7f;
            fuel=200000;
            TickScheme();
            Console.WriteLine($"status {task.Int("CurrentScheme")} stage {I(task.ArrayOf("SchemeStage")[type])} icon {schemes.Child("HUDIcon").Int("active")} enabled {task.Int("enabled")} clock {task.Child("Clock").Num("HourTime")}");
            if(schemeManager.Int("CurrentScheme")!=0||schemes.Child("HUDIcon").Int("active")!=0)throw new Exception("Expired guide still active");
        }
    }
}
