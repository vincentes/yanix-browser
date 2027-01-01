using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // Keep the scene's roster, persona, schedule, clips and script references.
    // Move the player to the requested side of a student for reproducible inputs.
    void ContactFrameTest(Resident p,string kind,string[] args){
        int id=p.Id;
        var actor=p.Script;
        bool walking=kind is "detour" or "occupied" or "corner";
        var center=new Vector3(0,0,-45);
        if(kind=="corner"){
            // Find a real one-sided obstruction on the ground floor.
            var axis=Vector3.UnitZ*2;
            bool found=false;
            for(float z=-46;z<-5&&!found;z+=.5f)for(float x=3;x<36;x+=.5f){
                var mid=new Vector3(x+.25f,0,z+.25f);
                var left=mid-Vector3.UnitX*.5f;
                if(!nav!.CanWalk(mid-axis,mid+axis)||nav.CanWalk(mid,mid+Vector3.UnitX*.5f)||
                    !nav.CanWalk(left-axis,left+axis)||!nav.CanWalk(mid,left))continue;
                center=mid;found=true;break;
            }
            EventRequire(found,"No unobstructed path beside a wall");
        }
        bool wall=args.Contains("wall");
        float step=args.Contains("slow")?.2f:.05f;
        p.Position=walking?center-Vector3.UnitZ*2:center;
        var target=walking&&kind!="occupied"?center+Vector3.UnitZ*2:center;
        var dest=new Slot{{"position",Values(target)},{"rotation",Rotation(0)}};
        p.Plan[p.Phase]=new(20,"Seat","Stand",dest,p.Current.Code,[]);
        p.Path=walking?[target]:[];
        p.Arrived=!walking;p.Next=0;p.Yaw=0;
        p.Transform["position"]=Values(p.Position);p.Transform["rotation"]=Rotation(0);
        actor["CurrentDestination"]=dest;
        actor["IgnoreTimer"]=0f;
        root["CanMove"]=1;
        if(kind=="held"){
            var tool=props.Values.First(o=>o.Type=="WeaponScript"&&o.Script.Int("Suspicious")==0&&OnFloor(o));
            Carry("Take",tool.Key);
            EventRequire(Equipped?.Int("Suspicious")==0,"Missing tool fixture");
        }else if(kind is "armed" or "detained")Carry("Take",277223);
        var at=walking?center:center+Vector3.UnitZ*(kind=="approach"?-.8f:.86f);
        // At the side the player is outside the head's forward hemisphere,
        // but in the arc checked by UpdateMisc. Straight ahead, vision acts first.
        if(kind=="armed")at=center+new Vector3(.76f,0,-.3f);
        float[] sensor=[at.X,at.Y,at.Z,MathF.PI,0,0,0,0,0];
        int[] mask=order.Where(r=>wall||r.Id!=id).Select(r=>r.Id).ToArray();
        bool locked=false,announced=false,alarmed=false,shoved=false,sprayed=false;
        float drift=0,nearest=100,side=0;
        for(int i=0;i*step<15&&!SchoolLost;i++){
            sensor[4]=kind=="approach"&&i==0?1:0;
            if(kind=="occupied"&&i*step>=9)sensor[0]=2;
            using var doc=JsonDocument.Parse(ReactionFrame(step,sensor,mask));
            var frame=doc.RootElement;
            var contact=frame.GetProperty("contact");
            if(contact.ValueKind==JsonValueKind.Object){
                if(contact.TryGetProperty("position",out var pos)){
                    var corrected=new Vector3(pos[0].GetSingle(),pos[1].GetSingle(),pos[2].GetSingle());
                    drift=Math.Max(drift,Vector3.Distance(playerPosition,corrected));
                    sensor[0]=corrected.X;sensor[1]=corrected.Y;sensor[2]=corrected.Z;
                    sensor[3]=contact.GetProperty("yaw").GetSingle();
                }
                locked|=contact.TryGetProperty("freeze",out var stop)&&stop.GetBoolean();
            }
            var ui=frame.GetProperty("ui");
            if(ui.TryGetProperty("speaker",out var who)&&who.ValueKind==JsonValueKind.Number&&who.GetInt32()==id)
                announced|=!string.IsNullOrWhiteSpace(ui.GetProperty("speech").GetString());
            alarmed|=actor.Int("Alarmed")!=0;
            shoved|=actor.Int("Shoving")!=0;
            sprayed|=actor.Int("Spraying")!=0;
            side=Math.Max(side,MathF.Abs(p.Position.X-center.X));
            if(kind=="corner")EventRequire(p.Position.X<center.X+.03f&&nav!.CanWalk(p.Position,p.Position),"Walked through the wall");
            nearest=Math.Min(nearest,Vector3.Distance(p.Position,playerPosition));
            if(i*step<9&&kind=="occupied")EventRequire(!p.Arrived,"Declared occupied goal reached");
        }
        Console.WriteLine($"Contact {kind} {id} reached={p.Arrived} near={nearest:F3} drift={drift:F3} side={side:F3} warning={actor.Int("WarningsGiven")} locked={locked} subtitle={announced} alarmed={alarmed} shove={shoved} spray={sprayed} loss={ContactDefeat}");
        if(walking){
            EventRequire(drift<.005f&&nearest>=.299f&&p.Arrived&&Vector3.Distance(p.Position,target)<.1f,"Blocked or displaced");
            if(kind=="occupied"){
                EventRequire((actor.Int("WarningsGiven")>0)==!wall&&announced==!wall,"Missing or unexpected warning");
            }else EventRequire(side>.3f&&side<.8f,"Missing or excessive steering");
        }else if(wall){
            EventRequire(!locked&&!shoved&&!sprayed,"Contact through wall");
        }else if(kind=="detained"){
            EventRequire(alarmed&&locked&&actor.Int("Witnessed")==DialogueConstant("StudentWitnessType","Weapon")&&
                items["CounselorScript"].Int("Interrogating")==1,"Missing council referral");
        }else if(kind=="armed"){
            EventRequire(sprayed&&locked&&announced&&ContactDefeat=="Expelled","Missing armed response");
        }else{
            if(kind=="approach"){
                EventRequire(alarmed,"Approach from behind was missed");
                EventRequire(actor.Num("TempBlindTimer")==0,"Council member did not regain sight after the startle.");
            }
            EventRequire(shoved&&locked&&announced&&!sprayed&&root.Int("CanMove")!=0,"Missing shove, warning or release");
        }
    }

    void ContactTest(string[] args){
        int token=Array.IndexOf(args,"contact");
        string kind=args[token+1];
        if(kind is "detour" or "occupied" or "corner" or "approach" or "armed" or "detained" or "held"){
            ContactFrameTest(people[int.Parse(args[token+2])],kind,args);
            return;
        }
        bool classic=manager.Int("Eighties")!=0;
        var ids=kind=="portraits"?people.Values.Where(p=>p.Id>1&&p.Id<90).Select(p=>p.Id).ToArray():
            new[]{int.Parse(args[token+2])};
        var center=new Vector3(0,0,-45);
        int phases=0,poses=0;
        foreach(int id in ids){
            var p=people[id];
            var actor=p.Script;
            var anim=actor.Child("CharacterAnimation");
            var cam=actor.ArrayOf("CameraAnims");
            var now=schoolClock.Num("HourTime");
            var start=p.Position;
            root["CanMove"]=1;
            p.Position=center;
            p.Arrived=kind!="sidestep";
            p.Yaw=0;
            p.Transform["position"]=Vec(center.X,center.Y,center.Z);
            p.Transform["rotation"]=Rotation(0);
            playerRunning=args.Contains("run");playerStance=args.Contains("crouch")?1:0;
            playerSpeed=kind is "bump" or "rear" or "repeat" or "aimbump"?playerRunning?5:1:0;
            playerAiming=kind is "portraits" or "photo" or "gaze" or "aimbump" or "distant" or "behind" or "obstructed";
            playerCameraTarget=playerAiming?id:0;
            playerYaw=MathF.PI;
            root["Aiming"]=I(playerAiming);
            playerPosition=center+new Vector3(0,0,kind switch{
                "photo" or "portraits" or "obstructed"=>1.16f,"rear"=>-1.5f,"behind"=>-1.2f,
                "distant"=>2.1f,"collision"=>.07f,"gaze" or "stay"=>.8f,_=>.43f});
            if(classic&&playerAiming)root["Club"]=7;
            if(kind=="talk"){
                EventRequire(CanOpenConversation(p),"The student was unexpectedly blocked.");
                actor["Alarm"]=5f;
                EventRequire(!CanOpenConversation(p),"Dialogue opened during a reaction.");
                actor["Alarm"]=0f;
                EventRequire(CanOpenConversation(p),"Dialogue did not recover.");
                int period=schoolClock.Int("Period");
                schoolClock["Period"]=2;
                EventRequire(!CanOpenConversation(p),"Conversation opened during class.");
                schoolClock["Period"]=3;
                actor["BusyAtLunch"]=1;
                EventRequire(!CanOpenConversation(p),"Conversation opened during a protected lunch.");
                schoolClock["Period"]=period;
                actor["BusyAtLunch"]=0;
                foreach(var reason in new[]{"Warned","Ignoring","Wet"}){
                    actor[reason]=1;
                    EventRequire(!CanOpenConversation(p),$"Conversation opened despite {reason}.");
                    actor[reason]=0;
                }
                Console.WriteLine($"Student {id} accepted normal conversation, declined during alarm and recovered.");
                return;
            }
            bool wall=args.Contains("wall");
            int seen=0,shoves=0,previous=actor.Int("Shoving"),creepy=root.Int("Creepiness");
            bool near=false,stopped=false,locked=false,restored=false;
            var first=playerPosition;
            const float step=.05f;
            int count=kind switch{
                "portraits" or "photo"=>200,"warn" or "repeat"=>600,"stay"=>390,"collision"=>1,_=>90};
            for(int i=0;i<count;i++){
                if(kind=="repeat"&&i>0&&i<205&&i%45==0)playerPosition=p.Position+new Vector3(0,0,.43f);
                if(i==350&&kind=="stay")playerPosition.Z+=2;
                if(i==70){playerAiming=false;playerCameraTarget=0;root["Aiming"]=0;}
                bool covered=wall||kind=="obstructed"||shoves>0&&args.Contains("close");
                ObservePlayer(playerPosition.X,playerPosition.Y,playerPosition.Z,playerYaw,playerSpeed,playerStance,
                    playerAiming,playerCameraTarget,playerRunning,covered?[id]:[]);
                bool held=TickContact(p,step,now);
                if(actor.Int("CameraReacting")!=0){
                    int phase=actor.Int("CameraReactPhase");
                    if(phase is >=1 and <=3){
                        var clip=(string)cam[phase]!;
                        EventRequire(held&&clip==anim.Read("clip") as string&&anim.Child(clip).Num("length")>0,$"Missing camera animation for student {id}, phase {phase}.");
                        if(i==22)EventRequire(!CanOpenConversation(p),"Conversation replaced an active camera pose.");
                        seen|=1<<phase;
                    }
                }
                if(actor.Int("Shoving")!=0&&previous==0){
                    shoves++;
                    var clip=(string)actor["ShoveAnim"]!;
                    EventRequire(held&&clip==anim.Read("clip") as string&&anim.Child(clip).Num("length")>0,$"Missing shove for {id}.");
                }
                previous=actor.Int("Shoving");
                var result=PlayerContact(step);
                if(result!=null){
                    var state=JsonSerializer.SerializeToElement(result);
                    if(state.TryGetProperty("position",out var xyz)){
                        playerPosition=new Vector3(xyz[0].GetSingle(),xyz[1].GetSingle(),xyz[2].GetSingle());
                        playerYaw=state.GetProperty("yaw").GetSingle();
                    }
                    if(state.TryGetProperty("freeze",out var freeze))locked|=freeze.GetBoolean();
                    if(state.TryGetProperty("stopAiming",out var close)&&close.GetBoolean()){
                        stopped=true;playerAiming=false;playerCameraTarget=0;
                    }
                }
                if(kind=="stay"&&i==150)EventRequire(HeartLevel>.9f&&HeartRate is >=60 and <=240,"Proximity heartbeat did not rise");
                if(kind=="stay"&&i==389)EventRequire(HeartLevel<.001f,"Proximity heartbeat did not recover");
                if(root.Int("NearSenpai")!=0)near=true;
                if(actor.Int("Alarmed")!=0||ContactDefeat!=null)break;
                if(args.Contains("files")&&!restored&&i==24){
                    var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{0,0,-44,0,0,3,0,1})))!;
                    int current=actor.Int("CameraReactPhase");
                    var clip=anim.Read("clip") as string;
                    float time=string.IsNullOrEmpty(clip)?0:anim.Child(clip).Num("time");
                    SchoolResume(1,file);
                    p=people[id];actor=p.Script;anim=actor.Child("CharacterAnimation");cam=actor.ArrayOf("CameraAnims");
                    EventRequire(current==actor.Int("CameraReactPhase")&&
                        (string.IsNullOrEmpty(clip)||MathF.Abs(time-anim.Child(clip).Num("time"))<.001f),"Reaction changed on reload.");
                    restored=true;
                }
            }
            if(wall){
                EventRequire(!locked&&shoves==0&&seen==0&&actor.Int("WarningsGiven")==0&&
                    Vector3.Distance(playerPosition,first)<.001f,"Contact through wall.");
            }else if(kind is "portraits" or "photo"){
                bool expect=actor.Int("Club") is not (12 or 14)&&(classic||id!=10);
                EventRequire(seen==(expect?14:0),$"Camera phases for student {id} were {seen}.");
                EventRequire(!ProximityBusy(p)&&actor.Int("Routine")!=0,$"Student {id} failed to resume.");
                if(expect)poses++;
                phases+=System.Numerics.BitOperations.PopCount((uint)seen);
            }else if(kind is "distant" or "behind" or "obstructed")EventRequire(seen==0,"Off-target camera pose.");
            else if(kind is "bump" or "aimbump"){
                EventRequire(shoves==1&&locked&&Vector3.Distance(playerPosition,first)>.45f&&
                    root.Int("CanMove")!=0&&!ProximityBusy(p)&&actor.Int("Routine")!=0,"Shove did not release both actors.");
                if(kind=="aimbump")EventRequire(stopped,"Camera remained active after shove.");
            }else if(kind=="repeat"){
                EventRequire(shoves==5,"Repeated contact lost a shove.");
                EventRequire(actor.Int("Club")==14?actor.Int("Threatened")!=0&&actor.Int("Alarmed")!=0:
                    ContactDefeat=="Expelled","Missing escalation.");
            }else if(kind=="collision")EventRequire(MathF.Abs(Vector3.Distance(playerPosition,center)-.3f)<.001f,"Collider radius incorrect.");
            else if(kind=="warn")EventRequire(actor.Int("WarningsGiven")>=5&&(actor.Num("PendingRep")<0)==(actor.Int("Teacher")==0),$"Wrong warning count or reputation change for student {id} warnings={actor.Int("WarningsGiven")}, distance={actor.Num("DistanceToPlayer")}, timer={actor.Num("PersonalSpaceTimer")}, loss={actor.Num("RepLoss")} position={playerPosition} p={p.Position}.");
            else if(kind=="rear")EventRequire((actor.Int("Alarmed")!=0||actor.Num("Alarm")>=100)==(playerStance==0),"Unexpected council response to movement from behind.");
            else if(kind=="stay")EventRequire(near&&root.Int("NearSenpai")==0&&root.Int("Creepiness")>creepy,"Senpai proximity effect did not progress.");
            else if(kind=="gaze")EventRequire(near&&stopped,"Close-up aiming did not stop.");
            if(kind!="portraits")Console.WriteLine($"Contact {kind} student={id}, phases={seen} shoves={shoves} warningCount={actor.Int("WarningsGiven")} reputation={actor.Num("PendingRep")} near={near} stopCamera={stopped} loss={ContactDefeat}.");
            p.Position=start;
            p.Transform["position"]=Vec(start.X,start.Y,start.Z);
        }
        if(kind=="portraits")Console.WriteLine($"Tested {ids.Length} students, {poses} responses over {phases} animation phases.");
    }
}
