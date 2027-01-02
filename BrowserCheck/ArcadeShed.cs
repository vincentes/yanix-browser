using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? pocket;
    Resident? keyHolder;
    float keyPatrolDuration;

    void PreparePocket()
    {
        pocket=null;keyHolder=null;
        if(!people.TryGetValue(71,out var leader)||manager.Int("MissionMode")!=0)return;
        pocket=new ArcadeRuntime(this,data.GetProperty("pocket"));
        var saved=(fuel,scale,delta);
        try{
            fuel=1500000;scale=1;delta=0;
            arcade=pocket;
            keyPatrolDuration=pocket.AssignKey(leader);
            if(keyPatrolDuration>0)keyHolder=leader;
        }finally{arcade=null;(fuel,scale,delta)=saved;}
    }

    void AdvancePocket(float dt)
    {
        if(pocket==null||keyHolder==null||dt<=0||arcade!=null||!pocket.SameCampus()||pocket.Stealing)return;
        var saved=(delta,fuel,scale);
        try{
            arcade=pocket;delta=dt;fuel=500000;scale=1;
            pocket.ObserveHolder();
        }finally{arcade=null;(delta,fuel,scale)=saved;}
    }

    public string SchoolPocket(string buttons,float dt,float x,float y,float z,float facing)
    {
        if(scene!="SchoolScene"||arcade!=null||pocket==null||keyHolder==null||!pocket.SameCampus())return "null";
        var saved=(key,horizontal,vertical,fuel,scale,delta);
        try{
            arcade=pocket;fuel=1500000;scale=1;delta=Math.Clamp(dt,0,.1f);
            return pocket.PocketFrame(buttons,new(x,y,z),facing);
        }finally{arcade=null;(key,horizontal,vertical,fuel,scale,delta)=saved;}
    }

    sealed partial class ArcadeRuntime
    {
        Resident holder=null!;
        Slot owner=>holder.Script;
        Slot handle=>owner.Child("PickPocket");
        Slot handlePrompt=>handle.Child("Prompt");
        Slot holdMeter=>(Slot)handlePrompt.ArrayOf("Circle")[3]!;
        Slot keyGame=>player.manager.Child("PickpocketMinigame");
        Slot cameraEffects=>root.Child("CameraEffects");
        bool reacting;
        public bool Stealing{get;private set;}
        Instruction holdFrom=null!,holdUntil=null!,caughtFrom=null!,caughtUntil=null!;
        MethodDefinition promptFrame=null!,movement=null!;

        void Segment(MethodDefinition method,Slot actor,Instruction from,Instruction until)
        {
            var end=player.stopAt;
            player.stopAt=until;
            try{player.Execute(method,actor,[],from);}
            finally{player.stopAt=end;}
        }

        void FindPromptInput()
        {
            // PromptScript first computes visibility in Unity's camera. Execute
            // the button/hold section once that visibility test passes here.
            promptFrame=Method("PromptScript","Update")!;
            var prompt=promptFrame.Body.Instructions;
            holdFrom=prompt.First(i=>i.OpCode.Code==Code.Ldsfld&&i.Operand is FieldReference{Name:"Xbox_A"}&&
                i.Next.Operand is MethodReference{Name:"GetButton"});
            var hold=prompt.First(i=>i.Offset>holdFrom.Offset&&i.Operand is FieldReference{Name:"AcceptingInput"});
            holdUntil=(Instruction)prompt.First(i=>i.Offset>hold.Offset&&i.OpCode.Code is Code.Brfalse or Code.Brfalse_S).Operand;

            movement=Method("YandereScript","UpdateMovement")!;
            var code=movement.Body.Instructions;
            var timer=code.First(i=>i.OpCode.Code==Code.Stfld&&i.Operand is FieldReference{Name:"CaughtTimer"});
            var begin=code.Last(i=>i.Offset<timer.Offset&&i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"Pickpocketing"});
            caughtFrom=begin.Previous;
            caughtUntil=(Instruction)begin.Next.Operand;
        }

        public float AssignKey(Resident resident)
        {
            campusPlayer=root;
            holder=resident;
            var roles=metadata.GetProperty("actors");
            var role=roles[owner.Int("Male")+1];
            FromCampus(holder.Transform);
            BindCampusMotion(owner,role,false);
            BindCampusMotion(root,roles[0],false);
            owner["Clock"]=Item("ClockScript");
            owner.Child("MyBento");
            owner["CameraEffects"]=cameraEffects;
            cameraEffects.Child("Streaks").Child("color")["a"]=0f;
            cameraEffects.Child("MurderStreaks").Child("color")["a"]=0f;
            owner["Paranoia"]=2f-Convert.ToSingle(Call("SchoolGlobals","get_SchoolAtmosphere",null));
            var setup=Method("StudentScript","Start")!;
            var code=setup.Body.Instructions;
            var marker=code.First(i=>i.OpCode.Code==Code.Ldstr&&i.Operand is "f02_thinking_00"&&
                i.Next.Operand is FieldReference{Name:"ClubAnim"});
            var begin=code.Last(i=>i.Offset<marker.Offset&&i.Operand is FieldReference{Name:"Eighties"}).Previous.Previous;
            var exit=code.First(i=>i.Offset>marker.Offset&&i.OpCode.Code==Code.Br);
            Segment(setup,owner,begin,(Instruction)exit.Operand);
            string clip=(string)owner["PatrolAnim"]!;
            var state=owner.Child("CharacterAnimation").Child(clip);
            if(state.Num("length")<=0||state.Num("speed")<=0)return 0;
            var parent=new Slot();
            parent.Child("gameObject")["active"]=1;
            var t=handle.Child("transform");
            CampusTransform(t,parent,Vec(0,0,0),Quat(Quaternion.Identity));
            handle["enabled"]=1;handle["Student"]=owner;
            handle["ID"]=role.GetProperty("id").GetInt32();
            handle.Child("PickpocketPanel");
            handle.Child("TimeBar");
            handle.Child("AlarmDisc");
            handle.Child("Key")["active"]=1;
            CampusTransform(handle.Child("PickpocketSpot"),holder.Transform,role.GetProperty("spot"));
            var prompt=handlePrompt;
            foreach(var prop in role.GetProperty("prompt").EnumerateObject())prompt[prop.Name]=player.Decode(prop.Value);
            prompt["transform"]=t;prompt["Yandere"]=root;
            prompt["Circle"]=new Slot[]{new(),new(),new(),new()};
            prompt["Label"]=new Slot[]{new(),new(),new(),new()};
            prompt["AcceptingInput"]=new object[]{1,1,1,1};
            holdMeter["fillAmount"]=1f;
            player.PreparePickpocket(keyGame);
            Call("PickpocketScript","Start",handle);
            if(handle.Int("enabled")==0)return 0;
            FindPromptInput();
            return state.Num("length")/state.Num("speed");
        }

        Vector3? LooseKey=>handle.Child("transform").Read("parent")==null&&handle.Int("enabled")!=0?
            Matrix(handle.Child("transform")).Translation:null;

        void KeyUpdate()
        {
            // The nav grid grounds the destination and the student separately.
            // Only count down the key window once the student stops walking.
            var moving=!holder.Arrived||holder.Paused||holder.Finished||owner.Int("Following")!=0||
                owner.Int("Distracted")!=0||owner.Int("Distracting")!=0;
            owner["DistanceToDestination"]=moving?float.PositiveInfinity:0f;
            if(handle.Int("enabled")==0)return;
            var tr=handle.Child("transform");
            if((holder.Finished||owner.Int("Tranquil")!=0)&&tr.Read("parent") is Slot hook){
                // The source drops this prompt when its owner falls. Preserve
                // the world transform through the actual SetParent(null).
                FromCampus(holder.Transform);
                CampusTransform(hook,holder.Transform,Vec(0,0,0),Quat(Quaternion.Identity));
                var go=handlePrompt.Child("gameObject");
                go["transform"]=tr;go["active"]=1;
                handle["gameObject"]=tr["gameObject"]=go;
                go.Child("BoxCollider");go.Child("Rigidbody");
            }
            Call("PickpocketScript","Update",handle);
            if(LooseKey is Vector3 at){
                var floor=player.nav!.Ground(holder.Position).Y;
                if(at.Y>floor+.045f){
                    float speed=handle.Num("dropSpeed")+9.81f*player.delta;
                    handle["dropSpeed"]=speed;
                    at.Y=MathF.Max(floor+.045f,at.Y-speed*player.delta);
                    tr["localPosition"]=Point(at);
                }
            }
        }

        void React()
        {
            if(!reacting)return;
            // A live reaction frame already advanced this witness unless the
            // pickpocket overlay owns the clock or the actor is in dialogue.
            if(player.observing&&!Stealing&&owner.Int("Talking")==0){
                if(owner.Int("Alarmed")==0){reacting=false;holder.Paused=false;}
                return;
            }
            bool awaiting=owner.Int("Reacted")==0;
            Call("StudentScript","UpdateAlarmed",owner);
            if(awaiting&&owner.Int("Reacted")!=0&&player.dialogueSubtitle.Num("Timer")>0)
                player.dialogueSubtitle["Timed"]=1;
            holder.Yaw=ToCampus(holder.Transform)[3];
            if(owner.Int("Alarmed")==0){reacting=false;holder.Paused=false;}
        }

        public void ObserveHolder()
        {
            if(handle.Int("enabled")==0)return;
            if(reacting){
                FromCampus(root.Child("transform"));
                FromCampus(holder.Transform);
                React();
            }
            KeyUpdate();
        }

        bool InReach(Vector3 pos)
        {
            if(LooseKey is Vector3 point){
                float radius=handlePrompt.Num("MinimumDistance");
                return root.Int("CanMove")!=0&&handlePrompt.Int("enabled")!=0&&Vector3.DistanceSquared(point,pos)<=radius*radius;
            }
            if(handle.Int("enabled")==0||handlePrompt.Int("enabled")==0||reacting||holder.Paused||holder.Finished||
               owner.Int("KeyStolen")!=0||owner.Int("Routine")==0||root.Int("CanMove")==0||
               root.Int("Armed")!=0||root.Int("Aiming")!=0||root.Int("Chased")!=0||root.Int("Chasers")>0||
               root.Read("PickUp")!=null||root.Read("Pursuer")!=null)return false;
            var d=holder.Position-pos;
            float range=handlePrompt.Num("MinimumDistance");
            return MathF.Abs(d.Y)<1f&&d.X*d.X+d.Z*d.Z<range*range;
        }

        void StartKeyPrompt(string buttons,Vector3 pos,float facing)
        {
            var body=root.Child("transform");
            body["position"]=Point(pos);body["rotation"]=Rotation(facing);
            FromCampus(body);
            FromCampus(holder.Transform);
            root.Child("MyController")["transform"]=body;
            var old=root.Read("NearestPrompt");
            root["NearestPrompt"]=handlePrompt;
            Input(buttons);
            try{Segment(promptFrame,handlePrompt,holdFrom,holdUntil);}
            finally{root["NearestPrompt"]=old;}
            if(holdMeter.Num("fillAmount")>0)return;
            float dt=player.delta;player.delta=0;
            try{KeyUpdate();}finally{player.delta=dt;}
            Stealing=keyGame.Int("Show")!=0;
        }

        void PocketStep(string buttons)
        {
            var dt=player.delta;
            if(held.Count>0)Input("");
            Input(buttons);
            time+=dt;AdvanceMotion();
            if(keyGame.Int("Show")!=0){
                if(holder.Current.Patrol.Length>1){
                    holder.Wait+=dt;
                    if(holder.Wait>=player.keyPatrolDuration){
                        holder.Waypoint=(holder.Waypoint+1)%holder.Current.Patrol.Length;
                        player.Destination(holder);
                    }
                }
                player.TickPickpocket(keyGame,player.key,dt);
                KeyUpdate();
                if(root.Int("Caught")!=0){
                    holder.Wait=0;
                    Call("StudentScript","BecomeAlarmed",owner);
                    reacting=owner.Int("Alarmed")!=0;
                    holder.Paused=reacting;
                }
            }
            if(root.Int("Caught")!=0){
                React();
                Call("CameraEffectsScript","Update",cameraEffects);
                Segment(movement,root,caughtFrom,caughtUntil);
            }
            Stealing=root.Int("Pickpocketing")!=0;
        }

        public string PocketFrame(string buttons,Vector3 pos,float facing)
        {
            bool hadKey=player.inventory.Int("ShedKey")!=0;
            bool wasActive=Stealing;
            if(Stealing)PocketStep(buttons);
            else if(InReach(pos))StartKeyPrompt(buttons,pos,facing);
            else holdMeter["fillAmount"]=1f;
            var anim=root.Child("CharacterAnimation");
            string clip=anim.Read("clip") as string??"";
            bool visible=handle.Int("enabled")!=0;
            string patrol=(string)owner["PatrolAnim"]!;
            var pose=owner.Child("CharacterAnimation");
            string role=reacting?pose.Read("clip") as string??"":holder.Current.Patrol.Length>0&&holder.Arrived&&!holder.Paused?patrol:"";
            return JsonSerializer.Serialize(new{
                pickup=!hadKey&&player.inventory.Int("ShedKey")!=0?new ItemHint("Shed key","Open the Gardening Club shed"):null,
                active=Stealing,available=InReach(pos),visible,held=holdMeter.Num("fillAmount"),
                dropped=LooseKey is Vector3 at?Coordinates(at):null,
                panel=visible&&handle.Child("PickpocketPanel").Int("enabled")!=0,
                bar=handle.Child("TimeBar").Num("fillAmount"),key=owner.Int("KeyStolen")!=0,
                label=((Slot)handlePrompt.ArrayOf("Label")[3]!).Read("text")?.ToString()?.Trim(),
                position=wasActive||Stealing?ToCampus(root.Child("transform")):null,
                clip,age=anim.Child(clip).Num("time"),role,angle=holder.Yaw,
                motion=reacting?owner.Num("AlarmTimer"):holder.Wait*pose.Child(patrol).Num("speed"),
                door=metadata.GetProperty("door"),padlock=metadata.GetProperty("lock"),
                locked=player.manager.Child("ShedDoor").Int("Locked")!=0,
                alarm=reacting
            });
        }

        object? PocketCall(string id,MethodReference fn,Slot? self,object?[] args)
        {
            if(id=="Object.Instantiate"&&args[0]==handle.Read("AlarmDisc"))
                return player.QueueActionAlarm((Slot)args[1]!);
            return SparCall(id,fn,self,args);
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolPocket(string buttons,float dt,float x,float y,float z,float facing)=>
        live!.SchoolPocket(buttons,dt,x,y,z,facing);
}
