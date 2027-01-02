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

    const int CarryBox=277078;
    const string BoxScript="CarryableCardboardBoxScript";
    Slot? FrameBox=>devicePickups.TryGetValue(CarryBox,out var part)?part.Script.Read(BoxScript) as Slot:null;

    bool BoxClosed=>FrameBox?.Int("Closed")==1;
    int BoxedTool=>FrameBox?.Read("MyCutter") is Slot tool&&Equals(tool.Read("AssignmentOwner"),0)
        ?props.Values.FirstOrDefault(p=>p.Script==tool)?.Key??0:0;
    void BoxOwner(Slot tool,int? owner){
        if(Equals(tool.Read("AssignmentOwner"),owner))return;
        tool["AssignmentOwner"]=owner;
        campusRevision++;
        changedProp=true;
    }

    void BindBox(Slot pickup){
        pickup["enabled"]=0;
        var box=Node(0,277079);
        if(box.Read("PickUp")!=pickup)return;
        var go=pickup.Child("gameObject");
        box["Prompt"]=pickup.Child("Prompt");
        box["gameObject"]=go;
        box["transform"]=pickup.Child("transform");
        box["enabled"]=I(inventory.Int("MaskingTape")!=0);
        box["Collider"]=pickup.Child("MyCollider");
        box.Child("Prompt")["enabled"]=box.Int("enabled");
        go[BoxScript]=pickup[BoxScript]=box;
    }
    void BoxActions(List<CampusAction> options){
        if(FrameBox is not {} box||box.Int("enabled")==0||HeldStudent!=null||root.Int("Attacking")!=0)return;
        var pickup=box.Child("PickUp");
        var held=root.Read("PickUp");
        var at=At(pickup.Child("transform"));
        if(held==pickup){
            if(pickup.Read("StuckBoxCutter")==null)return;
            foreach(var p in order){
                if(p.Id is <=1 or >=90||p.Script.Int("IndirectMotion")!=0||TalkHidden(p)||HearingBusy(p)||ReactionBusy(p))continue;
                options.Add(new("AskBoxHelp",CarryBox,p.Id,p.Position,"Ask for help",Hold:0));
            }
        }else if(held==null&&box.Child("Prompt").Int("enabled")!=0){
            if(box.Int("Closed")==0)options.Add(new("CloseBox",CarryBox,0,at,"Close box",1.25f));
            else if(box.Read("MyCutter")==null&&Equipped is Slot tool&&tool.Int("WeaponID")==5&&tool.Child("Blood").Int("enabled")==0)
                options.Add(new("InsertCutter",CarryBox,0,at,"Insert box cutter",1.25f));
        }
    }
    bool UseBox(CampusAction action){
        if(FrameBox is not {} box)return false;
        List<CampusAction> options=[];
        BoxActions(options);
        if(!options.Contains(action))return false;
        if(action.Key=="AskBoxHelp"){
            var actor=people[action.Target].Script;
            actor["CanGiveHelp"]=1;
            try{
                if(!CanOpenConversation(people[action.Target],enter:true))return false;
            }finally{actor["CanGiveHelp"]=0;}
            if(root.Int("Interaction")!=DialogueConstant("YandereInteractionType","AskingForHelp")){
                if(root.Read("TargetStudent")==actor)FinishBoxReply(actor);
                return false;
            }
            root.Child("ShoulderCamera")["Repositioning"]=1;
            root["BoxHelper"]=actor;
            actor["IndirectMotion"]=4;
            var anim=actor.Child("CharacterAnimation");
            var clip=(string)actor["PullBoxCutterAnim"]!;
            anim.Child(clip)["length"]=3f;
            anim.Child(clip)["time"]=0f;
            SetCampusPose("f02_idleShort_00",0);
            return true;
        }
        Press(box,BoxScript,0);
        ((Slot)box.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=1f;
        if(action.Key=="CloseBox"){
            PlaceDevice(devicePickups[CarryBox]);
            return BoxClosed;
        }
        if(box.Read("MyCutter") is not Slot inserted)return false;
        BoxOwner(inserted,0);
        return inserted.Int("InBox")!=0;
    }

    void FinishBoxReply(Slot actor){
        if(root.Read("TargetStudent")==actor)Run("DialogueWheelScript","End",wheel);
        actor["IndirectMotion"]=0;actor["CanGiveHelp"]=0;
        root["BoxHelper"]=null;
        root["Interaction"]=0;
        CloseConversation(actor);
        root["CanMove"]=1;
        root.Child("ShoulderCamera")["Repositioning"]=0;
        changedProp=true;
    }

    void StepBox(float dt){
        if(FrameBox is not {} box||box.Read("MyCutter") is not Slot tool)return;
        if(root.Read("BoxHelper") is Slot actor&&people.TryGetValue(actor.Int("StudentID"),out var p)){
            var anim=actor.Child("CharacterAnimation");
            StepClip(anim,dt);
            if(root.Int("Interaction")!=0){
                playerSpeaking=true;
                try{Run("YandereScript","UpdateTalking",root);}
                finally{playerSpeaking=false;}
            }
            if(actor.Int("Interaction")!=0)Run("TalkingScript","Update",actor.Child("Talk"));
            if(root.Read("TargetStudent")==actor){
                var t=actor.Child("transform");
                p.Position=At(t);p.Yaw=Angle(t);p.Pose=20;
                SetCampusPose("f02_idleShort_00",5f-root.Num("TalkTimer"));
            }else FinishBoxReply(actor);
        }
        // The stock dialogue owns the transfer times. The floor-item UI
        // reserves owner 0 for a boxed item, the actor ID for a hand-held
        // item, and null for an item available to the normal pickup prompt.
        var tr=tool.Child("transform");
        var parent=tr.Read("parent");
        if(root.Read("BoxHelper") is Slot helper&&parent==helper.Read("RightHand")){
            BoxOwner(tool,helper.Int("StudentID"));
        }else if(parent==box.Read("transform")){
            var carried=root.Read("PickUp")==box.Read("PickUp");
            BoxOwner(tool,carried||tool.Int("InBox")!=0?0:null);
            tr["position"]=Values(At(box.Child("transform"))+Vector3.UnitY*tr.Child("localPosition").Num("y"));
        }else{
            Run(BoxScript,"Update",box);
            BoxOwner(tool,null);
        }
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
        BoxActions(options);
        if(RobotReady)options.Add(new("AssignRobot",RobotSite,0,schoolRobot!.Position,"Program robot"));
        if(HeldStudent is {} rag&&CanStore(rag))
            options.Add(new("StoreCaptive",276584,rag.Int("StudentID"),At(tranqCase!.Child("transform")),"Place in case",1f));
        foreach(var p in assignedStudents)
            if(CanAssign(p))options.Add(new("AssignTarget",0,p.Id,p.Position,"Give weapon"));
    }

    bool UseIndirectAction(CampusAction action){
        if(action.Site==CarryBox)return UseBox(action);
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
        StepBox(dt);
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
        // Earlier saves only bound the masking tape's stub prompt.
        if(FrameBox is Slot oldBox&&oldBox.Read("Prompt")!=oldBox.Child("PickUp").Read("Prompt")){
            var part=devicePickups[CarryBox];
            var pickup=part.Script;
            var prompt=PreparePrompt(pickup.Child("Prompt"));
            var t=Node(0,part.Tid);
            prompt["Yandere"]=root;
            BindCleanupPickup(pickup,pickup.Child("m_GameObject"),t,prompt,Angle(t),part.Name);
            BindBox(pickup);
        }
        if(root.Read("BoxHelper")!=null){
            root["CanMove"]=0;
            root.Child("ShoulderCamera")["Repositioning"]=1;
            SetCampusPose("f02_idleShort_00",5f-root.Num("TalkTimer"));
        }
        PrepareRobot(true);
        assignedStudents.Clear();
        foreach(var p in order)if(p.Script.Int("IndirectMotion")==1)assignedStudents.Add(p);
        if(manager.Read("FragileWeapon") is Slot tool&&tool.Int("AssignmentDropped")!=0)BindAssignedPickup(tool);
        if(saved==CaseMotion&&root.Int("TranquilHiding")!=0)
            SetCampusPose(CaseMotion,root.Child("CharacterAnimation").Child(CaseMotion).Num("time"));
    }
}
