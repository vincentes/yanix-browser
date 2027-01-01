sealed partial class Player
{
    Slot wednesdayPhoto=>items["OsanaWednesdayLunchEventScript"];
    Slot fridayPlaylist=>items["OsanaFridayBeforeClassEvent1Script"];
    Slot fridayChat=>items["OsanaFridayBeforeClassEvent2Script"];
    Slot fridayLunch=>items["OsanaFridayLunchEventScript"];

    bool PhotoDue=>FirstModernWeek&&wednesdayPhoto.Int("enabled")!=0&&
        (schoolClock.Int("Period") is 3 or 6||wednesdayPhoto.Int("Phase")>0);
    bool FridayMorningDue(float hour)=>FirstModernWeek&&
        (fridayChat.Int("enabled")!=0&&(hour<8||fridayChat.Int("Phase")>0)||
         fridayPlaylist.Int("enabled")!=0&&(hour<8||fridayPlaylist.Int("Phase")>0));
    bool FridayLunchDue(float hour)=>FirstModernWeek&&fridayLunch.Int("enabled")!=0&&
        (hour>=13&&schoolClock.Int("Period")==3||fridayLunch.Int("Phase")>0);
    bool RivalStoryDue(float hour)=>PhotoDue||PoolDue||FridayMorningDue(hour)||FridayLunchDue(hour)||FriendMeetingDue(hour);

    Slot? RivalObserver=>friendMeeting is { } meeting&&meeting.Int("enabled")==1&&meeting.Int("Phase")>0?meeting:
        FirstModernWeek&&fridayChat.Int("enabled")!=0&&fridayChat.Int("Phase")>=4?fridayChat:
        FirstModernWeek&&fridayLunch.Int("enabled")!=0&&fridayLunch.Child("Spy").Child("Prompt").Int("enabled")!=0?fridayLunch:null;

    void TickRivalStory(float hour,float dt){
        if(FriendMeetingDue(hour))TickVoice("OsanaMorningFriendEventScript",friendMeeting!,dt);
        if(PoolDue)TickPool(dt);
        if(PhotoDue)TickVoice("OsanaWednesdayLunchEventScript",wednesdayPhoto,dt);
        if(FridayMorningDue(hour)){
            if(fridayChat.Int("enabled")!=0){
                if(people.TryGetValue(fridayChat.Int("GanguroID"),out var guest))EventParticipant(guest,dt);
                TickVoice("OsanaFridayBeforeClassEvent2Script",fridayChat,dt);
            }
            if(fridayPlaylist.Int("enabled")!=0)
                TickVoice("OsanaFridayBeforeClassEvent1Script",fridayPlaylist,dt);
        }
        if(FridayLunchDue(hour))TickVoice("OsanaFridayLunchEventScript",fridayLunch,dt);
    }

    object? RivalPhone(Resident p){
        if(p.Id==12&&p.Current.Action=="BakeSale"&&p.Script.Child("SmartPhone").Int("active")!=0){
            var phone=p.Script.Child("SmartPhone").Child("transform");
            return new{at=Coords(phone.Child("localPosition")),angles=Coords(phone.Child("localEulerAngles"))};
        }
        if(!FirstModernWeek||p.Id is not (1 or 11))return null;
        bool lunch=fridayLunch.Int("enabled")!=0&&fridayLunch.Int("Phase")>0;
        if(!lunch&&(!PhotoDue||wednesdayPhoto.Int("Phase")==0))return null;
        var rival=(lunch?fridayLunch:wednesdayPhoto).Child("Rival");
        int holder=lunch&&fridayLunch.Int("Return")!=0?1:11;
        if(p.Id!=holder||rival.Child("SmartPhone").Int("active")==0)return null;
        return new{original=true};
    }
}
