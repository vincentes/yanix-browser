using System.Numerics;
using System.Text.Json;
sealed partial class Player
{
    public void TestMecha(string[] args){
        bool restricted=args.Contains("mission")||args.Contains("challenge");
        if(restricted){
            fuel=700000;
            if(args.Contains("mission")){
                Run("MissionModeGlobals","set_MissionMode",null,1);
                Run("MissionModeGlobals","set_MissionTarget",null,6);
                Run("MissionModeGlobals","set_MissionDifficulty",null,1);
            }else Run("ChallengeGlobals","set_KnifeOnly",null,1);
            Load("SchoolScene");Clock(30);
        }
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        void Save(){
            if(!args.Contains("save"))return;
            SaveIndirectTest();
        }
        CampusAction? Find(string name)=>CurrentCampusActions().FirstOrDefault(o=>o.Key==name);
        void Use(string name){
            var action=Find(name)??throw new InvalidOperationException("Missing "+name);
            IndirectStand(action.At);
            EventRequire(IndirectCall(name,action.Site).GetProperty("ok").GetBoolean(),"Failed "+name);
        }
        EventRequire(Find("MechaKey")==null&&Find("MechaUnlock")==null&&Find("MechaTarp")==null&&Find("MechaRide")==null,"Premature access");
        foreach(char c in "deedbu")MechaInput(c.ToString());
        EventRequire(!MechaOn,"Code matched too early");
        var result=MechaInput("g");
        if(restricted||manager.Int("Eighties")!=0){
            EventRequire(!MechaOn&&Find("MechaKey")==null&&MechaInput("RB")=="null","Debug-only keys in unsupported mode");
            return;
        }
        EventRequire(MechaOn&&police.Int("Invalid")==1,"No key group "+result);
        EventRequire(mechaKeys.Count==5&&Find("MechaUnlock")==null,"Wrong initial key prompts");
        int remote=Find("MechaKey")!.Site;
        EventRequire(!IndirectCall("MechaKey",remote).GetProperty("ok").GetBoolean(),"Key pickup out of range");
        Save();
        for(int i=0;i<5;i++){
            int current=Find("MechaKey")!.Site;
            Use("MechaKey");
            EventRequire(!IndirectCall("MechaKey",current).GetProperty("ok").GetBoolean(),"Duplicate key pickup");
            EventRequire(inventory.Int("MysteriousKeys")==1,"No key");
            Use("MechaUnlock");
            EventRequire(inventory.Int("MysteriousKeys")==0&&mechLock!.Script.Int("Unlocked")==i+1,"Unexpected chain count");
            if(i==1||i==4)Save();
        }
        EventRequire(Find("MechaKey")==null&&Find("MechaUnlock")==null,"Unlocking twice");
        Use("MechaTarp");
        for(int i=0;i<30;i++)AdvanceFrame(.05f);
        EventRequire(campusProps[mechTarp!.Tid][4]==0,"Tarp still visible");
        Save();
        Use("MechaRide");
        EventRequire(Riding&&root.Int("Egg")==1,"Did not mount");
        Save();
        var at=At(Vehicle.Child("transform"));
        float angle=Angle(Vehicle.Child("transform"));
        void Drive(bool sprint=false,bool moving=false){
            var origin=At(root.Child("transform"));
            var motion=JsonSerializer.Deserialize<JsonElement>(Move(origin.X,origin.Y,origin.Z,angle,0,moving?1:0,sprint,.05f,0));
            EventRequire(motion[3].GetString()=="f02_riding_00","Lost riding animation");
            var dest=origin+new Vector3(motion[0].GetSingle(),0,motion[1].GetSingle());
            IndirectStand(dest);
            AdvanceFrame(.05f);
        }
        void Place(int id,float x,float z){
            var p=people[id];
            p.Position=VehicleWorld(At(root.Child("transform")),angle,new(x,0,z));
            p.Transform["position"]=Values(p.Position);p.Paused=true;p.Next=0;p.Path.Clear();
            p.Script.Child("gameObject")["active"]=1;
        }
        if(args.Contains("shots")){
            if(args.Contains("switch"))MechaInput("X");
            EventRequire((Vehicle.Read("ShellType")==Vehicle.Read("DestructiveShell"))==args.Contains("switch"),"Shell type not applied");
            if(args.Contains("wall")){
                var center=VehicleWorld(at,angle,new(0,1.5f,3));
                EventRequire(MechaWalls([center.X,center.Y,center.Z,MathF.Cos(angle),-MathF.Sin(angle),2,.1f,1.5f])=="true","Missing wall");
            }
            Place(1,.68f,2f);Place(21,.68f,6f);
            MechaInput("RB");
            Drive();
            EventRequire(Vehicle.ArrayOf("rounds").Length==1,"First shell missing");
            Save();
            for(int i=0;i<10;i++)Drive();
            bool stopped=args.Contains("wall")&&args.Contains("switch");
            EventRequire(Vehicle.ArrayOf("rounds").Length==(stopped?0:4)&&Vehicle.Int("Fire")==0,"Wrong volley length "+Vehicle.ArrayOf("rounds").Length);
            EventRequire(people[21].Finished!=stopped&&!people[1].Finished&&police.Int("Deaths")==I(!stopped)&&
                people[21].Script.Int("DeathType")== (stopped?0:4),"Projectile collision failed");
            for(int i=0;i<102;i++)Drive();
            EventRequire(Vehicle.ArrayOf("rounds").Length==0,"Expired shots still visible");
        }else{
            Place(21,0,1f);
            for(int i=0;i<4;i++)Drive();
            EventRequire(!people[21].Finished,"Stationary contact counted");
            Place(21,3,0);
            for(int i=0;i<60;i++)Drive(true,true);
            EventRequire(Vehicle.Num("Speed")>5&&Vector3.Distance(At(Vehicle.Child("transform")),at)>4,"Vehicle failed to accelerate");
            // Simulate a wall rejecting the proposed displacement. The browser
            // reports its actual, collision-adjusted position before the next tick.
            var stop=At(root.Child("transform"));
            Move(stop.X,stop.Y,stop.Z,angle,0,1,true,.05f,0);
            IndirectStand(stop);
            AdvanceFrame(.05f);
            EventRequire(At(Vehicle.Child("transform"))==stop,"Vehicle ignored actual position");
            Place(1,0,1f);
            Place(21,0,1f);
            Drive(true,true);
            var p=people[21];
            EventRequire(p.Finished&&!people[1].Finished&&police.Int("Deaths")==1&&p.Script.Child("Ragdoll").Int("Dismembered")!=0,
                $"Fast contact failed {p.Finished} {police.Int("Deaths")} {p.Position} {At(Vehicle.Child("transform"))}");
            for(int i=0;i<20;i++)Drive(false,true);
            Place(22,0,1f);Drive(false,true);
            EventRequire(people[22].Finished&&people[22].Script.Child("Ragdoll").Int("Dismembered")==0&&police.Int("Deaths")==2&&police.Int("Corpses")==1,
                $"Slow contact failed {police.Int("Deaths")} {police.Int("Corpses")}");
        }
        Save();
        EventRequire(Riding&&MechaOn&&CurrentCampusActions().Count==0,"Riding state lost");
        MechaInput("RS");
        EventRequire(!Riding&&root.Int("CanMove")==1&&Find("MechaRide")!=null,"Dismount blocked input");
        Use("MechaRide");MechaInput("LS");
        EventRequire(!Riding&&root.Int("CanMove")==1,"Second dismount failed");
        if(!args.Contains("shots")){
            EventRequire(ChecklistPartsView().Length==6&&police.Int("BodyParts")==6,"Missing post-contact scene entries");
            var part=CurrentCampusActions().First(a=>a.Key=="TakePart"&&a.Target==21);
            IndirectStand(part.At);
            EventRequire(IndirectCall("TakePart",part.Site,part.Target).GetProperty("ok").GetBoolean()&&HeldPart,"Part pickup failed");
            Save();
            EventRequire(HeldPart&&IndirectCall("DropPart",part.Site,part.Target).GetProperty("ok").GetBoolean()&&!HeldPart,"Part drop failed");
        }
        Console.WriteLine("MECHA OK");
    }
}
