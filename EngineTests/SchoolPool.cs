using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void SchoolPoolTest(string[] args){
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        fuel=600000;
        int day=int.Parse(args[1]);
        int week=args.Contains("later")?2:1;
        Run("DateGlobals","set_Week",null,week);
        Run("DateGlobals","set_Weekday",null,day);
        Run("GameGlobals","set_EightiesTutorial",null,0);
        Load("SchoolScene"); Clock(30);PrepareRoutes(grid);
        bool expected=manager.Int("Eighties")==0&&day==4&&week==1;
        var item=poolTrip;
        EventRequire(item.Int("enabled")==I(expected)&&!PoolDue,"Pool available before lunch or on the wrong day");
        if(!expected)return;
        EventClass();
        var rival=people[11];var friend=people[10];
        bool solo=args.Contains("solo"),weight=args.Contains("weight"),resume=args.Contains("resume");
        if(solo)friend.Script["FollowTarget"]=null;
        void Place(Vector3 at)=>root.Child("transform")["position"]=Values(at);
        string Clip(Resident p)=>p.Script.Child("CharacterAnimation").Read("clip") as string??"";
        JsonElement View()=>JsonSerializer.Deserialize<JsonElement>(SchoolEvents());
        JsonElement[] Voices()=>(JsonSerializer.Deserialize<JsonElement[]>(Dialogue())??[])
            .Where(q=>q.GetProperty("speaker").ValueKind==JsonValueKind.Number&&q.GetProperty("speaker").GetInt32()==11).ToArray();
        JsonElement Pose(int id)=>View().GetProperty("cast").EnumerateArray().Single(t=>t.GetProperty("id").GetInt32()==id).GetProperty("pool");
        var stages=new HashSet<int>();
        var turns=new HashSet<int>();
        bool restored=false,transferred=false,caught=false;
        int mphase=1;
        Place(At(PoolMark(1))+new Vector3(0,0,4.3f));
        for(int i=0;i<5800;i++){
            Clock(6);AdvanceFrame(.2f);
            int phase=item.Int("Phase");
            if(stages.Add(phase)){
                Console.WriteLine($"{schoolClock.Num("HourTime"):f3} phase {phase} rival {Clip(rival)} friend {friend.Script.Int("SunbathePhase")} {Clip(friend)}");
                if(phase==1){
                    EventRequire(item.Read("Rival")==rival.Script&&rival.Script.Int("InEvent")!=0,"Osana failed to leave class");
                    EventRequire((item.Read("Friend")==friend.Script)==!solo&&(solo||friend.Script.Int("CanTalk")==0),"Wrong companion");
                }
                if(phase==2){
                    EventRequire(communal.Int("SteamCountdown")==1&&Clip(rival)==(string)rival.Script["StripAnim"]!,"Missing locker change");
                    EventRequire(!Pose(11).GetProperty("swim").GetBoolean(),"Uniform changed before steam");
                }
                if(phase==3){
                    EventRequire(Pose(11).GetProperty("swim").GetBoolean()&&rival.Script.Read("CurrentDestination")==PoolMark(1),"Missing pool route");
                    if(args.Contains("fast")){
                        EventClass();AdvanceFrame(.15f);
                        EventRequire(item.Int("enabled")==0&&friend.Script.Int("PoolMotion")==0&&rival.Script.Int("InEvent")==0,"Class skip did not release event");
                        return;
                    }
                }
                if(phase is >=4 and <=8){
                    int anim=phase switch{4=>1,5 or 7=>2,6=>3,_=>4};
                    EventRequire(Clip(rival)==PoolAnimation(anim)&&Pose(11).GetProperty("hair").GetString()=="Hair_"+item.ArrayOf("EventAnim")[anim],"Hair and body mismatched");
                }
                if(phase==6){
                    EventRequire(rival.Script.Int("Blind")==1&&rival.Script.Child("Ragdoll").Child("Zs").Int("active")==1,"Sleep state missing");
                    if(!solo)EventRequire(friend.Script.Int("SunbathePhase")==3&&Clip(friend)==PoolAnimation(2)&&Pose(10).GetProperty("swim").GetBoolean(),"Friend never joined Osana");
                    EventRequire(!CanStartPool&&StartPool()=="null","No weight required");
                }
                if(phase==7)EventRequire(rival.Script.Int("Blind")==0&&schoolClock.Num("HourTime")>13.375f,"Wake-up time incorrect");
            }
            int line=item.Int("MurderPhase")>1?5:phase switch{4=>1,6=>2,7=>3,8=>4,_=>0};
            if(line!=0&&turns.Add(line)){
                var cue=Voices().Single();
                var clip=(Slot)item.ArrayOf("SpeechClip")[line]!;
                EventRequire(cue.GetProperty("id").GetInt32()==clip.Int("recording")&&clip.Int("recording")!=0,"Wrong pool recording");
                EventRequire(View().GetProperty("line").GetString()==(string)item.ArrayOf("SpeechText")[line]!,"Pool caption mismatch");
                EventRequire(Math.Abs(cue.GetProperty("point")[1].GetSingle()-rival.Position.Y-1.48)<.1,"Voice detached");
            }
            if(phase==6&&!restored&&resume&&item.Num("Timer")>.5f){
                var camera=At(root.Child("transform"));
                var view=JsonSerializer.Serialize(new float[]{camera.X,camera.Y,camera.Z,0,0,3,0,1});
                var before=Voices().Single();
                var saved=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,view))!;
                for(int j=0;j<15;j++)AdvanceFrame(.2f);
                SchoolResume(1,saved);RefreshSchoolGrid(grid);
                rival=people[11];friend=people[10];item=poolTrip;
                var after=Voices().Single();
                EventRequire(after.GetProperty("id").GetInt32()==before.GetProperty("id").GetInt32()&&
                    Math.Abs(after.GetProperty("time").GetSingle()-before.GetProperty("time").GetSingle())<.01,"Pool audio failed to resume");
                EventRequire(Pose(11).GetProperty("sleep").GetSingle()>.5f,"Missing sleeping gesture on resume");
                restored=true;
            }
            if(phase==6&&args.Contains("alarm")){
                rival.Script["Alarmed"]=1;AdvanceFrame(.05f);
                EventRequire(item.Int("enabled")==0&&rival.Script.Int("Blind")==0&&rival.Script.Int("InEvent")==0&&
                    friend.Script.Int("CanTalk")!=0&&friend.Script.Int("PoolMotion")==0,"Alarm did not stop outing");
                return;
            }
            if(phase==6&&weight&&(!resume||restored)&&item.Int("Murdering")==0&&item.Int("OsanaDrowned")==0&&!caught){
                root["PickUp"]=Node(0,279400);
                Place(At(PoolMark(1)));
                AdvanceFrame(.05f);
                EventRequire(CanStartPool&&StartPool()=="null","Prompt distance ignored");
                Place(At(PoolMark(2)));
                if(!solo){
                    StartPool();
                    EventRequire(item.Int("Murdering")==0&&notification?.Contains("Raibaru")==true,"Raibaru did not block the prompt");
                    friend.Position=At(manager.Child("FemaleStripSpot"));
                    AdvanceFrame(.05f);
                }
                StartPool();
                EventRequire(item.Int("Murdering")!=0&&root.Int("CanMove")==0,"Action did not start");
            }
            if(item.Int("Murdering")!=0){
                float time=root.Child("CharacterAnimation").Child(PoolAnimation(5)).Num("time");
                if(args.Contains("chase")&&time>.55f){
                    root["Chased"]=1;caught=true;
                }
                if(time>1&&!transferred){
                    var state=View().GetProperty("pool").GetProperty("weight");
                    EventRequire(state.GetProperty("clip").GetString()=="Weight_"+item.ArrayOf("EventAnim")[5]&&
                        Math.Abs(state.GetProperty("time").GetSingle()-time)<.001,"Weight timing mismatch");
                    transferred=true;
                }
                mphase=Math.Max(mphase,item.Int("MurderPhase"));
            }
            if(item.Int("enabled")==0)break;
        }
        if(caught){
            EventRequire(item.Int("Murdering")==0&&item.Int("OsanaDrowned")==0&&root.Int("CanMove")==1,"Interrupted animation took player control");
            return;
        }
        if(weight){
            EventRequire(transferred&&turns.SetEquals([1,2,5])&&mphase==4&&item.Int("OsanaDrowned")!=0&&rival.Finished,"Weight sequence incomplete");
            EventRequire(manager.Int("RivalEliminated")!=0&&police.Int("Corpses")!=0&&police.Child("EndOfDay").Int("PoolEvent")!=0,"Consequence missing");
            return;
        }
        EventRequire(turns.SetEquals([1,2,3,4])&&stages.Count==11&&item.Int("enabled")==0&&item.Int("Phase")==10,"Pool outing did not finish");
        EventRequire(rival.Script.Int("Schoolwear")==1&&rival.Script.Int("Blind")==0&&rival.Script.Int("InEvent")==0&&
            (solo||friend.Script.Int("CanTalk")!=0&&friend.Script.Int("Schoolwear")==1&&friend.Script.Int("PoolMotion")==0),"Students did not resume");
        EventRequire(restored==resume,"Save branch was not tested");
    }
}
