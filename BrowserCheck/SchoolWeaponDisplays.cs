using System.Numerics;

sealed partial class Player
{
    readonly Dictionary<int,Prop> weaponDisplays=[];
    const string GlassLow="f02_breakGlassLow_00";
    const int GarroteDelivery=276545;
    // DropsScript indices 5..8 have the same ID and pickup controller as
    // these inactive bottles in the school scene.
    static readonly int[] MealDeliveries=[277476,276962,279082,282011];
    static int DeliveryItem(int order)=>order switch{
        >=5 and <=8=>MealDeliveries[order-5],15=>GarroteDelivery,_=>0
    };

    void ResetWeaponCases(){
        weaponDisplays.Clear();
        foreach(var row in data.GetProperty("data").GetProperty("SchoolScene").EnumerateObject()){
            if(row.Value.GetProperty("type").GetString()!="BugListScript")continue;
            var list=Node(0,int.Parse(row.Name));
            if(list.Int("Week")==manager.Int("Week"))continue;
            foreach(var entry in list.ArrayOf("Bugs").OfType<Slot>())
                entry.Child("gameObject")["active"]=0;
        }
        foreach(var bug in infoBugs.Values){
            fuel=100000;
            Run("BugScript","Start",bug.Script);
        }
        if(!SchoolData.TryGetProperty("handling",out var spec)||!spec.TryGetProperty("interactions",out var table))return;
        var rooms=data.GetProperty("locations").GetProperty("SchoolScene");
        foreach(var row in table.EnumerateObject()){
            if(!rooms.TryGetProperty(row.Name,out var place)||!place.GetProperty("active").GetBoolean()||
               place.GetProperty("type").GetString()!="DisplayCaseScript")continue;
            int id=int.Parse(row.Name);
            long tid=place.GetProperty("tid").GetInt64();
            var s=Node(0,id);
            var door=Node(0,tid);
            s["transform"]=s["Door"]=door;
            s["gameObject"]=s.Read("m_GameObject")??new Slot();
            s.Child("gameObject")["active"]=s["enabled"]=1;
            var at=place.GetProperty("at");
            door["position"]=Values(SoundVector(at));
            door["rotation"]=Rotation(at[3].GetSingle());
            var fixture=spec.GetProperty("fixtures").GetProperty(tid.ToString());
            door["localPosition"]=Values(SoundVector(fixture.GetProperty("position")));
            var point=row.Value.GetProperty("BreakSpot");
            var spot=s.Child("BreakSpot");
            spot["position"]=Values(SoundVector(point));
            spot["rotation"]=Rotation(point[3].GetSingle());
            var prompt=PreparePrompt(s.Child("Prompt"));
            prompt["Yandere"]=root;prompt["enabled"]=1;
            weaponDisplays[id]=new(id,"DisplayCaseScript","Display case",tid,s);
        }
    }

    bool LockedExhibit(int id){
        if(id==282010)return ClosedMedicineDoor();
        if(id==276474&&nav!=null&&WeaponCase() is Slot latch)return latch.Int("Open")==0;
        int site=id switch{
            275520 or 282251=>282660, 275882=>282457, 279172 or 281323=>278650,_=>0
        };
        return site!=0&&weaponDisplays.TryGetValue(site,out var display)&&
            display.Script.Int("Open")==0&&display.Script.Int("Broken")==0;
    }

    bool AvailableBug(Slot s)=>manager.Int("Eighties")==0&&s.Int("Placed")==0&&s.Int("enabled")!=0&&
        s.Child("gameObject").Int("active")!=0&&s.Child("Prompt").Int("enabled")!=0;

    void CollectWeaponCases(List<CampusAction> options){
        if(root.Int("CanMove")==0||root.Int("Attacking")!=0||root.Int("BreakingGlass")!=0||HeldStudent!=null)return;
        foreach(var bug in infoBugs.Values){
            if(!AvailableBug(bug.Script))continue;
            var prompt=bug.Script.Child("Prompt");
            options.Add(new("PlantBug",bug.Key,0,At(bug.Script.Child("transform")),"Plant listening device",prompt.Num("MinimumDistance")));
        }
        foreach(var d in weaponDisplays.Values){
            var s=d.Script;
            if(s.Int("Open")!=0||s.Int("Broken")!=0||s.Child("Prompt").Int("enabled")==0)continue;
            var at=At(s.Child("BreakSpot"));
            var radius=s.Child("Prompt").Num("MinimumDistance");
            if(radius<=0)radius=2;
            options.Add(new("DisplayUnlock",d.Key,0,at,"Unlock display case",radius));
            options.Add(new("DisplayBreak",d.Key,0,at,"Break display glass",radius));
        }
    }

    bool UseWeaponCaseAction(CampusAction action){
        if(action.Key=="PlantBug"){
            if(!infoBugs.TryGetValue(action.Site,out var bug)||!AvailableBug(bug.Script))return false;
            Press(bug.Script,"BugScript",0);
            Run("BugScript","RememberIfPlaced",bug.Script);
            return bug.Script.Int("Placed")!=0;
        }
        if(action.Key is not ("DisplayUnlock" or "DisplayBreak")||
           !weaponDisplays.TryGetValue(action.Site,out var d))return false;
        var s=d.Script;
        if(s.Int("Open")!=0||s.Int("Broken")!=0||s.Child("Prompt").Int("enabled")==0)return false;
        int button=action.Key=="DisplayBreak"?1:0;
        var circle=(Slot)s.Child("Prompt").ArrayOf("Circle")[button]!;
        circle["fillAmount"]=0f;
        try{TickExhibit(d,1f/30);}
        finally{circle["fillAmount"]=1f;}
        return s.Int("Open")!=0||s.Num("BreakTimer")>0;
    }

    void TickExhibit(Prop display,float dt){
        var s=display.Script;
        var before=(fuel,delta,scale,inSchoolEvent);
        try{
            inSchoolEvent=true;delta=dt;scale=1;fuel=450000;
            // Let the installed controller authorize the key or strength
            // check, operate the hinge and raise the alarm. End just before
            // it iterates Unity-only glass fragments.
            ContactBlock("DisplayCaseScript","Update",s,0,0x04a3);
            if(s.Num("BreakTimer")>0){
                var motion=(string)s["BreakAnimName"]!;
                var state=root.Child("CharacterAnimation").Child(motion);
                state["length"]=motion==GlassLow?2.8666668f:1.4666667f;
                SetCampusPose(motion,state.Num("time"));
            }
            if(s.Int("Open")==0&&s.Int("Broken")==0)return;
            var door=s.Child("Door");
            var local=Pos(door.Child("localPosition"));
            float angle=s.Num("Rotation")*MathF.PI/180;
            bool visible=s.Int("Broken")==0;
            switch(s.Int("Type")){
                case 1:SetCampusProp((int)display.Tid,local,0,visible,0,angle);break;
                case 2:SetCampusProp((int)display.Tid,local,MathF.PI/2,visible,angle,-MathF.PI/2);break;
                case 3:SetCampusProp((int)display.Tid,local,angle,visible,-MathF.PI/2);break;
            }
            if(!visible||s.Int("enabled")==0)campusRevision++;
        }finally{(fuel,delta,scale,inSchoolEvent)=before;}
    }

    void StepCampusDelivery(float dt){
        if(manager.Int("Eighties")!=0||!items.TryGetValue("InfoChanWindowScript",out var window)||
            window.Int("Drop")==0)return;
        int n=window.Int("Orders");
        Prop? prop=null;
        int selected=0;
        if(n>0){
            // Use the latest available order. Unrelated products remain
            // queued in order. Repeat purchases wait for their model to
            // be picked up before the next one can land.
            var queue=window.ArrayOf("ItemsToDrop");
            if(n>=queue.Length)return;
            int slot=n;
            for(;slot>0;slot--){
                selected=I(queue[slot]);
                if(props.TryGetValue(DeliveryItem(selected),out prop)&&!OnFloor(prop))break;
            }
            if(slot==0)return;
            if(slot!=n){
                Array.Copy(queue,slot+1,queue,slot,n-slot);
                queue[n]=selected;
            }
        }
        var drops=window.ArrayOf("Drops");
        var original=drops[selected];
        if(prop!=null){
            var item=prop.Script;
            var go=item.Child("gameObject");
            if(selected==15){
                go["WeaponScript"]=item;
                go["Rigidbody"]=item.Child("MyRigidbody");
            }else drops[selected]=go;
        }
        // DropPoint is the installed window marker above the courtyard.
        var point=window.Child("DropPoint");
        point["position"]=Vec(1.562f,9.6426f,30.5f);
        var prior=(delta,fuel);
        try{
            delta=dt;fuel=300000;
            Run("InfoChanWindowScript","Update",window);
        }finally{drops[selected]=original;(delta,fuel)=prior;}
        if(prop==null||window.Int("Orders")==n)return;
        var ground=At(point);
        ground.Y=(nav!.FloorBelow(ground)??0)+.08f;
        var script=prop.Script;
        script.Child("transform")["position"]=Values(ground);
        if(selected==15)script.Child("MyRigidbody")["isKinematic"]=1;
        else script.Child("Prompt")["enabled"]=1;
        script.Child("gameObject")["active"]=1;
        campusRevision++;
    }

    void StepWeaponCases(float dt){
        if(dt>0)StepCampusDelivery(dt);
        foreach(var d in weaponDisplays.Values){
            var s=d.Script;
            if(s.Int("enabled")!=0&&(s.Num("BreakTimer")>0||s.Int("Open")!=0))TickExhibit(d,dt);
        }
        if(root.Int("BreakingGlass")==0||root.Read("BreakAnim") is not string motion)return;
        var controller=root.Child("MyController");
        var prior=(controller.Read("eventActor"),fuel,inSchoolEvent,delta);
        try{
            controller["eventActor"]=root.Child("transform");
            inSchoolEvent=true;fuel=250000;delta=Math.Min(.1f,dt);
            var state=root.Child("CharacterAnimation").Child(motion);
            float time=state.Num("time")+dt;
            state["time"]=time;
            ContactBlock("YandereScript","UpdateMovement",root,0x74b2,0x7565);
            if(root.Int("BreakingGlass")!=0){
                root["CanMove"]=0;
                SetCampusPose(motion,time);
            }else{
                state["time"]=0f;
                SetCampusPose(null,0);
            }
        }finally{(controller["eventActor"],fuel,inSchoolEvent,delta)=prior;}
    }
}
