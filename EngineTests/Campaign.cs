using System.Text.Json;

static class Campaign
{
    static JsonElement Parse(string data)=>JsonSerializer.Deserialize<JsonElement>(data);
    public static JsonElement Travel(Player player,JsonElement state,bool skip=false){
        for(int j=0;j<150;j++){
            var stage=state.GetProperty("scene").GetString();
            if(state.GetProperty("next").GetString()!="")break;
            if(state.GetProperty("controller").GetString()!="PhoneScript")Console.WriteLine("Travel "+stage+" "+state.GetProperty("controller")+" "+state.GetProperty("phase"));
            JsonElement Tick(string cmd="",int frames=130)=>Parse(player.Tick(cmd,frames,1f/30));
            if(stage=="LoadingScene"||stage=="CourtroomScene"||state.GetProperty("controller").GetString()=="EightiesEndCutsceneScript"||stage=="GenocideScene"){
                for(int i=0;i<170 && state.GetProperty("scene").GetString()==stage&&state.GetProperty("next").GetString()=="";i++){
                    state=Tick("A",stage=="CourtroomScene"?40:150);
                    if(stage=="CourtroomScene"&&state.GetProperty("phase").GetInt32()>=70)Console.WriteLine("Judgement "+state);
                }
                if(stage==state.GetProperty("scene").GetString())break;
            } else if(stage=="CalendarScene"){
                state=Tick();
                if(state.GetProperty("scene").GetString()==stage)state=Tick("A");
            } else if(stage=="HomeScene"&&state.GetProperty("controller").GetString()!="HomeClockScript"){
                state=state.GetProperty("controller").GetString()=="PhoneScript"?Tick("A",25):skip?Parse(player.Hold("X",90)):Tick();

            } else if(stage=="HomeScene"&&state.GetProperty("night").GetBoolean()){
                state=Parse(player.Sleep());
            } else if(stage is "VisualNovelScene" or "BusStopScene" or "PostCreditsScene" or "PhoneScene" or "PostAmaiScene" or "EightiesCutsceneScene" or "WalkToSchoolScene"){
                for(int i=0;i<160&&state.GetProperty("scene").GetString()==stage&&state.GetProperty("next").GetString()=="";i++){
                    var name=state.GetProperty("controller").GetString();
                    state=name is "PhoneScript" or "VisualNovelScript" or "EightiesCutsceneScript" or "WalkToSchoolManagerScript"?Tick("A",18):skip&&i==1?Parse(player.Hold("X",100)):Tick();
                }
                if(stage==state.GetProperty("scene").GetString())break;
            } else break;
        }
        return state;
    }
    public static void Walk(Player player,int days,JsonElement? topics=null)
    {
        for(int day=1;day<=days;day++){
            Console.WriteLine("Day "+day+" "+player.Clock(10));
            if(topics.HasValue)Conversations.Strategy(player,topics.Value,11+(day-1)/5);
            for(int period=0;period<2;period++){
                var snap=Parse(player.ClassChoice("Attend"));
                if(snap.TryGetProperty("blocked",out _))throw new Exception("Cannot study");
                if(!snap.TryGetProperty("points",out var pts))throw new Exception("Unexpected class event "+snap.ToString());
                int points=pts.GetInt32();
                if(topics.HasValue&&day<=11)for(int turns=0;turns<6&&snap.GetProperty("selected").GetInt32()!=4;turns++)snap=Parse(player.ClassChoice("Down"));
                for(int i=0;i<points;i++)player.ClassChoice("Right");
                string result=player.ClassChoice("A");
                for(int i=0;!Parse(result).GetProperty("done").GetBoolean()&&i<8;i++){
                    Console.WriteLine("Prompt "+Parse(result).GetProperty("rank"));
                    result=player.ClassChoice("A");
                }
                var done=Parse(result);
                Console.WriteLine("Class "+done.GetProperty("hour")+" points "+done.GetProperty("values")+" ranks "+done.GetProperty("ranks"));
            }
            var gate=Parse(player.EndSchool("Gate"));
            Console.WriteLine("Leave "+gate);
            if(gate.GetProperty("lost").GetBoolean())return;
            for(int n=0;n<10;n++){
                var state=Parse(player.EndSchool("Continue"));
                if(state.TryGetProperty("confession",out var confess)){
                    for(int j=0;j<52&&state.TryGetProperty("confession",out _);j++){
                        Console.WriteLine("Friday "+state);
                        state=Parse(player.Confession("",160));
                    }
                    Console.WriteLine("Friday finish "+state);
                    if((state.TryGetProperty("end",out var end)&&end.GetBoolean())||state.TryGetProperty("confession",out _))return;
                }
                if(state.TryGetProperty("scene",out var name)){
                    if(name.GetString()!="HomeScene"){Console.WriteLine("Branch "+state);return;}
                    Console.WriteLine("Night "+state.GetProperty("weekday")+" "+state.GetProperty("money"));
                    break;
                }
                Console.WriteLine("End page "+state);
            }
            player.Sleep();
            player.Tick("",135,1f/30);
            player.Tick("A",130,1f/30);
            var next=Parse(player.Tick("",120,1f/30));
            if(next.GetProperty("scene").GetString()=="CalendarScene"&&next.GetProperty("next").GetString()=="")next=Parse(player.Tick("A",135,1f/30));
            if(day>=5)next=Travel(player,next);
            Console.WriteLine("Morning "+next);
            if(next.GetProperty("scene").GetString()!="HomeScene")return;
            if(Environment.GetEnvironmentVariable("TEST_RECEIPTS")=="1")Console.WriteLine("Checkpoint "+day+" "+player.Checkpoint());
            var to=Parse(player.Depart());
            Console.WriteLine("Departure "+to.GetProperty("scene")+" "+to.GetProperty("next"));
            if(to.GetProperty("scene").GetString()=="WalkToSchoolScene"){
                var convo=Parse(player.Tick("",135,1f/30));
                int count=0;
                while(convo.GetProperty("scene").GetString()=="WalkToSchoolScene" && ++count<140){
                    convo=Parse(player.Tick("A",3,1f/30));
                    if(convo.GetProperty("fading").GetInt32()!=0)break;
                }
                Console.WriteLine("Dialogue "+count);
                to=Parse(player.Tick("",150,1f/30));
            }
            if(to.GetProperty("scene").GetString()!="SchoolScene")return;
        }
    }
}
