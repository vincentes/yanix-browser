using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Text.Json;

sealed partial class Player
{
    void ClubAssignments(){
        // Resume StudentScript.Start at the authored club-specific schedule,
        // after assignment of cleaning roles and before unrelated render setup.
        var start=module.GetType("StudentScript").Methods.Single(m=>m.Name=="Start");
        var code=start.Body.Instructions;
        var begin=code.Single(i=>i.OpCode.Code==Code.Stfld&&i.Operand is FieldReference{Name:"CleaningRole"}).Next;
        stopAt=code.Last(i=>i.OpCode.Code==Code.Stfld&&i.Operand is FieldReference{Name:"OriginalClubAnim"}).Next;
        try{
            foreach(var actor in pupils){
                if(actor.Int("StudentID")>=90)continue;
                fuel=250000;
                try{Execute(start,actor,[],begin);}
                catch(Exception e){throw new Exception("Club member "+actor.Int("StudentID")+" / "+e.Message,e);}
            }
        }finally{stopAt=null;}
    }

    void BeginClubActivity(){
        delta=1f/30;scale=1;key="";
        for(int frame=0;frame<40&&police.Int("FadeOut")!=0;frame++){
            fuel=3000000;
            Run("PoliceScript","Update",police);
        }
        for(int frame=0;frame<50;frame++){
            fuel=1000000;
            Run("ClubManagerScript","Update",clubs);
            Run("ClubWindowScript","Update",membership);
            if(membership.Int("PerformingActivity")!=0&&membership.Child("ActivityWindow").Child("localScale").Num("x")>.98f)break;
        }
        if(membership.Int("PerformingActivity")==0)throw new InvalidOperationException("Club activity did not start.");
        var move=module.GetType("YandereScript").Methods.Single(m=>m.Name=="UpdateMovement");
        var code=move.Body.Instructions;
        var begin=code.Single(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"ClubActivity"}).Previous;
        stopAt=code.Single(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"Possessed"}).Previous;
        try{Execute(move,root,[],begin);}finally{stopAt=null;}
        foreach(var actor in pupils){
            if(actor.Int("ClubActivity")==0)continue;
            if(actor.Int("Club")==DialogueConstant("ClubType","Cooking"))Run("StudentScript","PickRandomAnim",actor);
            if(actor.Int("Club")==DialogueConstant("ClubType","Photography"))Run("StudentScript","PickRandomSleuthAnim",actor);
            Run("StudentScript","UpdateStop",actor);
        }
    }

    string FinishClubActivity(){
        delta=1f/30;scale=1;
        for(int n=0;n<32&&police.Int("ClubActivity")!=0;n++){
            fuel=1000000;
            key=clubs.Int("Phase")==2?"A":"";
            Run("ClubManagerScript","Update",clubs);
            Run("ClubWindowScript","Update",membership);
        }
        key="";
        if(police.Int("FadeOut")==0)throw new InvalidOperationException("Club activity did not complete.");
        police["DayOver"]=1;
        CloseConversation(partner!);
        return "{\"done\":true,\"ended\":true}";
    }

    IEnumerable<object> ActivityProps(Slot actor){
        float[]? ReadVector(object? value)=>value is Slot v?[v.Num("x"),v.Num("y"),v.Num("z")]:null;
        foreach(var label in new[]{"Paintbrush","Palette","ScienceProps","Drumsticks","Instruments"}){
            var objects=actor.Read(label) as object?[]??[actor.Read(label)];
            for(int i=0;i<objects.Length;i++){
                if(objects[i] is not Slot model)continue;
                bool leader=actor.Int("StudentID")==51&&label=="Instruments"&&i==1;
                if(!leader&&model.Int("active")==0)continue;
                var t=model.Child("transform");
                yield return new { key=label+i,spine=t.Read("parent")!=null&&t.Read("parent")==actor.Read("Spine"),
                    offset=ReadVector(t.Read("localPosition")),angles=ReadVector(t.Read("localEulerAngles")) };
            }
        }
    }

    object ActivityScene(){
        var camera=clubs.Child("MainCamera").Child("transform");
        var activity=clubs.Int("Club");
        object Capture(Slot actor,int id){
            var t=actor.Child("transform");
            return new {id,position=Location(t),yaw=t.Child("eulerAngles").Num("y"),attire=actor.Int("ClubAttire")!=0,
                clip=actor.Child("CharacterAnimation").Read("clip"),club=actor.Read("ClubAnim"),pose=actor.Read("ActivityAnim"),
                props=id==0?null:ActivityProps(actor),seat=actor.Read("SocialSitAnim"),active=actor.Int("ClubActivity")!=0};
        }
        var objects=new List<string>();
        if(clubs.Child("Cake").Int("active")!=0)objects.Add("Cake0");
        foreach(var label in new[]{"GameScreens","Cultists"}){
            if(label=="Cultists"&&clubs.Child("Ritual").Int("active")==0)continue;
            var list=clubs.ArrayOf(label);
            for(int i=1;i<list.Length;i++)if(list[i] is Slot obj&&obj.Int("active")!=0)objects.Add(label+i);
        }
        var members=pupils.Where(p=>p.Int("Club")==activity&&p.Int("Tranquil")==0&&p.Child("gameObject").Int("active")!=0&&
            Truth(Run("StudentScript","get_Alive",p))).Select(p=>Capture(p,p.Int("StudentID")));
        return new {camera=Location(camera),pitch=camera.Child("rotation").Num("pitch"),club=activity,attended=clubs.Int("ActivitiesAttended"),
            objects,actors=activity is 3 or 14?members:members.Prepend(Capture(root,0))};
    }
}
