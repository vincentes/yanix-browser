using Microsoft.JSInterop;
using System.Text.Json;

sealed partial class Player
{
    // The camera asks for a fresh snapshot on activation and while the
    // ability is held. No student state is cached across a scene load.
    public string SchoolVision(bool requested,bool gaze){
        if(scene!="SchoolScene")return "null";
        bool active=requested&&root.Int("CanMove")!=0&&root.Int("Chased")==0&&
            root.Int("Aiming")==0&&root.Int("Noticed")==0&&liveAttack==null;
        root["YandereVision"]=I(active);
        bool missionMode=manager.Int("MissionMode")!=0;
        bool ready=manager.Int("Eighties")!=0||missionMode||root.Child("Inventory").Int("SenpaiShots")>0;
        bool free=Equipped==null&&root.Read("PickUp")==null&&root.Int("Carrying")==0&&root.Int("Dragging")==0;
        root["SenpaiGazing"]=I(active&&gaze&&ready&&free);
        if(!active)return "null";

        int rival=missionMode||manager.Int("RivalEliminated")!=0?0:manager.Int("RivalID");
        var photos=manager.Read("StudentPhotographed") as object?[]??[];
        var targets=new HashSet<int>();
        if(missionMode){
            if(mission.Int("MultiMission")!=0)targets.UnionWith(mission.ArrayOf("Target").Skip(1).Select(I));
            else targets.Add(mission.Int("TargetID"));
        }
        var colors=new Dictionary<int,int>();
        var roster=manager.ArrayOf("Students");
        for(int i=1;i<roster.Length;i++){
            if(roster[i] is not Slot s)continue;
            // StudentScript.Start and its later outline refreshes distinguish
            // photographed students and friends from unknown bystanders.
            if(s.Int("DeathType")!=0)colors[i]=0xff8000;
            else if(targets.Contains(i)||s.Int("MissionModeTarget")!=0||i==rival)colors[i]=0xff0000;
            else if(i==1&&!missionMode)colors[i]=0xff00ff;
            else if(s.Int("Grudge")!=0)colors[i]=0xffff00;
            else if(s.Int("Friend")!=0||i<photos.Length&&I(photos[i])!=0)colors[i]=0x00ff00;
        }
        var budget=fuel;
        try{
            fuel=750000;
            Run("YandereScript","UpdateConcealedWeaponStatus",root);
            Run("YandereScript","UpdateConcealedItemStatus",root);
        }finally{fuel=budget;}
        bool stashWeapon=root.Child("ConcealedWeaponLabel").Num("alpha")==1;
        bool stashItem=root.Child("ConcealedItemLabel").Num("alpha")==1;
        var weaponHint=root.Child("ConcealedWeaponLabel").Read("text");
        var itemHint=root.Child("ConcealedItemLabel").Read("text");
        var evidence=props.Values.Where(p=>p.Type=="WeaponScript"&&p.Script.Int("Evidence")!=0).Select(p=>p.Key);
        return JsonSerializer.Serialize(new{ready,free,rival,stashWeapon,stashItem,weaponHint,itemHint,tag=manager.Int("TagStudentID"),colors,evidence,
            gaze=root.Int("SenpaiGazing")!=0});
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable]public static string SchoolVision(bool requested,bool gaze)=>live!.SchoolVision(requested,gaze);
}
