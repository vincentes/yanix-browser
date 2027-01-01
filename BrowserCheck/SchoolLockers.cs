using System.Numerics;

sealed partial class Player
{
    static Slot SpawnShoePair(){
        var pair=new Slot();
        var t=pair.Child("transform");
        t["transform"]=t;
        t["gameObject"]=pair;
        var children=new Slot[2];
        for(int i=0;i<2;i++){
            var child=children[i]=new Slot();
            child["transform"]=child;
            child["parent"]=t;
            child.Child("gameObject")["transform"]=child;
        }
        t["children"]=children;
        return pair;
    }

    static void BindLocker(Slot actor,Slot shoes){
        shoes["Student"]=actor;
        shoes["transform"]=actor.Child("transform");
        shoes["gameObject"]=actor.Child("gameObject");
        shoes["enabled"]=0;
        shoes.Child("NewPairOfShoes")["NewStudentShoes"]=1;
        foreach(var side in new[]{"Right","Left"}){
            var shoe=shoes.Child(side+"CasualShoe");
            shoe["parent"]=shoes.Child(side+"Foot");
            shoe["transform"]=shoe;
            shoe.Child("gameObject")["transform"]=shoe;
        }
    }

    static object? ShoeView(Resident p){
        if(p.Script.Int("ChangingShoes")==0)return null;
        var shoes=p.Script.Child("ShoeRemoval");
        var parent=shoes.Child("ShoeParent");
        return new{phase=shoes.Int("Phase"),exit=shoes.Int("exit")!=0,
            at=Location(shoes.Read("Locker")),position=Coords(parent.Child("localPosition")),
            yaw=parent.Child("localEulerAngles").Num("y")*MathF.PI/180};
    }

    void PrepareLockerModel(Slot actor,Slot shoes){
        if(shoes.Read("Locker")==null){
            // Cosmetic geometry and materials were already resolved by the
            // local renderer. The script needs the three live material slots.
            var cosmetic=actor.Child("Cosmetic");
            int initialized=cosmetic.Int("Initialized");
            cosmetic["Initialized"]=1;
            cosmetic.Child("UniformTexture");cosmetic.Child("CasualTexture");cosmetic.Child("SocksTexture");
            try{Run("ShoeRemovalScript","Start",shoes);}
            finally{cosmetic["Initialized"]=initialized;}
            shoes.Child("ShoeParent").Child("localEulerAngles")["y"]=180f;
        }
    }

    void BeginLocker(Resident p,Slot shoes){
        var actor=p.Script;
        bool exit=p.Current.Action=="Shoes";
        PrepareLockerModel(actor,shoes);
        actor.Child("SmartPhone")["active"]=0;
        actor.Child("Pathfinding")["canSearch"]=actor.Child("Pathfinding")["canMove"]=0;
        actor["CanTalk"]=actor["Routine"]=0;
        actor["ChangingShoes"]=1;
        shoes["enabled"]=1;
        shoes["exit"]=I(exit);
        Run("ShoeRemovalScript",exit?"LeavingSchool":"StartChangingShoes",shoes);
        var name=(string)shoes["RemovalAnim"]!;
        var state=actor.Child("CharacterAnimation").Child(name);
        state["time"]=0f;
        state["length"]=SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("eventMotions").GetProperty(name).GetSingle();
    }

    bool TickLocker(Resident p,float elapsed){
        var actor=p.Script;
        if(!p.Arrived||p.Current.Place!="Locker"||p.Phase+1>=p.Plan.Length||
            p.Current.Action!="Shoes"&&(p.Phase!=1||actor.Int("Indoors")!=0))return false;
        var shoes=actor.Child("ShoeRemoval");
        if(shoes.Read("Student")!=actor||p.Destination==null)return false;
        var previous=delta;
        float rate=scale;
        bool eventMode=inSchoolEvent;
        var controller=actor.Child("MyController");
        var previousActor=controller.Read("eventActor");
        try{
            inSchoolEvent=true;scale=1;fuel=400000;
            controller["eventActor"]=p.Transform;
            p.Transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
            p.Transform["rotation"]=Rotation(p.Yaw);
            // Locker scripts advance on the animation clock even when the
            // phone skips several school minutes in a single simulation step.
            if(shoes.Int("enabled")==0)BeginLocker(p,shoes);
            var animation=actor.Child("CharacterAnimation");
            var state=animation.Child((string)shoes["RemovalAnim"]!);
            while(elapsed>0&&shoes.Int("enabled")!=0){
                delta=Math.Min(.1f,elapsed);
                elapsed-=delta;
                state["time"]=state.Num("time")+delta;
                Run("ShoeRemovalScript","Update",shoes);
                Run("ShoeRemovalScript","LateUpdate",shoes);
            }
            p.Position=At(p.Transform);
            p.Yaw=Angle(p.Transform);
            p.Pose=20;
        }finally{
            controller["eventActor"]=previousActor;
            inSchoolEvent=eventMode;delta=previous;scale=rate;
        }
        if(shoes.Int("enabled")==0){
            actor["ChangingShoes"]=0;
            if(actor.Int("Routine")!=0){
                actor.Child("Pathfinding")["canSearch"]=actor.Child("Pathfinding")["canMove"]=1;
                SetPhase(p,shoes.Int("exit")!=0?actor.Int("Phase"):p.Phase+1);
            }
        }
        return true;
    }

    void ResetLocker(Resident p){
        if(p.Script.Int("ChangingShoes")==0)return;
        var shoes=p.Script.Child("ShoeRemoval");
        fuel=500000;
        Run("ShoeRemovalScript","PutOnShoes",shoes);
        p.Script["ChangingShoes"]=0;
        p.Script["Routine"]=1;
        shoes["enabled"]=0;
    }
}
