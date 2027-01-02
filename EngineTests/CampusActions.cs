using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestCampusActions(string[] args){
        bool classic=manager.Int("Eighties")!=0;
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        void Start(){
            fuel=800000;
            Run("DateGlobals","set_Weekday",null,1);
            Run("GameGlobals","set_EightiesTutorial",null,0);
            Load("SchoolScene");Clock(30);PrepareRoutes(grid);
        }
        JsonElement Request(string command,int site=0,int target=0)=>
            JsonSerializer.Deserialize<JsonElement>(CampusActions(command,site,target));
        bool Use(string command,int site,int id)=>Request(command,site,id).GetProperty("ok").GetBoolean();
        void Save(){
            if(manager.Int("MissionMode")!=0)return; // Mission mode has no save slots.
            var pos=At(root.Child("transform"));
            var snapshot=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new[]{pos.X,pos.Y,pos.Z,0,0,3,0,1})))!;
            SchoolResume(1,snapshot);
        }
        void Stand(Vector3 v)=>ObservePlayer(v.X,v.Y,v.Z,0,0,0,false,0,false,[]);
        void Tick(){
            Clock(3);
            AdvanceFrame(.1f);
        }
        Start();
        Stand(new(0,0,-75));
        EventRequire(!Use("Pillow",0,0)&&!Use("Unknown",0,0),"Inactive option accepted");
        var list=Request("List").GetProperty("options");
        EventRequire(list.GetArrayLength()>0&&Request("Nearby").GetProperty("options").GetArrayLength()<list.GetArrayLength(),"No campus actions or missing distance filter");
        var sample=list.EnumerateArray().First();
        EventRequire(!Use(sample.GetProperty("key").GetString()!,sample.GetProperty("site").GetInt32(),sample.GetProperty("target").GetInt32()),"Remote option accepted");
        Save();
        Console.WriteLine($"Initial campus options {list.GetArrayLength()} classic={classic}");
        foreach(string key in new[]{"Freezer","Exhibit"}){
            if(args.Contains("short"))break;
            if(args.Contains("exhibit")&&key!="Exhibit"||args.Contains("freezer")&&key!="Freezer")continue;
            int[] guests=manager.Int("MissionMode")!=0?[mission.Int("TargetID")]:
                new[]{0,1}.Select(gender=>order.First(p=>p.Id>11&&p.Id<75&&p.Script.Int("Male")==gender).Id).ToArray();
            foreach(int id in guests){
                Start();
                bool iron=key=="Exhibit";
                var entry=(iron?ironMaidens:freezers).Values.Single();
                Slot Station()=>actionStations[entry.Key].Script;
                Resident Guest()=>people[id];
                var point=At(Station().Child("YandereSpot"));
                var player=nav!.Point(nav.Nearest(Vector3.Lerp(point,At(Station().Child("transform")),.32f)));
                Stand(player);
                void Place(Vector3 at){
                    Guest().Position=at;
                    Guest().Transform["position"]=Values(at);
                }
                Place(player+new Vector3(.52f,0,0));
                root.Child("Class")["PhysicalGrade"]=0;
                EventRequire(!Use(key,entry.Key,id),"Grade lock ignored");
                root.Child("Class")["PhysicalGrade"]=1;
                EventRequire(CurrentCampusActions().Any(p=>p.Key==key&&p.Target==id),"No prompt at "+key+" "+player+" student "+id);
                Place(player+Vector3.UnitX*2);
                EventRequire(!Use(key,entry.Key,id),"Student walked away during hold");
                Place(player+new Vector3(.52f,0,0));
                EventRequire(Use(key,entry.Key,id)&&!Use(key,entry.Key,id),"Station did not activate once");
                for(int i=0;i<340;i++){
                    Tick();
                    if(i==16){
                        EventRequire(campusPose!=null&&root.Int("CanMove")==0&&Guest().Pose==20,"Paired motion missing");
                        if(args.Contains("save")){
                            Save();
                            EventRequire(campusPose!=null&&root.Int("CanMove")==0,"Lost pending motion");
                        }
                    }
                    if(Guest().Finished&&root.Int("CanMove")==1)break;
                }
                EventRequire(root.Int("CanMove")==1&&campusPose==null,"Player locked at "+key);
                EventRequire(Guest().Script.Int("DeathType")== (iron?10:12)&&Guest().Finished,"Wrong outcome "+key);
                EventRequire(police.Int("Corpses")==1&&police.Int("Deaths")==1&&fallenStudents.Count==1,"Duplicate or missing outcome "+key);
                if(args.Contains("save"))Save();
                EventRequire(Use("Open"+key,entry.Key,0),"Missing reopen "+key+" at "+At(root.Child("transform")));
                for(int i=0;i<60;i++)Tick();
                EventRequire(Station().Int("Shut")==0&&Station().Int("Open")==0,"Station stuck");
                EventRequire(fallenStudents.Count==1&&Guest().Script.Child("Ragdoll").Int("Hidden")==0&&police.Int("HiddenCorpses")==0,"Lost guest on reopen");
                Console.WriteLine($"{key} student={id} male={Guest().Script.Int("Male")} passed");
            }
        }
    }
}
