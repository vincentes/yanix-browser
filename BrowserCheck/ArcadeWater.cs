using Microsoft.JSInterop;
using Mono.Cecil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? water;

    void PrepareWater(bool restoring)
    {
        water=null;
        if(nav==null||people.Count==0)return;
        water=new ArcadeRuntime(this,data.GetProperty("water"));
        var prior=(fuel,delta);
        try{
            fuel=2000000;delta=0;arcade=water;
            water.InitWater(restoring);
        }finally{arcade=null;(fuel,delta)=prior;}
    }

    void DropCarriedBucket(Slot bucket)
    {
        var body=root.Child("transform");
        var prior=(arcade,fuel);
        try{
            arcade=water;fuel=1600000;
            water!.DropWater(bucket,At(body),Angle(body));
        }finally{(arcade,fuel)=prior;}
    }

    public string SchoolBucket(string buttons,float dt,float x,float y,float z,float yaw)
    {
        if(scene!="SchoolScene"||arcade!=null||water==null||!water.SameCampus())return "null";
        var prior=(delta,fuel,scale,key,horizontal,vertical);
        try{
            arcade=water;delta=Math.Clamp(dt,0,.1f);fuel=2200000;scale=1;
            return water.WaterFrame(buttons,new(x,y,z),yaw);
        }finally{arcade=null;(delta,fuel,scale,key,horizontal,vertical)=prior;}
    }

    sealed partial class ArcadeRuntime
    {
        readonly Dictionary<int,Slot> buckets=[],washpoints=[],trapDoors=[];
        public Slot? WaterTap {get;private set;}
        Slot? lastWaterPrompt;
        int lastWaterButton;
        Slot? pressedBucket=>root.Read("PickUp") is Slot pickup?pickup.Read("Bucket") as Slot:null;

        public void InitWater(bool restoring)
        {
            campusPlayer=root;
            FindPromptInput();
            if(!restoring&&player.handset==null)BindLockerPositions();
            Slot Bind(JsonElement row,string type){
                var actor=Local(row.GetProperty("key").GetInt32());
                if(restoring)return actor;
                var go=actor.Child("m_GameObject");
                var t=Local(row.GetProperty("tid").GetInt32());
                t["gameObject"]=actor["gameObject"]=go;
                go["active"]=1;go[type]=actor;
                go["transform"]=actor["transform"]=t;
                var at=row.GetProperty("at");
                t["position"]=Position(at);
                t["rotation"]=Rotation(at[3].GetSingle());
                FromCampus(t);
                var prompt=actor.Child("Prompt");
                SetupActivityPrompt(prompt,row.GetProperty("prompt"));
                prompt["enabled"]=1;
                prompt["InView"]=1;
                prompt["DistanceSqr"]=999f;
                return actor;
            }
            InitStations(restoring);
            foreach(var row in metadata.GetProperty("buckets").EnumerateArray()){
                var bucket=Bind(row,"BucketScript");
                buckets[row.GetProperty("key").GetInt32()]=bucket;
                if(restoring)continue;
                var go=bucket.Child("gameObject");
                var item=bucket.Child("PickUp");
                item["transform"]=bucket["transform"];
                item["gameObject"]=go;
                item["BucketScript"]=bucket;
                go["PickUpScript"]=item;
                go["Collider"]=item.Child("MyCollider");
                go["Rigidbody"]=item.Child("MyRigidbody");
                foreach(var name in new[]{"Water","Blood","Gas","Brown"}){
                    var renderer=bucket.Child(name);
                    var t=renderer.Child("transform");
                    CampusTransform(t,bucket.Child("transform"),Vec(0,0,0),Quat(Quaternion.Identity));
                    renderer.Child("material")["color"]=new Slot{{"r",1f},{"g",1f},{"b",1f},{"a",0f}};
                }
                Call("PickUpScript","Start",item);
                Call("BucketScript","Start",bucket);
            }
            foreach(var row in metadata.GetProperty("sinks").EnumerateArray()){
                var key=row.GetProperty("key").GetInt32();
                if(player.facilities.ContainsKey(key))washpoints[key]=Bind(row,"SinkScript");
            }
            foreach(var row in metadata.GetProperty("doors").EnumerateArray()){
                var key=row.GetProperty("key").GetInt32();
                if(player.doors.ContainsKey(key))trapDoors[key]=Bind(row,"DoorScript");
            }
        }

        public void DropWater(Slot bucket,Vector3 pos,float yaw)
        {
            Call("PickUpScript","Drop",bucket.Child("PickUp"));
            if(pressedBucket!=null)return;
            var t=bucket.Child("transform");
            var goal=pos+new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw))*.6f;
            t["position"]=Point(player.nav!.Ground(goal));t["rotation"]=Rotation(yaw);
            FromCampus(t);
            bucket.Child("Prompt")["enabled"]=1;
        }

        void PrepareTrap(Slot door)
        {
            // DoorScript's startup uses the same collider and panel bindings as
            // ordinary doors. Use its campus transforms while it caches them.
            if(door.Int("Initialized")!=0)return;
            player.arcade=null;
            try{player.Run("DoorScript","Start",door);}
            finally{player.arcade=this;}
        }

        string BucketState(Slot bucket)
        {
            if(bucket==pressedBucket)return "carried";
            if(bucket.Int("Fly")!=0)return "falling";
            if(bucket.Int("Trap")!=0)return "trap";
            return "ground";
        }

        object WaterModel(int key,Slot bucket)
        {
            var t=bucket.Child("transform");
            var water=bucket.Child("Water");
            var surface=water.Child("transform");
            var size=surface.Child("localScale");
            float[] Layer(string name){
                var layer=bucket.Child(name);var transform=layer.Child("transform");
                return [layer.Child("material").Child("color").Num("a"),transform.Child("localPosition").Num("y"),transform.Child("localScale").Num("x")];
            }
            return new{
                key,state=BucketState(bucket),full=bucket.Int("Full")!=0,
                bleached=bucket.Int("Bleached")!=0,
                fluids=new[]{Layer("Blood"),Layer("Gas"),Layer("Brown")},
                spray=bucket.Read("WaterEffect") is Slot effect?CabinetPose(effect):null,
                hit=bucket.Int("WaterHit")!=0,age=bucket.Num("WaterAge"),ground=bucket.Num("GroundY"),
                pose=bucket==pressedBucket?LocalPose(t):CabinetPose(t),scale=t.Child("localScale").Num("x"),
                level=surface.Child("localPosition").Num("y"),radius=size.Num("x"),
                opacity=water.Child("material").Child("color").Num("a")
            };
        }

        static float[] LocalPose(Slot t)
        {
            var p=t.Child("localPosition");var q=Q(t.Child("localRotation"));
            return [p.Num("x"),p.Num("y"),p.Num("z"),q.X,q.Y,q.Z,q.W];
        }

        static Slot WaterMeter(Slot prompt,int index)=>(Slot)prompt.ArrayOf("Circle")[index]!;

        public string WaterFrame(string buttons,Vector3 pos,float yaw)
        {
            var playerBody=root.Child("transform");
            playerBody["position"]=Point(pos);playerBody["rotation"]=Rotation(yaw);
            FromCampus(playerBody);
            if(buttons=="Drop"&&pressedBucket is Slot dropping)DropWater(dropping,pos,yaw);
            var previousGear=root.Read("PickUp");
            var carried=pressedBucket;
            Slot? target=null;
            int id=0,index=0;
            float best=float.MaxValue;
            var point=pos;
            void Check(int k,Slot holder,int button){
                var prompt=holder.Child("Prompt");
                var p=washStations.ContainsKey(k)?At(holder.Child("transform")):Matrix(holder.Child("transform")).Translation;
                var d=(p.X-pos.X)*(p.X-pos.X)+(p.Z-pos.Z)*(p.Z-pos.Z);
                if(d>=best||!ActionAllowed(prompt,p,pos))return;
                id=k;target=holder;best=d;point=p;index=button;
            }
            var traps=new List<int>();
            foreach(var (key,door) in trapDoors){
                bool armed=door.Int("BucketSet")!=0;
                if(armed)traps.Add(key);
                if(door.Int("Locked")!=0||!armed&&carried?.Int("Full")!=1)continue;
                Check(key,door,1);
            }
            foreach(var (key,bucket) in buckets){
                if(bucket.Read("WaterEffect")!=null){
                    bucket["WaterAge"]=bucket.Num("WaterAge")+player.delta;
                    if(bucket.Num("WaterAge")<metadata.GetProperty("life").GetSingle())WetContact(bucket,bucket.Child("WaterCollider"));
                    else bucket["WaterCollider"]=bucket["WaterEffect"]=null;
                }
                if(bucket.Int("Fly")!=0)Fall(bucket);
                if(bucket.Int("Fly")!=0||bucket.Int("UpdateAppearance")!=0)Call("BucketScript","Update",bucket);
                if(carried==null&&bucket.Int("Fly")==0&&bucket.Int("Trap")==0&&
                    !player.chippers.Values.Any(c=>c.Script.Read("Bucket")==bucket.Read("PickUp")))Check(key,bucket,3);
            }
            if(carried!=null)
                foreach(var (key,sink) in washpoints)Check(key,sink,0);
            if(carried==null||target==null){
                if(root.Read("PickUp") is Slot heldItem&&heldItem.Read("BloodCleaner") is Slot bot&&bot.Num("Blood")>0){
                    // A filled cleaner uses the same sink as a full bucket.
                    // Prioritize the tap over a spare bucket beside the sink.
                    var priorBest=best;best=float.MaxValue;
                    foreach(var (key,sink) in washpoints)Check(key,sink,0);
                    best=best==float.MaxValue?priorBest:0;
                }
                foreach(var (key,c) in washStations){
                    int button=StationChoice(c);
                    if(button>=0)Check(key,c.Body,button);
                }
            }
            bool station=washStations.TryGetValue(id,out var selected);
            var nearby=index==3&&!station?target:null;
            if(HeldMop==null&&root.Read("Mop") is Slot oldMop){
                root["Mopping"]=0;
                Call("MopScript","Update",oldMop);
            }
            if(HeldMop is Slot heldMop){
                if(root.Int("Dipping")==0)
                    root["Bucket"]=nearby!=null&&Vector3.DistanceSquared(point,pos)<1&&MathF.Abs(point.Y-pos.Y)<.1f&&
                        (player.nav==null||player.nav.CanWalk(pos,point))?nearby:null;
                StepMop(heldMop,buttons=="A"?buttons:"");
            }
            if(pourMeter!=null&&(nearby==null||nearby.Read("Prompt")!=pourMeter||buttons!="A")){
                ActionMeter(pourMeter)["fillAmount"]=1f;
                pourMeter=null;
            }
            bool additive=false;
            WaterTap=target!=null&&index==0?Point(new Vector3(point.X,pos.Y+.84f,point.Z)):null;
            var handle=target?.Child("Prompt");
            if(lastWaterPrompt!=null&&(handle!=lastWaterPrompt||buttons==""))WaterMeter(lastWaterPrompt,lastWaterButton)["fillAmount"]=1f;
            lastWaterPrompt=handle;lastWaterButton=index;
            int changed=0;
            bool available=target!=null;
            if(root.Int("Dipping")==0&&target!=null&&handle!=null){
                if(index==1){
                    PrepareTrap(target);
                    handle["DistanceSqr"]=best;
                    Call("DoorScript","Update",target);
                    available=target.Int("CanSetBucket")!=0||target.Int("BucketSet")!=0;
                }else if(index==0&&!station){
                    handle["InView"]=1;
                    Call("SinkScript","Update",target);
                }else if(!station){
                    Call("BucketScript","Update",target);
                    if(HeldAdditive)WaterTap=Point(point+Vector3.UnitY*.24f);
                    additive=PourAdditive(target,buttons,pos,yaw);
                }
                if(available&&buttons==("ABXY"[index]).ToString()){
                    HoldAction(handle,buttons,pos,yaw);
                    if(WaterMeter(handle,index).Num("fillAmount")<=0){
                        if(station)StationAction(selected!,index);
                        else if(index==3&&target.Int("Dippable")!=0&&HeldMop!=null)
                            Call("BucketScript","Update",target);
                        else if(index==3)Call("PickUpScript","LateUpdate",target.Child("PickUp"));
                        else if(index==0)Call("SinkScript","Update",target);
                        else{
                            var armed=target.Int("BucketSet");
                            Call("DoorScript","Update",target);
                            if(target.Int("BucketSet")!=armed){
                                changed=id;player.animating[id]=target;
                                if(armed==0)traps.Add(id);
                                else{traps.Remove(id);if(pressedBucket!=null)pressedBucket["Trap"]=0;}
                            }
                        }
                        WaterMeter(handle,index)["fillAmount"]=1f;
                        available=false;
                    }
                }
                if(index==1)handle["DistanceSqr"]=999f;
            }
            if(pressedBucket!=null)Call("PickUpScript","LateUpdate",pressedBucket.Child("PickUp"));
            var dip=StepDip();
            if(dip!=null)available=false;
            var mop=HeldMop;
            var message=dip==null?(additive?handle:mop?.Child("Prompt")):null;
            var at=point;
            if(handle!=null)at.Y+=Convert.ToSingle(handle.ArrayOf("OffsetY")[index]);
            return JsonSerializer.Serialize(new{
                changedGear=root.Read("PickUp")!=previousGear,
                cleaner=washStations.Values.FirstOrDefault(c=>c.Item!=null&&c.Item==root.Read("PickUp"))?.Id??0,sweeping=root.Int("Mopping")!=0,dip,
                cleaners=washStations.Values.Select(StationModel),
                extra=message==null?null:new{label=ActionLabel(message),held=ActionMeter(message).Num("fillAmount"),
                    at=additive?Coordinates(point+Vector3.UnitY*Convert.ToSingle(message.ArrayOf("OffsetY")[0])):null},
                active=false,visible=true,available,id,key="EQFR"[index].ToString(),
                label=handle==null?"":((Slot)handle.ArrayOf("Label")[index]!).Read("text")?.ToString()?.Trim(),
                held=handle==null?1f:WaterMeter(handle,index).Num("fillAmount"),
                at=new[]{at.X,at.Y,at.Z},carrying=pressedBucket!=null,changed,traps,
                models=buckets.Select(pair=>WaterModel(pair.Key,pair.Value))
            });
        }

        object? WaterCall(string id,MethodReference fn,Slot? self,object?[] args)
        {
            var a=args.ElementAtOrDefault(0);
            if(id=="Object.Instantiate"&&a!=null&&args.Length==3){
                if(player.dippingController&&a==root.Child("Mop").Read("Splash"))return new Slot{{"transform",new Slot()}};
                if(a==waterEmitter)return SplashObject((Slot)args[1]!, (Slot)args[2]!);
                if(waterReaction!=null){
                    if(a==waterReaction.Read("AlarmDisc"))return player.QueueActionAlarm((Slot)args[1]!);
                    return SplashObject((Slot)args[1]!, (Slot)args[2]!);
                }
            }
            if(id=="MeshFilter.set_mesh"){self!["mesh"]=a;return null;}
            if(id=="MinMaxGradient.op_Implicit")return new Slot{{"color",a}};
            if(id=="YandereScript.EmptyHands"){Call("YandereScript","EmptyHands",root);return null;}
            // DropWater resolves placement against the school navigation mesh.
            if(id=="Physics.OverlapSphere")return Array.Empty<object?>();
            if(id=="Transform.Rotate"&&a is Slot spin){
                self!["localRotation"]=Quat(Q(self.Child("localRotation"))*Angles(spin));
                return null;
            }
            return SparCall(id,fn,self,args);
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolBucket(string buttons,float dt,float x,float y,float z,float yaw)=>
        live!.SchoolBucket(buttons,dt,x,y,z,yaw);
}
