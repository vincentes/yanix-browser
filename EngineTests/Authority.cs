using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void CheckVisionRanges(bool friday){
        float baseRange=people[21].Script.Num("VisionDistance");
        foreach(int id in new[]{21,41,86,94}){
            var p=people[id];var a=p.Script;
            float expected=id switch{86=>2*baseRange,94=>12*a.Num("Paranoia"),41 when friday=>baseRange+5,_=>baseRange};
            float actual=a.Num("VisionDistance");
            EventRequire(expected>0&&MathF.Abs(actual-expected)<.001f,$"Student {id} sight {actual}, expected {expected}");
            p.Position=Vector3.Zero;p.Yaw=0;
            bool See(float z){
                ObservePlayer(0,0,z,0,0,0,false,0,false,[]);
                return SeesPlayer(p);
            }
            EventRequire(See(actual-.2f)&&!See(actual+.2f)&&!See(-1),$"Student {id} field of view");
            Console.WriteLine($"Vision {id} range={actual} Friday={friday}");
        }
    }

    public void TestAuthority(string[] args){
        if(args.Contains("friday")){
            fuel=400000;
            Run("DateGlobals","set_Week",null,1);
            Run("DateGlobals","set_Weekday",null,5);
            Load("SchoolScene");
            Clock(30);
        }
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(args.Contains("ranges")){
            CheckVisionRanges(args.Contains("friday"));
            return;
        }
        bool desk=args.Contains("desk");
        var where=desk?new Vector3(-27.35f,0,1.2f):new Vector3(0,0,-25);
        var id=desk?94:int.TryParse(args.ElementAtOrDefault(1),out var actor)?actor:1;
        var student=people[id];var s=student.Script;
        if(!desk){
            // An arrived teacher turns toward the desk. Keep the player in front
            // of that heading unless testing the moment the teacher turns away.
            student.Yaw=!args.Contains("edge")&&s.Int("Teacher")!=0&&student.Destination!=null?
                Angle(student.Destination):0;
            var front=new Vector3(MathF.Sin(student.Yaw),0,MathF.Cos(student.Yaw));
            student.Position=where-front*(args.Contains("behind")?-1.75f:1.75f);
            student.Transform["position"]=Values(student.Position);
            student.Transform["rotation"]=Rotation(student.Yaw);
            student.Path.Clear();student.Next=0;student.Arrived=true;
            s["InEvent"]=0;
        }
        if(args.Contains("weapon"))Carry("Take",277223);
        if(args.Contains("blood"))root["bloodiness"]=50f;
        if(args.Contains("low"))root["sanity"]=0f;
        if(args.Contains("mild"))root["sanity"]=33.333f;
        if(args.Contains("paint"))root["Paint"]=1;
        if(args.Contains("laugh")){root["Laughing"]=1;root["LaughIntensity"]=20f;}
        if(args.Contains("desk")||args.Contains("theft")){
            root["Rummaging"]=1;
            root["CanMove"]=0;
        }
        var sensor=new float[]{where.X,0,where.Z,MathF.PI*.5f,0,0,0,0,0,0,where.X,2,where.Z-3,0};
        int[] mask=args.Contains("wall")?order.Select(p=>p.Id).ToArray():args.Contains("isolated")?order.Where(p=>p.Id!=id).Select(p=>p.Id).ToArray():[];
        var shoulder=root.Child("ShoulderCamera");
        bool caught=false,visible=false;
        float peak=0;
        for(int f=0;f<350&&!SchoolLost;f++){
            if(args.Contains("skip")&&(f==65||f==100||f==150||f==200))sensor[13]=1;else sensor[13]=0;
            using var result=JsonDocument.Parse(ReactionFrame(.05f,sensor,mask));
            if(root.Int("Noticed")!=0)caught=true;
            visible|=s.Int("YandereVisible")!=0;
            peak=Math.Max(peak,s.Num("Alarm"));
            bool ready=shoulder.Child("Counselor").Int("Interrogating")!=0;
            if(f%10==0||SchoolLost||ready)
                Console.WriteLine($"N {f} id={id} alarm={s.Num("Alarm"):F1} armed={I(Equipped!=null)} event={s.Int("InEvent")} seen={s.Int("YandereVisible")} witness={s.Int("Witnessed")} concern={s.Int("Concern")} stop={s.Int("Stop")} noticed={root.Int("Noticed")} camera={shoulder.Int("Noticed")} phase={shoulder.Int("Phase")} t={shoulder.Num("NoticedTimer"):F1} cause={s.Int("GameOverCause")} desk={root.Int("Rummaging")} talk={ready} {reactions.GetValueOrDefault(id).Clip}");
            if(ready)break;
        }
        var counselor=shoulder.Child("Counselor");
        int crime=0;
        if(!desk&&id==94&&(args.Contains("isolated")||args.Contains("wall"))&&
           !args.Intersect(new[]{"weapon","theft","laugh"}).Any()){
            bool blood=args.Contains("blood")&&!args.Contains("paint"),low=args.Contains("low");
            if(args.Contains("edge")||args.Contains("behind")||args.Contains("wall")||!blood&&!low){
                bool firstSeen=args.Contains("edge")&&!args.Contains("wall")&&(blood||low);
                EventRequire(visible==firstSeen&&(peak>0)==firstSeen&&s.Num("Alarm")==0,"Unexpected sight or alarm decay");
                EventRequire(!caught&&s.Int("Witnessed")==0&&counselor.Int("Interrogating")==0,"Unjustified referral");
            }else{
                string kind=blood?low?"BloodAndInsanity":"Blood":"Insanity";
                EventRequire(visible&&peak>0&&caught&&counselor.Int("Interrogating")==1,"Teacher did not refer "+kind);
                EventRequire(s.Int("Witnessed")==DialogueConstant("StudentWitnessType",kind)&&s.Int("Concern")==5,"Wrong observation for "+kind);
                crime=blood?1:2;
            }
        }
        if(args.Contains("counselor")){
            TestCounselor(args);
            if(crime!=0)EventRequire(counselor.Int("CrimeID")==crime,"Wrong counselor response");
        }
        Console.WriteLine($"Authority completed noticed={caught} lost={SchoolLost} talk={shoulder.Child("Counselor").Int("Interrogating")}");
    }
}
