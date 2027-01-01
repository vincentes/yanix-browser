using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot? audioDesk=>items.GetValueOrDefault("AudioSoftwareScript");
    bool EditingConversation=>audioDesk?.Int("Editing")==1;

    void PrepareAudioDesk(JsonElement assets){
        if(audioDesk is not Slot desk||!assets.TryGetProperty("audioDesk",out var spec))return;
        foreach(var screen in spec.GetProperty("screens").EnumerateObject()){
            var go=Node(0,long.Parse(screen.Name));
            go["gameObject"]=go;
            go["transform"]=Node(0,screen.Value.GetInt64());
            go["enabled"]=1;
            go["active"]=0;
        }
        var source=Node(0,spec.GetProperty("source").GetInt64());
        source["eventTimer"]=1;
        desk["AudioSource"]=source;
        desk["Yandere"]=root;
        var prompt=PreparePrompt(desk.Child("Prompt"));
        prompt["Yandere"]=root;
        prompt["MinimumDistance"]=spec.GetProperty("distance").GetSingle();
        prompt["label"]=spec.GetProperty("label").GetString();
        prompt["offset"]=spec.GetProperty("offset").GetSingle();
        Run("AudioSoftwareScript","Start",desk);
    }

    bool CanEditConversation=>FirstModernWeek&&!dayEnded&&audioDesk is Slot desk&&
        desk.Int("enabled")!=0&&desk.Child("gameObject").Int("active")!=0&&
        desk.Int("ConversationRecorded")!=0&&inventory.Int("RivalPhone")!=0&&
        !EditingConversation&&root.Int("CanMove")!=0&&root.Int("Chased")==0&&root.Int("Chasers")==0;

    void TickAudioDesk(float elapsed){
        var held=key;
        float previous=delta,rate=scale;
        var body=root.Child("MyController");
        var desk=audioDesk!;
        try{
            key="";delta=elapsed;scale=1;fuel=500000;inSchoolEvent=true;
            body["eventActor"]=root.Child("transform");
            Run("AudioSoftwareScript","Update",desk);
            // Unlike proximity dialogue the workstation has no distance falloff.
            float visible=EditingConversation?1f:0f;
            desk.Child("EventSubtitle").Child("transform")["localScale"]=Vec(visible,visible,visible);
        }finally{
            body.Remove("eventActor");
            key=held;delta=previous;scale=rate;inSchoolEvent=false;
        }
    }

    object? AudioDeskView(){
        if(audioDesk is not Slot desk)return null;
        if(EditingConversation){
            var t=root.Child("transform");
            return new{action=new{busy=true,position=Coords(t.Child("position")),yaw=Angle(t),
                clip=root.Child("CharacterAnimation").Read("clip")}};
        }
        if(!CanEditConversation)return null;
        var prompt=desk.Child("Prompt");
        var at=PropXYZ(desk);
        at[1]+=prompt.Num("offset");
        return new{at,spot=Coords(desk.Child("SitSpot").Child("position")),caption=prompt.Read("label"),distance=prompt.Num("MinimumDistance")};
    }

    // This action has one fixed target, the recorded conversation.
    public string EditConversation(){
        if(scene!="SchoolScene"||!CanEditConversation)return "null";
        var desk=audioDesk!;
        var prompt=desk.Child("Prompt");
        var radius=prompt.Num("MinimumDistance");
        if(Vector3.DistanceSquared(At(root.Child("transform")),At(desk.Child("SitSpot")))>radius*radius)return "null";
        var circle=(Slot)prompt.ArrayOf("Circle")[0]!;
        circle["fillAmount"]=0f;
        try{TickAudioDesk(.001f);}
        finally{circle["fillAmount"]=1f;}
        return JsonSerializer.Serialize(AudioDeskView());
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string EditConversation()=>live!.EditConversation();
}
