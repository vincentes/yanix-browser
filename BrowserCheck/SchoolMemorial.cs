using Microsoft.JSInterop;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Text.Json;

sealed partial class Player
{
    Slot memorial=>items["MemorialSceneScript"];

    Slot MemorialFlowers(){
        var vase=new Slot();
        var position=vase.Child("transform");
        var flowers=memorial.Read("flowers") as object?[]??[];
        memorial["flowers"]=flowers.Append(position).ToArray();
        return vase;
    }

    // StudentManager.Update checks for yesterday's memorial once the player
    // and student roster have loaded. Isolate that block from normal routing.
    bool BeginMemorial(){
        if(manager.Int("MissionMode")!=0||preferences.Int("LoadingSave")!=0)return false;
        if(I(Run("GameGlobals","get_SenpaiMourning",null))!=0&&people.TryGetValue(1,out var senpai)){
            senpai.Script.Child("gameObject")["active"]=0;
            senpai.Finished=true;
        }
        if(manager.Int("YandereLate")!=0||
           memorial.Int("entered")!=0||
           I(Run("StudentGlobals","get_MemorialStudents",null)) is <1 or >9)return false;
        var camera=manager.Child("MainCamera");
        camera["story"]=1;
        camera["localScale"]=Vec(1,1,1);
        camera["transform"]=camera;
        root.Child("RPGCamera")["transform"]=camera;
        var update=module.GetType("StudentManagerScript").Methods.Single(m=>m.Name=="Update");
        var test=update.Body.Instructions.First(i=>i.OpCode.Code==Code.Ldfld&&i.Operand is FieldReference{Name:"LoadedSave"});
        stopAt=(Instruction)test.Next.Operand;
        try{Execute(update,manager,[],test.Previous);}finally{stopAt=null;}
        if(memorial.Int("enabled")==0)return false;
        memorial["entered"]=1;
        root["Subtitle"]=dialogueSubtitle;
        // SkipTo8 invokes shoe changes for the whole roster. The browser
        // already has the three material slots used by ShoeRemovalScript.
        foreach(var pupil in pupils){
            var cosmetic=pupil.Child("Cosmetic");
            cosmetic["beforeMemorial"]=cosmetic.Int("Initialized");
            cosmetic["Initialized"]=1;
            cosmetic.Child("UniformTexture");
            cosmetic.Child("CasualTexture");
            cosmetic.Child("SocksTexture");
        }
        Run("MemorialSceneScript","Start",memorial);
        return true;
    }

    string MemorialState(bool setup){
        var camera=manager.Child("MainCamera");
        bool finished=memorial.Int("enabled")==0;
        var line=dialogueSubtitle.Child("Label");
        var group=memorial.Child("CanvasGroup").Child("transform");
        var portraits=new List<string>();
        if(setup){
            var frames=memorial.ArrayOf("Canvases");
            var pictures=memorial.ArrayOf("Portraits");
            for(int i=1;i<frames.Length;i++){
                if(frames[i] is not Slot panel||panel.Int("active")==0)continue;
                if(pictures[i] is Slot photo&&photo.Read("mainTexture") is Slot image&&guiResources.TryGetValue(image,out var key))portraits.Add(key);
            }
        }
        var actor=root.Child("transform");
        return JsonSerializer.Serialize(new{
            assembly=true,finished,ready=memorial.Int("Eulogized")!=0&&memorial.Int("FadeOut")==0,
            subtitle=line.Read("text"),bloom=memorial.Num("BloomIntensity"),
            camera=Coords(camera.Child("position")),angles=Coords(camera.Child("eulerAngles")),
            portraits,group=group.Read("localPosition") is Slot pos?Coords(pos):null,
            flowers=setup?(memorial.Read("flowers") as object?[]??[]).OfType<Slot>().Select(t=>new{pos=Coords(t.Child("position")),angles=Coords(t.Child("eulerAngles"))}):null,
            hero=finished?Coords(actor.Child("position")):null,yaw=actor.Child("eulerAngles").Num("y")*ToRadians,
            hour=schoolClock.Num("HourTime")
        });
    }

    public string SchoolMemorial(string button,int frames){
        if(scene!="SchoolScene")return "null";
        fuel=8000000;
        delta=1f/30;scale=1;key="";
        if(button=="Enter")return BeginMemorial()?MemorialState(true):"null";
        if(memorial.Int("entered")==0||memorial.Int("enabled")==0)return "null";
        for(int i=0;i<Math.Clamp(frames,0,30)&&memorial.Int("enabled")!=0;i++){
            key=i==0?button:"";
            Run("MemorialSceneScript","Update",memorial);
            Run("PromptBarScript","Update",controls);
            if(dialogueSubtitle.Num("Timer")>0)Run("SubtitleScript","Update",dialogueSubtitle);
        }
        key="";
        if(memorial.Int("enabled")==0){
            manager.Child("MainCamera")["story"]=0;
            foreach(var pupil in pupils){
                var cosmetic=pupil.Child("Cosmetic");
                cosmetic["Initialized"]=cosmetic.Int("beforeMemorial");
                cosmetic.Remove("beforeMemorial");
            }
            ResumeAtDesks(schoolClock.Num("HourTime"));
        }
        return MemorialState(false);
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolMemorial(string button,int frames)=>live!.SchoolMemorial(button,frames);
}
