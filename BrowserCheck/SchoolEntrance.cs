using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    Slot? GateMorning=>manager.Read("MorningMeeting") as Slot;
    Slot? GateAfter=>manager.Read("LeavingMeeting") as Slot;
    bool ExitDue(float hour)=>hour>=17.2f&&GateAfter?.Int("enabled")==1;
    bool MorningDue=>GateMorning?.Int("enabled")==1;

    void PrepareEntrance(JsonElement assets){
        manager.Remove("MorningMeeting");
        manager.Remove("LeavingMeeting");
        int week=manager.Int("Week");
        if(week is not (1 or 2)||manager.Int("Eighties")!=0||manager.Int("MissionMode")!=0||manager.Int("CustomMode")!=0)return;
        fuel=500000;
        int day=I(Run("DateGlobals","get_Weekday",null));
        // Friday of Week 2 activates the cake object through its own sequence.
        if(week==2&&day==5)return;
        foreach(var pair in assets.GetProperty("transforms").EnumerateObject()){
            var item=Node(0,long.Parse(pair.Name));
            if(item.Int("EventDay")!=day||item.Int("RivalID")!=10+week)continue;
            var go=item.Child("gameObject");
            if(go.Int("active")==0)continue;
            if(week==1&&go.Read("RivalAfterClassEventManagerScript")==item){
                item["Yandere"]=root;
                item["StudentManager"]=manager;
                Run("RivalAfterClassEventManagerScript","Start",item);
                manager["LeavingMeeting"]=item;
            }
            if(go.Read("RivalMorningEventManagerScript")==item){
                item["Yandere"]=root;
                item["StudentManager"]=manager;
                foreach(var spot in item.ArrayOf("Location").OfType<Slot>())
                    spot["eulerAngles"]=Vec(0,Angle(spot)*180/MathF.PI,0);
                Run("RivalMorningEventManagerScript","Start",item);
                if(manager.ArrayOf("Students")[10+week]==null)item["enabled"]=0;
                manager["MorningMeeting"]=item;
            }
        }
    }

    void MorningFrame(Slot meeting,float dt){
        bool before=meeting.Int("Phase")==0;
        TickVoice("RivalMorningEventManagerScript",meeting,dt);
        if(!before||meeting.Int("Phase")==0)return;
        // The morning controller places the characters directly at the
        // gate. Keep the pathfinder suspended until their conversation ends.
        foreach(string name in new[]{"Senpai","Rival","Friend"}){
            if(meeting.Read(name) is not Slot actor||!people.TryGetValue(actor.Int("StudentID"),out var p))continue;
            PlaceAtEntrance(p);
        }
    }

    static void PlaceAtEntrance(Resident p){
        var actor=p.Script;
        var t=p.Transform;
        p.Position=At(t);
        p.Yaw=t.Child("eulerAngles").Num("y")*MathF.PI/180;
        t["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
        t["rotation"]=Rotation(p.Yaw);
        actor["EntrancePose"]=1;
        actor["EventRouting"]=1;
        p.Pose=20;
    }

    bool HeldAtEntrance(Resident p){
        var actor=p.Script;
        if(actor.Int("EntrancePose")==0)return false;
        // On an interruption Raibaru stays InEvent while walking to the
        // next conversation. Only the original gate pose is stationary.
        if(actor.Int("InEvent")==0||!MorningDue&&manager.Int("Eighties")==0){
            actor["EntrancePose"]=0;
            return false;
        }
        p.Position=At(p.Transform);
        p.Yaw=Angle(p.Transform);
        p.Pose=20;
        return true;
    }
}
