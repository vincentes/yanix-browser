using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestSchoolLife(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(args.Contains("gate")){
            MeasureArrival(args);
            return;
        }
        if(!args.Contains("traffic"))CheckSchoolAwareness();
        CheckPassage();
    }

    void CheckSchoolAwareness(){
        var p=people[21];var q=people[22];var r=people[23];
        var at=new Vector3(0,0,-45);
        void Place(Resident student,Vector3 point,float yaw){
            student.Position=point;student.Yaw=yaw;student.Pose=1;
            student.Transform["position"]=Values(point);
            student.Transform["rotation"]=Rotation(yaw);
        }
        void View(bool blocked){
            ObservePlayer(0,0,-43,0,0,0,false,0,false,blocked?[p.Id]:[]);
        }
        void Watch(int frames){
            for(int i=0;i<frames;i++){BeginObservation(.05f);TickReaction(p,.05f);ReactionUI(.05f);}
        }
        void Think(int frames){
            for(int i=0;i<frames;i++)TickAttention(.05f);
        }
        void Save(){
            string file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[0,0,-43,0,-0.3,3,0,1]"))!;
            SchoolResume(1,file);
            p=people[21];q=people[22];r=people[23];
            View(false);
        }
        Place(p,at,0);
        View(true);
        Carry("Take",277223);
        Watch(8);
        EventRequire(p.Attention.Memory==null,"Weapon spotted through a wall.");
        View(false);
        Watch(2);
        var m=p.Attention.Memory;
        EventRequire(m is {Source:21,Kind:Incident.Weapon,Told:false},"Missing firsthand memory.");
        Carry("Slot",0);
        View(true);
        Watch(180);
        EventRequire(p.Attention.Memory==m&&!ReactionBusy(p),"Repeated incident or failed to resume the route.");
        Save();
        EventRequire(p.Attention.Memory==m&&q.Attention.Memory==null,"Save leak between students.");
        Place(p,at,0);
        View(true);Think(34);
        EventRequire(!p.Attention.Looking,"Remembered a student through a blocked sightline.");
        View(false);Think(2);
        EventRequire(!p.Attention.Looking,"Looked with no delay.");
        Think(7);
        EventRequire(p.Attention.Looking&&p.Attention.Hesitate>0,"Missing delayed glance.");
        var face=JsonSerializer.SerializeToElement(ReactionFaces(.05f)).EnumerateArray().First(f=>f.GetProperty("id").GetInt32()==p.Id);
        EventRequire(face.GetProperty("gaze").GetArrayLength()==2,"Missing animated gaze.");
        float spacing=ComfortDistance(p);
        p.Script["Friend"]=1;
        EventRequire(ComfortDistance(p)<spacing,"Friendship did not change spacing.");
        p.Script["Friend"]=0;

        Place(q,at+Vector3.UnitX+Vector3.UnitY*4,MathF.PI);
        Think(35);
        EventRequire(q.Attention.Memory==null&&exchanges.Count==0,"Whisper heard across floors.");
        var door=entrances.First(d=>d.Door.Int("Open")==0);
        EventRequire(ShutDoorBetween(door.Center-door.Normal,door.Center+door.Normal),"Shut door ignored.");
        Place(q,at+Vector3.UnitX,MathF.PI/2);
        Think(39);
        EventRequire(exchanges.Count==0&&q.Attention.Memory==null,"Started talking to the back of a head.");
        Place(q,at+Vector3.UnitX,-MathF.PI/2);
        for(int i=0;i<27&&exchanges.Count==0;i++)Think(1);
        EventRequire(exchanges.Count==1&&p.Attention.Looking&&q.Attention.Looking,"No exchange between nearby clubmates.");
        TickAttention(0);
        EventRequire(exchanges.Count==1,"A paused frame erased an exchange.");
        effectsToPlay.Clear();
        Think(8);
        EventRequire(effectsToPlay.Count(s=>s.name=="StudentWhisper")==1,"Missing or repeated whisper.");
        q.Script["InEvent"]=1;
        Think(1);
        EventRequire(q.Attention.Memory==null&&exchanges.Count==0,"Interrupted warning leaked.");
        q.Script["InEvent"]=0;
        int before=police.Int("Witnesses");
        float repBefore=rep.Num("PendingRep");
        effectsToPlay.Clear();
        Think(86);
        EventRequire(effectsToPlay.Count(s=>s.name=="StudentWhisper")==1,"The second warning did not play once.");
        EventRequire(p.Attention.Memory is {Told:true}&&q.Attention.Memory is {Source:21,Kind:Incident.Weapon},"Failed to share firsthand memory.");
        EventRequire(police.Int("Witnesses")==before&&q.Script.Int("Witness")==0&&q.Script.Num("Alarm")==0&&rep.Num("PendingRep")==repBefore,
            "Hearsay raised a real alarm or cost reputation.");
        Save();
        Place(r,at-Vector3.UnitX,MathF.PI/2);
        Think(100);
        EventRequire(exchanges.Count==0&&r.Attention.Memory==null,"Rumor cascaded on reload.");
        var heard=Opening(ConversationContext(q.Script));
        EventRequire(heard.Line.Contains(FirstName(p.Script))&&heard.Answers.Length==2,"Conversation lost its source.");
        heard.Answers[0].Choose();
        EventRequire(!WaryOfPlayer(q)&&WaryOfPlayer(p),"Reassurance affected the wrong student.");
        var direct=Opening(ConversationContext(p.Script));
        EventRequire(direct.Line!=heard.Line&&direct.Answers.Length==2,"No direct explanation.");
        direct.Answers[1].Choose();
        EventRequire(ComfortDistance(p)>spacing,"Dismissal had no effect.");
        Save();
        EventRequire(WaryOfPlayer(p)&&!WaryOfPlayer(q)&&ConcernOpening(ConversationContext(p.Script))==null,
            "Conversation repeated after reload.");
        schoolClock["Weekday"]=schoolClock.Int("Weekday")+2;
        RestoreAttention();
        EventRequire(p.Attention.Memory!=null&&q.Attention.Memory==null,"Hearsay did not fade before direct memory.");
        manager["Week"]=manager.Int("Week")+1;
        RestoreAttention();
        EventRequire(p.Attention.Memory==null,"Suspicion leaked into a different week.");
        preferences[ConcernKey(p.Id)]="{bad data";
        RestoreAttention();
        EventRequire(p.Attention.Memory==null&&preferences.Read(ConcernKey(p.Id))==null,"Bad memory prevented recovery.");

        Place(p,at,0);
        View(false);
        bool SawGlance(){
            for(int i=0;i<18;i++){
                Think(1);
                if(p.Attention.Looking)return true;
            }
            return false;
        }
        EventRequire(!SawGlance(),"A stranger stared at a distant player.");
        p.Script["Friend"]=1;
        EventRequire(SawGlance(),"A friend failed to recognize the player.");
        p.Script["Friend"]=0;
        RestoreAttention();
        Place(p,at,MathF.PI/2);
        Place(q,at+Vector3.UnitX,-MathF.PI/2);
        foreach(var member in new[]{p,q}){
            member.Plan[member.Phase]=member.Current with{Action="Socialize"};
            member.Script["GroupMotion"]=1;
            member.Pose=4;member.Arrived=true;
        }
        p.Script["SpeechAge"]=.01f;
        Think(1);
        EventRequire(!q.Attention.Looking,"Group glance had no reaction delay.");
        p.Script["SpeechAge"]=.73f;
        Think(1);
        EventRequire(q.Attention.Looking,"A nearby group listener never acknowledged the speaker.");
        p.Script["SpeechAge"]=0f;
        Think(1);
        EventRequire(!q.Attention.Looking,"A completed group line kept control of the listener.");
        Console.WriteLine("Passed personal memory, vision, delayed glance, friendship, private warning, social replies and save/restore.");
    }

    void CheckPassage(){
        var p=people[21];var q=people[22];
        var at=new Vector3(0,0,-45);
        observing=false;
        foreach(var other in order)other.Finished=other!=p&&other!=q;
        void Place(Resident person,Vector3 from,Vector3 to){
            person.Paused=person.Arrived=false;
            person.Next=0;
            person.Pose=from==to?4:1;
            person.Position=person.FrameStart=from;
            person.Path=from==to?[]:[to];
            person.Stride=default;
            EventRequire(nav!.CanWalk(from,to,exact:true),"Test lane is blocked.");
        }
        void CheckMove(Resident person,float budget){
            EventRequire(Vector3.Distance(person.FrameStart,person.Position)<=budget+.0001f,"Gained speed while steering.");
            EventRequire(nav!.CanWalk(person.FrameStart,person.Position,exact:true),"Walked through an obstacle.");
        }
        void Scenario(string name,float dt,Vector3 from,Vector3 target,float speed){
            Place(p,at-Vector3.UnitX*2,at+Vector3.UnitX*2);
            Place(q,from,target);
            float closest=float.MaxValue;
            for(int i=0;i*dt<8;i++){
                p.FrameStart=p.Position;q.FrameStart=q.Position;
                p.Stride=q.Stride=default;
                WalkPath(p,dt,1);WalkPath(q,dt,speed);
                SampleStride(p,dt);SampleStride(q,dt);
                SteerCrowd();Separate(dt);
                CheckMove(p,dt);CheckMove(q,dt*speed);
                closest=Math.Min(closest,Vector3.Distance(p.Position,q.Position));
                if(p.Next==p.Path.Count&&q.Next==q.Path.Count)break;
            }
            Console.WriteLine($"{name} dt={dt:F3} clearance={closest:F3}");
            EventRequire(p.Next==p.Path.Count&&q.Next==q.Path.Count,$"{name} deadlocked.");
            EventRequire(closest>=.40f,$"{name} clearance fell to {closest:F3} m.");
        }
        foreach(float dt in new[]{1f/60,.1f,.2f}){
            Scenario("Opposite",dt,at+Vector3.UnitX*2,at-Vector3.UnitX*2,1);
            Scenario("Crossing",dt,at+Vector3.UnitZ*2,at-Vector3.UnitZ*2,1);
            Scenario("Stationary",dt,at,at,0);
            Scenario("Following",dt,at-Vector3.UnitX,at+Vector3.UnitX*3,.75f);
        }
        var door=entrances.First();
        p.Stride.Rate=q.Stride.Rate=1;
        p.Position=door.Center+door.Normal*.57f;
        q.Position=door.Center-door.Normal*.08f;
        EventRequire(QueueAtDoor(p,q)&&p.Stride.Rate<1&&q.Stride.Rate==1,"Student at threshold should have priority.");
        p.Stride.Rate=1;
        q.Position=door.Center-door.Normal*.57f;
        EventRequire(QueueAtDoor(q,p)&&p.Stride.Rate==1&&q.Stride.Rate<1,"Unstable doorway tie.");
        ObservePlayer(at.X,at.Y,at.Z,0,0,0,false,0,false,[]);
        p.Position=at+Vector3.UnitX*.47f;
        EventRequire(!KeepsPlayerClear(p,at+Vector3.UnitX*.1f)&&KeepsPlayerClear(p,at+Vector3.UnitX*.56f),
            "Crowd steering ignored player clearance.");
        float PassPlayer(Concern? memory){
            Place(p,at-Vector3.UnitZ*2,at+Vector3.UnitZ*2);
            p.Attention.Memory=memory;
            float nearest=float.MaxValue;
            for(int i=0;i<140&&p.Next<p.Path.Count;i++){
                WalkPath(p,.05f,1);
                nearest=Math.Min(nearest,Vector3.Distance(p.Position,at));
            }
            EventRequire(p.Next==p.Path.Count,"Stopped at a player despite a clear lane.");
            return nearest;
        }
        float ordinary=PassPlayer(null);
        float wary=PassPlayer(new(manager.Int("Week"),SocialDay,p.Id,Incident.Weapon));
        EventRequire(wary>ordinary+.06f,$"The wary approach did not leave more space ({ordinary:F3}, {wary:F3}).");
        Console.WriteLine("Passed crowd passing, queueing and doorway priority.");
    }

    void MeasureArrival(string[] args){
        float dt=args.Contains("slow")?.2f:args.Contains("fast")?.05f:.1f;
        bool observe=args.Contains("observe");
        float overlaps=0,over35=0,over47=0;
        var counts=new int[6];
        for(int i=0;i*dt<120;i++){
            Clock((int)MathF.Round((i+1)*dt*30)-(int)MathF.Round(i*dt*30));
            if(observe)ObservePlayer(3f,0,-46,0,0,0,false,0,false,[]);
            AdvanceFrame(dt);
            if((i+1)%(int)MathF.Round(20/dt)==0)counts[(int)MathF.Round((i+1)*dt/20)-1]=order.Count(p=>p.Phase>=2);
            for(int j=0;j<order.Count;j++){
                var p=order[j];
                if(p.Finished||p.Paused||p.Pose!=1)continue;
                if(p.Position.Z> -20)continue;
                for(int k=0;k<order.Count;k++){
                    var q=order[k];
                    if(j==k||q.Finished||q.Paused||q.Pose==1&&j>k)continue;
                    var ds=Vector3.DistanceSquared(p.Position,q.Position);
                    if(ds<.47f*.47f)over47+=dt;
                    if(ds<.35f*.35f)over35+=dt;
                    if(ds<.2f*.2f)overlaps+=dt;
                }
            }
        }
        Console.WriteLine($"Arrival dt={dt:F3} pair-seconds <.2m {overlaps:F2} <.35m {over35:F2} <.47m {over47:F2}. Past lockers every 20 s: {string.Join(",",counts)}");
        EventRequire(over35<65&&counts[^1]>=70,"Entrance spacing or progress regressed.");
    }
}
