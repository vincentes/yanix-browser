using System.Numerics;

sealed partial class Player
{
    const string CaseMotion="f02_carryDisposeA_00";
    readonly List<Resident> assignedStudents=[];

    void CheckAssignmentWall(Slot actor,float distance){
        var t=actor.Child("transform");
        var at=At(t);
        if(nav!=null&&!nav.CanWalk(at,at+Pos(Facing(Angle(t)))*distance))actor["TooCloseToWall"]=1;
    }

    void ResetIndirectActions(){
        assignedStudents.Clear();
        int previous=fuel;
        try{
            fuel=2000000;
            PrepareRobot(false);
            PrepareAssignment(false);
            PrepareAssignment(true);
        }finally{fuel=previous;}
    }

    void PrepareAssignment(bool fragile){
        string global=fragile?"FragileSlave":"StudentSlave";
        int id=I(Run("StudentGlobals","get_"+global,null));
        if(id<=1)return;
        if(!people.TryGetValue(id,out var p)||p.Finished){
            Run("StudentGlobals","set_"+global,null,0);
            return;
        }
        var s=p.Script;
        s["Slave"]=1;s["FragileSlave"]=I(fragile);
        if(!fragile)manager["MindBrokenSlave"]=s;
        else PrepareAssignedProp();
        var spot=manager.Child(fragile?"FragileSlaveSpot":"SlaveSpot");
        p.Position=At(spot);p.Yaw=Angle(spot);
        p.Transform["position"]=Values(p.Position);p.Transform["rotation"]=Rotation(p.Yaw);
        foreach(var key in new[]{"PoolStairs","NEStairs","NWStairs","SEStairs","SWStairs"})
            s[key]=manager.Child(key);
        s.Child("HipCollider").Child("transform");
        s.Child("Broken").Child("Subtitle");
        s.Child("Broken")["HairPhysics"]=new object?[]{new Slot(),new Slot()};
        ContactBlock("StudentScript","Start",s,0x3cc4,0x3d79);
        Run("StudentScript","GetDestinations",s);
        p.Plan=Schedule(s);
        SetPhase(p,2);
        p.Arrived=true;p.Pose=20;
        s["IndirectMotion"]=1;
        var anim=s.Child("CharacterAnimation");
        string prefix=s.Int("Male")==0?"f02_":"";
        anim.Child(prefix+"brokenStandUp_00")["length"]=5.733334f;
        anim.Child(prefix+"murderSuicide_00")["length"]=36.666667f;
        anim.Child(prefix+"brokenAttackFailA_00")["length"]=10f;
        anim.Child(prefix+"suicide_00")["length"]=11.9f;
        anim["clip"]=s.Read("BrokenSitAnim");
        assignedStudents.Add(p);
    }

    void PrepareAssignedProp(){
        // This prop starts attached to the scheduled student, so PrepareItems
        // deliberately leaves it out of the floor pickup set.
        var w=manager.Child("FragileWeapon");
        var go=w.Child("m_GameObject");
        var t=Node(0,172708);
        w["Yandere"]=root;
        w["AssignmentOwner"]=I(Run("StudentGlobals","get_FragileSlave",null));
        w["transform"]=go["transform"]=t;
        w["gameObject"]=t["gameObject"]=go;
        go["active"]=1;
        w.Child("MyAudio");
        w.Child("MyRigidbody")["isKinematic"]=1;
        PreparePrompt(w.Child("Prompt"))["Yandere"]=root;
        ContactBlock("WeaponScript","Start",w,0x0234,0x026b);
    }

    bool CanStore(Slot rag){
        if(tranqCase==null||tranqCase.Int("enabled")==0||tranqCase.Int("Occupied")!=0||tranqCase.Int("Animate")!=0||
            root.Int("Dragging")==0||rag.Int("Tranquil")==0||rag.Int("Dragged")==0||rag.Int("Dumped")!=0)return false;
        var here=At(root.Child("transform"));
        var at=At(tranqCase.Child("transform"));
        return here.X>at.X&&Vector3.DistanceSquared(here,at)<1;
    }

    bool CanAssign(Resident p)=>!p.Finished&&p.Script.Int("Slave")!=0&&p.Script.Int("FragileSlave")==0&&
        p.Script.Int("Hunting")==0&&p.Script.Int("Suicide")==0&&p.Script.Int("IndirectMotion")==1&&
        Equipped is Slot weapon&&weapon.Int("Concealable")!=0&&weapon.Int("Type")==1&&weapon.Int("Broken")==0;

    void CollectIndirectActions(List<CampusAction> options){
        if(root.Int("CanMove")==0||root.Int("Chased")!=0||root.Int("Chasers")!=0||phone.Int("Show")!=0)return;
        if(RobotReady)options.Add(new("AssignRobot",RobotSite,0,schoolRobot!.Position,"Program robot"));
        if(HeldStudent is {} rag&&CanStore(rag))
            options.Add(new("StoreCaptive",276584,rag.Int("StudentID"),At(tranqCase!.Child("transform")),"Place in case",1f));
        foreach(var p in assignedStudents)
            if(CanAssign(p))options.Add(new("AssignTarget",0,p.Id,p.Position,"Give weapon"));
    }

    bool UseIndirectAction(CampusAction action){
        if(action.Key=="AssignRobot")return UseRobot();
        if(action.Key=="StoreCaptive"&&HeldStudent is {} rag&&rag.Int("StudentID")==action.Target&&CanStore(rag)){
            PrepareCaseRagdoll(rag);
            root["TranqCase"]=tranqCase;
            tranqCase!["Ragdoll"]=rag;
            Press(tranqCase,"TranqCaseScript",0);
            return root.Int("TranquilHiding")!=0&&tranqCase.Int("VictimID")==action.Target;
        }
        if(action.Key=="AssignTarget"&&people.TryGetValue(action.Target,out var p)&&CanAssign(p)){
            StartDirectory();
            if(started.Add("StudentInfoMenuScript"))Run("StudentInfoMenuScript","Start",directory);
            ContactBlock("StudentScript","UpdateTalkInput",p.Script,0x10d9,0x122f);
            PhoneFrame("");
            p.Script["SelectingAssignment"]=1;
            return directory.Int("Targeting")!=0&&phone.Int("Show")!=0;
        }
        return false;
    }

    void StepCasePlacement(float dt){
        if(tranqCase?.Read("Ragdoll") is not Slot rag)return;
        var action=root.Child("CharacterAnimation").Child(CaseMotion);
        if(root.Num("DumpTimer")>1)action["time"]=action.Num("time")+dt;
        else if(root.Num("DumpTimer")==0)action["time"]=0f;
        var input=handlingInput;
        try{
            handlingInput=true;
            PlayerAction("TranquilHiding");
            playerPosition=At(root.Child("transform"));
            playerYaw=Angle(root.Child("transform"));
            if(rag.Int("Dumped")!=0){
                var reply=rag.Child("CharacterAnimation").Child(BodyClip(rag,"DumpedAnim")!);
                reply["time"]=action.Num("time");
                ContactBlock("RagdollScript","Update",rag,0x1441,0x17ad);
            }
            if(root.Int("TranquilHiding")!=0)SetCampusPose(CaseMotion,action.Num("time"));
            else{rag["Hidden"]=1;campusRevision++;}
        }finally{handlingInput=input;}
    }

    void CloseAssignmentPicker(){
        if(schoolRobot!=null)directory["RobotTargeting"]=0;
        foreach(var p in assignedStudents){
            var s=p.Script;
            if(!s.Remove("SelectingAssignment"))continue;
            if(root.Read("TargetStudent")==s){
                root["TargetStudent"]=null;
                root["Interaction"]=0;
            }
            directory["Targeting"]=0;
            if(s.Read("MyWeapon") is Slot weapon){
                weapon["AssignmentOwner"]=p.Id;
                campusRevision++;
            }
        }
    }

    void StepAssignment(Resident p,float dt){
        var s=p.Script;
        if(p.Finished||s.Int("IndirectMotion")==0)return;
        var anim=s.Child("CharacterAnimation");
        StepClip(anim,dt);
        if(s.Int("Hunting")==0&&s.Int("Suicide")==0){
            ContactBlock("StudentScript","UpdateRoutine",s,0x4df5,0xe8cd);
            return;
        }
        var target=s.Read("HuntTarget") as Slot;
        var q=target==null?null:people.GetValueOrDefault(target.Int("StudentID"));
        if(q!=null){
            if(target!.Int("IndirectMotion")==2)StepClip(target.Child("CharacterAnimation"),dt);
            s["DistanceToDestination"]=Vector3.Distance(p.Position,q.Position);
        }
        var tool=s.Read("MyWeapon") as Slot;
        if(tool!=null){
            if(tool.Read("AssignmentOwner")==null){tool["AssignmentOwner"]=p.Id;campusRevision++;}
            var right=new Vector3(MathF.Cos(p.Yaw),0,-MathF.Sin(p.Yaw));
            tool.Child("transform")["position"]=Values(p.Position+right*.27f+Vector3.UnitY);
        }
        ContactBlock("StudentScript","UpdateRoutine",s,0x16a24,0x18c9a);
        if(tool!=null&&s.Read("MyWeapon")==null){
            tool.Remove("AssignmentOwner");
            var t=tool.Child("transform");
            var landing=DropLanding(p.Position,At(t)-p.Position-Vector3.UnitY);
            t["position"]=Values(landing+Vector3.UnitY*.08f);
            t["rotation"]=Rotation(p.Yaw);
            if(tool==manager.Read("FragileWeapon")){
                tool["AssignmentDropped"]=1;
                BindAssignedPickup(tool);
            }
            campusRevision++;
        }
        if(q!=null&&target!=null&&p!=q){
            if(s.Int("AttackWillFail")!=0&&s.Int("Hunting")==0&&target.Int("IndirectMotion")==2){
                target["Hunter"]=null;
                target["IndirectMotion"]=target["Hunted"]=0;
                ResumeStudent(q);
            }else if(target.Read("Hunter")==s&&!q.Finished){
                target["IndirectMotion"]=2;
                q.Pose=20;
                q.Position=At(q.Transform);q.Yaw=Angle(q.Transform);
            }else if(s.Int("Hunting")!=0&&s.Child("Pathfinding").Int("canMove")!=0){
                SteerFavor(p,q.Position,dt,.7f,p.Speed);
                p.Transform["position"]=Values(p.Position);p.Transform["rotation"]=Rotation(p.Yaw);
            }
            if(target.Int("DeathType")==8&&!q.Finished)FinishCampusIncident(q.Id,8,target.Int("DeathCause"),target.Child("CharacterAnimation").Read("clip") as string);
        }
        p.Position=At(p.Transform);p.Yaw=Angle(p.Transform);p.Pose=20;
        if(s.Int("DeathType")==8&&!p.Finished)FinishCampusIncident(p.Id,8,s.Int("DeathCause"),anim.Read("clip") as string);
    }

    void StepIndirectActions(float dt){
        if(root.Int("TranquilHiding")!=0)StepCasePlacement(dt);
        if(assignedStudents.Count==0&&schoolRobot==null)return;
        var previous=inSchoolEvent;
        try{
            inSchoolEvent=true;
            StepRobot(dt);
            foreach(var p in assignedStudents)StepAssignment(p,dt);
        }finally{inSchoolEvent=previous;}
    }

    void BindAssignedPickup(Slot tool){
        props[280163]=new Prop(280163,"WeaponScript",tool.Read("Name") as string??"Knife",172708,tool);
    }
    string? SaveIndirectActions()=>root.Int("TranquilHiding")!=0?CaseMotion:null;
    void RestoreIndirectActions(string? saved){
        PrepareRobot(true);
        assignedStudents.Clear();
        foreach(var p in order)if(p.Script.Int("IndirectMotion")==1)assignedStudents.Add(p);
        if(manager.Read("FragileWeapon") is Slot tool&&tool.Int("AssignmentDropped")!=0)BindAssignedPickup(tool);
        if(saved==CaseMotion&&root.Int("TranquilHiding")!=0)
            SetCampusPose(CaseMotion,root.Child("CharacterAnimation").Child(CaseMotion).Num("time"));
    }
}
