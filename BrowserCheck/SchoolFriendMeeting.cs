using System.Text.Json;

sealed partial class Player
{
    Slot? friendMeeting=>manager.Read("MorningFriendMeeting") as Slot;
    bool FriendMeetingDue(float hour)=>!MorningDue&&friendMeeting is { } item&&item.Int("enabled")!=0&&
        (hour<8||item.Int("Phase")>0);

    static Slot? FriendSpeaker(Slot meeting){
        var speakers=meeting.ArrayOf("Speaker");
        int index=Math.Max(0,meeting.Int("SpeechPhase")-1);
        return index<speakers.Length?meeting.Read(I(speakers[index])==1?"Rival":"Friend") as Slot:null;
    }

    void PrepareFriendMeeting(JsonElement assets){
        manager.Remove("MorningFriendMeeting");
        bool present=FirstModernWeek&&manager.ArrayOf("Students")[10]!=null&&manager.ArrayOf("Students")[11]!=null;
        foreach(var pair in assets.GetProperty("transforms").EnumerateObject()){
            var item=Node(0,long.Parse(pair.Name));
            var go=item.Child("gameObject");
            if(go.Read("OsanaMorningFriendEventScript")!=item||go.Int("active")==0)continue;
            if(!present){item["enabled"]=0;continue;}
            item["Yandere"]=root;
            item["StudentManager"]=manager;
            Run("OsanaMorningFriendEventScript","Start",item);
            if(item.Int("enabled")!=0)manager["MorningFriendMeeting"]=item;
        }
    }
}
