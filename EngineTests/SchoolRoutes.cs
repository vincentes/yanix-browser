using System.Numerics;

sealed partial class Player
{
    // Follow the installed schedules without clock changes interrupting a leg.
    // Use the actual spawn for the first segment, then the previous arrival.
    public void TestSchoolRoutes(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var graph=nav!;
        foreach(var p in order)
            EventRequire(graph.CanWalk(p.Position,p.Position),$"Student {p.Id} spawned in a blocked cell at {p.Position}.");
        if(args.Contains("flow")){CheckSchoolTraffic(args);return;}
        int legs=0,stairs=0,samples=0,nodes=0;
        var detours=args.Contains("avoid")?new HashSet<(Vector3,Vector3)>():null;
        float dt=args.Contains("slow")?.2f:args.Contains("fast")?1f/60:.05f;
        foreach(var p in order){
            float speed=args.Contains("run")?4f:p.Speed;
            EventRequire(speed>0,"Missing walking speed");
            foreach(var job in p.Plan.Skip(1)){
                // Pool laps run over water, outside the movement graph.
                var target=job.Patrol.FirstOrDefault()??job.Target;
                if(target==null||job.Pool)continue;
                p.Path=graph.Route(p.Position,At(target));
                p.Next=0;
                legs++;
                nodes+=p.Path.Count;
                EventRequire(p.Path.Count>0,$"Student {p.Id} could not reach {job.Place}.");
                if(MathF.Abs(p.Path[^1].Y-p.Position.Y)>2)stairs++;
                var from=p.Position;
                float distance=0;
                foreach(var waypoint in p.Path){
                    EventRequire(graph.CanWalk(from,waypoint,exact:true),$"Blocked segment {from} to {waypoint}");
                    float length=Vector3.Distance(from,waypoint);
                    if(length>=2.25f)detours?.Add((from,waypoint));
                    distance+=length;
                    from=waypoint;
                }
                double elapsed=0;
                while(p.Next<p.Path.Count){
                    var prior=p.Position;
                    float unused=WalkPath(p,dt,speed);
                    elapsed+=dt-unused;
                    samples++;
                    if(Vector3.Distance(prior,p.Position)>dt*speed+.0001f)
                        throw new Exception($"Student {p.Id} exceeded {speed} m/s going from {prior} to {p.Position}.");
                    if(!graph.CanWalk(p.Position,p.Position))
                        throw new Exception($"Student {p.Id} crossed a wall or left the floor at {p.Position}.");
                    if(elapsed*speed>distance+.05f)throw new Exception($"Stuck on the route to {job.Place}.");
                }
                EventRequire(p.Position==p.Path[^1]&&Math.Abs(elapsed*speed-distance)<.05f,
                    $"Student {p.Id} cut a corner on the route to {job.Place}.");
            }
        }
        EventRequire(legs>order.Count&&stairs>order.Count,"Missing cross-floor routes");
        Console.WriteLine($"Routes passed for {order.Count} people, {legs} legs, {stairs} floor changes, {nodes} nodes and {samples} movement samples.");
        if(detours!=null)CheckRouteAvoidance(detours,dt);
    }

    // Put the player on each long segment, then move them away. A student
    // can sidestep or wait but must still have a clear route to the corner.
    void CheckRouteAvoidance(HashSet<(Vector3,Vector3)> segments,float dt){
        var p=people[21];
        root["CanMove"]=1;
        float clearance=p.Script.Child("MyController").Num("radius")+root.Child("MyController").Num("radius");
        int ramps=0;
        foreach(var (start,end) in segments){
            var obstruction=start+Vector3.Normalize(end-start)*1.08f;
            ObservePlayer(obstruction.X,obstruction.Y,obstruction.Z,0,0,0,false,0,false,[]);
            p.Position=start;p.Path=[end];p.Next=0;p.Pose=1;
            if(MathF.Abs(start.Y-end.Y)>.3f)ramps++;
            float limit=Vector3.Distance(start,end)/p.Speed+5;
            for(int i=0;i*dt<limit&&p.Next==0;i++){
                if(i*dt>=3)observing=false;
                var prior=p.Position;
                WalkPath(p,dt,p.Speed);
                var offset=p.Position-obstruction;
                offset.Y=0;
                if(observing&&offset.Length()<clearance-.001f)
                    throw new Exception($"Detour overlapped the player at {obstruction}.");
                if(Vector3.Distance(prior,p.Position)>dt*p.Speed+.0001f||
                    !nav!.CanWalk(p.Position,p.Position)||!nav.CanWalk(p.Position,end,exact:true))
                    throw new Exception($"Invalid detour from {start} to {end} at {p.Position}.");
            }
            EventRequire(p.Next==1&&p.Position==end,"Student did not resume the blocked route.");
        }
        EventRequire(ramps>0&&segments.Count>ramps,"Missing stair or corridor detours.");
        Console.WriteLine($"Detours passed for {segments.Count} segments including {ramps} ramps.");
    }

    // Check concurrent travel, including locker changes, crowded corridors
    // and scripted events handing students back to their normal schedules.
    void CheckSchoolTraffic(string[] args){
        bool high=args.Contains("high");
        float dt=high?.05f:.2f;
        int frames=high?4400:4200;
        var prev=order.Select(p=>p.Position).ToArray();
        var idle=new float[order.Count];
        int steps=0,exits=0;
        if(args.Contains("player"))ObservePlayer(0,0,-35,0,0,0,false,0,false,[]);
        for(int i=0;i<frames;i++){
            Clock(high?1+i%2:6);
            AdvanceFrame(dt);
            for(int j=0;j<order.Count;j++){
                var p=order[j];
                var prior=prev[j];
                prev[j]=p.Position;
                if(p.Finished||p.Current.Pool||p.Paused||p.Pose is not (1 or 2)){
                    idle[j]=0;
                    continue;
                }
                float speed=Math.Max(p.Pose==2?2.8f:p.Speed,p.Script.Child("Pathfinding").Num("speed"));
                float travel=Vector3.Distance(prior,p.Position);
                if(travel>dt*speed+.0001f)
                    throw new Exception($"Student {p.Id} moved {travel} m in {dt} seconds at {speed} m/s on frame {i}.");
                idle[j]=travel<.0001f?idle[j]+dt:0;
                if(idle[j]>2)throw new Exception($"Student {p.Id} kept walking in place at {p.Position}.");
                steps++;
                if(nav!.CanWalk(p.Position,p.Position))continue;
                // A seated animation can finish inside a bench collider.
                // Only allow a continuous exit towards the first open node.
                if(p.Next==0&&p.Path.Count>0&&!nav.CanWalk(prior,prior)&&
                   Vector3.DistanceSquared(prior,p.Path[0])<1.21f&&
                   Vector3.DistanceSquared(p.Position,p.Path[0])<Vector3.DistanceSquared(prior,p.Path[0])){
                    exits++;
                    continue;
                }
                throw new Exception($"Student {p.Id} crossed a wall or left the floor from {prior} to {p.Position} at frame {i}.");
            }
        }
        EventRequire(steps>10000&&order.All(p=>p.Current.Place!="Locker"||p.Phase!=1),"Incomplete arrivals");
        Console.WriteLine($"Traffic passed for {order.Count} people over {steps} steps, {exits} returning from seated positions.");
    }
}
