using System.Text.Json;
sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        public string ArrowInputs()
        {
            // Only the arrows currently overlapping their visible track symbols.
            string[] keys=["Left","Down","Up","Right"];
            List<string> matches=[];
            int prefab=prefabs[DanceUi.Child("arrowPrefab")][0].GetProperty("go").GetInt32();
            foreach(var item in uiElements){
                if(item.Int("assetId")!=prefab)continue;
                var t=item.Child("transform");
                if(Math.Abs(t.Child("anchoredPosition").Num("y")-DanceUi.Child("offset").Num("y"))<17)
                    matches.Add(keys[Array.IndexOf(DanceUi.ArrayOf("uiTracks"),t.Read("parent"))]);
            }
            return string.Join(",",matches);
        }
    }
    public void TestCabinet(string[] args)
    {
        Clock(60);
        string mode=args.Contains("retro")?"Retro":"Dance";
        if(mode=="Retro"){
            Console.WriteLine(PassTime("Open"));
            for(int i=0;i<2;i++)Console.WriteLine(PassTime("Up"));
            Console.WriteLine(PassTime("A"));
        }
        else Console.WriteLine(SchoolCabinet("Locate","",1));
        if(args.Contains("blocked")){
            police["Corpses"]=1;police["HiddenCorpses"]=0;
            var blocked=JsonSerializer.Deserialize<JsonElement>(SchoolCabinet("Begin","",1));
            if(blocked.GetProperty("active").GetBoolean()||blocked.GetProperty("notices").GetArrayLength()!=2)
                throw new Exception("Dance floor gating failed");
            Console.WriteLine("Blocked on school conditions");
        }
        else if(args.Contains("complete")){
            if(mode=="Retro"){
                SchoolCabinet("Retro","A",1);
                for(int i=0;i<550;i+=3){
                    var phone=items["RetroMinigameScript"];
                    if(phone.Int("GameOver")!=0)break;
                    float y=phone.Child("Heart").Child("transform").Child("localPosition").Num("y");
                    string key=y<3.5f&&phone.Num("Momentum")<0?"A":"";
                    SchoolCabinet("Retro",key,3);
                }
                if(visits.GetValueOrDefault("RetroHeartScript.OnTriggerEnter")==0)throw new Exception("Retro collision missing");
                SchoolCabinet("Retro","",90);
                var retry=JsonSerializer.Deserialize<JsonElement>(SchoolCabinet("Retro","A",1));
                if(retry.GetProperty("over").GetBoolean())throw new Exception("Retro retry ignored");
                SchoolCabinet("Retro","B",1);
            }
            else{
                SchoolCabinet("Begin","",135);
                int selection=args.FirstOrDefault(x=>x.StartsWith("level")) is string choice?int.Parse(choice[5..]):0;
                for(int i=0;i<selection;i++){
                    SchoolCabinet("Dance","Right",1);
                    SchoolCabinet("Dance","",1);
                }
                SchoolCabinet("Dance","A",3);
                bool success=false;
                for(int step=0;step<240*60;step+=3){
                    var state=JsonSerializer.Deserialize<JsonElement>(SchoolCabinet("Dance",cabinet!.ArrowInputs(),3));
                    if(state.GetProperty("won").GetBoolean()){
                        Console.WriteLine("Score "+state.GetProperty("score")+" chain "+state.GetProperty("combo"));
                        success=true;break;
                    }
                    if(state.GetProperty("failed").GetBoolean())break;
                }
                if(!success)throw new Exception("Visual controls did not clear the dance stage");
                SchoolCabinet("Dance","",153);
                SchoolCabinet("Dance","A",1);
                if(preferences.Int("Dance")!=(selection==4?0:1))throw new Exception("Dance award mismatch");
                SchoolCabinet("Begin","",136);
                if(items["DDRManager"].Child("continueText").Child("color").Num("a")!=0f)
                    throw new Exception("Stale continue prompt after reopening");
                SchoolCabinet("Dance","B",1);
            }
            if(root.Int("CanMove")==0||schoolClock.Int("StopTime")!=0||schoolClock.Int("TimeSkip")!=0)
                throw new Exception("School did not resume");
        }
        else foreach(var input in args.Skip(1)){
            if(input is "retro" or "dance" or "1989")continue;
            string[] parts=input.Split('/');
            string cmd=parts[0]=="Begin"?"Begin":mode;
            var response=SchoolCabinet(cmd,cmd=="Begin"?"":parts[0],parts.Length>1?int.Parse(parts[1]):1);
            var frame=JsonSerializer.Deserialize<JsonElement>(response);
            Console.Write(input+" ");
            foreach(var field in frame.EnumerateObject())
                if(field.Name is not ("camera" or "machine" or "pipes" or "scroll"))
                    Console.Write(field.Name+"="+(field.Name=="rows"?field.Value.GetArrayLength():field.Value.ToString())+" ");
            Console.WriteLine();
        }
        Console.WriteLine("CanMove="+root.Int("CanMove")+" clock="+schoolClock.Int("StopTime")+
            " earned="+preferences.Int("Dance")+" heartbeat="+visits.GetValueOrDefault("RetroHeartScript.OnTriggerEnter"));
    }
}
