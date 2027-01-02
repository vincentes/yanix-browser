using System.Numerics;

sealed partial class Player
{
    const int SchoolGate=278355;
    const string GateTrip="trip_00";
    static readonly Vector3 gateButton=new(-10,1.25f,-49.676f);
    Slot GateController=>manager.Child("Gate");
    bool GateMoving{
        get{
            var g=GateController;
            float x=g.Child("RightGate").Child("localPosition").Num("x");
            return x!=(g.Int("Closed")!=0?2.325f:7f);
        }
    }
    bool NeedsGateSteps=>GateMoving||GateController.Int("Arrival")==2||GateController.Int("StaffRoute")!=0||
        GateController.Int("ManuallyAdjusted")==0&&GateController.Int("Closed")!=I(schoolClock.Num("PresentTime") is >480 and <930)||
        GateController.Int("Arrival")==1&&schoolClock.Num("HourTime")>7.9f;

    // Clock jumps end at minute boundaries. Only the part strictly after
    // 07:54 belongs to the late student's route.
    void PrepareGateJump(float elapsed){
        var g=GateController;
        if(g.Int("Arrival")!=1||schoolClock.Num("HourTime")<=7.9f)return;
        float age=(schoolClock.Num("PresentTime")-474f)*60/Math.Max(.001f,schoolClock.Num("TimeSpeed"));
        g["ArrivalDelay"]=Math.Max(0,elapsed-age);
    }

    void PrepareGate(){
        var g=GateController;
        if(g.Int("GateReady")!=0)return;
        var prompt=PreparePrompt(g.Child("Prompt"));
        prompt["Yandere"]=root;prompt["enabled"]=1;
        prompt.Child("transform")["position"]=Values(gateButton);
        g["Clock"]=schoolClock;g["StudentManager"]=manager;
        g.Child("RightGate")["localPosition"]=Vec(7,0,.4f);
        g.Child("LeftGate")["localPosition"]=Vec(-7,0,.4f);
        g.Child("EmergencyDoor")["enabled"]=1;
        g["GateReady"]=1;
        ShowGate();
        if(manager.Int("Eighties")!=0){schoolClock["LateStudent"]=0;return;}
        if(schoolClock.Int("LateStudent")==0||schoolClock.Num("HourTime")>7.9f||!people.TryGetValue(7,out var p)||p.Finished)return;
        var saved=fuel;
        try{
            fuel=200000;
            var s=p.Script;
            ContactBlock("StudentScript","Start",s,0x0ca5,0x0ce6);
            ContactBlock("StudentScript","Start",s,0x0cf1,0x0d26);
            if(s.Child("gameObject").Int("active")==0){
                p.Pose=-1;
                p.Finished=true;
                g["Arrival"]=1;
            }
        }finally{fuel=saved;}
    }

    void ShowGate(){
        var g=GateController;
        SetCampusProp(140943,new(g.Child("RightGate").Child("localPosition").Num("x"),0,-49.6f),-MathF.PI);
        SetCampusProp(165701,new(g.Child("LeftGate").Child("localPosition").Num("x"),0,-49.6f),-MathF.PI);
    }

    void CollectGateAction(List<CampusAction> options){
        var g=GateController;
        if(g.Child("Prompt").Int("enabled")==0)return;
        bool closed=g.Int("Closed")!=0;
        options.Add(new(closed?"GateOpen":"GateClose",SchoolGate,0,gateButton,closed?"Open school gate":"Close school gate",1.6f,.35f));
    }

    bool UseGateAction(CampusAction action){
        var g=GateController;
        Press(g,"GateScript",0);
        ShowGate();
        return g.Int("ManuallyAdjusted")!=0&&g.Int("Closed")==I(action.Key=="GateClose");
    }

    void AttendClassFromGate(){
        var g=GateController;
        int arrival=g.Int("Arrival");
        if(arrival==0||!people.TryGetValue(7,out var p))return;
        // AttendClass normally activates the late student before seating
        // everyone. This jump can also interrupt the arrival animation.
        if(arrival==1){
            Run("ClockScript","ActivateLateStudent",schoolClock);
            if(p.Script.Int("Hurry")!=0)p.Finished=false;
        }
        g["Arrival"]=0;
        p.Script["ContextMotion"]=p.Script["Tripping"]=p.Script["Blind"]=0;
        p.Script["Routine"]=1;
    }

    void ActivateGateArrival(){
        var p=people[7];var s=p.Script;
        GateController["Arrival"]=0;
        Run("ClockScript","ActivateLateStudent",schoolClock);
        if(s.Int("Hurry")==0||s.Int("DeathType")!=0)return;
        p.Finished=false;
        p.Plan=Schedule(s);
        var spawn=At(p.Transform);
        var start=nav!.Nearest(spawn);
        if(start>=0)p.Position=nav.Point(start);
        SetPhase(p,1);
        if(schoolClock.Num("HourTime")>=8||s.Int("MustTrip")==0)return;
        GateController["Arrival"]=2;
        s["ContextMotion"]=1;
        s.Child("BountyCollider").Child("transform");
        s.Child("BountyCollider").Child("BoxCollider");
        s.Child("CharacterAnimation").Child(GateTrip)["length"]=6.3f;
        EnsureStudentEliminationFields(s);
    }

    void TickGateArrival(float dt){
        var g=GateController;
        var p=people[7];var s=p.Script;
        if(p.Finished||s.Int("DeathType")!=0||s.Int("Dying")!=0){
            g["Arrival"]=0;s["ContextMotion"]=0;return;
        }
        var anim=s.Child("CharacterAnimation");
        if(s.Int("Tripping")==0){
            WalkPath(p,dt,4);
            EventParticipant(p,0);
            var run=(string)s["RunAnim"]!;
            anim["clip"]=run;
            anim.Child(run)["time"]=anim.Child(run).Num("time")+dt;
            // The original approach decides when this student trips.
            ContactBlock("StudentScript","UpdateRoutine",s,0x0302,0x0436);
            if(s.Int("Tripping")==0&&p.Next<p.Path.Count)return;
        }
        if(s.Int("Tripping")!=0){
            var motion=anim.Child(GateTrip);
            motion["time"]=motion.Num("time")+dt;
            bool previous=inSchoolEvent;
            try{
                inSchoolEvent=true;
                EventParticipant(p,0);
                ContactBlock("StudentScript","UpdateRoutine",s,0x1a712,0x1a870);
                p.Position=At(p.Transform);
            }finally{inSchoolEvent=previous;}
            if(s.Int("DeathType")==10){
                g["Arrival"]=0;
                FinishCampusIncident(7,10,fallMotion:GateTrip);
                return;
            }
            if(s.Int("Tripping")!=0)return;
        }
        g["Arrival"]=0;s["ContextMotion"]=0;
        Destination(p);
    }

    void GateStaffRoute(Slot g){
        if(!people.TryGetValue(97,out var p)||p.Finished||p.Script.Int("Routine")==0){
            g["StaffRoute"]=0;
            return;
        }
        bool checking=p.Script.Read("CurrentDestination")==g.Child("Prompt").Read("transform");
        if(I(checking)==g.Int("StaffRoute"))return;
        g["StaffRoute"]=I(checking);
        if(!checking){Destination(p);return;}
        p.Path=nav!.Route(p.Position,gateButton);
        p.Next=0;p.Wait=0;p.Arrived=false;
    }

    void StepGate(float dt){
        var g=GateController;
        if(!NeedsGateSteps&&g.Child("Prompt").Int("enabled")!=0&&
            (!people.TryGetValue(97,out var staff)||staff.Current.Code!=0||
             g.Int("ManuallyAdjusted")==0&&Vector3.DistanceSquared(staff.Position,gateButton)>=1.96f))return;
        float before=delta;
        try{
            // Crushing is true for only a few frames at the end of travel.
            // Bound the closing steps even when time is accelerated.
            for(float left=dt;left>.00001f;){
                float step=GateMoving?Math.Min(left,1f/60f):left;
                delta=step;
                Run("GateScript","Update",g);
                GateStaffRoute(g);
                if(g.Int("Arrival")==1&&schoolClock.Num("HourTime")>7.9f){
                    float delay=g.Num("ArrivalDelay");
                    g["ArrivalDelay"]=Math.Max(0,delay-step);
                    if(delay<step){
                        ActivateGateArrival();
                        delta=step-delay;
                    }
                }
                if(g.Int("Arrival")==2)TickGateArrival(delta);
                left-=step;
            }
            ShowGate();
        }finally{delta=before;}
    }
}
