using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot portal => items["PortalScript"];
    Slot lesson => items["ClassScript"];
    static readonly string[] Subjects=["Biology","Chemistry","Language","Physical","Psychology"];
    static readonly string[] Directions=["Left","Right","Up","Down"];
    static Slot PreparePrompt(Slot p){
        p["Circle"] = Enumerable.Range(0,4).Select(_=>new Slot{{"fillAmount",1f}}).ToArray();
        p["Label"]=new Slot[]{new(),new(),new(),new()};
        p["HideButton"]=new object[]{0,0,0,0};
        p["OffsetY"]=new object[]{0f,0f,0f,0f};
        p["OffsetX"]=new object[]{0f,0f,0f,0f};
        p["DistanceSqr"]=999f;
        return p;
    }
    void PrepareClass(){
        PrepareEventSources();
        manager.Child("Portal")["PortalScript"]=portal;
        foreach(var anchor in SchoolData.GetProperty("anchors").EnumerateObject())
            items[anchor.Name]["transform"]=Node(0,anchor.Value.GetInt64());
        PrepareOffice();
        foreach(var name in new[]{"OsanaVendingMachineEventScript","OsanaMondayBeforeClassEventScript","OsanaFridayBeforeClassEvent1Script","OsanaFridayBeforeClassEvent2Script","OsanaMondayLunchEventScript","OsanaFridayLunchEventScript","OsanaTuesdayLunchEventScript","OsanaWednesdayLunchEventScript","OsanaThursdayAfterClassEventScript"}){
            if(!items.TryGetValue(name,out var e))continue;
            e["StudentManager"]=manager;
            e["Yandere"]=root;
            if(module.GetType(name).Methods.Any(m=>m.Name=="Start"))Run(name,"Start",e);
            int rival=e.Int("RivalID");
            if(rival==0)rival=11;
            e["Rival"]=manager.ArrayOf("Students")[rival];
            e["Senpai"]=manager.ArrayOf("Students")[1];
            if(e.Int("GanguroID") is >0 and <101){
                e["Ganguro"]=manager.ArrayOf("Students")[e.Int("GanguroID")];
                if(e.Read("Ganguro")==null)e["Rival"]=null;
            }
            if(e.Read("Rival")==null||manager.Int("MissionMode")!=0)e["enabled"]=0;
        }
        portal.Child("OsanaClubEvent")["StudentManager"]=manager;
        var facingDoor=portal.Child("DoorVisibleFromLectureCamera");
        if(facingDoor.Int("Initialized")==0)Run("DoorScript","Start",facingDoor);
        foreach(var p in pupils){
            PreparePrompt(p.Child("Prompt"))["Yandere"]=root;
            PreparePrompt(p.Child("MyBento").Child("Prompt"));
        }
        foreach(var can in manager.ArrayOf("TrashCans").OfType<Slot>()){
            can["Yandere"]=root;
            PreparePrompt(can.Child("Prompt"))["Yandere"]=root;
        }
        PreparePrompt(manager.Child("Container").Child("Prompt"))["Yandere"]=root;
        var prompt=portal.Child("Prompt");
        prompt["Circle"]=new Slot[]{new(){{"fillAmount",1f}}};
        prompt["Label"]=new Slot[]{new()};
        portal.Child("DeskCollider")["radius"]=.5f;
        lesson.Child("DescWindow")["active"]=1;
        fuel=200000;
        Run("PortalScript","Start",portal);
        Run("ClassScript","Start",lesson);
    }
    void Control(Slot obj,string button){
        key=button;
        foreach(var name in Directions)obj.Child("InputManager")["Tapped"+name]=I(name==key);
    }
    public string ClassChoice(string button){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        var clock=items["ClockScript"];
        delta=1f/30;horizontal=vertical=0;
        var doorKey=doors.First(kv=>kv.Value==portal.Read("DoorVisibleFromLectureCamera")).Key;
        var circle=(Slot)portal.Child("Prompt").ArrayOf("Circle")[0]!;
        if(button=="Attend"){
            if(root.Int("InClass")!=0 || clock.Num("HourTime")>=15.5f)throw new InvalidOperationException("Class unavailable");
            portal["CanAttendClass"]=1; fuel=150000;
            Run("PortalScript","CheckForProblems",portal);
            if(portal.Int("CanAttendClass")==0)return JsonSerializer.Serialize(new{blocked=true,reason=Equipped!=null?"Put away the item first.":root.Num("bloodiness")>0?"Your uniform is stained.":root.Num("sanity")<33.333f?"Recover your sanity first.":null});
            foreach(var p in pupils)p["Indoors"]=1;
            animating[doorKey]=doors[doorKey];
            circle["fillAmount"]=0f;
            button="";
        }
        else if(root.Int("InClass")==0)throw new InvalidOperationException("No class in progress");
        for(int i=0;i<140;i++){
            fuel=500000;
            Control(lesson,i==0?button:"");
            if(lesson.Child("gameObject").Int("active")!=0){
                Run("ClassScript","Update",lesson);
                if(lesson.Int("GradeUp")!=0 && lesson.Child("GradeUpWindow").Child("localScale").Num("x")>.91f)break;
                if(lesson.Int("Show")!=0 && lesson.Child("Darkness").Num("alpha")<=.001f &&
                  (lesson.Int("ShowWarning")==0||lesson.Child("WarningWindow").Child("localScale").Num("x")>.91f))break;
            }else {
                // CharacterController.Move is ordinarily applied by the world
                // movement loop. During a transition the portal script owns the
                // transform and can use its own seat interpolation directly.
                var controller=root.Child("MyController");
                int enabled=controller.Int("enabled"),slide=portal.Int("SlideIntoSeat");
                if(portal.Int("Transition")!=0&&portal.Int("FadeOut")!=0){
                    portal["SlideIntoSeat"]=1;controller["enabled"]=0;
                }
                Run("PortalScript","Update",portal);
                portal["SlideIntoSeat"]=slide;controller["enabled"]=enabled;
                if(portal.Child("EvidenceWarning").Int("active")!=0)return EvidencePrompt();
                if(police.Int("DayOver")!=0)return "{\"interrupted\":true}";
                if(portal.Int("Transition")==0){
                    if(root.Int("InClass")!=0)throw new InvalidOperationException("Unexpected classroom transition");
                    key="";
                    // Finish the two scheduled bell checks while still in class.
                    // The accelerated portal transition skips their ordinary frames.
                    root["InClass"]=1;
                    for(int iBell=0;iBell<2;iBell++)Run("NotificationManagerScript","Update",notices);
                    root["InClass"]=0;
                    _=Clock(2);
                    ResumeAtDesks(clock.Num("HourTime"));
                    break;
                }
            }
        }
        SettlePromptBar();
        return JsonSerializer.Serialize(new {
            view=new{
                camera=Coords(root.Child("MainCamera").Child("transform").Child("position")),
                look=Coords(root.Child("MainCamera").Child("transform").Child("eulerAngles")),
                pen=root.Child("LifeNotePen").Int("active")!=0,paper=portal.Child("Paper").Int("active")!=0,
                actor=Coords(root.Child("transform").Child("position")),
                yaw=root.Child("transform").Child("localEulerAngles").Num("y"),
                clip=root.Child("CharacterAnimation").Read("clip") as string
            },
            doorKey,done=root.Int("InClass")==0,selected=lesson.Int("Selected")-1,points=lesson.Int("StudyPoints"),
            late=portal.Int("Late"),hour=clock.Num("HourTime"),subjects=Subjects,
            values=lesson.ArrayOf("Subject").Skip(1),added=lesson.ArrayOf("SubjectTemp").Skip(1),
            ranks=Subjects.Select(s=>lesson.Int(s+"Grade")),description=lesson.Child("DescLabel").Read("text"),
            details=lesson.Child("DetailsWindow").Int("active")!=0,benefits=lesson.ArrayOf("BenefitLabels").OfType<Slot>().Select(b=>b.Read("text")),
            warning=lesson.Int("ShowWarning")!=0,rank=lesson.Int("GradeUp")!=0?new[]{lesson.Child("GradeUpName").Read("text"),lesson.Child("GradeUpDesc").Read("text")}:null
        });
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string ClassChoice(string button)=>live!.ClassChoice(button);
}
