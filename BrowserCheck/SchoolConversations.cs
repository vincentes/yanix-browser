sealed partial class Player
{
    Slot? mondayCall,thursdayPlaza,calling;
    Slot mondayTour=>portal.Child("OsanaClubEvent");
    Slot mondayRoof=>mondayTour.Child("RooftopConversation");
    bool FirstModernWeek=>manager.Int("Week")==1&&manager.Int("Eighties")==0&&manager.Int("MissionMode")==0&&manager.Int("CustomMode")==0;

    void PrepareSchoolStories(){
        if(!FirstModernWeek)return;
        fuel=500000;
        var info=police.Child("EndOfDay").ArrayOf("LearnedRival1Info");
        for(int i=1;i<info.Length;i++)info[i]=Run("EventGlobals","get_OsanaEvent"+i,null);
        if(mondayCall!=null)Run("PhoneEventScript","Start",mondayCall);
        if(thursdayPlaza!=null)Run("EventManagerScript","Start",thursdayPlaza);
        Run("EventManagerScript","Start",mondayRoof);
    }

    static bool ConversationDue(Slot? item,float hour)=>
        item!=null&&item.Int("enabled")!=0&&(item.Int("EventOn")!=0||
        item.Int("EventCheck")!=0&&item.Int("CanHappen")!=0&&hour>=item.Num("StartTime"));

    bool CallDue(float hour)=>mondayCall!=null&&mondayCall.Int("enabled")!=0&&
        (mondayCall.Int("EventActive")!=0||mondayCall.Int("EventCheck")!=0&&hour>=mondayCall.Num("EventTime"));

    bool ConversationsDue(float hour)=>FirstModernWeek&&
        (CallDue(hour)||mondayTour.Int("enabled")!=0||ConversationDue(mondayRoof,hour)||ConversationDue(thursdayPlaza,hour));

    object? ConversationPhone(Resident p){
        if(p.Id!=11||mondayCall?.Int("EventActive")!=1||p.Script.Child("SmartPhone").Int("active")==0)return null;
        var t=p.Script.Child("SmartPhone").Child("transform");
        return new{at=Coords(t.Child("localPosition")),angles=Coords(t.Child("localEulerAngles"))};
    }

    void TickConversations(float dt){
        if(!FirstModernWeek)return;
        float hour=schoolClock.Num("HourTime");
        if(CallDue(hour)){
            calling=mondayCall!;
            if(calling.Read("VoiceClip") is Slot voice){
                var source=voice.Child("AudioSource");
                source["time"]=Math.Min(source.Num("time")+dt,calling.Num("CurrentClipLength"));
            }
            try{Run("PhoneEventScript","Update",calling);}
            finally{calling=null;}
        }
        if(mondayTour.Int("enabled")!=0){
            if(started.Add("OsanaClubEvent"))Run("OsanaClubEventScript","Start",mondayTour);
            if(mondayTour.Int("enabled")!=0)Run("OsanaClubEventScript","Update",mondayTour);
        }
        if(ConversationDue(mondayRoof,hour))Run("EventManagerScript","Update",mondayRoof);
        if(ConversationDue(thursdayPlaza,hour))Run("EventManagerScript","Update",thursdayPlaza!);
    }
}
