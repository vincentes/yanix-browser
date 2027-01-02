using System.Numerics;

sealed partial class Player
{
    int groundObserver;
    readonly List<Prop> classroomTools=[];
    // The routine can reserve, pick up, drop or return a prop between user
    // inputs. Send the changed transforms without driving the inventory menu.
    readonly Dictionary<int,(bool active,bool ground,int holder,int slot,Vector3 at)> toolState=[];
    static int ToolHolder(Slot item){
        if(item.Int("AssignmentOwner")>0)return item.Int("AssignmentOwner");
        if(item.Read("Returner") is Slot student&&student.Read("RightHand") is Slot hand&&
           item.Child("transform").Read("parent")==hand)return student.Int("StudentID");
        return 0;
    }
    // A reserved prop may still be lying on the floor. Once the pickup
    // animation parents it to RightHand, use the student's current position
    // for the source Drop() distance checks and the settled world pose.
    void PlaceReturningTool(Slot student){
        if(student.Read("BloodPool") is not Slot tr||tr.Read("WeaponScript") is not Slot tool||
            ToolHolder(tool)!=student.Int("StudentID")||!people.TryGetValue(student.Int("StudentID"),out var p))return;
        var right=new Vector3(MathF.Cos(p.Yaw),0,-MathF.Sin(p.Yaw));
        var floor=DropLanding(p.Position,right*.27f);
        tr["position"]=Values(floor+Vector3.UnitY*.08f);
    }

    List<object>? GroundChanges(){
        List<object>? updated=null;
        var slots=root.ArrayOf("Weapon");
        foreach(var p in classroomTools){
            var tool=p.Script;
            bool active=OnFloor(p),ground=Detectable(p);
            int holder=ToolHolder(tool),slot=Array.IndexOf(slots,tool);
            var at=At(tool.Child("transform"));
            var next=(active,ground,holder,slot,at);
            if(toolState.TryGetValue(p.Key,out var old)&&old==next)continue;
            toolState[p.Key]=next;
            (updated??=[]).Add(new{id=p.Key,active,ground,holder,slot,at=Coordinates(at)});
        }
        return updated;
    }
    void PrepareGroundItems(){
        toolState.Clear();
        classroomTools.Clear();
        var wm=root.Child("WeaponManager");
        var weapons=wm.ArrayOf("Weapons");
        foreach(var q in props.Values){
            if(q.Type!="WeaponScript")continue;
            var item=q.Script;
            int index=Array.IndexOf(weapons,item);
            if(index<0)continue;
            classroomTools.Add(q);
            item["GlobalID"]=index;
            var tr=item.Child("transform");
            tr["WeaponScript"]=item;
            tr["transform"]=tr;
            var game=item.Child("gameObject");
            game["groundItem"]=q.Key;
            game["WeaponScript"]=item;
            var collider=item.Child("MyCollider");
            collider["gameObject"]=game;
            collider["transform"]=tr;
            if(item.Int("BroughtFromHome")==0){
                var origin=item.Child("Origin");
                origin["position"]=item.Read("StartingPosition");
                origin["rotation"]=tr.Read("rotation");
                origin["transform"]=origin;
            }
        }
    }
    bool Detectable(Prop q){
        var item=q.Script;
        return (item.Int("Misplaced")!=0||item.Child("Blood").Int("enabled")!=0)&&
            item.Int("enabled")!=0&&item.Read("Returner")==null&&item.Child("transform").Read("parent")==null&&OnFloor(q);
    }
    bool CanSeeTool(Resident p,int key){
        if(!props.TryGetValue(key,out var q)||!Detectable(q)||blockedEyes.Contains(256*key+p.Id)||
            p.Finished||p.Script.Int("Blind")!=0||p.Script.Int("TemporarilyBlind")!=0)return false;
        var to=At(q.Script.Child("transform"))-p.Position;
        var facing=EyeForward(p,out var height);
        to.Y-=height;
        float range=p.Script.Num("VisionDistance");
        return to.LengthSquared()<=range*range&&Vector3.Dot(facing,to)>=0;
    }
    void InspectGround(float dt){
        groundObserver=0;
        if(manager.Int("GameOverIminent")!=0)return;
        var tools=root.Child("WeaponManager");
        if(tools.Int("MisplacedWeapons")<=0&&police.Int("BloodyWeapons")<=0&&
            police.Child("BloodParent").Read("children") is not object?[] {Length:>0}&&
            police.Child("LimbParent").Read("children") is not object?[] {Length:>0})return;
        int old=fuel;
        fuel=300000;
        try{
            // StudentManager.Update schedules one inspection per frame and
            // refreshes the shared collider list when the cursor wraps.
            ContactBlock("StudentManagerScript","Update",manager,0x2486,0x2541);
            groundObserver=manager.Int("CurrentID");
            foreach(var q in classroomTools){
                float seconds=q.Script.Num("NoticeTimer");
                if(seconds>0)q.Script["NoticeTimer"]=MathF.Max(0,seconds-dt);
            }
        }finally{fuel=old;}
    }
    static bool Examining(Slot s)=>s.Int("InvestigatingBloodPool")!=0||s.Int("ReturningMisplacedWeapon")!=0;
    void InvestigateGround(Resident p,float dt){
        var s=p.Script;
        if(s.Read("CurrentDestination") is Slot dest)s["DistanceToDestination"]=Vector3.Distance(p.Position,At(dest));
        ContactBlock("StudentScript","UpdateRoutine",s,0x1b658,0x1c31c);
        if(!Examining(s)||s.Int("Fleeing")!=0)return;
        var path=s.Child("Pathfinding");
        if(path.Int("canMove")==0||path.Read("target") is not Slot goal)return;
        var end=At(goal);
        if(s.Read("ReactionGoal")!=goal||p.Path.Count==0){
            s["ReactionGoal"]=goal;
            p.Path=nav!.Route(p.Position,end);p.Next=0;
        }
        WalkPath(p,dt,Math.Max(.2f,path.Num("speed")));
        p.Transform["position"]=Values(p.Position);
        p.Transform["rotation"]=Rotation(p.Yaw);
    }
}

