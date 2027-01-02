using Microsoft.JSInterop;
using System.Text.Json;

sealed partial class Player
{
    Slot controls=>items["PromptBarScript"];
    Slot notices=>items["NotificationManagerScript"];
    Slot phone=>items["PauseScreenScript"];
    readonly List<Slot> notifications=[];

    void PrepareSchoolScreens(){
        notifications.Clear();
        // Multiple applications can use the same script (e.g. task and tutorial
        // lists). Bind all of them even when items contains only the last one.
        foreach(var item in pointers.Values){
            if(item.Read("m_GameObject") is not Slot go||!go.ContainsKey("panelId"))continue;
            item["gameObject"]=go;
            item["transform"]=go.Read("transform");
        }
        Run("NotificationManagerScript","Awake",notices);
        Run("PromptBarScript","Awake",controls);
        Run("PromptBarScript","Start",controls);
        Run("LocationScript","Start",items["LocationScript"]);
    }
    void StartSchoolScreens(){
        fuel=600000;delta=1f/30;key="";
        if(manager.Int("Eighties")!=0)Run("StudentManagerScript","EightiesifyLabel",manager,root.Child("SanityLabel"));
        Run("ReputationScript","UpdatePendingRepLabel",rep);
        // Restore the counselor's record and initialize the expulsion meter
        // before any investigation uses the end-of-day panel.
        Run("CounselorScript","Start",items["CounselorScript"]);
        Run("StatsScript","Awake",items["StatsScript"]);
        Run("HintScript","Start",items["HintScript"]);
        Run("PauseScreenScript","Start",phone);
        SchoolHudTick();
    }
    void SettlePromptBar(){
        float previous=delta;
        delta=.1f;
        Run("PromptBarScript","Update",controls);
        delta=previous;
    }
    Slot SpawnNotice(){
        var go=new Slot();
        var tr=go.Child("transform");
        tr["gameObject"]=go;
        var notice=go.Child("NotificationScript");
        notice["gameObject"]=go;
        notice["transform"]=tr;
        notice["Display"]=1;
        notice.Child("Panel")["alpha"]=1f;
        notice.Child("Label");
        notice["Icon"]=new Slot[]{new(),new()};
        notifications.Add(notice);
        notices.Child("NotificationParent")["children"]=notifications.Select(n=>n["transform"]).ToArray();
        Run("NotificationScript","Start",notice);
        return go;
    }
    void SchoolHudTick(){
        Run("MoneyLabelScript","Update",items["MoneyLabelScript"]);
        TickStudentSpeech();
        TickScheme();
        Run("ReputationScript","Update",rep);
        Run("NotificationManagerScript","Update",notices);
        root.Child("SanityLabel")["text"]=root.Num("sanity").ToString("0")+"%";
        if(notifications.Count==0)return;
        foreach(var n in notifications)Run("NotificationScript","Update",n);
        if(notifications.RemoveAll(n=>n.Child("gameObject").Int("destroyed")!=0)>0)
            notices.Child("NotificationParent")["children"]=notifications.Select(n=>n["transform"]).ToArray();
    }
    object NoticeState(){
        float top=notices.Child("NotificationParent").Child("localPosition").Num("y");
        return notifications.Where(n=>n.Int("pickupHint")==0).Select(n=>new{
            text=n.Child("Label").Read("text"),kind=n.Read("noticeKind"),
            y=top+n.Child("transform").Child("localPosition").Num("y"),
            alpha=n.Child("Panel").Num("alpha")
        });
    }
    public string SchoolNotice(string message){
        if(script!="YandereScript")throw new InvalidOperationException(scene);
        if(message.Length>0&&message.Length<=240){
            fuel=100000;
            notices["CustomText"]=message;
            int custom=I(module.GetType("NotificationType").Fields.Single(f=>f.Name=="Custom").Constant);
            ShowNotification(notices,custom);
        }
        return JsonSerializer.Serialize(NoticeState());
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolNotice(string message)=>live!.SchoolNotice(message);
}
