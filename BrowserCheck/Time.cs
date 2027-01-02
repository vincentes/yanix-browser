using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player{
    Slot timetable=>items["PassTimeScript"];
    Slot schoolClock=>items["ClockScript"];
    bool dayEnded=>police.Int("DayOver")!=0;
    void FacilityTick(){
        // The native ending check runs in the branch with no police countdown.
        if(!dayEnded&&manager.Int("MissionMode")==0&&
           (police.Int("Show")!=0||police.Int("Deaths")>police.Int("DeathLimit")))
            Run("PoliceScript","Update",police);
        if(clubs.Int("ClubActivityReminder")!=0&&schoolClock.Num("HourTime")>=17)Run("ClubManagerScript","Update",clubs);
        foreach(var p in facilities.Values)
            if(p.Type=="IncineratorScript"&&p.Script.Num("Timer")>0)Run(p.Type,"Update",p.Script);
    }
    public string PassTime(string command){
        if(scene!="SchoolScene"||manager.Int("MissionMode")!=0)throw new InvalidOperationException(scene);
        fuel=600000;key="";delta=1f/30;
        var c=schoolClock;
        if(command=="Open"){
            timetable["Clock"]=c;
            timetable["Selected"]=1;
            Run("PassTimeScript","GetCurrentTime",timetable);
        }
        else if(Directions.Contains(command)){
            Control(timetable,command);
            Run("PassTimeScript","Update",timetable);
        }
        else if(command=="A"){
            if(timetable.Int("TargetTime")<=c.Num("PresentTime"))return "{\"blocked\":true}";
            if(Equipped!=null)Run("YandereScript","Unequip",root);
            c["TargetTime"]=timetable.Int("TargetTime");c["StopTime"]=0;c["TimeSkip"]=1;
            Run("YandereScript","ResetYandereEffects",root);
            root.Child("Phone")["active"]=1;
            root.Child("CameraEffects").Child("Streaks").Child("color")["a"]=0f;
            root.Child("CameraEffects").Child("MurderStreaks").Child("color")["a"]=0f;
            Run("ClockScript","Update",c);
        }
        else if(command=="B"&&c.Int("TimeSkip")!=0){
            Run("ClockScript","EndTimeSkip",c);
        }
        else if(command=="Tick"){
            // Advance to successive minute boundaries. The scene clock updates
            // events, periods and the time skip's original stopping condition.
            for(int n=0;n<18&&c.Int("TimeSkip")!=0&&!dayEnded;n++){
                fuel=500000;
                var at=c.Num("PresentTime");
                var next=MathF.Min(MathF.Floor(at)+1,c.Num("TargetTime"));
                float rate=c.Num("TimeSpeed")/60f*(c.Int("Period")==3?.5f:1f);
                float step=Math.Clamp((next+.005f-at)/MathF.Max(.0001f,rate),.01f,60f);
                delta=step/MathF.Max(scale,.001f);
                Run("ClockScript","Update",c);
                FacilityTick();
                SchoolHudTick();
                AdvanceSchedule(step,c.Num("HourTime"));
            }
        }
        else throw new ArgumentException(command);
        bool finished=command is "Tick" or "B" or "A"&&c.Int("TimeSkip")==0;
        if(finished){
            scale=1f;
            root["CanMove"]=1;root["CanMoveTimer"]=0f;
            if(nav!=null)Advance(0);
        }
        return JsonSerializer.Serialize(new{
            selected=timetable.Int("Selected"),target=timetable.Int("TargetTime"),description=timetable.Child("TimeDisplay").Read("text"),
            current=c.Child("TimeLabel").Read("text")??c.Read("TimeText"),minute=c.Num("PresentTime"),
            period=c.Child("PeriodLabel").Read("text"),active=c.Int("TimeSkip")!=0,ended=dayEnded
        });
    }
}
public static partial class BrowserPlayer{
    [JSInvokable] public static string PassTime(string key)=>live!.PassTime(key);
}
