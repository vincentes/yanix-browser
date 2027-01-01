using System.Numerics;

sealed partial class Player
{
    // Door transforms may be above the floor. Use the supplied entrance plane,
    // not the moving hinge or the player's camera, to test a conversation.
    readonly record struct Doorway(Slot Door,Vector3 Center,Vector3 Normal,float Width);
    readonly List<Doorway> entrances=[];
    void PrepareEntrances(){
        entrances.Clear();
        foreach(var row in SchoolData.GetProperty("doors").EnumerateArray()){
            if(!doors.TryGetValue(row.GetProperty("key").GetInt32(),out var door))continue;
            var at=row.GetProperty("at");
            float yaw=at[3].GetSingle();
            var normal=new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw));
            entrances.Add(new(door,SoundVector(at),normal,row.GetProperty("panels").GetArrayLength()>1?1.08f:.59f));
        }
    }
    bool ShutDoorBetween(Vector3 a,Vector3 b){
        foreach(var door in entrances){
            var start=a-door.Center;
            if(start.LengthSquared()>9||MathF.Abs(start.Y)>1.5f||door.Door.Int("Open")!=0)continue;
            float before=Vector3.Dot(start,door.Normal);
            float after=Vector3.Dot(b-door.Center,door.Normal);
            if(before*after>=0)continue;
            var crossing=start+(b-a)*(before/(before-after));
            if(crossing.X*crossing.X+crossing.Z*crossing.Z<=door.Width*door.Width)return true;
        }
        return false;
    }

    // Predict from the actual step the route controller just made. Only
    // ordinary walk frames participate. Timed scenes, stairs, sprints and
    // reaches into exact marks keep their own controllers.
    struct Stride {
        public Vector3 Forward;
        public float Speed,Rate,Turn,Risk;
        public readonly Vector3 Right=>new(Forward.Z,0,-Forward.X);
    }
    static void SampleStride(Resident p,float dt){
        var step=p.Position-p.FrameStart;
        if(dt<=0||MathF.Abs(step.Y)>.001f||step.LengthSquared()<1e-7f||
            p.Next>=p.Path.Count||Vector3.DistanceSquared(p.Path[p.Next],p.Position)<.15f)return;
        step.Y=0;
        float length=step.Length();
        if(length>.0001f)p.Stride=new Stride{Forward=step/length,Speed=length/dt,Rate=1};
    }
    // At a doorway let the person occupying the threshold go first. An
    // equal arrival uses student ID as a stable tie-breaker in either order.
    bool QueueAtDoor(Resident p,Resident q){
        var middle=(p.Position+q.Position)*.5f;
        foreach(var door in entrances){
            var d=middle-door.Center;
            if(d.LengthSquared()>3||MathF.Abs(d.Y)>1.45f)continue;
            float along=Vector3.Dot(d,door.Normal);
            if(MathF.Abs(along)>1.14f||d.X*d.X+d.Z*d.Z-along*along>door.Width*door.Width)continue;
            float priority=Vector3.DistanceSquared(p.Position,door.Center)-Vector3.DistanceSquared(q.Position,door.Center);
            var later=Math.Abs(priority)<.04f?(p.Id>q.Id?p:q):(priority>0?p:q);
            later.Stride.Rate=Math.Min(later.Stride.Rate,.28f);
            return true;
        }
        return false;
    }
    static void PlanPass(Resident p,Vector3 difference,float risk,float width,bool leftOnTie=false){
        ref var step=ref p.Stride;
        if(step.Speed<=0||step.Risk>=risk||Vector3.Dot(step.Forward,difference)<-.02f)return;
        var side=Vector3.Dot(step.Right,difference);
        // Aim for the nearer free lane. On an exactly head-on encounter
        // both favour their own right, so they separate without oscillating.
        step.Turn=(side>.045f||leftOnTie&&side>=-.045f?-1:1)*width;
        step.Risk=risk;
    }
    void Anticipate(Resident p,Resident q,Vector3 difference){
        ref var a=ref p.Stride;
        ref var b=ref q.Stride;
        if(a.Speed==0&&b.Speed==0||MathF.Abs(difference.Y)>.35f)return;
        difference.Y=0;
        if(a.Speed>0&&b.Speed>0&&p.Next+1<p.Path.Count&&q.Next+1<q.Path.Count){
            // Some routes funnel the whole group onto one corner before
            // turning into a lane. Leave room before reaching the turn.
            var join=p.Path[p.Next];
            if(Vector3.DistanceSquared(join,q.Path[q.Next])<.03f&&Vector3.DistanceSquared(join,p.Position)<2.6f){
                float lead=Vector3.Distance(p.Position,join)-Vector3.Distance(q.Position,join);
                if(MathF.Abs(lead)<.58f){
                    var later=MathF.Abs(lead)<.02f?(p.Id>q.Id?p:q):(lead>0?p:q);
                    later.Stride.Rate=Math.Min(later.Stride.Rate,.27f+MathF.Abs(lead));
                    return;
                }
            }
        }
        var velocity=a.Forward*a.Speed-b.Forward*b.Speed;
        float dot=Vector3.Dot(a.Forward,b.Forward);
        if(dot>.8f){
            float ahead=Vector3.Dot(a.Forward,difference);
            float side=Vector3.Dot(a.Right,difference);
            if(MathF.Abs(ahead)>=.65f||MathF.Abs(side)>.53f)return;
            if(MathF.Abs(side)>.12f||MathF.Abs(ahead)<.12f){
                PlanPass(p,difference,.6f,.26f,p.Id>q.Id);
                PlanPass(q,-difference,.6f,.26f,q.Id>p.Id);
            }else{
                var behind=ahead>0?p:q;
                behind.Stride.Rate=Math.Min(behind.Stride.Rate,Math.Clamp(2*MathF.Abs(ahead)-.3f,.28f,1));
            }
            return;
        }
        float relative=velocity.LengthSquared();
        if(relative<.01f)return;
        float seconds=Vector3.Dot(velocity,difference)/relative;
        if(seconds<0||seconds>.78f)return;
        var gap=difference-seconds*velocity;
        float miss=gap.LengthSquared();
        if(miss>.55f*.55f)return;
        float risk=(1-seconds)*(1-miss);
        if(dot<-.56f){
            PlanPass(p,difference,risk,.54f);
            PlanPass(q,-difference,risk,.54f);
        }else if(a.Speed==0||b.Speed==0){
            var walker=a.Speed>0?p:q;
            var other=a.Speed>0?q:p;
            bool changing=other.Pose==20&&other.Script.Int("ChangingShoes")!=0;
            if(!changing&&other.Pose is not (0 or 3 or 4)||other.Finished||other.Paused||
                Vector3.DistanceSquared(walker.Path[walker.Next],other.Position)<.22f)return;
            PlanPass(walker,other.Position-walker.Position,risk,.71f);
        }else if(seconds<.65f&&nav!.CanWalk(p.Position,q.Position,exact:true)){
            if(QueueAtDoor(p,q))return;
            float priority=Vector3.Dot(a.Forward+b.Forward,difference);
            var later=Math.Abs(priority)<.05f?(p.Id>q.Id?p:q):(priority>0?p:q);
            later.Stride.Rate=Math.Min(later.Stride.Rate,.32f);
        }
    }
    void SteerCrowd(){
        foreach(var p in order)if(p.Stride.Speed>0&&(p.Finished||p.Paused||p.Pose!=1||p.Next>=p.Path.Count))p.Stride=default;
        for(int i=0;i<order.Count;i++){
            var p=order[i];
            if(p.Finished)continue;
            for(int j=i+1;j<order.Count;j++){
                var q=order[j];
                var difference=q.Position-p.Position;
                if(difference.LengthSquared()<=1.66f*1.66f&&!q.Finished)
                    Anticipate(p,q,difference);
            }
        }
        foreach(var p in order){
            ref var step=ref p.Stride;
            if(step.Speed==0||step.Turn==0&&step.Rate==1)continue;
            // Change direction within the existing movement budget. Recheck
            // the whole segment after a sidestep, especially at a stair or wall.
            var move=(p.Position-p.FrameStart)*step.Rate;
            var offset=step.Right*step.Turn;
            var candidate=p.FrameStart+Vector3.Normalize(step.Forward+offset)*move.Length();
            if(KeepsPlayerClear(p,candidate)&&nav!.CanWalk(p.FrameStart,candidate,exact:true)&&nav.CanWalk(candidate,p.Path[p.Next],exact:true))
                p.Position=candidate;
        }
    }
}
