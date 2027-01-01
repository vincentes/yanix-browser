using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    bool trailInput;
    public string SchoolTrail(string input){
        if(script!="YandereScript")throw new InvalidOperationException(scene);
        var window=items["TrailWindowScript"];
        fuel=200000;
        var old=(delta,key,scale);
        try{
            var actor=window.Child("Yandere");
            actor["PauseScreen"]=phone;
            if(started.Add("TrailWindowScript")){
                Run("TrailWindowScript","Start",window);
                Run("TrailWindowScript","UpdateHighlight",window);
            }
            if(input=="Open"){
                window.Child("gameObject")["active"]=1;
                Run("PromptBarScript","ClearButtons",controls);
                ((Slot)controls.ArrayOf("Label")[1]!)["text"]="Exit";
                Run("PromptBarScript","UpdateButtons",controls);
                controls["Show"]=1;
            }else if(input is "B" or "Up" or "Down"){
                Control(phone,input);
                delta=1f/30;
                trailInput=true;
                Run("TrailWindowScript","Update",window);
                Control(phone,"");
                if(input=="B")controls["Show"]=0;
            }
            if(input!="Route")SettlePromptBar();
            int index=Math.Clamp(window.Int("Selected"),1,15);
            int id=manager.Int("TagStudentID");
            if(manager.Child("Tag").Read("Target")==null||!people.ContainsKey(id))
                id=index switch{2=>1,3=>manager.Int("RivalID"),_=>0};
            var target=window.ArrayOf("Destinations")[index] as Slot;
            if(id>0&&people.TryGetValue(id,out var p))target=p.Script.Read("transform") as Slot;
            // The current scheme takes priority over both a tag and
            // the selected destination. UpdateSchemeDestinations binds
            // several steps to the live transform of a moving student.
            var task=items["SchemeManagerScript"];
            bool scheme=task.Int("CurrentScheme")!=0;
            if(scheme){
                var stages=task.ArrayOf("SchemeStage");
                var steps=task.ArrayOf("CurrentDestinations");
                int keyIndex=task.Int("SchemeID");
                int stage=(uint)keyIndex<stages.Length?I(stages[keyIndex]):-1;
                target=(uint)stage<steps.Length?steps[stage] as Slot:null;
                id=0;
                if(target!=null)foreach(var q in order)
                    if(q.Script.Read("transform")==target){id=q.Id;break;}
            }
            return JsonSerializer.Serialize(new{
                index,id,scheme,point=target?.Read("position") is Slot at?Coords(at):null,
                close=input=="B",show=window.Child("gameObject").Int("active")!=0
            });
        }finally{
            trailInput=false;
            (delta,key,scale)=old;
        }
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchemeStep(bool next)=>live!.SchemeStep(next)?"true":"false";
    [JSInvokable] public static string SchoolTrail(string input)=>live!.SchoolTrail(input);
}
