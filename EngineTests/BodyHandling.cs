using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // Real encounter and equipment state. No manufactured disposal commands.
    public void TestBodyHandling(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var where=WitnessOrigin;
        int id=args.Contains("key")?71:args.Contains("male")?22:81;
        PlaceWitness(id,0,.8f,MathF.PI);
        var frame=new[]{where.X,where.Y,where.Z,0};
        var limbs=new[]{0f,.1f,where.Z+.7f,0,.1f,where.Z+.5f,0,.1f,where.Z+.3f,0,.1f,where.Z+.9f};
        void Require(bool ok,string what){
            if(!ok)throw new Exception(what+" "+HandlingState());
        }
        string PressBody(int index)=>Handling(id,index,0,[..frame,..limbs]);
        void Step(float seconds){
            for(int i=0;i<seconds*30;i++)Handling(0,-1,1f/30,frame);
        }
        var garden=new float[]{-63.7f,0,-35,MathF.PI/2};
        var hole=gardenHoles[275176].Script;
        if(args.Contains("garden")){
            Carry("Take",275538);
            Console.WriteLine(Handling(275176,0,0,garden));
            Require(root.Int("Digging")==1,"dig");
            for(int i=0;i<315;i++)Handling(0,-1,1f/30,garden);
            Require(root.Int("Digging")==0&&hole.Int("Dug")!=0,"garden ready");
            Carry("Menu",1);
        }
        if(args.Contains("sewer")){
            Carry("Take",279819);
            Console.WriteLine(Handling(281153,0,0,[34,0,23.5f,0]));
            Require(manholes[281153].Script.Int("Open")==1,"open cover");
            Carry("Menu",1);
        }
        if(args.Contains("acid")){
            var vat=chippers.Values.Single(c=>c.Script.Int("Acid")==1).Script;
            Require(vat.Child("Prompt").Int("enabled")==0,"vat should require club");
            root["Club"]=8;fuel=1200000;
            Run("ClubManagerScript","ActivateClubBenefit",clubs);
            Require(vat.Child("Prompt").Int("enabled")==1,"science benefit");
        }
        PressBody(1);
        Require(HeldStudent==null&&fallenStudents.Count==0&&!people[id].Finished&&people[id].Script.Int("DeathType")==0,"untouched");
        ObservePlayer(where.X,0,where.Z,0,0,0,false,0,false,[]);
        Carry("Take",277223);
        var result=JsonSerializer.Deserialize<JsonElement>(Encounter(id,[]));
        Require(result.GetProperty("corpses").GetInt32()==1,"encounter");
        var body=people[id].Script.Child("Ragdoll");
        if(args.Contains("key")){
            Carry("Menu",1);
            for(int n=0;n<30;n++)AdvancePocket(.05f);
            var owner=people[id];
            var at=owner.Position;
            var state=JsonSerializer.Deserialize<JsonElement>(SchoolPocket("",0,at.X,at.Y,at.Z,0));
            Console.WriteLine(state);
            Require(state.GetProperty("available").GetBoolean()&&state.GetProperty("dropped").ValueKind==JsonValueKind.Array,"loose shed key");
            if(args.Contains("save"))ResumeWitnessFrame(frame);
            for(int n=0;n<14;n++)SchoolPocket("Y",.05f,at.X,at.Y,at.Z,0);
            Require(inventory.Int("ShedKey")!=0&&manager.Child("ShedDoor").Int("Locked")==0,"pick up key");
            return;
        }
        Console.WriteLine($"Male={body.Int("Male")} "+HandlingState());
        if(args.Contains("trail")){
            // Take one student away from an existing pool and return to
            // the same tile after visiting the floors directly above it.
            var spawner=body.Child("BloodPoolSpawner");
            void Advance(int n,bool contacts=true){
                for(int i=0;i<n;i++){
                    Handling(0,-1,.05f,frame);
                    if(contacts)AdvanceBlood(.05f);
                    Require(spawner.Int("NearbyBlood")>=0,"negative pool contact count");
                }
            }
            void MoveTo(float y,bool contacts){
                PressBody(3);
                Advance(70,contacts);
                Require(HeldStudent==body&&root.Int("Carrying")==1,"pick up bleeding student");
                frame=[where.X,y,where.Z+1,0];
                Advance(3,contacts);
                Carry("Menu",1);
                Advance(29,contacts);
                Require(spawner.Child("MyCollider").Int("enabled")==0,"released trigger reopened too early");
                Advance(6,contacts);
                Advance(39);
                Require(spawner.Int("NearbyBlood")==1,"lost contact with the new floor");
            }
            Advance(35);
            Require(Pools.Length==1&&spawner.Int("NearbyBlood")==1,"initial contact");
            foreach(int y in new[]{4,8,12}){
                MoveTo(y,true);
                Require(Pools.Length==1+y/4,"duplicate pool on the upper floor");
            }
            if(args.Contains("save")){
                ResumeWitnessFrame(frame);
                body=people[id].Script.Child("Ragdoll");
                spawner=body.Child("BloodPoolSpawner");
            }
            // Trigger events can pause while paired actions are playing.
            foreach(int y in new[]{8,4,0})MoveTo(y,false);
            Require(Pools.Length==4&&spawner.Int("PoolsSpawned")==4,"duplicate pool after returning");
            foreach(var y in new[]{0,4,8,12}){
                var position=new Vector3(where.X,y+.012f,where.Z+1);
                var tr=Pools.OfType<Slot>().Single(t=>Vector3.DistanceSquared(At(t),position)<.001f);
                Require(tr.Child("BloodPoolScript").Int("StudentBloodID")==id,"pool identity lost");
            }
            Console.WriteLine("One pool per floor after carry and return.");
            // Moving the hips just inside the pool's edge must not hide the
            // fact that the shrinking pool later leaves a stationary sensor.
            SetFallen(people[id],new Vector3(.48f,0,where.Z+1),0);
            Advance(2);
            Require(Pools.Length==4&&spawner.Int("NearbyBlood")==1,"pool edge");
            var lower=(Slot)Pools[0]!;
            var upper=(Slot)Pools[1]!;
            var upperScale=upper.Child("localScale").Num("x");
            WaterAction(new(25.5f,0,-31.35f),"Y","Carry");
            root.Child("PickUp").Child("Mop")["Bleached"]=1;
            WaterStep(where,"A");
            Require(root.Int("Mopping")!=0,"sweep at pool edge");
            float[] head=[0,.07f,where.Z+1,.19f,.22f,.22f,0,0,0,1];
            for(int i=0;i<14;i++){
                SchoolCleaning("A",.05f,where.X,where.Y,where.Z,0,head);
                AdvanceBlood(.05f);
            }
            Require(lower.Int("destroyed")==0&&lower.Child("localScale").Num("x")<.4f,"shrink original pool");
            Require(upper.Child("localScale").Num("x")==upperScale,"swept through a floor");
            Require(Pools.Length==5&&spawner.Int("NearbyBlood")==1,"stale contact after mopping");
            return;
        }
        Console.WriteLine(PressBody(1));
        Require(HeldStudent==body&&root.Int("Dragging")!=0&&body.Int("LimbID")==2,"drag");
        Console.WriteLine(Move(where.X,0,where.Z,0,0,1,false,.03f));
        if(args.Contains("motion")){
            // The nearest limb is a leg. Feed the world marker and velocity
            // back just as the scene solver does during a drag.
            var pose=new float[MotionValues];
            pose[3]=1;pose[4]=.12f;pose[5]=.9f;pose[6]=where.Z;
            for(int i=7;i<pose.Length;i+=13){
                pose[i]=.21f;pose[i+1]=.18f;pose[i+2]=where.Z+.5f;
                pose[i+6]=1;pose[i+7]=.75f;
            }
            var hip=new Vector3(.21f,.18f,where.Z+.5f);
            string Apply(Vector3 v)=>Handling(0,-1,1f/60,[..frame,id,v.X,v.Y,v.Z,0,..pose]);
            Apply(hip);
            Require(At(body.Child("Prompt").Child("transform"))==hip&&At(people[id].Script.Child("Hips"))==hip,"drag marker");
            Apply(hip+Vector3.UnitX*30);
            Require(At(people[id].Script.Child("Hips"))==hip,"reject a stale drag frame");
            ResumeWitnessFrame(frame);
            body=people[id].Script.Child("Ragdoll");
            var view=JsonSerializer.Deserialize<JsonElement>(Handling(0,-1,0,frame)).GetProperty("bodies")[0];
            Require(HeldStudent==body&&view.GetProperty("motion").Deserialize<float[]>()!.SequenceEqual(pose)&&
                At(people[id].Script.Child("Hips"))==hip,"resume pose, marker and grip");
            Move(where.X,0,where.Z,0,0,1,true,.03f);
            Step(.04f);
            Require(HeldStudent==null&&DynamicBody(body),"sprint releases the grip while the body is moving");
            hip.X+=.04f;
            Apply(hip);
            Require(At(people[id].Script.Child("Hips"))==hip,"keep motion after release");
            Move(where.X,0,where.Z,0,0,0,false,.03f);
        }else PressBody(1);
        Require(HeldStudent==null&&root.Int("Dragging")==0,"release");
        Console.WriteLine(PressBody(3));
        Require(HandlingPhase=="Lifting"&&body.Read("motion")==null,"lift clears physical pose");
        Step(.5f);
        Console.WriteLine(HandlingState());
        Step(3);
        Require(HandlingPhase==null&&root.Int("Carrying")!=0,"carry");
        Console.WriteLine(Move(where.X,0,where.Z,0,0,1,false,.03f));
        if(args.Contains("save")){
            ResumeWitnessFrame(frame);
            body=people[id].Script.Child("Ragdoll");
            Require(HeldStudent==body&&root.Int("Carrying")!=0,"resume");
        }
        if(args.Contains("garden")){
            Handling(0,-1,.05f,garden);
            Carry("Menu",1);
            Step(.1f);
            Require(hole.Int("Bury")!=0,"trigger");
            Carry("Take",275538);
            Console.WriteLine(Handling(275176,0,0,garden));
            Require(root.Int("Burying")!=0,"bury begun");
            for(int i=0;i<315;i++)Handling(0,-1,1f/30,garden);
            Require(root.Int("CanMove")!=0&&body.Int("Disposed")!=0&&!VisibleBody(body)&&police.Int("Corpses")==0,"buried");
            Console.WriteLine(BrowserAudio());
            return;
        }
        int station=args.Contains("burn")?276186:args.Contains("acid")?(args.Contains("--classic")?281494:278056):
            args.Contains("sewer")?281153:args.Contains("kiln")?277317:
            args.Contains("wood")?280339:args.Contains("locker")?276001:args.Contains("freezer")?275641:
            args.Contains("chest")?282200:args.Contains("coffin")?282549:args.Contains("roof")?275056:0;
        if(station!=0){
            var prop=handlingStations[station];
            var s=prop.Script;
            var at=At(s.Child("transform"));
            at.X-=station==276186?1.8f:.4f;
            frame=[at.X,at.Y,at.Z,MathF.PI/2];
            Handling(0,-1,.05f,frame);
            Console.WriteLine(Handling(station,-1,0,frame));
            string Use(int index)=>Handling(station,index,0,frame);
            Console.WriteLine(Use(bodyLockers.ContainsKey(station)||station is 275056 or 281153?0:3));
            for(int i=0;i<200;i++){
                var r=JsonSerializer.Deserialize<JsonElement>(Handling(0,-1,1f/30,frame));
                if(r.GetProperty("action").ValueKind==JsonValueKind.Object){
                    var a=r.GetProperty("action");
                    var v=a.GetProperty("position");
                    frame=[v[0].GetSingle(),v[1].GetSingle(),v[2].GetSingle(),a.GetProperty("yaw").GetSingle()];
                }
                if(station==275056&&i==80&&args.Contains("save")){
                    var inAir=people[id].Position;
                    Require(inAir.Y is >1 and <11&&body.Read("flight")!=null,"roof release");
                    var velocity=Pos(body.Child("flight"));
                    ResumeWitnessFrame(frame);
                    body=people[id].Script.Child("Ragdoll");
                    Require(people[id].Position==inAir&&Pos(body.Child("flight"))==velocity&&DynamicBody(body),"resume roof arc");
                }
                TickDisposal(1f/30);
                if(i%40==0)Console.WriteLine(i+" "+HandlingState());
            }
            Console.WriteLine($"Incident: free={root.Int("CanMove")} visible={VisibleBody(body)} hidden={police.Int("HiddenCorpses")} removed={people[id].Script.Int("Removed")} disposed={body.Int("Disposed")} corpses={police.Int("Corpses")} occupied={s.Int("Occupied")} ready={s.Int("Ready")}");
            Require(HeldStudent==null&&root.Int("CanMove")!=0,"free after station");
            if(bodyLockers.ContainsKey(station)){
                Require(!VisibleBody(body)&&police.Int("HiddenCorpses")==1,"hide");
                if(args.Contains("save")){
                    ResumeWitnessFrame(frame);
                    body=people[id].Script.Child("Ragdoll");
                    Require(!VisibleBody(body),"hidden on restore");
                }
                Console.WriteLine(Use(0));
                Require(VisibleBody(body)&&police.Int("HiddenCorpses")==0,"release locker");
            }else if(station==276186){
                Require(!VisibleBody(body)&&s.Int("Ready")!=0,"incinerator");
                Console.WriteLine(Use(0));
                Require(s.Num("Timer")>0&&police.Int("Corpses")==0,"burn");
            }else if(station==280339){
                Require(s.Int("Occupied")!=0,"wood");
                Console.WriteLine(Use(0));
                WaterAction(new(25.5f,0,-29.9f),"Y","Carry");
                var bucket=root.Child("PickUp").Child("Bucket");
                Console.WriteLine(Use(0));
                Require(s.Read("Bucket")!=null&&root.Read("PickUp")==null,"place bucket");
                Console.WriteLine(Use(0));
                for(int i=0;i<370;i++)TickDisposal(1f/30);
                Require(s.Int("Occupied")==0&&s.Int("Victims")==1&&bucket.Int("Full")==1&&bucket.Num("Bloodiness")==100,"processed");
            }else if(station==275056)Require(people[id].Position.Y<.1f,"landed");
            else Require(body.Int("Disposed")!=0&&!VisibleBody(body)&&police.Int("Corpses")==0,"dispose");
            Console.WriteLine(BrowserAudio());
            return;
        }
        Carry("Menu",1);
        Console.WriteLine(HandlingState());
        Require(HeldStudent==null&&root.Int("Carrying")==0,"empty hands");
        var hips=people[id].Script.Child("Hips");
        Step(.1f);
        Require(body.Int("Falling")!=0&&At(hips).Y is >.3f and <1.22f,"carry release in progress");
        Step(.5f);
        Require(MathF.Abs(At(hips).Y-.3f)<.0001f,"landed marker");
        Step(4.6f);
        Require(body.Int("Falling")==0&&body.Int("Settled")!=0,"settled after five seconds");
        PressBody(1);
        Require(root.Int("Dragging")!=0,"re-grab a settled limb");
        PressBody(1);
        Require(body.Int("Settled")==0&&body.Num("SettleTimer")==0,"wake on release");
    }
}
