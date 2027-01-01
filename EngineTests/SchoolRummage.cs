using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestRummage(string[] args){
        var desk=new Vector3(-27.35f,0,1.2f);
        var gap=new Vector3(4,8,21.4f);
        var at=desk;
        float yaw=0;
        var watcher=people[args.Contains("teacher")?97:3];
        if(args.Contains("hear")||args.Contains("teacher")){
            SetPhase(watcher,2);
            watcher.Position=desk+Vector3.UnitZ*3.25f;watcher.Yaw=MathF.PI;
            watcher.Transform["position"]=SoundPoint(watcher.Position);
            watcher.Transform["rotation"]=Rotation(watcher.Yaw);
            Destination(watcher);
        }
        int Stage()=>I(Run("SchemeManagerScript","GetSchemeStage",root.Child("SchemeManager"),410));
        bool heard=false;
        JsonElement Step(string key=""){
            var state=JsonSerializer.Deserialize<JsonElement>(SchoolRummage(key,.05f,at.X,at.Y,at.Z,yaw));
            if(state.GetProperty("position").ValueKind==JsonValueKind.Array){
                var row=state.GetProperty("position");at=SoundVector(row);yaw=row[3].GetSingle();
            }
            ReactionFrame(.05f,[at.X,at.Y,at.Z,yaw,0,0,0,0,0],args.Contains("open")?[]:order.Where(x=>x.Id!=watcher.Id).Select(x=>x.Id).ToArray());
            if(key!=""&&state.GetProperty("active").GetBoolean())Console.WriteLine($"Hearing after {root.Int("Rummaging")}/{root.Int("CanMove")} noticed {root.Int("Noticed")} alarmed {string.Join(',',order.Where(x=>x.Script.Int("Alarmed")!=0).Select(x=>x.Id))}");
            heard|=watcher.Script.Int("Alarmed")!=0;
            return state;
        }
        void Save(){
            var snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new[]{at.X,at.Y,at.Z,yaw,-.2f,3,0,1})))!;
            SchoolResume(1,snapshot);
            watcher=people[watcher.Id];
        }
        void Use(string label){
            var state=Step();
            Console.WriteLine($"Hearing desk {at} {state.GetProperty("label")} stage {Stage()}");
            EventRequire(state.GetProperty("available").GetBoolean()&&state.GetProperty("label").GetString()==label,label+" unavailable");
            for(int i=0;i<15&&state.GetProperty("available").GetBoolean();i++)state=Step("A");
            EventRequire(!state.GetProperty("available").GetBoolean(),label+" ignored");
            if(root.Int("Noticed")!=0)return;
            if(state.GetProperty("active").GetBoolean()){
                EventRequire(root.Int("Rummaging")==1&&root.Int("CanMove")==0,"Desk control not captured");
                Giggle(at.X,at.Y,at.Z,0);
                EventRequire(root.Int("Laughing")==0,"Giggle interrupted the desk");
                for(int i=0;i<120&&root.Int("Rummaging")!=0;i++){
                    state=Step();
                    if(i%30==0)Console.WriteLine($"Hearing desk search {i} actor {at} heading {yaw} time {root.Num("RummageTimer")} observer {watcher.Script.Int("Alarmed")} heard {heard}");
                }
                EventRequire(root.Int("Rummaging")==0,"Rummaging never stopped");
            }
            if(args.Contains("save"))Save();
        }
        if(args.Contains("invalid")){
            EventRequire(!Step().GetProperty("available").GetBoolean(),"Consumed answer sheet prompt available");
            Console.WriteLine("Hearing unavailable desk passed");return;
        }
        Use("Steal Answer Sheet");
        if(args.Contains("hear")||args.Contains("teacher"))EventRequire(heard,"Nobody heard rummaging");
        if(args.Contains("teacher")||args.Contains("open")){
            EventRequire(root.Int("Noticed")!=0&&inventory.Int("AnswerSheet")==0,"Rummaging not interrupted by teacher");
            Console.WriteLine("Hearing desk teacher noticed");return;
        }
        EventRequire(Stage()==5&&inventory.Int("AnswerSheet")==1&&root.Int("CanMove")==1,"No sheet");
        if(manager.Int("Eighties")!=0){Console.WriteLine("Hearing classic desk passed");return;}
        at=gap;
        Use("Duplicate Answer Sheet");
        EventRequire(Stage()==6&&inventory.Int("AnswerSheet")==0,"No handoff");
        for(int i=0;i<90;i++)Step();
        Use("Pick Up Sheets");
        EventRequire(Stage()==7&&inventory.Int("AnswerSheet")==1&&inventory.Int("DuplicateSheet")==1,"No copy");
        at=desk;
        Use("Return Answer Sheet");
        EventRequire(Stage()==8&&inventory.Int("AnswerSheet")==0&&inventory.Int("DuplicateSheet")==1,"Original not returned");
        Console.WriteLine("Hearing desk passed");
    }
}
