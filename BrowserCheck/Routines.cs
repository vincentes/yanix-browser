using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    static Vector3 Pos(Slot value)=>new(value.Num("x"),value.Num("y"),value.Num("z"));
    static Vector3 At(Slot transform)=>Pos(transform.Child("position"));
    static float Angle(Slot transform)=>transform.Child("rotation").Num("yaw");
    static float Turn(float angle,float target,float dt)=>angle+MathF.IEEERemainder(target-angle,MathF.Tau)*(1-MathF.Exp(-dt*10));

    sealed record Assignment(float Until,string Place,string Action,Slot? Target,int Code,Slot[] Patrol)
    {
        public bool Track=>Action=="Club"&&Place=="Club"&&Patrol.Length==15;
        public bool Pool=>Action=="Club"&&Place=="Club"&&Patrol.Length==3;
        public bool Sport=>Track||Pool;
    }
    sealed class Resident
    {
        public required Slot Script,Transform;
        public StudentAttention Attention=new();
        public Stride Stride;
        public required Assignment[] Plan;
        public int Id,Phase,Next,Waypoint,Pose,Leader;
        public float Yaw,Speed,Wait,SteerTimer;
        public Vector3 Position,FrameStart;
        public bool Arrived,Paused,Finished;
        public List<Vector3> Path=[];
        public Assignment Current=>Plan[Phase];
        public Slot? Destination=>Current.Patrol is { Length:>0 } route?route[Waypoint]:Current.Target;
    }
    readonly Dictionary<int,Resident> people=new();
    Navigation? nav;
    float[] crowdState=[];
    readonly List<Resident> order=new();

    static Assignment[] Schedule(Slot actor)
    {
        var blocks=actor.ArrayOf("ScheduleBlocks");
        var dest=actor.ArrayOf("Destinations");
        var actions=actor.ArrayOf("Actions");
        var result=new Assignment[blocks.Length];
        for(int j=0;j<blocks.Length;j++){
            var block=(Slot)blocks[j]!;
            var target=dest[j] as Slot;
            var place=(string)block["destination"]!;
            var action=(string)block["action"]!;
            Slot[] patrol=[];
            var m=actor.Child("StudentManager");
            int id=actor.Int("StudentID"),club=actor.Int("Club");
            if(place=="Patrol"){
                var route=m.Child("Patrols").ArrayOf("List")[id] as Slot;
                if(club==10&&action=="Club"&&id is >=72 and <=75&&block.Num("time")>16&&m.ArrayOf("GardeningPatrols")[id-71] is Slot garden)
                    route=garden;
                if(route?.Read("children") is object?[] children)patrol=children.OfType<Slot>().Where(v=>v.ContainsKey("position")).ToArray();
            }else if(place=="Club"&&action=="Club"&&club==9&&m.Child("Clubs").ArrayOf("List")[id] is Slot field&&field.Read("children") is object?[] lane&&lane.Length>=18){
                bool pool=block.Num("time")>16&&m.Int("PoolClosed")==0;
                patrol=(pool?lane[15..18]:lane[..15]).Cast<Slot>().ToArray();
            }
            result[j]=new(block.Num("time"),place,action,target,I(actions[j]),patrol);
        }
        return result;
    }

    public string Route(float x,float y,float z,float u,float v,float w)
    {
        if(nav==null || scene!="SchoolScene")throw new InvalidOperationException("Campus navigation not ready");
        return JsonSerializer.Serialize(nav.Route(new(x,y,z),new(u,v,w)).Select(p=>new[]{p.X,p.Y,p.Z}));
    }

    // AstarPath.Scan is requested after additive scenes have moved club members.
    // The collision grid stays valid, so rebuild routes only for moved students.
    void RefreshStudentRoutes(){
        if(nav==null)return;
        foreach(var p in order){
            if(p.Finished)continue;
            var at=At(p.Transform);
            if(!float.IsFinite(at.Y)||at.Y>20||Vector3.DistanceSquared(at,p.Position)<.0001f)continue;
            p.Position=nav.Ground(at);
            p.Transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
            p.Yaw=Angle(p.Transform);
            Destination(p);
        }
    }

    void ResumeAtDesks(float hour)
    {
        if(nav==null)return;
        foreach(var p in order){
            if(p.Finished || !Truth(Run("StudentScript","get_Alive",p.Script))) continue;
            var point=At(p.Transform);
            if(!float.IsFinite(point.Y)||point.Y>20)continue;
            p.Position=nav.Ground(point);
            p.Yaw=Angle(p.Transform);
            // Transform properties are value types. A seated student must not move the desk.
            p.Transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
            p.Transform["rotation"]=Rotation(p.Yaw);
            ResetLocker(p);
            p.Paused=false;
            // PortalScript may have placed the rival's bag or changed a lunch
            // destination while the class screen was open.
            p.Plan=Schedule(p.Script);
            int next=1;
            while(next<p.Plan.Length-1 && hour>=p.Plan[next].Until)next++;
            SetPhase(p,next);
        }
    }

    public string PrepareRoutes(byte[] grid)
    {
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        if(practiceResumed&&nav!=null)return JsonSerializer.Serialize(new[]{nav.Walkable,nav.Connected,nav.Islands,order.Count});
        nav=new Navigation(SchoolData.GetProperty("grid"),grid);
        people.Clear();order.Clear();
        PrepareEventRoutes();
        PrepareFridayCake();
        PrepareRivalDay(false);
        PrepareSleuths();
        PrepareDesk();
        PrepareNotes();
        foreach(var actor in pupils){
            int id=actor.Int("StudentID");
            var transform=actor.Child("transform");
            var spawn=nav.Ground(At(transform));
            // A few authored spawns straddle the edge of a locker, office
            // wall or the entry path. Start on the nearest clear tile on
            // this floor instead of walking out through the obstruction.
            if(!nav.CanWalk(spawn,spawn)){
                int anchor=nav.Nearest(spawn);
                if(anchor>=0){
                    var point=nav.Point(anchor);
                    if(Vector3.DistanceSquared(point,spawn)<1f&&MathF.Abs(point.Y-spawn.Y)<.35f){
                        spawn=point;
                        transform["position"]=Values(spawn);
                    }
                }
            }
            var resident=new Resident {
                Script=actor,Transform=transform,Id=id,Speed=actor.Num("WalkSpeed"),
                Position=spawn,Yaw=Angle(transform),Plan=Schedule(actor),
                Leader=(actor.Read("FollowTarget") as Slot)?.Int("StudentID")??0
            };
            people[id]=resident;
            order.Add(resident);
        }
        PrepareAugmented();
        PreparePocket();
        PrepareLostPhone(false);
        PrepareWater(false);
        ResetReactions();
        ResetHearing();
        PrepareGroups();
        foreach(var p in order) {
            int first=1;
            if(p.Script.Int("Teacher")!=0 || p.Script.Int("Sleuthing")!=0 || p.Plan[1].Place!="Locker")
                while(first<p.Plan.Length-1&&p.Plan[first].Until<=7)first++;
            SetPhase(p,first);
        }
        ResetCampusActions();
        crowdState=new float[order.Count*6];
        return JsonSerializer.Serialize(new[]{nav.Walkable,nav.Connected,nav.Islands,order.Count});
    }
    void SetPhase(Resident p,int phase)
    {
        if(p.Script.Int("Club")==6&&p.Current.Place=="Club"&&p.Current.Action=="Club")p.Script["ClubAttire"]=0;
        if(HearingBusy(p))CancelHearing(p);
        if(p.Current.Action is "Sleuth" or "Stalk" or "Guard"||p.Current.Action=="SocialSit"&&p.Script.Int("Club")==7)
            LeaveSleuthPost(p);
        p.Phase=Math.Clamp(phase,0,p.Plan.Length-1);
        p.Script["Phase"]=p.Phase;
        AssignPoolSchedule(p);
        if(p.Script.Int("DeskLeader")!=0&&p.Current.Action!="Bully")ReleaseDesk(p.Script);
        p.Script["CurrentAction"]=p.Current.Code;
        if(p.Current.Action is "Stalk" or "Sleuth" or "Guard")AssignSleuthPost(p);
        if(p.Phase>1&&p.Plan[1].Place=="Locker")p.Script["Indoors"]=1;
        p.Waypoint=0;
        if(p.Current.Sport)StartSport(p);
        Destination(p);
        if(p.Script.Int("PoolReturn")!=0)LeavePool(p);
    }
    void Destination(Resident p)
    {
        var target=p.Destination;
        Vector3 at=target==null?p.Position:At(target);
        if(p.Current.Place=="Follow"&&people.TryGetValue(p.Leader,out var leader)){
            at=leader.Position-new Vector3(MathF.Sin(leader.Yaw),0,MathF.Cos(leader.Yaw));
            target=leader.Transform;
            p.SteerTimer=.83f;
        }
        p.Script["CurrentDestination"]=target;
        p.Script.Child("Pathfinding")["target"]=target;
        p.Next=0;p.Arrived=false;p.Wait=0;
        // The pool lane lies over water, outside the walkable ground graph.
        p.Path=p.Current.Pool&&p.Waypoint>0?[at]:nav!.Route(p.Position,at);
    }
    void TickResident(Resident p,float dt,float hour)
    {
        if(collectingTimedResidents&&TimedRoute(p,hour)){
            if(!timedResidents.Contains(p))timedResidents.Add(p);
            return;
        }
        if(!p.Finished&&(p.Script.Int("ContextMotion")!=0||p.Script.Int("DeviceMotion")!=0||p.Script.Int("IndirectMotion")!=0)){p.Pose=20;return;}
        if(dt>.201f&&NeedsMealSteps(p)){
            // A large clock jump must still cross the animation and route
            // boundaries in order. Stop splitting once control returns.
            for(int steps=0;dt>.201f&&steps<600&&NeedsMealSteps(p);steps++){
                TickResident(p,.2f,hour);
                dt-=.2f;
            }
        }
        // Spray sets Fleeing as well. Finish the contact animation and its
        // equipment/effect cues before handing control back to the witness.
        // Time skips can advance several seconds at once. Only the student
        // collecting a note or travelling to a meeting needs short steps.
        if(dt>.201f&&selectedLocker.Read("Student")==p.Script&&
           (selectedLocker.Int("NoteLeft")!=0||lockerFinder.Read("TargetedStudent")==p.Script)){
            while(dt>.0001f){
                var step=Math.Min(dt,.2f);
                TickLockerFinder(step);TickResident(p,step,hour);dt-=step;
            }
            return;
        }
        if(p.Script.Int("DeskMotion")!=0)p.Script["DeskMotion"]=0;
        if(p.Script.Int("SleuthMotion")!=0)p.Script["SleuthMotion"]=0;
        if(p.Script.Int("CheckingNote")!=0&&TickReading(p,dt))return;
        if(p.Script.Int("Spraying")!=0){TickContact(p,dt,hour);return;}
        if(TickReaction(p,dt)||TickCloudReaction(p,dt)||TickContact(p,dt,hour))return;
        if(p.Paused||p.Finished){p.Pose=0;return;}
        if(p.Script.Num("IgnoreFoodTimer")>0)p.Script["IgnoreFoodTimer"]=p.Script.Num("IgnoreFoodTimer")-dt;
        if(HoldHelp(p,dt))return;
        if(selectedLocker.Read("Student")==p.Script&&(TickReading(p,dt)||TickAppointment(p,dt)))return;
        if(TickWater(p,dt)||TickFavor(p,dt)||TickSnack(p,dt)||FridayConversation(p)||TickEventResident(p,dt)||TickPhoneSearch(p,dt))return;
        if(p.Script.Int("ChangingShoes")!=0&&TickLocker(p,dt))return;
        if(TickHearing(p,dt,hour)||TickCustomer(p,dt))return;
        if(TickMeal(p,dt))return;
        var job=p.Current;
        if(p.Phase<p.Plan.Length-1 && hour>=job.Until && !(job.Pool&&p.Script.Int("ClubActivityPhase")>15) && !(p.Phase==1&&job.Place=="Locker"&&(!p.Arrived||p.Wait<3.2f))){
            int phase=p.Phase+1;
            while(phase<p.Plan.Length-1 && hour>=p.Plan[phase].Until)phase++;
            SetPhase(p,phase);
            job=p.Current;
        }
        if(job.Action is "Stalk" or "Sleuth" or "Guard"&&TickSleuth(p,dt))return;
        bool following=job.Place=="Follow"&&people.ContainsKey(p.Leader);
        if(following && (p.SteerTimer-=dt)<=0){
            if(Vector3.DistanceSquared(p.Position,people[p.Leader].Position)>2.45f)Destination(p);
            else p.SteerTimer=.75f;
        }
        if(p.Next>=p.Path.Count){
            if(!p.Arrived&&job.Place=="Club"&&job.Action=="Club"&&p.Script.Int("Club")==6)p.Script["ClubAttire"]=1;
            p.Arrived=true;
            if(TickLocker(p,dt))return;
            p.Wait+=dt;
            p.Pose=job.Place=="Locker"?3:job.Place=="Exit"?0:4;
            if(p.Destination is Slot target)p.Yaw=Turn(p.Yaw,Angle(target),dt);
            if(TickDesk(p,dt))return;
            if((job.Action=="SocialSit"&&p.Script.Int("Club")==7||job.Action=="Club"&&p.Script.Int("Club")==15)&&TickSleuth(p,dt))return;
            if(job.Sport){SportStep(p);return;}
            if(job.Action is "Socialize" or "Gossip"||job.Action=="Club"&&p.Script.Int("Club")==6)GroupMark(p,dt);
            if(job.Action=="BakeSale"){ServeCake(p,dt);return;}
            bool watering=job.Place=="Patrol"&&job.Action=="Club"&&p.Id is >=72 and <=75&&job.Until>16;
            if(watering)p.Pose=11;
            if(job.Patrol.Length>1&&p.Wait>=(p==keyHolder?keyPatrolDuration:watering?5f:2.75f)){
                p.Waypoint=(p.Waypoint+1)%job.Patrol.Length;
                Destination(p);
            }
            if(job.Place=="Exit"){p.Finished=true;p.Pose=-1;}
            return;
        }
        bool running=job.Track&&p.Waypoint>=3||following && Vector3.DistanceSquared(p.Position,people[p.Leader].Position)>12;
        float speed=running?2.8f:p.Speed;
        if(!running&&p.Attention.Hesitate>0)speed*=.56f;
        p.Pose=job.Pool&&p.Waypoint>0?9:running?2:1;
        if(job.Action=="BakeSale"&&p.Script.Int("BakeSalePhase")==1)p.Pose=34;
        int corner=p.Next;
        WalkPath(p,dt,speed);
        if(p.Pose==1&&p.Next==corner&&p.Current.Place!="Follow"&&!job.Sport)SampleStride(p,dt);
        if(p.Pose==1){DeskWalk(p,dt);SleuthWalk(p,dt);}
    }
    // Return the time left at the last node for a scripted approach.
    float WalkPath(Resident p,float dt,float speed)
    {
        if(speed<=0)return 0;
        float distance=dt*speed;
        while(distance>0&&p.Next<p.Path.Count){
            var waypoint=p.Path[p.Next];
            var delta=waypoint-p.Position;
            float length=delta.Length();
            if(observing&&Vector3.DistanceSquared(p.Position,playerPosition)<1.6f){
                if(p.Next+1<p.Path.Count&&Vector3.DistanceSquared(waypoint,playerPosition)<.35f&&
                    nav!.CanWalk(p.Position,p.Path[p.Next+1],exact:true)){p.Next++;continue;}
                if(SteerAroundPlayer(p,delta,distance,dt))return 0;
            }
            if(length>.02f)p.Yaw=Turn(p.Yaw,MathF.Atan2(delta.X,delta.Z),dt);
            // Spend the distance to the corner, even on a short final
            // step. Skipping it cuts through walls and stair landings.
            if(length<=distance){
                distance-=length;
                p.Position=waypoint;
                p.Next++;
            } else {
                p.Position+=delta*(distance/length);
                return 0;
            }
        }
        return distance/speed;
    }
    // Deflect laterally without pushing an agent back past its next corner.
    void Avoid(Resident p,Vector3 push)
    {
        if(p.Paused||p.Arrived||p.Next>=p.Path.Count||p.Script.Int("Guarding")!=0||p.Script.Int("ListeningToReport")!=0)return;
        Vector3 d=p.Path[p.Next]-p.Position;
        float length=d.LengthSquared();
        if(length<.01f)return;
        float dot=Vector3.Dot(d,push);
        if(dot<0)push-=d*(dot/length);
        float limit=Math.Min(.8f,MathF.Sqrt(length)*1.4f);
        // Separation can steer a walking student, but must not add speed,
        // push them through a wall or leave a blocked route to the corner.
        var step=p.Position-p.FrameStart;
        step.Y=0;
        var move=step+push*limit;
        move.Y=0;
        float budget=step.LengthSquared(),travel=move.LengthSquared();
        if(budget<1e-8f||travel<1e-8f)return;
        if(travel>budget)move*=MathF.Sqrt(budget/travel);
        var at=p.FrameStart+move;
        at.Y=p.Position.Y;
        if(KeepsPlayerClear(p,at)&&nav!.CanWalk(p.Position,at,exact:true)&&nav.CanWalk(at,p.Path[p.Next],exact:true))
            p.Position=at;
    }
    void Separate(float dt)
    {
        for(int i=0;i<order.Count;i++){
            var p=order[i];
            if(p.Finished)continue;
            for(int j=i+1;j<order.Count;j++){
                var q=order[j];
                var offset=p.Position-q.Position;
                float ds=offset.LengthSquared();
                if(ds>.47f*.47f || q.Finished || ds<1e-8f)continue;
                float d=MathF.Sqrt(ds);
                offset.Y=0;
                var push=offset*((.47f-d)*Math.Min(.5f,dt*6f)/d);
                Avoid(p,push);
                Avoid(q,-push);
            }
        }
    }
    public string Advance(float elapsed)=>JsonSerializer.Serialize(AdvanceFrame(elapsed));
    float[] AdvanceFrame(float elapsed)
    {
        if(scene!="SchoolScene"||nav==null)throw new InvalidOperationException("Navigation not ready");
        var hour=items["ClockScript"].Num("HourTime");
        float dt=Math.Clamp(elapsed,0,.2f);
        if(partner!=null&&conversation!=null&&DialogueMode()=="Social"){
            PauseAttention();
            // Keep ambient routes moving without advancing scripted events,
            // perception or the school clock while the player reads.
            foreach(var p in order){
                if(p.Script==partner||p.Finished||p.Paused||p.Pose is not (1 or 2))continue;
                WalkPath(p,dt,p.Pose==2?2.8f:p.Speed);
                if(p.Next>=p.Path.Count)p.Pose=0;
            }
            return CrowdPositions();
        }
        while(raisedDiscs.TryDequeue(out var pulse))EmitReactionDisc(pulse.disc,pulse.origin);
        if(root.Int("Noticed")==0&&manager.Int("GameOverIminent")==0&&!OverheadShot){
            AdvanceHearing(dt);
            TickPoolSign(dt);
            TickLockerFinder(dt);
            TickSchoolEvents(dt);
            TickFridayCake(dt);
            TickRivalDay(dt);
            TickBakeSale(dt);
        }else if(root.Int("Noticed")!=0)TickAmbient(dt);
        BeginObservation(dt);
        StepCampusActions(dt);
        foreach(var p in order){
            p.FrameStart=p.Position;
            p.Stride=default;
            TickResident(p,dt,hour);
        }
        AdvanceAugmented(dt);
        AdvancePocket(dt);
        AdvanceRoofAlarm(dt);
        SteerCrowd();
        Separate(dt);
        var result=CrowdPositions();
        TickGroups(dt);
        TickAttention(dt);
        return result;
    }
    float[] CrowdPositions(){
        int i=0;
        foreach(var p in order){
            var value=p.Transform.Child("position");
            value["x"]=p.Position.X;
            value["y"]=p.Position.Y;
            value["z"]=p.Position.Z;
            p.Transform.Child("rotation")["yaw"]=p.Yaw;
            crowdState[i++]=p.Position.X;
            crowdState[i++]=p.Position.Y;
            crowdState[i++]=p.Position.Z;
            crowdState[i++]=p.Yaw;
            crowdState[i++]=p.Finished||p.Script.Int("WaterAway")!=0?-1:p.Pose==4&&p.Current.Action=="Miyuki"&&
                manager.Child("MiyukiEnemy").Child("Enemy").Int("active")==0?32:p.Pose;
            crowdState[i++]=p.Phase;
        }
        return crowdState;
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Giggle(float x,float y,float z,int level)=>live!.Giggle(x,y,z,level);
    [JSInvokable] public static string Route(float x,float y,float z,float u,float v,float w)=>live!.Route(x,y,z,u,v,w);
    [JSInvokable] public static string PrepareRoutes(byte[] grid)=>live!.PrepareRoutes(grid);
    [JSInvokable] public static string Advance(float elapsed)=>live!.Advance(elapsed);
}
