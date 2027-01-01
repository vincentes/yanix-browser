using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    static Vector3 WitnessOrigin=>new(0,0,-25);
    void PlaceWitness(int id,float x,float z,float yaw){
        var student=people[id];
        student.Position=WitnessOrigin+new Vector3(x,0,z);
        student.Yaw=yaw;student.Arrived=true;
        student.Path.Clear();student.Next=0;
        student.Transform["position"]=Values(student.Position);
        student.Transform["rotation"]=Rotation(yaw);
        student.Script.Child("Pathfinding")["canMove"]=1;
    }

    void ResumeWitnessFrame(float[] frame){
        var camera=JsonSerializer.Serialize(new[]{frame[0],frame[1],frame[2],0,-.3f,3,frame[3],1});
        var image=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,camera))!;
        _=SchoolResume(1,image);
    }

    // In-memory fixture. No user save file or live render state is modified.
    public void TestCampusWitnesses(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(args.Contains("intervention")){TestIntervention(args);return;}
        if(args.Contains("report")){TestReport(args);return;}
        if(args.Contains("photo")){TestWitnessPhoto(args);return;}
        static JsonElement Parse(string json)=>JsonSerializer.Deserialize<JsonElement>(json);
        int[] crowd=args.Where(n=>int.TryParse(n,out _)).Select(int.Parse).ToArray();
        if(crowd.Length==0)crowd=[21,76,3,90,81];
        var where=WitnessOrigin;
        int index=0;
        foreach(var id in crowd){
            var shift=(index++-(crowd.Length-1)/2f)*.72f;
            PlaceWitness(id,shift,-2.2f,MathF.Atan2(-shift,2.2f));
        }
        PlaceWitness(22,0,.8f,MathF.PI);
        var at=new float[]{where.X,where.Y,where.Z,0,0,0,0,0,0};
        bool through=args.Contains("wall"),direct=args.Contains("direct");
        int[] mask=through?crowd.Concat(crowd.Select(id=>22*256+id)).ToArray():[];
        ObservePlayer(where.X,0,where.Z,0,0,0,false,0,false,mask);
        var ids=JsonSerializer.Deserialize<int[]>(SchoolWitnesses(where.X,0,where.Z,0,mask))!;
        if(crowd.Any(id=>ids.Contains(id)==through))throw new Exception("Visibility mismatch");
        Carry("Take",277223);
        var result=Parse(Encounter(22,direct?ids:[]));
        if(result.GetProperty("corpses").GetInt32()!=1)throw new Exception("Missing corpse");
        Carry("Slot",0);
        root["bloodiness"]=root["WeaponTimer"]=0f;
        at[0]=3;at[2]=-72;
        // Seeing the attack directly sets Noticed on Senpai's update, which
        // closes the vision gate before the next student gets a turn.
        bool caughtBySenpai=direct&&!through&&ids.Contains(1)&&people[1].Script.Int("WitnessedMurder")!=0;
        var sw=System.Diagnostics.Stopwatch.StartNew();
        int n=args.Contains("long")?600:160;
        var motions=new HashSet<string>();
        for(int f=0;f<n;f++){
            if(args.Contains("save")&&f==20){
                var state=Parse(SchoolSnapshot(1,"[3,0,-72,0,-0.3,3,0,1]")).GetString()!;
                SchoolResume(1,state);
                Console.WriteLine($"Restored {fallenStudents.Count} evidence items");
            }
            if(f%5==0)Clock(5);
            var frame=Parse(ReactionFrame(.1f,at,mask));
            if(police.Int("Witnesses")<0)throw new Exception("Negative eyewitness count");
            if(frame.GetProperty("loss").ValueKind==JsonValueKind.String){
                Console.WriteLine("Loss "+frame.GetProperty("loss"));
                break;
            }
            foreach(var m in frame.GetProperty("motions").EnumerateArray())motions.Add(m.GetProperty("clip").GetString()!);
            if(f==0||f==50||f==150||f%200==199)
                foreach(int id in crowd){
                    var p=people[id];var s=p.Script;
                    Console.WriteLine($"Actor {id} f{f} class={s.Int("Class")} persona={s.Int("Persona")} seen={s.Int("WitnessedMurder")} corpse={s.Int("WitnessedCorpse")} flee={s.Int("Fleeing")} report={s.Int("ReportPhase")} finished={p.Finished} pos={p.Position} {reactions.GetValueOrDefault(id).Clip}");
                    if(f==0&&direct&&!through&&(!caughtBySenpai||id==1)&&s.Int("WitnessedMurder")==0)throw new Exception($"Witness {id} failed to recognize attack");
                    if(f==0&&caughtBySenpai&&id!=1&&s.Int("WitnessedMurder")!=0)
                        throw new Exception("New recognition after Senpai stopped the scene");
                    if(f==0&&!direct&&s.Int("WitnessedMurder")!=0)throw new Exception($"Incorrect identification by {id}");
                    if(f==0&&through&&(s.Int("WitnessedCorpse")!=0||s.Int("WitnessedMurder")!=0))throw new Exception($"Saw through wall {id}");
                    if(f==0&&!direct&&!through&&s.Int("WitnessedCorpse")==0)throw new Exception($"No discovery by {id}");
                }
        }
        Console.WriteLine($"Campus motions {string.Join(" ",motions.Order())}");
        Console.WriteLine($"Campus frames {n} ms={sw.ElapsedMilliseconds} police={police.Int("Called")} witnesses={police.Int("Witnesses")} reports={manager.Int("ReporterID")}");
    }
}
