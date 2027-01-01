using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    MethodDefinition? laughMovement;
    FavorRange? laughBegin,laughLoop;

    void PrepareLaughter()
    {
        if(laughMovement!=null)return;
        laughMovement=module.GetType("YandereScript").Methods.Single(m=>m.Name=="UpdateMovement");
        var code=laughMovement.Body.Instructions;
        var first=code.First(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"NoLaugh"});
        var done=code.First(i=>i.Offset>first.Offset&&i.OpCode.Code==Code.Br);
        laughBegin=new(first.Previous,(Instruction)done.Operand);
        // The next branch changes the clip, intensity and duration on RB
        // presses, emits a loud alarm at the threshold, then recovers sanity.
        var finish=code.First(i=>i.Offset>done.Offset&&i.Operand is MethodReference{Name:"StopLaughing"});
        var play=code.Last(i=>i.Offset<finish.Offset&&i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"LaughAnim"});
        laughLoop=new(play.Previous.Previous.Previous,finish.Next);
    }

    string LaughFrame(bool first,bool pulse,float dt)
    {
        if(scene!="SchoolScene"||nav==null)throw new InvalidOperationException("Hearing is only available on campus");
        var old=(inHearing,inSchoolEvent,delta,scale,key,fuel,stopAt);
        try{
            inHearing=inSchoolEvent=true;
            delta=Math.Clamp(dt,0,.1f);
            scale=1;
            key=pulse?"RB":"";
            fuel=1000000;
            var animation=root.Child("CharacterAnimation");
            var before=root.Read("LaughAnim") as string;
            if(first||root.Int("Laughing")!=0){
                var branch=first?laughBegin!:laughLoop!;
                stopAt=branch.After;
                Execute(laughMovement!,root,[],branch.First);
                stopAt=null;
            }
            int listeners=DispatchSounds();
            string clip=root.Read("LaughAnim") as string??"";
            if(root.Int("Laughing")==0)Silence("laugh");
            else if(first||before!=clip){
                var selected=root.Read("LaughClip") as Slot;
                if(manager.Int("Eighties")!=0&&root.Read("EightiesLaughs") is object?[] takes&&takes.Length>=5){
                    int i=Math.Clamp((root.Int("LaughIntensity")+4)/5,1,4);
                    selected=takes[i] as Slot;
                }
                if(NewLine(selected,"laugh",gain:.86f) is Utterance laugh){
                    laugh.Anchor=root.Child("transform");
                    laugh.Near=2; laugh.Far=14;
                }
            }
            float age=first||before!=clip?0:root.Num("LaughAge")+delta;
            root["LaughAge"]=age;
            if(clip!="")animation.Child(clip)["time"]=age;
            return JsonSerializer.Serialize(new{
                active=root.Int("Laughing")!=0,clip,age,listeners,sanity=root.Num("sanity"),
                intensity=root.Int("LaughIntensity"),time=root.Num("LaughTimer")
            });
        }finally{(inHearing,inSchoolEvent,delta,scale,key,fuel,stopAt)=old;}
    }

    public string Giggle(float x,float y,float z,int level)
    {
        playerPosition=new(x,y,z);
        root.Child("transform")["position"]=Vec(x,y,z);
        bool first=root.Int("Laughing")==0;
        if(first&&(root.Int("CanMove")==0||root.Int("PreparingThrow")!=0||root.Int("Noticed")!=0))
            return JsonSerializer.Serialize(new{active=false,listeners=0});
        return LaughFrame(first,!first,0);
    }

    public string LaughStep(bool pulse,float dt)=>LaughFrame(false,pulse,dt);
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string LaughStep(bool pulse,float dt)=>live!.LaughStep(pulse,dt);
}
