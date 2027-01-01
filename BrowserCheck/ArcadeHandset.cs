using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    ArcadeRuntime? handset;
    Slot communal=>manager.Child("CommunalLocker");
    Slot foundPhone=>communal.Child("RivalPhone");
    Slot phoneDesk=>manager.Child("StolenPhoneSpot");

    void PrepareLostPhone(bool restoring)
    {
        handset=null;
        if(nav==null||manager.Int("Eighties")!=0||manager.Int("MissionMode")!=0)return;
        handset=new ArcadeRuntime(this,data.GetProperty("handset"));
        var old=(fuel,delta);
        try{
            fuel=1500000;delta=0;arcade=handset;
            handset.InitPhone(restoring);
        }finally{arcade=null;(fuel,delta)=old;}
    }

    // The locker script owns placement, orientation, size, owner and skin.
    // Only the handset and its prompt are exposed to the renderer.
    void LeavePhone(Resident owner)
    {
        if(handset==null||owner.Script.Int("Male")!=0||!handset.SameCampus())return;
        var old=(fuel,delta);
        try{
            fuel=1500000;delta=0;arcade=handset;
            handset.Deposit(owner.Script);
        }finally{arcade=null;(fuel,delta)=old;}
    }

    public string SchoolHandset(string buttons,float dt,float x,float y,float z,float yaw,bool visible)
    {
        if(scene!="SchoolScene"||arcade!=null||handset==null||!handset.SameCampus()||
           foundPhone.Child("gameObject").Int("active")==0&&inventory.Int("RivalPhone")==0)return "null";
        var prior=(delta,fuel,scale,key,horizontal,vertical,checkingSight);
        try{
            arcade=handset;delta=Math.Clamp(dt,0,.1f);fuel=1600000;scale=1;
            return handset.PhoneFrame(buttons,new(x,y,z),yaw,visible);
        }finally{arcade=null;(delta,fuel,scale,key,horizontal,vertical,checkingSight)=prior;}
    }

    FavorRange? missingPhone,searchPhone,discoverPhone;
    void PhoneRanges()
    {
        if(missingPhone!=null)return;
        PrepareFavorRanges();
        var code=favorRoutine!.Body.Instructions;
        var missing=code.First(i=>i.Operand is MethodReference{Name:"RealizePhoneIsMissing"});
        var leave=code.Last(i=>i.Offset<missing.Offset&&i.Operand is FieldReference{Name:"Stolen",DeclaringType.Name:"RivalPhoneScript"});
        var after=code.First(i=>i.Offset>missing.Offset&&i.OpCode.Code==Code.Br);
        missingPhone=new(leave.Previous.Previous.Previous.Previous,(Instruction)after.Operand);
        var searching=code.First(i=>i.Operand is FieldReference{Name:"SearchPatrolAnim"});
        var index=code.Last(i=>i.Offset<searching.Offset&&i.Operand is FieldReference{Name:"PatrolID"});
        var guard=code.Last(i=>i.Offset<searching.Offset&&i.Operand is FieldReference{Name:"EndSearch"});
        searchPhone=new(index.Previous,(Instruction)guard.Next.Operand);
        var found=code.Last(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"EndSearch"});
        discoverPhone=new(found.Previous,(Instruction)found.Next.Operand);
    }

    void NoticeLostPhone(Resident member)
    {
        if(handset==null||foundPhone.Int("StudentID")!=member.Id)return;
        PhoneRanges();
        var actor=member.Script;
        fuel=1200000;
        foreach(var motion in data.GetProperty("handset").GetProperty("motions").EnumerateObject()){
            var state=actor.Child("CharacterAnimation").Child(motion.Name);
            state["length"]=motion.Value.GetSingle();state["speed"]=1f;
        }
        Run("StudentScript","SetOriginalScheduleBlocks",actor);
        Run("StudentScript","SetOriginalActions",actor);
        actor["RivalPrefix"]=manager.Int("RivalID")==member.Id?"Rival ":"";
        actor["Subtitle"]=dialogueSubtitle;
        actor["Clock"]=schoolClock;
        dialogueSubtitle["Speaker"]=actor;
        FavorFrame(member,missingPhone!,0);
        if(actor.Int("Phoneless")==0)return;
        if(dialogueSubtitle.Num("Timer")>0)StudentFarewell();
        member.Plan=Schedule(actor);
        var route=(Slot)manager.Child("SearchPatrols").ArrayOf("List")[actor.Int("Class")]!;
        var start=(Slot)route.ArrayOf("children")[0]!;
        var d=At(actor.Child("Seat"))-At(start);
        start["rotation"]=Rotation(MathF.Atan2(d.X,d.Z));
        Destination(member);
    }

    bool TickPhoneSearch(Resident member,float dt)
    {
        var actor=member.Script;
        if(handset==null||actor.Int("SearchingForPhone")==0&&actor.Int("EndSearch")==0)return false;
        PhoneRanges();
        var motion=actor.Child("CharacterAnimation");
        if(actor.Int("EndSearch")==0&&member.Current.Action!="Search Patrol")return false;
        if(actor.Int("EndSearch")==0&&actor.Num("BatheTimer")>0){
            float timer=Math.Max(0f,actor.Num("BatheTimer")-dt);
            actor["BatheTimer"]=timer;
            motion.Child("f02_losingPhone_00")["time"]=motion.Child("f02_losingPhone_00").Num("length")-timer;
            actor["PhoneMotion"]=1;member.Pose=20;
            return true;
        }
        var target=actor.Child("CurrentDestination");
        actor["PhoneMotion"]=0;
        if(actor.Int("EndSearch")==0&&actor.Int("PatrolID")==0&&member.Next<member.Path.Count)return false;
        if(actor.Int("EndSearch")==0&&Vector3.DistanceSquared(member.Position,At(target))>.36f){
            SteerFavor(member,At(target),dt,.45f);
            return true;
        }
        actor["PhoneMotion"]=1;
        member.Pose=20;
        member.Yaw=Turn(member.Yaw,Angle(target),dt);
        EventParticipant(member,0);
        bool found=actor.Int("EndSearch")!=0;
        var save=inSchoolEvent;
        try{
            inSchoolEvent=true;
            FavorFrame(member,found?discoverPhone!:searchPhone!,dt);
        }finally{inSchoolEvent=save;}
        if(!found&&actor.Int("EndSearch")!=0&&dialogueSubtitle.Num("Timer")>0){
            dialogueSubtitle["Speaker"]=actor;
            StudentFarewell();
        }
        if(found&&actor.Int("EndSearch")==0){
            actor["PhoneMotion"]=0;
            member.Plan=Schedule(actor);
            ResumeStudent(member);
            return true;
        }
        if(motion.Read("clip") is string clip)motion.Child(clip)["time"]=actor.Num("PatrolTimer");
        if(target!=actor.Read("CurrentDestination")){
            member.Next=0;member.Path=nav!.Route(member.Position,At(actor.Child("CurrentDestination")));
            member.Arrived=false;member.SteerTimer=0;
        }
        return true;
    }

    sealed partial class ArcadeRuntime
    {
        Slot misplaced=>player.foundPhone;
        Slot deskSpot=>player.phoneDesk;
        Slot handsetBody=>misplaced.Child("transform");
        Slot deskPoint=>deskSpot.Child("transform");

        public void InitPhone(bool restoring)
        {
            campusPlayer=root;
            if(restoring&&misplaced.Read("OriginalParent")!=null){
                FindPromptInput();
                return;
            }
            foreach(var item in new[]{misplaced,deskSpot}){
                var go=item.Child("m_GameObject");
                item["gameObject"]=go;
                item["transform"]=go.Child("transform");
                go.Child("transform")["gameObject"]=go;
                go["active"]=1;
            }
            SetupActivityPrompt(misplaced.Child("Prompt"),metadata.GetProperty("pickup"));
            SetupActivityPrompt(deskSpot.Child("Prompt"),metadata.GetProperty("drop"));
            var origin=new Slot();
            origin.Child("gameObject")["active"]=1;
            CampusTransform(origin,null,Vec(0,0,0),Quat(Quaternion.Identity));
            CampusTransform(handsetBody,origin,metadata.GetProperty("phone"));
            CampusTransform(deskPoint,null,metadata.GetProperty("target"));
            CampusTransform(deskSpot.Child("PhoneSpot"),deskPoint,metadata.GetProperty("place"));
            ToCampus(deskPoint);
            var port=misplaced.Child("StolenPhoneDropoff");
            PreparePrompt(port.Child("Prompt"))["Yandere"]=root;
            Call("RivalPhoneScript","Start",misplaced);
            Call("StolenPhoneSpotScript","Update",deskSpot);

            BindLockerPositions();
        }

        void BindLockerPositions()
        {
            // Same desk-facing locker marks as StudentManagerScript.Start.
            var places=player.manager.ArrayOf("StrippingPositions");
            var doors=player.manager.Child("ShowerLockers").ArrayOf("List");
            for(int i=1;i<Math.Min(places.Length,doors.Length);i++){
                if(doors[i] is not Slot entry)continue;
                float yaw=Angle(entry);
                var t=new Slot{{"position",Sum(entry.Child("position"),ScaleVec(Facing(yaw),.5f))},
                               {"rotation",Rotation(yaw+MathF.PI)}};
                FromCampus(t);t.Child("gameObject")["active"]=1;places[i]=t;
            }
        }

        public void Deposit(Slot actor)
        {
            var locker=player.communal;
            int index=actor.Int("GirlID");
            if(index<=0||index>=player.manager.ArrayOf("StrippingPositions").Length||
               player.manager.ArrayOf("StrippingPositions")[index]==null)return;
            var update=Method("TallLockerScript","Update")!;
            var code=update.Body.Instructions;
            var from=code.First(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"RivalPhone"}).Previous;
            var texture=code.First(i=>i.Offset>from.Offset&&i.Operand is MethodReference{Name:"set_mainTexture"});
            var through=(Instruction)texture.Next.Operand;
            var old=locker.Read("Student");
            locker["Student"]=actor;
            actor.Child("SmartPhone").Child("Renderer").Child("material");
            try{Segment(update,locker,from,through);}
            finally{locker["Student"]=old;}
        }

        public string PhoneFrame(string buttons,Vector3 pos,float yaw,bool visible)
        {
            bool carried=player.inventory.Int("RivalPhone")!=0;
            var source=carried?deskSpot:misplaced;
            if(carried){
                deskPoint["localPosition"]=deskPoint.Child("position");
                Call("StolenPhoneSpotScript","Update",deskSpot);
            }
            var target=source.Child("transform");
            var at=Matrix(target).Translation;
            var prompt=source.Child("Prompt");
            bool available=source.Int("enabled")!=0&&source.Child("gameObject").Int("active")!=0&&
                ActionAllowed(prompt,at,pos);
            if(!available)ActionMeter(prompt)["fillAmount"]=1f;
            else if(HoldAction(prompt,buttons,pos,yaw)){
                CheckWitnesses(pos,visible);
                Call(carried?"StolenPhoneSpotScript":"RivalPhoneScript","Update",source);
                available=source.Int("enabled")!=0&&source.Child("gameObject").Int("active")!=0;
            }
            var size=handsetBody.Child("localScale");
            return JsonSerializer.Serialize(new{
                active=false,visible=true,available,label=ActionLabel(prompt),held=ActionMeter(prompt).Num("fillAmount"),
                at=new[]{at.X,at.Y,at.Z},owner=misplaced.Int("StudentID"),
                phone=misplaced.Child("gameObject").Int("active")!=0?CabinetPose(handsetBody):null,
                scale=new[]{size.Num("x"),size.Num("y"),size.Num("z")}
            });
        }
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolHandset(string buttons,float dt,float x,float y,float z,float yaw,bool visible)=>
        live!.SchoolHandset(buttons,dt,x,y,z,yaw,visible);
}
