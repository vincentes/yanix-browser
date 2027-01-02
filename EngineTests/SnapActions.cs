using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    static JsonElement SnapRead(string json)=>JsonSerializer.Deserialize<JsonElement>(json);

    void SnapNotice(bool reload){
        for(int i=0;i<720;i++){Clock(6);AdvanceFrame(.2f);}
        if(reload)SaveIndirectTest();
        var p=people[1];
        TakeSchoolItem(277223);
        EventRequire(Equipped==props[277223].Script,"missed item");
        for(int i=0;i<340&&!SchoolLost;i++){
            var v=p.Position+Pos(Facing(p.Yaw))*1.75f;
            float[] frame=[v.X,v.Y,v.Z,p.Yaw+MathF.PI,0,0,0,0,0,0,v.X,v.Y+1.6f,v.Z-3,I(i%25==24)];
            ReactionFrame(.05f,frame,[]);
        }
        EventRequire(SchoolLost&&lossPanel.Int("Noticed")!=0,"missing notice reaction");
    }

    JsonElement SnapOptions(){
        var view=SnapRead(SchoolLoss("",0));
        for(int i=0;i<30&&!view.GetProperty("ready").GetBoolean();i++)
            view=SnapRead(SchoolLoss(i>=3?"A":"",30));
        EventRequire(view.GetProperty("ready").GetBoolean()&&view.GetProperty("selected").GetInt32()==1,"missing cursor");
        return view;
    }

    void TestSnapBlocked(){
        foreach(string cause in new[]{"Caught","Apprehended","Arrested","Expelled","Confessed","Exposed","ChallengeFailed","EndOfDay","Headmaster","Dead"}){
            SchoolLoss("Open/"+cause,0);
            var menu=SnapOptions();
            int n=menu.GetProperty("count").GetInt32();
            EventRequire(n<5&&menu.GetProperty("snap").ValueKind==JsonValueKind.Null,"unexpected fifth option "+cause);
            var last=SnapRead(SchoolLoss("Up",1));
            EventRequire(last.GetProperty("selected").GetInt32()==n&&SchoolSnap("",1,0,1,0)=="null","bad wrap "+cause);
            SchoolLoss("Down",1);
            string result=SchoolLoss("A",1);
            for(int i=0;i<20&&SchoolLost;i++)result=SchoolLoss("",30);
            EventRequire(!SchoolLost&&preferences.Int("SNAP")==0&&SnapRead(result).GetProperty("scene").GetString()=="SchoolScene","ordinary reset "+cause+" "+scene);
            Clock(6);
            PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
            Console.WriteLine($"Snap blocked {cause} retained {n} choices and reset");
        }
    }

    void TestSnapEntry(){
        var menu=SnapOptions();
        EventRequire(menu.GetProperty("count").GetInt32()==5&&SchoolSnap("",1,0,1,0)=="null","wrong options");
        EventRequire(SnapRead(SchoolLoss("Up",1)).GetProperty("selected").GetInt32()==5,"missing fifth choice");
        int last=0;
        for(int i=1;i<=17;i++){
            var state=SnapRead(SchoolLoss("A",3)).GetProperty("snap");
            EventRequire(state.GetProperty("phase").GetString()=="cracks"&&state.GetProperty("cracks").GetInt32()==i,"missed confirmation "+i);
            EventRequire(state.GetProperty("clip").GetString()!.StartsWith("f02_snapTwitch_"),"missing cursor motion");
            if(state.GetProperty("doors").ValueKind==JsonValueKind.Array){
                int count=state.GetProperty("doors").EnumerateArray().Count(d=>d[1].GetInt32()==1);
                EventRequire(count>=last,"door reset");
                last=count;
            }
        }
        EventRequire(last>100&&manager.Int("SnappedStudents")>=people.Count,"unfinished batches");
        var current=SnapRead(SchoolLoss("A",3)).GetProperty("snap");
        EventRequire(current.GetProperty("phase").GetString()=="rise"&&current.GetProperty("clip").GetString()=="f02_snapRise_00","missing rise");
        for(int i=0;i<14&&!current.GetProperty("live").GetBoolean();i++)
            current=SnapRead(SchoolLoss("",30)).GetProperty("snap");
        EventRequire(current.GetProperty("live").GetBoolean()&&current.GetProperty("timer").GetSingle()>=9,"missing handoff");
        EventRequire(current.GetProperty("actors").EnumerateArray().Any(p=>p.GetProperty("id").GetInt32()==1&&p.GetProperty("visible").GetBoolean()),"missing lead");
        var eye=Pos(PointOf(current.GetProperty("eye")));
        var focus=Pos(PointOf(current.GetProperty("focus")));
        var origin=Pos(PointOf(current.GetProperty("at")));
        EventRequire(Vector3.Distance(eye,origin) is >1 and <3&&Vector3.Distance(eye,focus)>.9f,"invalid camera");
        Console.WriteLine($"Snap handoff after {last} open doors, {current.GetProperty("actors").GetArrayLength()} actors");
    }

    void TestSnapPair(bool male){
        var actor=people[male?21:11];
        EventRequire(actor.Script.Int("Male")==I(male),"wrong rig");
        IndirectStand(actor.Position+new Vector3(0,0,.6f));
        var seen=new HashSet<int>();
        for(int i=0;i<140;i++){
            var state=SnapRead(SchoolSnap("",3,0,0,0)).GetProperty("snap");
            var student=state.GetProperty("actors").EnumerateArray().Single(x=>x.GetProperty("id").GetInt32()==actor.Id);
            if(state.GetProperty("phase").GetString()!="attack"){
                EventRequire(!student.GetProperty("visible").GetBoolean()&&seen.Count==5&&snapHero.Int("CanMove")==1,"incomplete scene "+seen.Count);
                Console.WriteLine($"Snap pair {actor.Id} verified {seen.Count} paired motions and return to player control");
                return;
            }
            string clip=state.GetProperty("clip").GetString()!;
            string expected=(male?"":"f02_")+clip[4..].Replace("A_00","B_00");
            EventRequire(student.GetProperty("visible").GetBoolean()&&student.GetProperty("clip").GetString()==expected,"desynchronized motion "+clip);
            seen.Add(snapHero.Int("AttackID"));
        }
        throw new InvalidOperationException("scene never released the controls");
    }

    // Find a clear stretch of this era's actual campus. Move out and back
    // exclusively through the player axes before approaching the lead.
    void TestSnapWalk(){
        var tr=snapHero.Child("transform");
        var origin=At(tr);
        float yaw=Angle(tr);
        SchoolSnap("",1,0,0,1.5f);
        EventRequire(MathF.Abs(Angle(tr)-yaw)>.001f,"look control ignored");
        SchoolSnap("",1,0,0,-1.5f);
        Vector3 direction=Vector3.Zero;
        float distance=0;
        for(int i=0;i<64;i++){
            var ray=Pos(Facing(i*MathF.Tau/64));
            var step=origin;
            for(int j=1;j<=48;j++){
                var point=nav!.Ground(origin+ray*(j*.25f));
                if(!nav.CanWalk(step,point,true)||snapActors.Any(s=>Vector3.DistanceSquared(point,At(s.Person.Transform))<1.2f))break;
                step=point;
                if(j*.25f>distance){distance=j*.25f;direction=ray;}
            }
        }
        Console.WriteLine($"Snap found {distance} metre lane at {origin} facing {direction}");
        EventRequire(distance>=4,"no clear lane");
        var axis=Pos(Facing(Angle(tr)));
        var right=new Vector3(axis.Z,0,-axis.X);
        void Walk(float sign){
            int frames=(int)MathF.Floor(distance*30);
            while(frames>0){
                int count=Math.Min(frames,30);
                SchoolSnap("",count,sign*Vector3.Dot(direction,right),sign*Vector3.Dot(direction,axis),0);
                EventRequire(snapHero.Int("CanMove")==1&&snapHero.Int("Teleports")==0,"interrupted walk");
                frames-=count;
            }
        }
        Walk(1);
        EventRequire(Vector3.Distance(origin,At(tr))>=distance-.15f,"walk stopped early "+At(tr));
        Walk(-1);
        EventRequire(Vector3.Distance(origin,At(tr))<.3f,"did not return "+At(tr));
        float x=Vector3.Dot(direction,right),z=Vector3.Dot(direction,axis);
        SchoolSnap("LB",1,x,z,0);
        EventRequire(Vector3.Distance(origin,At(tr)) is >3.9f and <4.3f,"missed dash");
        SchoolSnap("LB",1,-x,-z,0);
        EventRequire(Vector3.Distance(origin,At(tr))<.3f,"missed return dash");
        Console.WriteLine($"Snap walked {2*distance} m and checked both dash directions");
    }

    void TestSnapEnd(bool wait){
        var phases=new HashSet<int>();
        bool prompt=false;
        int elapsed=0;
        while(elapsed<10800){
            string key=!wait&&snapHero.Child("SuicidePrompt").Num("alpha")>0?"X":"";
            int count=wait?30:6;
            string report=SchoolSnap(key,count,0,!wait&&elapsed<30?1:0,0);
            elapsed+=count;
            var state=SnapRead(report);
            if(!SchoolLost){
                EventRequire(phases.Contains(7)&&prompt,"missed finale");
                EventRequire(preferences.Int("SNAP")==1&&preferences.Int("a")==1,"missing completion flags");
                EventRequire(state.GetProperty("scene").GetString()=="SchoolScene"&&SchoolSnap("",1,0,0,0)=="null","failed reset");
                Console.WriteLine($"Snap completed {elapsed/30f:F1} seconds via {(wait?"timers":"controls")}, new school scene");
                return;
            }
            var frame=state.GetProperty("snap");
            if(frame.GetProperty("phase").GetString()=="end"){
                int stage=frame.GetProperty("stage").GetInt32();
                phases.Add(stage);
                if(stage==6){
                    float y=frame.GetProperty("eye")[1].GetSingle();
                    EventRequire(frame.GetProperty("focus")[1].GetSingle()>y+.4f,"final camera lost pitch");
                }
                prompt|=frame.GetProperty("prompt").GetBoolean();
                EventRequire(frame.GetProperty("tool").GetInt32()!=0&&frame.GetProperty("armed").GetBoolean(),"missing held item");
            }
            if(!wait&&elapsed>=45)EventRequire(snapHero.Int("KillingSenpai")==1&&snapHero.Int("Teleports")==0,"manual movement missed destination");
        }
        throw new InvalidOperationException("missing finale");
    }

    public void TestSnapActions(string[] args){
        string test=args.ElementAtOrDefault(1)??"natural";
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(test=="blocked"){TestSnapBlocked();return;}
        if(test is "natural" or "walk")SnapNotice(test=="walk");
        else{
            for(int i=0;i<120;i++){Clock(6);AdvanceFrame(.2f);}
            SchoolLoss("Open/SenpaiNoticed",0);
        }
        TestSnapEntry();
        if(test is "pair" or "other"){TestSnapPair(test=="other");return;}
        if(test=="walk")TestSnapWalk();
        TestSnapEnd(test=="timed");
    }
}
