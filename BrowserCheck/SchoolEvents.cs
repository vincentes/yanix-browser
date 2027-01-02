using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    bool inSchoolEvent;
    Slot mondayDesk=>items["OsanaMondayBeforeClassEventScript"];
    Slot mondayPlaza=>mondayDesk.Child("NextEvent");
    Slot mondayLunch=>items["OsanaMondayLunchEventScript"];

    void PrepareEventSources(){
        mondayCall=thursdayPlaza=calling=null;
        var assets=SchoolData.GetProperty("events");
        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        foreach(var entry in assets.GetProperty("transforms").EnumerateObject()){
            var item=Node(0,long.Parse(entry.Name));
            var transform=Node(0,entry.Value.GetInt64());
            var go=item.Child("m_GameObject");
            item["gameObject"]=go;
            item["transform"]=transform;
            go["transform"]=transform;
            transform["gameObject"]=go;
            var metadata=locations.GetProperty(entry.Name);
            string type=metadata.GetProperty("type").GetString()!;
            go[type]=item;
            go["active"]=I(metadata.GetProperty("active").GetBoolean());
            if(type=="ModernRivalEventScript")Run(type,"Start",item);
            if(type=="PhoneEventScript"&&item.Int("EventStudentID")==11&&go.Int("active")!=0)mondayCall=item;
            if(type=="EventManagerScript"&&item.Int("OsanaID")==3&&go.Int("active")!=0)thursdayPlaza=item;
            if(type=="SpyScript")PrepareObserver(item);
            if(type=="MouseOrbitAndZoom"){
                var angles=assets.GetProperty("orbits").GetProperty(entry.Name);
                transform["eulerAngles"]=Vec(angles[0].GetSingle(),angles[1].GetSingle(),0);
                item["fieldOfView"]=angles[2].GetSingle();
            }
            if(type=="BentoScript"){
                item["Yandere"]=root;
                var prompt=PreparePrompt(item.Child("Prompt"));
                prompt["Yandere"]=root;
                go["PromptScript"]=prompt;
            }
        }
        PrepareAmbient(assets);
        PrepareWeekdays(assets);
        PreparePool();
        PrepareAudioDesk(assets);
        PrepareEntrance(assets);
        PrepareClassicMeetings();
        PrepareFriendMeeting(assets);
        foreach(var clip in assets.GetProperty("durations").EnumerateObject()){
            var key=clip.Name.Split('-');
            Node(int.Parse(key[0]),long.Parse(key[1]))["length"]=clip.Value.GetSingle();
        }
    }

    void PrepareEventRoutes(){
        PrepareMeals();
        PrepareSchoolStories();
        if(!FirstModernWeek&&(manager.Int("Eighties")==0||manager.Int("CustomMode")!=0||manager.Int("MissionMode")!=0))return;
        if(manager.ArrayOf("Students")[manager.Int("RivalID")] is not Slot rival)return;
        fuel=750000;
        var bag=manager.Child("RivalBookBag");
        PreparePrompt(bag.Child("Prompt"))["Yandere"]=root;
        Run("GenericRivalBagScript","Start",bag);
        Run("StudentScript","CheckIfWeNeedToPlaceBag",rival);
        if(FirstModernWeek&&manager.ArrayOf("Students")[10] is Slot friend&&friend.Read("FollowTarget")==rival){
            rival["Follower"]=friend;
            friend["TargetDistance"]=1f;
        }
    }

    void EventParticipant(Resident p,float dt){
        var actor=p.Script;
        var transform=p.Transform;
        transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
        transform["rotation"]=Rotation(p.Yaw);
        var controller=actor.Child("MyController");
        controller["eventActor"]=transform;
        controller["enabled"]=1;
        if(actor.Read("CurrentDestination") is Slot target){
            actor["DistanceToDestination"]=Vector3.Distance(At(target),p.Position);
        }
        if(actor.Read("FollowTargetDestination") is Slot offset){
            offset["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
            offset["rotation"]=Rotation(p.Yaw);
        }
        if(actor.Int("InEvent")==0&&actor.Int("Vomiting")==0)return;
        var animation=actor.Child("CharacterAnimation");
        if(animation.Read("clip") is not string name||name.Length==0)return;
        var state=animation.Child(name);
        state["time"]=state.Num("time")+dt*(state.ContainsKey("speed")?state.Num("speed"):1f);
        var motions=SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("eventMotions");
        if(motions.TryGetProperty(name,out var length))state["length"]=length.GetSingle();
    }

    bool RoofLunch=>mondayLunch.Int("enabled")!=0&&(schoolClock.Int("Period")==3||mondayLunch.Int("Phase")>0);

    void TickSchoolEvents(float dt){
        StepDialogue(dt);
        AgePoolEffects(dt);
        if(classicMeetings.Count!=0)TickClassicMeeting(dt);
        else TickSchoolCast(dt);
        TickAmbient(dt);
        for(float left=dt;left>0&&liveHelp is Slot help&&help.Int("Offering")!=0;left-=.1f)
            TickHelp(help,Math.Min(.1f,left));
        // The workstation and nearby conversations write to the same UILabel.
        if(dt>0&&EditingConversation)TickAudioDesk(dt);
    }

    void TickSchoolCast(float dt){
        // The browser's first rendered frame can precede ClockScript.Update.
        float hour=schoolClock.Num("HourTime");
        if(dt<=0||schoolClock.Int("Period")==0||manager.Int("CustomMode")!=0||
            mondayDesk.Int("enabled")==0&&mondayPlaza.Int("enabled")==0&&!RoofLunch&&!BookEvent&&!MorningDue&&!ExitDue(hour)&&!ConversationsDue(hour)&&!RivalStoryDue(hour)&&!VendingDue)return;
        int target=MorningDue?GateMorning!.Int("RivalID"):11;
        if(!people.TryGetValue(target,out var rival)||rival.Finished)return;
        if((RoofLunch||MorningDue||ExitDue(hour)||FridayLunchDue(hour))&&people.TryGetValue(1,out var senpai)&&senpai.Script.Int("Vomiting")==0)EventParticipant(senpai,dt);
        EventParticipant(rival,dt);
        if(people.TryGetValue(10,out var friend))EventParticipant(friend,dt);
        float elapsed=delta,rate=scale;
        var keyDown=key;
        inSchoolEvent=true;
        fuel=1000000;
        delta=dt;scale=1;key="";
        try{
            if(MorningDue)MorningFrame(GateMorning!,dt);
            if(ExitDue(hour))TickVoice("RivalAfterClassEventManagerScript",GateAfter!,dt);
            if(mondayDesk.Int("enabled")!=0)Run("OsanaMondayBeforeClassEventScript","Update",mondayDesk);
            if(mondayPlaza.Int("enabled")!=0){
                if(started.Add("MondayPlaza"))Run("EventManagerScript","Start",mondayPlaza);
                Run("EventManagerScript","Update",mondayPlaza);
            }
            if(VendingDue)TickVoice("OsanaVendingMachineEventScript",items["OsanaVendingMachineEventScript"],dt);
            TickConversations(dt);
            TickRivalStory(hour,dt);
            if(BookEvent)TickBook(dt);
            if(RoofLunch)Run("OsanaMondayLunchEventScript","Update",mondayLunch);
        }finally{
            inSchoolEvent=false;
            delta=elapsed;scale=rate;key=keyDown;
        }
    }

    void AdvanceScheduleBatch(float elapsed,float hour){
        if(SkipSale(elapsed,hour)||SkipFridayCake(elapsed,hour)||SkipRivalDay(elapsed,hour))return;
        // During a time skip the clock leaps to minute boundaries. Split the
        // original event scripts into smaller simulation steps so position
        // interpolation cannot overshoot and consecutive lines advance in order.
        bool classic=ClassicMeetingAt(hour)!=null;
        int target=classic?manager.Int("RivalID"):MorningDue?GateMorning!.Int("RivalID"):11;
        int visitor=FridayMorningDue(hour)?fridayChat.Int("GanguroID"):-1;
        bool lunch=classic||RoofLunch||MorningDue||ExitDue(hour)||FridayLunchDue(hour)||people.TryGetValue(1,out var student)&&student.Script.Int("Vomiting")!=0;
        bool active=manager.Int("CustomMode")==0&&(lunch||VendingDue||BookEvent||RivalStoryDue(hour)||ConversationsDue(hour)||mondayDesk.Int("enabled")!=0||
            mondayPlaza.Int("enabled")!=0&&hour>=mondayPlaza.Num("StartTime"));
        var pair=AmbientAt(hour);
        if(active||pair!=null){
            int count=Math.Max(1,(int)MathF.Ceiling(elapsed/.2f));
            float step=elapsed/count;
            for(int j=0;j<count;j++){
                TickSchoolEvents(step);
                TickAmbientPair(pair,step,hour);
                if(!active)continue;
                if(lunch&&people.TryGetValue(1,out var senpai))TickResident(senpai,step,hour);
                if(people.TryGetValue(target,out var rival))TickResident(rival,step,hour);
                if(!classic&&people.TryGetValue(10,out var friend))TickResident(friend,step,hour);
                if(people.TryGetValue(visitor,out var guest))TickResident(guest,step,hour);
            }
        }
        foreach(var p in order)if(pair?.Includes(p.Id)!=true&&(!active||(classic||p.Id!=10)&&p.Id!=target&&p.Id!=visitor&&(!lunch||p.Id!=1)))TickResident(p,elapsed,hour);
    }

    public string SchoolEvents(){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var subtitle=mondayDesk.Child("EventSubtitle");
        string? officeCaption=Headmaster?.Child("HeadmasterSubtitle").Read("text") as string;
        bool speaking=!string.IsNullOrEmpty(officeCaption);
        var props=SchoolData.GetProperty("events").GetProperty("props").EnumerateObject().Select(pair=>{
            var controller=Node(0,long.Parse(pair.Name));
            return new{id=pair.Name,active=controller.Child("gameObject").Int("active")!=0,enabled=controller.Int("enabled")!=0,at=PropXYZ(controller)};
        });
        var cast=order.Where(p=>p.Script.Int("HelpMotion")!=0&&p.Pose==20||p.Script.Int("CheckingNote")!=0||p.Pose==20&&p.Script.Read("NoteTarget")!=null||p.Script.Int("GroupMotion")!=0&&p.Script.Num("DistanceToPlayer")<45||p.Script.Int("DeskMotion")!=0||p.Script.Int("EatingSnack")!=0||p.Script.Int("MealReaction")!=0||p.Script.Int("DeviceMotion")!=0||p.Script.Int("IndirectMotion")!=0||p.Script.Int("ContextMotion")!=0||p.Script.Int("ContextRoutine")!=0||p.Script.Int("SleuthMotion")!=0||p.Script.Int("EventRouting")!=0||p.Script.Int("PhoneMotion")!=0||p.Script.Int("PoolMotion")!=0||PoolRegular(p.Script)||p.Script.Int("WaterMotion")!=0||p.Script.Int("ChangingShoes")!=0||
            p.Pose==20&&(p.Script.Int("BakeSale")!=0||p.Current.Action=="BakeSale")).Select(p=>{
            var animator=p.Script.Child("CharacterAnimation");
            var clip=animator.Read("clip") as string;
            return new{id=p.Id,clip,pool=PoolPose(p),routine=p.Script.Int("ContextRoutine")!=0,desk=p.Script.Int("DeskMotion")!=0,
                sleuth=p.Script.Int("SleuthMotion")!=0,clubSeat=p.Script.Int("SleuthMotion")==2,
                erasers=p.Script.Int("DeskLeader")!=0&&p.Script.Child("Eraser").Int("active")!=0&&p.Script.Child("Scrubber").Int("active")!=0,
                dust=p.Script.Num("DeskDustAge"),
                group=p.Script.Int("GroupMotion")!=0,speechAge=p.Script.Num("SpeechAge"),seated=SeatedPose(p.Script),snack=SnackView(p.Script),shoes=ShoeView(p),phone=RivalPhone(p)??ConversationPhone(p)??GroupPhone(p)??SleuthPhone(p),eventBook=p.Script.Child("EventBook").Int("active")!=0,
                writing=p.Id==12&&p.Script.Child("Notebook").Int("active")!=0&&p.Script.Child("Pencil").Int("active")!=0,time=string.IsNullOrEmpty(clip)?0:animator.Child(clip).Num("time")};
        });
        return JsonSerializer.Serialize(new{
            cast,props,locker=LockerView(),help=HelpView(),graffiti=DeskView(),sale=SaleView(),kitchen=KitchenAttire(),heldProps=RivalHandProps(),schoolbag=RivalBagView(),spy=ObserverView(),book=BookView(),pool=PoolTripView(),desk=AudioDeskView(),
            trays=order.Where(p=>p.Script.Child("Bento").Int("active")!=0).Select(TrayView),
            routine=people.TryGetValue(11,out var actor)&&actor.Plan.Length>2?actor.Plan[2].Action:null,
            bag=manager.ArrayOf("Students")[manager.Int("RivalID")] is Slot rival&&rival.Child("BookBag").Int("active")!=0?rival.Int("StudentID"):0,
            office=speaking,line=speaking?officeCaption:subtitle.Read("text")??"",
            scale=speaking?1:subtitle.Child("transform").Child("localScale").Num("x")
        });
    }
    bool TickEventResident(Resident p,float dt){
        var actor=p.Script;
        if(HeldAtEntrance(p)||TickPoolFriend(p,dt)||TickPoolRegular(p,dt))return true;
        TickRivalBag(p,dt);
        // On Friday the first call sets BagPlaced and sends the rival to a
        // second desk. Only the controller changes the action when finished.
        if(p.Current.Action=="PlaceBag"&&p.Next>=p.Path.Count){
            fuel=600000;
            Run("StudentScript","PlaceBag",actor);
            p.Plan=Schedule(actor);
            Destination(p);
        }
        if(actor.Int("Vomiting")!=0)RecoverFromLunch(p,dt);
        if(actor.Int("InEvent")==0&&actor.Int("Vomiting")==0){
            if(actor.Int("EventRouting")==0)return false;
            actor["EventRouting"]=0;
            actor.Child("Pathfinding")["canMove"]=actor.Child("Pathfinding")["canSearch"]=1;
            p.Plan=Schedule(actor);
            ResumeStudent(p);
            return false;
        }
        if(actor.Read("CurrentDestination") is not Slot dest)return false;
        var target=At(dest);
        var path=actor.Child("Pathfinding");
        if(actor.Read("EventTarget")!=dest||actor.Int("EventRouting")==0){
            actor["EventRouting"]=1;
            actor["EventTarget"]=dest;
            p.SteerTimer=0;
            p.Next=0;p.Arrived=false;p.Path.Clear();
            path["canMove"]=path["canSearch"]=1;
            if(actor.Int("Vomiting")==0&&path.Num("speed")<p.Speed)path["speed"]=p.Speed;
        }
        if(path.Int("canMove")==0){
            var prior=p.Position;
            p.Position=At(p.Transform);
            p.Yaw=Angle(p.Transform);
            // MoveTowardsTarget already aligned this participant. Running
            // the pathfinder too would pull a seated student off the mark.
            if(Vector3.DistanceSquared(prior,p.Position)>1e-8f){
                p.Pose=20;
                p.Next=p.Path.Count;
                p.SteerTimer=0;
                return true;
            }
        }
        float gap=.35f;
        bool follow=dest==mondayDesk.Child("Rival").Read("FollowTargetDestination")||dest==mondayDesk.Child("Rival").Read("transform");
        if(follow){
            gap=actor.Num("TargetDistance");
            path["speed"]=Vector3.Distance(target,p.Position)>4?4f:p.Speed;
        }
        var facing=p.Yaw;
        SteerFavor(p,target,dt,gap,p.Speed);
        if(actor.Int("Vomiting")!=0)p.Pose=20;
        if(p.Arrived){
            p.Pose=20;
            path["canMove"]=0;
            if(!follow)p.Yaw=Turn(facing,Angle(dest),dt);
        }
        return true;
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolEvents()=>live!.SchoolEvents();
}
