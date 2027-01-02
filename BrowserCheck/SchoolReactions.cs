using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    // The browser supplies geometry contacts. The student controller owns
    // recognition, alarm accumulation and consequences.
    Vector3 playerPosition,observedCamera;
    bool confirmNotice;
    float playerYaw,playerSpeed;
    int playerStance,playerCameraTarget;
    bool playerAiming,playerRunning,observing;
    readonly HashSet<int> blockedEyes=[];
    readonly Dictionary<int,(string Clip,float Time)> reactions=[];
    readonly Queue<(Slot disc,Resident origin)> raisedDiscs=new();
    Resident? reacting;
    bool ReactionBusy(Resident p){
        var s=p.Script;
        return p.Finished||p.Paused||s.Int("Alarmed")!=0||s.Int("WitnessedMurder")!=0||
            s.Int("Fleeing")!=0||s.Int("Guarding")!=0||Examining(s)||s.Int("ReportingMurder")!=0||s.Int("ListeningToReport")!=0||s.Int("Talking")!=0||
            s.Int("InEvent")!=0||s.Int("EventRouting")!=0||s.Int("ChangingShoes")!=0||
            s.Int("WaterRoute")!=0||s.Int("WaterAway")!=0||s.Int("Spraying")!=0||
            s.Int("Attacked")!=0||s.Int("Dying")!=0||s.Int("Stop")!=0;
    }
    void ResetReactions(bool restore=false){
        observing=false;shoulderShot=false;gaze.Clear();raisedDiscs.Clear();blockedEyes.Clear();reactions.Clear();reacting=null;
        playerPosition=At(root.Child("transform"));playerYaw=playerSpeed=0;
        playerRunning=playerAiming=false;playerStance=playerCameraTarget=0;
        fallenStudents.Clear();
        ResetStruggles(restore);
        PrepareEntrances();
        RestoreAttention();
        if(restore){
            liveAttack=null;
            foreach(var p in order)if(p.Finished)RegisterEvidence(p);
            return;
        }
        var hiding=manager.Child("HidingSpots").ArrayOf("List");
        for(int i=1;i<hiding.Length;i++)
            hiding[i]??=new Slot{{"position",Vec(0,0,0)}};
        ResetReactionUI();
        ResetProximity();
        root.Child("CharacterAnimation").Child("f02_shoveA_01")["length"]=1.5f;
        var oldFuel=fuel;
        fuel=3000000;
        foreach(var p in order){
            var a=p.Script;
            // StudentScript.Start and club setup already assigned each pupil's
            // sight range. Replacing it here would erase Friday and council bonuses.
            if(a.Int("Teacher")!=0){
                var faculty=manager.ArrayOf("Teachers");
                var room=a.Int("Class");
                if((uint)room<faculty.Length)faculty[room]=a;
                a["OriginallyTeacher"]=1;
                a["VisionDistance"]=a.Num("Paranoia")*(room>0?12:16);
            }
            a["StudentManager"]=manager;
            a["Subtitle"]=dialogueSubtitle;
            a["Police"]=police;
            var camera=a.Child("CameraEffects");
            camera["Yandere"]=root;
            camera.Child("Streaks").Child("color");
            camera.Child("MurderStreaks").Child("color");
            a["Reputation"]=items["ReputationScript"];
            foreach(var list in new[]{"VisibleCorpses","VisibleBlood","VisibleLimbs","VisibleWeapons"})
                a.Child(list)["entries"]=new List<object?>();
            var anim=a.Child("CharacterAnimation");
            foreach(var name in SchoolData.GetProperty("templates")[a.Int("Male")].GetProperty("eventMotions").EnumerateObject())
                anim.Child(name.Name)["length"]=name.Value.GetSingle();
            anim["defaultClip"]=a.Read("IdleAnim")??"";
            Run("StudentScript","UpdatePerception",a);
        }
        fuel=oldFuel;
    }
    void ReactionPose(Resident p,string clip,float time=-1){
        if(string.IsNullOrWhiteSpace(clip))return;
        reactions[p.Id]=(clip,time);
    }
    readonly Dictionary<int,(float Height,Vector3 Forward)> gaze=[];
    Vector3 EyeForward(Resident p,out float height){
        if(gaze.TryGetValue(p.Id,out var eye)){
            height=eye.Height;
            return eye.Forward;
        }
        height=p.Script.Int("Male")!=0?1.59f:1.5f;
        return new Vector3(MathF.Sin(p.Yaw),0,MathF.Cos(p.Yaw));
    }
    // The first nine fields describe the player. A visible rig supplies its
    // animated head's forward axis and eye height. Offscreen rigs use the
    // current simulation yaw, never the last visible frame's head transform.
    void ReadEyes(float[] frame){
        if(frame.Length<9||(frame.Length-9)%5!=0||frame.Any(v=>!float.IsFinite(v)))
            throw new ArgumentException("Invalid player frame");
        gaze.Clear();
        pinColliders.Clear();
        pinHips=null;
        confirmNotice=false;
        for(int i=9;i<frame.Length;i+=5){
            int id=(int)frame[i];
            var forward=new Vector3(frame[i+1],frame[i+2],frame[i+3]);
            if(id==-1){AddPinCollider(forward);continue;}
            if(id==-2){pinHips=forward;continue;}
            if(id==0){
                observedCamera=forward;
                confirmNotice=frame[i+4]!=0;
                continue;
            }
            if(!people.ContainsKey(id)||forward.LengthSquared()<.01f)continue;
            gaze[id]=(Math.Clamp(frame[i+4],.18f,2.35f),Vector3.Normalize(forward));
        }
    }
    bool SeesPlayer(Resident p){
        var s=p.Script;
        if(p.Finished||blockedEyes.Contains(p.Id)||s.Int("Blind")!=0||s.Int("TemporarilyBlind")!=0||
            root.Int("Invisible")!=0||s.Int("DeathType")!=0||s.Child("gameObject").Int("active")==0)return false;
        var to=playerPosition-p.Position;
        var forward=EyeForward(p,out var height);
        to.Y+=(playerStance==0?1.52f:playerStance==1?1.02f:.43f)-height;
        var range=s.Num("VisionDistance")+s.Num("VisionBonus");
        // PointIsInFOV tests the 90 degree half-angle of the head.
        return to.LengthSquared()<=range*range&&Vector3.Dot(to,forward)>=0;
    }
    void CheckReactionAlarm(Resident p){
        var a=p.Script;
        if(a.Num("Alarm")<100||a.Int("WitnessedMurder")!=0||a.Int("Alarmed")!=0&&a.Int("DiscCheck")==0)return;
        var old=reacting;
        try{
            reacting=p;
            Run("StudentScript","BecomeAlarmed",a);
        }finally{reacting=old;}
    }
    void ObservePlayer(float x,float y,float z,float yaw,float speed,int stance,bool aiming,int target,bool running,int[] blocked){
        RestoreCounterPlacement(ref x,ref y,ref z,ref yaw);
        playerPosition=new Vector3(x,y,z);
        playerYaw=yaw;playerSpeed=speed;playerStance=stance;
        playerAiming=aiming;playerCameraTarget=target;playerRunning=running;
        blockedEyes.Clear();
        foreach(var id in blocked)blockedEyes.Add(id);
        var t=root.Child("transform");
        t["position"]=Vec(x,y,z);t["rotation"]=Rotation(yaw);
        root.Child("Head")["position"]=Vec(x,y+(stance==0?1.52f:stance==1?1.02f:.43f),z);
        var hips=root.Child("Hips");
        hips["transform"]=hips;
        hips["position"]=Vec(x,y+(stance==0?.9f:stance==1?.58f:.22f),z);
        root.Child("Zoom")["Height"]=stance==0?1.42f:stance==1?.92f:.33f;
        root.Child("Stance")["current"]=stance;
        root["Aiming"]=I(aiming);
        root["HeadPosition"]=root.Child("Head").Read("position");
        observing=true;
    }
    static readonly string[] ActionTimers=["WeaponTimer","TheftTimer","MurderousActionTimer","SuspiciousActionTimer"];
    public string ReactionFrame(float elapsed,float[] player,int[] blocked){
        ReadEyes(player);
        float dt=Math.Clamp(elapsed,0,.2f)*(liveAttack?.Rate??1f);
        ObservePlayer(player[0],player[1],player[2],player[3],player[4],(int)player[5],player[6]!=0,(int)player[7],player[8]!=0,blocked);
        if(root.Int("Struggling")==0&&!ReturningFromStruggle&&!shoulderShot&&!CounterActive&&!OverheadShot)
            root.Child("ShoulderCamera").Child("transform")["position"]=Values(observedCamera);
        var state=AdvanceFrame(dt);
        var contact=TickCounter(dt)??TickStruggle(dt)??PlayerContact(dt);
        string? cause=campusLoss??ContactDefeat;
        if(lossPanel.Int("Exposed")!=0)cause="Exposed";
        var intervention=TickIntervention(dt,out var pinned);
        var notice=TickNoticed(dt,out var confrontation)??intervention;
        cause??=pinned;
        if(intervention!=null)contact=new{freeze=true,stopAiming=true,position=Coordinates(At(root.Child("transform"))),yaw=playerYaw};
        else if(!CounterActive&&(root.Int("Noticed")!=0||notice!=null))contact=new{freeze=true,stopAiming=true};
        var ui=ReactionUI(dt);
        cause??=confrontation;
        var office=OfficeFrame(dt,ref contact,ref cause);
        if(cause!=null&&!SchoolLost)TriggerSchoolLoss(cause);
        foreach(var name in ActionTimers){
            float time=root.Num(name);
            if(time>0)root[name]=Math.Max(0,time-dt);
        }
        return JsonSerializer.Serialize(new{
            state,contact,ui,notice,office,loss=cause,campus=CampusActionFrame(changesOnly:true),tools=GroundChanges(),faces=ReactionFaces(dt),
            pools=PoolView(),nearSenpai=root.Int("NearSenpai")!=0,
            heartLevel=HeartLevel,bpm=HeartRate,
            barefoot=root.Int("Schoolwear") is 0 or 2||root.Int("ClubAttire")!=0&&root.Int("Club")==6,
            motions=reactions.Select(entry=>new{id=entry.Key,clip=entry.Value.Clip,time=entry.Value.Time,
                phone=WitnessPhone(people[entry.Key])}),
            seen=order.Where(p=>p.Script.Int("YandereVisible")!=0&&!p.Finished).Select(p=>p.Id),
            alarmed=order.Where(p=>p.Script.Int("Alarmed")!=0&&!p.Finished).Select(p=>p.Id)
        });
    }
    bool ReactionStimulus(){
        if(Equipped!=null||root.Read("PickUp") is Slot||root.Num("bloodiness")>0||
            root.Num("sanity")<33.333f||root.Num("SuspiciousActionTimer")>0||root.Num("WeaponTimer")>0||
            root.Num("MurderousActionTimer")>0||root.Num("AnnoyingGiggleTimer")>0||
            root.Num("PotentiallyAnnoyingTimer")>0||playerStance!=0||root.Int("Rummaging")!=0||
            root.Num("TheftTimer")>0||root.Int("PreparingThrow")!=0&&root.Int("Obvious")!=0||
            root.Int("NearSenpai")!=0||root.Int("Trespassing")!=0||root.Int("Eavesdropping")!=0||
            root.Int("DelinquentFighting")!=0||root.Int("WrappingCorpse")!=0||root.Int("Struggling")!=0||
            root.Int("Mopping")!=0||root.Int("Cauterizing")!=0||root.Int("Yakuza")!=0||
            root.Int("Medusa")!=0||root.Int("GloveBlood")>0)return true;
        return root.Int("Laughing")!=0||root.Int("Attacking")!=0||root.Int("Pickpocketing")!=0||
            root.Int("Poisoning")!=0||root.Int("Lockpicking")!=0||root.Int("Dragging")!=0||
            root.Int("Carrying")!=0||root.Int("WearingRaincoat")!=0||root.Int("Schoolwear")==2;
    }
    void FollowReactionRoute(Resident p,float dt){
        var s=p.Script;
        var path=s.Child("Pathfinding");
        if(s.Read("CurrentDestination") is Slot at)
            s["DistanceToDestination"]=Vector3.Distance(p.Position,At(at));
        if(fleeingRange==null)PrepareFavorRanges();
        int witnesses=police.Int("Witnesses");
        FavorFrame(p,fleeingRange!,dt);
        if(s.Child("gameObject").Int("active")==0){
            // Once off campus the script no longer receives Update. Body-only
            // reports never contributed to the count of direct eyewitnesses.
            if(s.Int("ContributedWitness")==0||witnesses<=0)police["Witnesses"]=witnesses;
            s["ContributedWitness"]=0;
            p.Finished=true;
            p.Pose=-1;
            p.Path.Clear();
            p.Next=0;
            return;
        }
        if(s.Int("Fleeing")==0||path.Int("canMove")==0||path.Read("target") is not Slot goal)return;
        var point=At(goal);
        float speed=path.Num("speed");
        if(!float.IsFinite(speed)||speed<=0)return;
        if(Vector3.DistanceSquared(p.Position,point)<.04f)return;
        if(s.Read("ReactionGoal")!=goal||p.Path.Count==0||(p.SteerTimer-=dt)<=0&&RouteGoalMoved(p,point,.36f)){
            s["ReactionGoal"]=goal;
            p.Path=nav!.Route(p.Position,point);p.Next=0;p.SteerTimer=.35f;
        }
        WalkPath(p,dt,speed);
        p.Transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
        p.Transform["rotation"]=Rotation(p.Yaw);
    }
    // Contact lists are sampled on demand, on the frame a student asks for
    // help. PopulationManager's managed code chooses the busiest trigger,
    // averages its occupants and snaps the target to the correct floor.
    bool RefreshPopulation(Slot controller){
        bool any=false;
        foreach(var region in SchoolData.GetProperty("population").EnumerateArray()){
            var area=Node(0,region[0].GetInt64());
            var location=Node(0,region[1].GetInt64());
            area["transform"]=location;
            var list=area.Child("Students");
            if(list.Read("entries") is not List<object?> residents)list["entries"]=residents=new();
            residents.Clear();
            float x0=region[2].GetSingle(),y0=region[3].GetSingle(),z0=region[4].GetSingle();
            float x1=region[5].GetSingle(),y1=region[6].GetSingle(),z1=region[7].GetSingle();
            foreach(var p in order){
                var pt=p.Position;
                if(p.Finished||pt.X<x0||pt.X>x1||pt.Z<z0||pt.Z>z1||pt.Y+1.5f<y0||pt.Y>y1||
                    p.Script.Int("Teacher")!=0||p.Script.Int("DeathType")!=0||p.Script.Int("WaterAway")!=0)continue;
                residents.Add(p.Script);
            }
            area["Population"]=residents.Count;
            any|=residents.Count>0;
        }
        return any;
    }
    bool TickContact(Resident p,float dt,float hour){
        if(!observing)return false;
        var old=reacting;
        try{reacting=p;return TickProximity(p,dt,hour);}
        finally{reacting=old;}
    }
    bool visualStimulus;
    void BeginObservation(float dt){
        reactions.Clear();
        if(!observing)return;
        CheckRoomTriggers();
        UpdateBodyProximity();
        AdvanceBlood(dt);
        InspectGround(dt);
        visualStimulus=ReactionStimulus();
    }
    bool TickReaction(Resident p,float dt){
        if(!observing||p.Finished||p.Script.Int("WaterAway")!=0)return false;
        if(liveAttack?.Id==p.Id||Intervening(p)||CounterActive&&root.Child("ShoulderCamera").Read("counterStudent")==p.Script||
            YieldToIncident(p,dt)||CounterActive)return true;
        var s=p.Script;
        float distance=Vector3.Distance(playerPosition,p.Position);
        s["DistanceToPlayer"]=Math.Max(.01f,distance);
        var ignoring=s.Num("IgnoreTimer");
        if(ignoring>0)s["IgnoreTimer"]=Math.Max(0f,ignoring-dt);
        if(s.Num("InstantNoticeTimer")>0)s["InstantNoticeTimer"]=Math.Max(0f,s.Num("InstantNoticeTimer")-dt);
        // LateUpdate releases the brief blindness caused by a rear approach.
        // It runs even if UpdateVision has no suspicious action to process.
        float blind=s.Num("TempBlindTimer");
        if(blind>0){
            s["TempBlindTimer"]=Math.Max(0,blind-dt);
            if(blind<=dt)s["TemporarilyBlind"]=0;
        }
        // A reporting student stops the teacher's path and rotates the
        // teacher to face them until the native exchange is finished.
        bool listening=s.Int("ListeningToReport")!=0;
        if(listening)p.Yaw=Angle(p.Transform);
        var active=listening||s.Int("Alarmed")!=0||s.Int("WitnessedMurder")!=0||s.Int("Fleeing")!=0||s.Int("Guarding")!=0||Examining(s);
        // A sound can set YandereVisible without raising Alarm. Give
        // UpdateVision one last frame to clear it after the stimulus ends.
        if(!active&&p.Id!=groundObserver&&s.Int("YandereVisible")==0&&s.Num("Alarm")<=0&&
            s.Num("WitnessCooldownTimer")<=0&&s.Num("AmnesiaTimer")<=0&&
            (!visualStimulus||distance>s.Num("VisionDistance")+s.Num("VisionBonus"))&&
            (fallenStudents.Count==0||!fallenStudents.Any(body=>CanSeeEvidence(p,body))))return false;
        var old=(delta,fuel,scale,reacting);
        var oldSpeaker=dialogueSubtitle.Read("Speaker");
        var oldText=dialogueSubtitle.Child("Label").Read("text");
        float oldTime=dialogueSubtitle.Num("Timer");
        try{
            delta=dt;scale=1;fuel=400000;reacting=p;
            dialogueSubtitle["Speaker"]=s;
            p.Transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
            p.Transform["rotation"]=Rotation(p.Yaw);
            var anim=s.Child("CharacterAnimation");
            if(active&&anim.Read("clip") is string clip&&clip.Length!=0){
                var row=anim.Child(clip);
                row["time"]=row.Num("time")+dt*(row.ContainsKey("speed")?row.Num("speed"):1f);
            }
            if(!active&&s.Num("Alarm")<0)s["Alarm"]=0f;
            if(s.Int("Fleeing")!=0)FollowReactionRoute(p,dt);
            else if(Examining(s))InvestigateGround(p,dt);
            if(p.Finished||BindCounter(p))return true;
            int witnesses=police.Int("Witnesses");
            ContactSight(p,distance);
            bool alerted=s.Int("Alarmed")!=0;
            Run("StudentScript","UpdateVision",s);
            if(!alerted&&s.Int("Alarmed")!=0)RememberSighting(p);
            if(s.Num("Alarm")<0)s["Alarm"]=0f;
            if(s.Int("WitnessedMurder")!=0)Run("StudentScript","UpdateWitnessedMurder",s);
            else if(s.Int("Alarmed")!=0)Run("StudentScript","UpdateAlarmed",s);
            if(police.Int("Witnesses")>witnesses)s["ContributedWitness"]=1;
            if(!listening&&s.Int("Alarmed")==0&&s.Int("WitnessedMurder")==0&&s.Int("Fleeing")==0&&s.Int("Guarding")==0&&!Examining(s)){
                if(active&&s.Read("ReactionGoal")!=null){
                    s.Remove("ReactionGoal");
                    Destination(p);
                }
                return false;
            }
            s["Alarm"]=Math.Max(0f,s.Num("Alarm"));
            p.Yaw=Angle(p.Transform);
            p.Pose=0;
            if(anim.Read("clip") is string motion)ReactionPose(p,motion,anim.Child(motion).Num("time"));
            return true;
        }finally{
            if(oldTime==dialogueSubtitle.Num("Timer")&&Equals(oldText,dialogueSubtitle.Child("Label").Read("text")))
                dialogueSubtitle["Speaker"]=oldSpeaker;
            (delta,fuel,scale,reacting)=old;
        }
    }
    object? ReactionBinding(string id,object? receiver,Slot? self,object? a,object? b){
        if(actingNotice){
            var value=NoticeBinding(id,self,a);
            if(value!=unbound)return value;
        }
        switch(id){
            case "LayerMask.op_Implicit":return a is Slot mask?mask.Int("m_Bits"):I(a);
            // Final placement during reports, chases and group interventions
            // is driven by StudentScript.MoveTowardsTarget. Keep the movement
            // on that student's controller, separate from player input.
            case "CharacterController.Move" when reacting is { } mover&&self!=null&&
                self==mover.Script.Read("MyController")&&self.Read("eventActor")==null&&a is Slot move:
                mover.Position=At(mover.Transform)+Pos(move);
                mover.Transform["position"]=Values(mover.Position);
                return 0;
            case "PopulationManagerScript.GetCrowdedLocation":
                if(!RefreshPopulation(self!))return Vec(0,0,-6);
                break;
            case "List`1.GetEnumerator":{
                IEnumerable<object?> list=receiver as object?[]??(IEnumerable<object?>?)self?.Read("entries")??throw new InvalidDataException("Missing list");
                return new Slot{{"reactionIter",list.GetEnumerator()}};
            }
            case "Enumerator.MoveNext" when self?.Read("reactionIter") is IEnumerator<object?> iter:return I(iter.MoveNext());
            case "Enumerator.get_Current" when self?.Read("reactionIter") is IEnumerator<object?> current:return current.Current;
            case "Enumerator.Dispose":return null;
            case "Object.Instantiate" when reacting is { } inspecting&&a==inspecting.Script.Read("EmptyGameObject")&&b is Slot pt:{
                var game=new Slot{{"active",1}};
                var transform=game.Child("transform");
                transform["gameObject"]=game;
                transform["position"]=pt;
                transform["rotation"]=Rotation(0);
                return game;
            }
            case "Object.Instantiate" when reacting is { } caller&&a is Slot guard&&guard==caller.Script.Read("EnterGuardStateCollider")&&b is Slot anchor:{
                // The landline report creates a one-frame, world-aligned
                // box, size (3,2,7) and center (0,1,3.5) from the caller.
                var trigger=new Slot();
                var at=Pos(anchor);
                foreach(var teacher in order){
                    if(teacher.Finished||teacher.Script.Int("Teacher")==0||!AvailableContact(teacher))continue;
                    var d=teacher.Position-at;
                    if(MathF.Abs(d.X)<=1.5f&&MathF.Abs(d.Y)<2&&d.Z is >=0 and <=7)
                        Run("EnterGuardStateColliderScript","OnTriggerEnter",trigger,DeviceCollider(teacher));
                }
                return trigger;
            }
            case "Object.Instantiate" when reacting is { } origin&&a==origin.Script.Read("AlarmDisc"):{
                var game=new Slot{{"active",1}};
                game["gameObject"]=game;
                var disc=game.Child("AlarmDiscScript");
                var transform=game.Child("transform");
                transform["gameObject"]=game;
                transform["position"]=b;
                disc["gameObject"]=game;
                disc["transform"]=transform;
                raisedDiscs.Enqueue((disc,origin));
                return game;
            }
            case "StudentScript.CanSeeObject" when self!=null&&people.TryGetValue(self.Int("StudentID"),out var p):
                if(a==root.Read("gameObject"))return I(SeesPlayer(p));
                if(a is Slot pool&&pool.Int("poolId")>0)return I(CanSeeGroundObject(p,pool,pool.Int("poolId")));
                if(a is Slot part&&part.Int("partSight")>0)return I(CanSeeGroundObject(p,part,part.Int("partSight")));
                if(a is Slot ground&&ground.Int("groundItem")>0)return I(CanSeeTool(p,ground.Int("groundItem")));
                if(a is Slot hit&&people.TryGetValue(hit.Int("evidenceStudent"),out var corpse))return I(CanSeeEvidence(p,corpse));
                break;
        }
        return unbound;
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string ReactionFrame(float elapsed,float[] player,int[] blocked)=>live!.ReactionFrame(elapsed,player,blocked);
}
