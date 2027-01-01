using Microsoft.JSInterop;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // WaterFrame owns the buttons, shared prompts and wash bucket. A mop
    // also needs the animated head's contact box each frame it is sweeping.
    public string SchoolCleaning(string buttons,float dt,float x,float y,float z,float yaw,float[] head){
        if(buttons=="A"&&water!=null&&root.Int("Mopping")!=0&&head.Length==10&&head.All(float.IsFinite)){
            var mop=root.Read("Mop") as Slot;
            if(mop!=null&&mop.Child("HeadCollider").Int("enabled")!=0)
                SweepContacts(mop,head,Math.Clamp(dt,0,.1f));
        }
        return SchoolBucket(buttons,dt,x,y,z,yaw);
    }

    // Unity tests the two box colliders, including the shoe's yaw and the
    // animation-driven tilt of the mop. Use all 15 separating axes in mop space.
    static bool HeadTouchesPrint(Vector3 offset,Vector3 head,Slot tr,Quaternion inverse){
        var foot=Pos(tr.Child("dimensions"))*.5f;
        var yaw=tr.Child("eulerAngles").Num("y")*MathF.PI/180;
        var rotation=inverse*Quaternion.CreateFromAxisAngle(Vector3.UnitY,yaw);
        var x=Vector3.Transform(Vector3.UnitX*foot.X,rotation);
        var y=Vector3.Transform(Vector3.UnitY*foot.Y,rotation);
        var z=Vector3.Transform(Vector3.UnitZ*foot.Z,rotation);
        var bounds=head+Vector3.Abs(x)+Vector3.Abs(y)+Vector3.Abs(z);
        if(Vector3.Clamp(offset,-bounds,bounds)!=offset)return false;
        bool Gap(Vector3 axis)=>MathF.Abs(Vector3.Dot(offset,axis))>Vector3.Dot(head,Vector3.Abs(axis))+
            MathF.Abs(Vector3.Dot(x,axis))+MathF.Abs(Vector3.Dot(y,axis))+MathF.Abs(Vector3.Dot(z,axis))+1e-6f;
        bool Separated(Vector3 side)=>Gap(side)||Gap(Vector3.Cross(side,Vector3.UnitX))||
            Gap(Vector3.Cross(side,Vector3.UnitY))||Gap(Vector3.Cross(side,Vector3.UnitZ));
        return !Separated(x)&&!Separated(y)&&!Separated(z);
    }

    void SweepContacts(Slot mop,float[] head,float elapsed){
        if(Pools.Length==0||elapsed<=0)return;
        var center=new Vector3(head[0],head[1],head[2]);
        var half=new Vector3(head[3],head[4],head[5]);
        var q=new Quaternion(head[6],head[7],head[8],head[9]);
        if(Vector3.DistanceSquared(center,At(root.Child("transform")))>9||
            half.LengthSquared()>.5f||q.LengthSquared()<.9f)return;
        var inverse=Quaternion.Inverse(Quaternion.Normalize(q));
        var prior=(delta,fuel,scale);
        try{
            delta=elapsed;fuel=900000;scale=1;
            foreach(var tr in Pools.OfType<Slot>()){
                if(tr.Int("destroyed")!=0)continue;
                var hit=tr.Child("Collider");
                var offset=Vector3.Transform(At(tr)-center,inverse);
                if(tr.Int("foot")!=0){
                    if(!HeadTouchesPrint(offset,half,tr,inverse))continue;
                }else{
                    var r=hit.Num("radius")*tr.Child("localScale").Num("x");
                    if(Vector3.DistanceSquared(Vector3.Clamp(offset,-half,half),offset)>r*r)continue;
                }
                Run("MopHeadScript","OnTriggerStay",mop.Child("MopHeadScript"),hit);
            }
        }finally{(delta,fuel,scale)=prior;}
    }

    // The controller queries a wall even on the last frame when Dipping has already cleared.
    bool dippingController;
    void UpdateDip(){
        dippingController=true;
        try{PlayerAction("Dipping");}
        finally{dippingController=false;}
    }

    sealed partial class ArcadeRuntime
    {
        // Reuse the very same objects as SchoolCleanup and its save graph.
        sealed record Station(int Id,string Model,Slot Body,Slot? Item){
            public Slot Prompt=>Body.Child("Prompt");
            public Slot Transform=>Body.Child("transform");
            public bool Active=>Body.Child("gameObject").Int("active")!=0&&Body.Child("gameObject").Int("destroyed")==0&&
                (Item==null||Item.Int("Disposed")==0&&!Bagged(Item));
        }
        readonly Dictionary<int,Station> washStations=[];
        Slot? pourMeter;
        Slot? HeldMop=>root.Read("PickUp") is Slot item?item.Read("Mop") as Slot:null;
        bool HeldAdditive=>root.Read("PickUp") is Slot item&&(item.Int("Bleach")!=0||item.Int("JerryCan")!=0||item.Int("BrownPaint")!=0);

        void InitStations(bool restoring){
            if(!metadata.TryGetProperty("cleaning",out var rows))return;
            foreach(var row in rows.EnumerateArray()){
                int id=row.GetProperty("key").GetInt32();
                var body=Local(id);
                if(body.Read("transform")==null||body.Read("Prompt")==null)continue;
                string model=row.TryGetProperty("model",out var modelKey)?modelKey.GetString()!:"washer";
                var item=model=="washer"?null:player.FindCleanupPickup(id);
                if(item==null&&model!="washer")continue;
                var station=washStations[id]=new Station(id,model,body,item);
                var p=station.Prompt;
                if(restoring&&p.Int("washPrompt")!=0)continue;
                SetupActivityPrompt(p,row.GetProperty("prompt"));
                p["washPrompt"]=1;
                p["PauseScreen"]=player.phone;
                p["InView"]=1;
                p["DistanceSqr"]=999f;
                if(model=="mop")CampusTransform(body.Child("Head"),station.Transform,Vec(0,0,0),Quat(Quaternion.Identity));
            }
        }

        object StationModel(Station c){
            var item=c.Item;
            if(item==null)return new{id=c.Id,model=c.Model,at=PropXYZ(c.Body),yaw=Angle(c.Transform),
                rotation=c.Body.Num("Rotation"),washing=c.Body.Int("Washing")!=0};
            bool held=root.Read("PickUp")==item;
            bool home=At(c.Transform)==Pos(item.Child("OriginalPosition"));
            return new{
                id=c.Id,model=c.Model,active=c.Active,held,home,at=PropXYZ(c.Body),yaw=Angle(c.Transform),
                spark=c.Model=="mop"&&c.Body.Child("Sparkles").Int("isPlaying")!=0,
                blood=c.Model=="mop"?c.Body.Child("Blood").Child("material").Child("color").Num("a"):0,
                lens=c.Model is "robot" or "super"&&c.Body.Child("Lens").Int("active")!=0,
                uniform=c.Model=="uniform"?Array.FindIndex(c.Body.ArrayOf("Uniforms"),o=>o is Slot u&&u.Int("active")!=0):0,
                left=item.Int("LeftHand")!=0,hold=held?Coordinates(Pos(item.Child("HoldPosition"))):null,
                turn=held?Coordinates(Pos(item.Child("HoldRotation"))):null
            };
        }

        int StationChoice(Station c){
            if(!c.Active)return -1;
            if(c.Model!="washer")return c.Item==root.Read("PickUp")||Truth(c.Prompt.ArrayOf("HideButton")[3])?-1:3;
            if(c.Body.Int("Washing")!=0)return -1;
            var garment=root.Read("PickUp") as Slot;
            bool load=garment?.Int("Clothing")==1&&(garment.Int("Evidence")!=0||garment.Int("RedPaint")!=0)&&
                c.Body.Int("ClothingInMachine")<c.Body.ArrayOf("ClothingList").Length;
            bool start=c.Body.Int("ClothingInMachine")>0&&c.Body.Num("AnimationTimer")<=0;
            c.Prompt.ArrayOf("HideButton")[3]=I(!load);
            c.Prompt.ArrayOf("HideButton")[0]=I(!start);
            return load?3:start?0:-1;
        }

        void StationAction(Station c,int button){
            // Take, load and start use the existing managed command handlers.
            // Run outside of ArcadeRuntime so drops use normal item placement.
            var prior=player.arcade;
            try{
                player.arcade=null;
                // SchoolCleanup invokes Press itself. Finish this meter before
                // the washer's first Update to avoid inserting the item twice.
                WaterMeter(c.Prompt,button)["fillAmount"]=1f;
                player.SchoolCleanup(c.Model=="washer"?(button==3?"LoadWash":"StartWash"):"Take",c.Id);
            }finally{player.arcade=prior;}
        }

        void StepMop(Slot mop,string buttons){
            Input(buttons);
            if(root.Int("Mopping")!=0)
                player.ContactBlock("YandereScript","Update",root,0x0172,0x018e);
            Call("MopScript","Update",mop);
        }

        object? StepDip(){
            if(root.Int("Dipping")==0||HeldMop is not Slot mop||root.Read("Bucket") is not Slot bucket)return null;
            var anim=root.Child("CharacterAnimation").Child("f02_dipping_00");
            // YandereScript.Start sets both dipping and sweeping to twice the clip rate.
            anim["length"]=metadata.GetProperty("dipping").GetSingle();
            anim["time"]=anim.Num("time")+player.delta*2;
            int phase=mop.Int("Phase");
            Call("BucketScript","Update",bucket);
            player.UpdateDip();
            float yaw=ToCampus(root.Child("transform"))[3];
            return new{clip="f02_dipping_00",yaw,time=anim.Num("time"),busy=root.Int("Dipping")!=0,
                splash=phase==0&&mop.Int("Phase")==1?Coordinates(Matrix(bucket.Child("transform")).Translation+Vector3.UnitY*.2f):null};
        }

        bool PourAdditive(Slot bucket,string buttons,Vector3 pos,float yaw){
            var prompt=bucket.Child("Prompt");
            bool ready=HeldAdditive&&!Truth(prompt.ArrayOf("HideButton")[0]);
            if(pourMeter!=null&&(!ready||pourMeter!=prompt||buttons!="A"))ActionMeter(pourMeter)["fillAmount"]=1f;
            pourMeter=ready?prompt:null;
            if(!ready||buttons!="A"||!HoldAction(prompt,buttons,pos,yaw))return ready;
            Call("BucketScript","Update",bucket);
            ActionMeter(prompt)["fillAmount"]=1f;
            pourMeter=null;
            return false;
        }
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolCleaning(string buttons,float dt,float x,float y,float z,float yaw,float[] head)=>
        live!.SchoolCleaning(buttons,dt,x,y,z,yaw,head);
}
