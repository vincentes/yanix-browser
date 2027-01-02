using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    const string PillowMotion="f02_smotherA_00",FreezerMotion="f02_freezerMurder_A",
        ExhibitMotion="f02_pushIntoIronMaiden_00_A";
    readonly Dictionary<int,Prop> actionStations=[];
    readonly Dictionary<int,int[]> stationPanels=[];

    void ResetStationActions(){
        actionStations.Clear();
        stationPanels.Clear();
        if(!SchoolData.TryGetProperty("handling",out var spec)||!spec.TryGetProperty("interactions",out var table))return;
        var rooms=data.GetProperty("locations").GetProperty("SchoolScene");
        foreach(var row in table.EnumerateObject()){
            int id=int.Parse(row.Name);
            var place=rooms.GetProperty(row.Name);
            if(!place.GetProperty("active").GetBoolean())continue;
            var meta=row.Value;
            Prop station;
            if(ironMaidens.TryGetValue(id,out var iron))station=iron;
            else if(freezers.TryGetValue(id,out var freezer))station=freezer;
            else if(place.GetProperty("type").GetString()=="PillowScript"){
                var script=Node(0,id);
                long tid=place.GetProperty("tid").GetInt64();
                var t=Node(0,tid);
                script["transform"]=t;
                t["transform"]=t;
                t["position"]=Values(SoundVector(meta.GetProperty("at")));
                t["rotation"]=Rotation(meta.GetProperty("at")[3].GetSingle());
                script["StudentManager"]=manager;script["Yandere"]=root;
                script["enabled"]=1;
                PreparePrompt(script.Child("Prompt"))["Yandere"]=root;
                station=new(id,"PillowScript","Infirmary bed",tid,script);
            }else continue;
            foreach(var key in new[]{"YandereSpot","VictimSpot"}){
                if(!meta.TryGetProperty(key,out var point))continue;
                var marker=station.Script.Child(key);
                marker["position"]=Values(SoundVector(point));
                marker["rotation"]=Rotation(point[3].GetSingle());
            }
            int[] panels=meta.GetProperty("panels").EnumerateArray().Select(p=>p.GetInt32()).ToArray();
            if(station.Type=="FreezerKillScript"){
                var panel=spec.GetProperty("fixtures").GetProperty(panels[0].ToString());
                station.Script.Child("Door")["localPosition"]=Values(SoundVector(panel.GetProperty("position")));
            }
            if(station.Type=="IronMaidenScript"){
                for(int i=0;i<panels.Length;i++){
                    var panel=spec.GetProperty("fixtures").GetProperty(panels[i].ToString());
                    ((Slot)station.Script.ArrayOf("Door")[i]!)["localPosition"]=Values(SoundVector(panel.GetProperty("position")));
                }
            }
            actionStations[id]=station;
            stationPanels[id]=panels;
        }
        root.Child("CharacterAnimation").Child(PillowMotion)["length"]=12.5f;
    }
    static bool StationReady(Resident p)=>p.Id>1&&!p.Finished&&p.Script.Int("Teacher")==0&&
        p.Script.Int("Dying")==0&&p.Script.Int("DeathType")==0&&p.Script.Int("Hunted")==0&&
        p.Script.Int("WaterAway")==0&&p.Script.Int("Attacked")==0&&p.Script.Int("Removed")==0&&
        p.Script.Int("IndirectMotion")==0&&p.Script.Int("DeviceMotion")==0&&p.Script.Int("ContextMotion")==0;
    static bool AtRest(Resident p)=>p.Arrived&&(p.Script.Int("Sleepy")!=0||p.Script.Int("Sedated")!=0||
        p.Current.Action is "Relax" or "Sleep");
    void CollectStationActions(List<CampusAction> options){
        if(root.Int("CanMove")==0||root.Int("Attacking")!=0||HeldStudent!=null||
            root.Int("Chased")!=0||root.Int("Chasers")!=0)return;
        var here=At(root.Child("transform"));
        foreach(var entry in actionStations.Values){
            var s=entry.Script;
            if(s.Int("StationActor")!=0||s.Int("Open")!=0||s.Int("ShovePhase")!=0)continue;
            var spot=At(s.Child("transform"));
            if(entry.Type=="PillowScript"){
                if(s.Int("enabled")==0)continue;
                var resting=order.FirstOrDefault(p=>AtRest(p)&&StationReady(p)&&Vector3.DistanceSquared(p.Position,spot)<1);
                if(resting!=null)options.Add(new("Pillow",entry.Key,resting.Id,spot,"Smother "+resting.Script.Read("Name"),1f,1));
                continue;
            }
            bool iron=entry.Type=="IronMaidenScript";
            if(s.Int("Shut")!=0){
                options.Add(new(iron?"OpenExhibit":"OpenFreezer",entry.Key,0,spot,iron?"Open doors":"Open freezer",2f));
                continue;
            }
            if(iron&&s.Int("Bloody")!=0&&root.Int("Mopping")==0&&root.Read("Mop") is Slot mop&&
                root.Read("PickUp") is Slot held&&held.Read("Mop")==mop&&mop.Int("Bleached")!=0&&mop.Num("Bloodiness")==0)
                options.Add(new("CleanExhibit",entry.Key,0,spot,"Clean exhibit",2f));
            if(root.Child("Class").Int("PhysicalGrade")+root.Child("Class").Int("PhysicalBonus")<=0)continue;
            if(Vector3.DistanceSquared(here,spot)>16)continue;
            // Both controllers choose the first live student in roster order.
            // A second person stepping closer must not change a held target.
            var partner=order.Where(p=>StationReady(p)&&Vector3.DistanceSquared(p.Position,here)<1).MinBy(p=>p.Id);
            if(partner!=null)
                options.Add(new(iron?"Exhibit":"Freezer",entry.Key,partner.Id,spot,
                    (iron?"Push into iron maiden":"Push into freezer"),2f,1));
        }
    }

    bool UseStationAction(CampusAction action){
        if(!actionStations.TryGetValue(action.Site,out var station))return false;
        var s=station.Script;
        bool iron=station.Type=="IronMaidenScript";
        if(action.Key is "OpenExhibit" or "OpenFreezer" or "CleanExhibit"){
            var body=s.Read("Corpse") as Slot;
            if(action.Key=="CleanExhibit"){
                Press(s,station.Type,0);
                // PromptScript normally refills this circle on release. Leaving
                // it empty restarts FadeOut on every tick of FadeIn.
                ((Slot)s.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=1f;
                return CleaningExhibit(s);
            }
            Press(s,station.Type,2);
            if(body!=null&&s.Read("Corpse")==null&&people.TryGetValue(body.Int("StudentID"),out var released)){
                // SpitCorpseOut detaches the mesh. The original engine's
                // activation callbacks also release the hidden-body count.
                if(body.Int("Hidden")!=0){
                    body["Hidden"]=0;
                    police["HiddenCorpses"]=Math.Max(0,police.Int("HiddenCorpses")-1);
                }
                released.Position=At(released.Transform);
                released.Yaw=Angle(released.Transform);
            }
            return true;
        }
        var p=people[action.Target];
        EnsureStudentTrapFields(p.Script);
        if(action.Key=="Pillow"){
            s["Student"]=p.Script;
            s["Timer"]=0f;
            s["Display"]=1;
            s.Child("Prompt").Child("gameObject")["active"]=1;
            Press(s,station.Type,2);
            if(s.Int("Phase")!=1)return false;
        }else{
            s["KilledRival"]=0;
            Press(s,station.Type,2);
            if(s.Int("ShovePhase")!=1||s.Read("Victim")!=p.Script)return false;
            if(iron)root.Child("CharacterAnimation").Child(ExhibitMotion)["time"]=0f;
        }
        s["StationTime"]=0f;
        s["StationActor"]=p.Id;
        p.Script["ContextMotion"]=1;
        p.Pose=20;
        SetCampusPose(root.Read("IdleAnim") as string??"f02_idleShort_00",0);
        return true;
    }

    bool CleaningExhibit(Slot station){
        if(station.Int("FadeIn")==0&&station.Int("FadeOut")==0)return false;
        root["CanMove"]=0;
        SetCampusPose((string?)root.Read("IdleAnim")??"f02_idleShort_00",0,station.Child("CleanUpDarkness").Num("alpha"));
        return true;
    }
    void RestoreStationActions(){
        foreach(var entry in actionStations.Values){
            var s=entry.Script;
            if(entry.Type=="IronMaidenScript"&&CleaningExhibit(s))continue;
            if(s.Int("StationActor")<=0)continue;
            // ExitPhone grants control while loading. The freezer has a
            // separate final phase where the player is already free to walk.
            if(entry.Type!="FreezerKillScript"||s.Int("ShovePhase")!=3)root["CanMove"]=0;
            StationStep(entry,0);
        }
    }
    void StepStationActions(float dt){
        foreach(var entry in actionStations.Values){
            var s=entry.Script;
            if(entry.Type=="IronMaidenScript"&&CleaningExhibit(s))continue;
            if(s.Int("StationActor")>0)StationStep(entry,dt);
            else if(s.Int("Open")!=0||s.Int("StationOpening")!=0)StationDoors(entry);
        }
    }
    void StationDoors(Prop entry){
        var s=entry.Script;
        s["StationOpening"]=s.Int("Open");
        var panels=stationPanels[entry.Key];
        if(entry.Type=="FreezerKillScript")
            SetCampusProp(panels[0],AtLocal(s.Child("Door")),0);
        if(entry.Type!="IronMaidenScript")return;
        for(int i=0;i<panels.Length;i++){
            var door=(Slot)s.ArrayOf("Door")[i]!;
            float radians=Convert.ToSingle(s.ArrayOf("Rotation")[i])*MathF.PI/180;
            SetCampusProp(panels[i],AtLocal(door),(i==0?6.5f:-6.5f)*MathF.PI/180,true,0,radians);
        }
        static Vector3 AtLocal(Slot door)=>Pos(door.Child("localPosition"));
    }
    void StationStep(Prop entry,float dt){
        var s=entry.Script;
        if(!people.TryGetValue(s.Int("StationActor"),out var p))return;
        var a=p.Script;
        var marker=s.Child("YandereSpot");
        bool bed=entry.Type=="PillowScript",iron=entry.Type=="IronMaidenScript";
        string clip=bed?PillowMotion:iron?ExhibitMotion:FreezerMotion;
        var anim=root.Child("CharacterAnimation").Child(clip);
        if(bed&&dt>0){
            if(s.Int("Phase")==2)anim["time"]=s.Num("StationTime")+dt;
            Run(entry.Type,"Update",s);
            if(s.Int("enabled")==0&&a.Int("DeathType")==0){
                // The controller cancels the interaction if a chase starts.
                root["CanMove"]=a["enabled"]=1;
                a.Child("MyController")["enabled"]=1;
                a["ContextMotion"]=s["StationActor"]=root["MurderousActionTimer"]=0;
                a.Child("transform")["parent"]=null;
                SetCampusPose(null,0);
                return;
            }
        }
        var phase=s.Int(bed?"Phase":"ShovePhase");
        if(!bed)StationDoors(entry);
        float time=s.Num("StationTime");
        if(phase>=2)time+=dt;
        s["StationTime"]=time;
        float along=Math.Clamp(s.Num(bed?"Timer":"ShoveTimer"),0,1);
        bool playerLocked=bed||iron||phase is 1 or 2;
        if(playerLocked&&phase>0&&root.Int("CanMove")==0){
            var t=root.Child("transform");
            t["position"]=Values(phase==1?Vector3.Lerp(At(t),At(marker),along):At(marker));
            t["rotation"]=marker["rotation"];
            SetCampusPose(phase==1?(root.Read("IdleAnim") as string??"f02_idleShort_00"):clip,time);
        }
        if(phase>0&&!p.Finished){
            var destination=At(bed?s.Child("transform"):s.Child("VictimSpot"));
            p.Position=phase==1?Vector3.Lerp(p.Position,destination,along):destination;
            p.Yaw=Angle(marker);
            p.Transform["position"]=Values(p.Position);
            p.Transform["rotation"]=Rotation(p.Yaw);
            p.Pose=20;
            if(phase>=2){
                var playback=a.Child("CharacterAnimation");
                bool male=a.Int("Male")!=0;
                string response=bed?(male?"smotherB_00":"f02_smotherB_00"):
                    iron?(male?"pushIntoIronMaiden_01_B":"f02_pushIntoIronMaiden_00_B"):
                         (male?"freezerMurder_B":"f02_freezerMurder_B");
                playback["clip"]=response;
                playback.Child(response)["time"]=time;
            }
        }
        int type=a.Int("DeathType");
        if(type==0)return;
        if(!p.Finished){
            if(iron)p.Position=At(s.Child("transform"));
            FinishCampusIncident(p.Id,type,fallMotion:a.Child("CharacterAnimation").Read("clip") as string);
        }
        if(iron&&root.Int("CanMove")==0)return;
        if(iron)s["ShovePhase"]=0;
        s["StationActor"]=0;
        s["StationTime"]=0f;
        if(playerLocked)SetCampusPose(null,0);
    }
}
