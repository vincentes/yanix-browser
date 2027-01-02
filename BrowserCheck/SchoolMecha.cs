using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    sealed record MechaSite(int Id,int Tid,Slot Script,Vector3 Origin,float Yaw,Vector3 Target,string Label,float Range);
    readonly Dictionary<int,MechaSite> mechaKeys=[];
    MechaSite? mechLock,mechTarp,mechRide;
    Slot? mechConsole;
    JsonElement mechData;
    bool Riding=>mechRide!=null&&root.Int("Riding")!=0;
    bool MechaOn=>mechConsole!=null&&mechConsole.Child("debug").Child("Keys").Int("active")!=0;
    Slot Vehicle=>mechRide!.Script;

    void PrepareMecha(bool restoring){
        mechLock=mechTarp=mechRide=null;
        mechConsole=null;
        mechaKeys.Clear();
        if(!restoring)mechaWalls=[];
        if(manager.Int("Eighties")!=0||manager.Int("MissionMode")!=0||
           !SchoolData.TryGetProperty("handling",out var handling)||!handling.TryGetProperty("mecha",out mechData))return;
        foreach(var flag in new[]{"AlphabetMode","LoveSick","KokonaTutorial","EightiesTutorial"})
            if(Truth(Run("GameGlobals","get_"+flag,null)))return;
        foreach(var flag in new[]{"KnifeOnly","NoAlerts","NoBag","NoFriends","NoGaming","NoInfo","NoLaugh","RivalsOnly"})
            if(Truth(Run("ChallengeGlobals","get_"+flag,null)))return;
        var console=Node(0,mechData.GetProperty("console").GetInt32());
        mechConsole=console;
        var debug=console.Child("debug");
        debug["gameObject"]=debug.Child("m_GameObject");
        // ConsoleLogScript owns the code and index. No debug command or unrelated unlock is exposed.
        bool first=!restoring||debug.Int("MechaReady")==0;
        if(first){
            debug["MechaReady"]=1;
            debug.Child("Keys")["active"]=0;
        }
        MechaSite Read(JsonElement desc,bool enabled){
            int id=desc.GetProperty("id").GetInt32(),tid=desc.GetProperty("tid").GetInt32();
            var s=Node(0,id);var tr=Node(0,tid);
            var pose=desc.GetProperty("at");
            var origin=SoundVector(pose);float angle=pose[3].GetSingle();
            var target=desc.TryGetProperty("target",out var point)?SoundVector(point):origin;
            if(first){
                var go=s.Child("m_GameObject");
                s["gameObject"]=tr["gameObject"]=go;
                s["transform"]=go["transform"]=tr["transform"]=tr;
                tr["position"]=Values(origin);tr["rotation"]=Rotation(angle);
                go["active"]=1;
                var prompt=PreparePrompt(s.Child("Prompt"));
                prompt["Yandere"]=root;prompt["transform"]=tr;
                prompt["enabled"]=s["enabled"]=I(enabled);
                prompt["InView"]=1;
            }
            return new(id,tid,s,origin,angle,target,desc.GetProperty("label").GetString()!,desc.GetProperty("distance").GetSingle());
        }
        foreach(var node in mechData.GetProperty("keys").EnumerateArray()){
            var site=Read(node,true);
            mechaKeys.Add(site.Id,site);
        }
        mechLock=Read(mechData.GetProperty("lock"),true);
        mechTarp=Read(mechData.GetProperty("tarp"),false);
        mechRide=Read(mechData.GetProperty("vehicle"),false);
        if(first){
            Vehicle.Child("StudentCrusher")["active"]=0;
            Vehicle["rounds"]=Array.Empty<object?>();
            foreach(var item in Vehicle.ArrayOf("Wheels").OfType<Slot>())item["rotation"]=Rotation(mechRide.Yaw);
            if(Truth(Run("GameGlobals","get_Debug",null))||debug.Int("Editor")!=0)RevealMechaKeys();
        }
        if(MechaOn){
            ShowMechaKeys();
            SyncMechaModel();
        }
    }

    void RevealMechaKeys(){
        if(mechConsole==null||MechaOn)return;
        // Retain the installed disqualification for this debug-only game route.
        police["Invalid"]=1;
        mechConsole.Child("debug").Child("Keys")["active"]=1;
        ShowMechaKeys();
        notification="Mysterious keys unlocked";
        campusRevision++;
    }
    void ShowMechaKeys(){
        foreach(var site in mechaKeys.Values)
            SetCampusProp(site.Tid,site.Origin,site.Yaw,site.Script.Child("gameObject").Int("destroyed")==0);
    }

    void CollectMechaActions(List<CampusAction> list){
        if(!MechaOn||Riding||root.Int("CanMove")==0)return;
        void Add(string key,MechaSite site,Vector3 at,string? label=null){
            if(site.Script.Child("Prompt").Int("enabled")==0||site.Script.Child("gameObject").Int("destroyed")!=0)return;
            list.Add(new(key,site.Id,0,at,label??site.Label,site.Range));
        }
        foreach(var site in mechaKeys.Values)Add("MechaKey",site,site.Target);
        int left=mechaKeys.Count-mechLock!.Script.Int("Unlocked");
        if(left>0){
            if(inventory.Int("MysteriousKeys")>0)Add("MechaUnlock",mechLock,mechLock.Target,$"{mechLock.Label} ({left} left)");
        }else if(mechTarp!.Script.Int("Unwrap")==0)Add("MechaTarp",mechTarp,mechTarp.Target);
        else if(root.Read("PickUp")==null&&Equipped==null)Add("MechaRide",mechRide!,At(Vehicle.Child("transform")));
    }
    bool UseMechaAction(CampusAction action){
        if(!MechaOn||Riding)return false;
        switch(action.Key){
            case "MechaKey":
                Press(mechaKeys[action.Site].Script,"CollectibleScript",0);
                ShowMechaKeys();
                notification="Mysterious keys: "+inventory.Int("MysteriousKeys");
                break;
            case "MechaUnlock":{
                var site=mechLock!;
                Press(site.Script,"ChainScript",0);
                int index=site.Script.Int("Unlocked")-1;
                if(index<0)return false;
                int tid=mechData.GetProperty("chains")[index].GetInt32();
                SetCampusProp(tid,mechRide!.Origin,mechRide.Yaw,false);
                break;
            }
            case "MechaTarp":
                Press(mechTarp!.Script,"TarpScript",0);
                break;
            case "MechaRide":{
                var actor=root.Child("transform");
                var mech=Vehicle.Child("transform");
                actor["position"]=mech.Read("position");
                actor["rotation"]=mech.Read("rotation");
                actor["localPosition"]=Vec(0,0,0);
                Vehicle["Speed"]=0f;
                InvokeMecha("",true);
                SyncMechaModel();
                return Riding;
            }
            default:return false;
        }
        return true;
    }

    public string MechaInput(string input){
        if(scene!="SchoolScene"||nav==null||mechConsole==null||dayEnded||campusLoss!=null)return "null";
        var before=(delta,scale,fuel,key,disposalAction);
        try{
            delta=0;scale=1;fuel=750000;key=input;disposalAction=true;
            notification=null;
            if(!MechaOn){
                if(input.Length!=1||!mechConsole.ArrayOf("code").Contains(input))return "null";
                Run("ConsoleLogScript","Update",mechConsole);
                if(!MechaOn)return "null";
            }else if(Riding&&input is "X" or "RB" or "LS" or "RS"){
                InvokeMecha(input,false);
                if(!Riding){Vehicle["Speed"]=0f;Vehicle["Fire"]=0;Vehicle["ShotsFired"]=0;Vehicle["Timer"]=0f;}
                SyncMechaModel();campusRevision++;
            }else return "null";
            return JsonSerializer.Serialize(new{ok=true,message=notification,frame=CampusActionFrame()});
        }finally{(delta,scale,fuel,key,disposalAction)=before;}
    }

    void InvokeMecha(string input,bool mount){
        var before=(delta,horizontal,vertical,dx,dz,key);
        try{
            delta=horizontal=vertical=0;key=input;
            if(mount){
                Press(Vehicle,"MechaScript",0);
                ((Slot)Vehicle.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=1f;
            }else Run("MechaScript","Update",Vehicle);
        }finally{(delta,horizontal,vertical,dx,dz,key)=before;}
    }

    string MoveMecha(float x,float y,float z,int count){
        var t=Vehicle.Child("transform");
        t["position"]=Vec(x,y,z);
        var facing=Angle(t);
        root["ToggleRun"]=0;
        for(int j=0;j<count;j++){
            BindMechaSpawnPoints();
            Run("MechaScript","Update",Vehicle);
            facing=Angle(t);
            Vehicle["roll"]=MathF.IEEERemainder(Vehicle.Num("roll")+MathF.Tau*Vehicle.Num("Speed")*delta,MathF.Tau);
        }
        root.Child("transform")["rotation"]=Rotation(facing);
        return JsonSerializer.Serialize(new object[]{dx,dz,facing,"f02_riding_00",.15f,0});
    }

    static Vector3 VehicleWorld(Vector3 at,float angle,Vector3 local)=>
        at+Vector3.Transform(local,Quaternion.CreateFromAxisAngle(Vector3.UnitY,angle));
    void BindMechaSpawnPoints(){
        var t=Vehicle.Child("transform");var at=At(t);float heading=Angle(t);
        int i=1;
        foreach(var v in mechData.GetProperty("offsets").EnumerateArray())
            ((Slot)Vehicle.ArrayOf("SpawnPoints")[i++]!)["position"]=Values(VehicleWorld(at,heading,SoundVector(v)));
    }

    void SyncMechaModel(){
        var t=Vehicle.Child("transform");
        var at=At(t);float angle=Angle(t);
        SetCampusProp(mechRide!.Tid,at,angle);
        int index=0;
        foreach(var wheel in mechData.GetProperty("wheels").EnumerateArray()){
            float heading=index++==0?Angle((Slot)Vehicle.ArrayOf("Wheels")[0]!):angle;
            SetCampusProp(wheel.GetProperty("tid").GetInt32(),VehicleWorld(at,angle,SoundVector(wheel.GetProperty("local"))),heading,true,Vehicle.Num("roll"));
        }
    }

    void StepMecha(float dt){
        if(!MechaOn)return;
        if(mechTarp!.Script.Int("Unwrap")!=0){
            var t=mechTarp.Script.Child("transform");
            SetCampusProp(mechTarp.Tid,mechTarp.Origin,mechTarp.Yaw,t.Child("localScale").Num("z")>.08f,t.Child("localEulerAngles").Num("x")*MathF.PI/180);
        }
        if(Riding){
            var t=Vehicle.Child("transform");
            t["position"]=root.Child("transform").Read("position");
            SyncMechaModel();
            TickMechaContacts();
        }
        TickMechaRounds(dt);
    }

    object? MechaView(){
        if(!MechaOn)return null;
        var t=Vehicle.Child("transform");
        return new{riding=Riding,at=Coordinates(At(t)),yaw=Angle(t),speed=Vehicle.Num("Speed"),
            destructive=Vehicle.Read("ShellType")==Vehicle.Read("DestructiveShell"),keys=inventory.Int("MysteriousKeys"),
            shots=Vehicle.ArrayOf("rounds").OfType<Slot>().Select(r=>{
                var v=At(r.Child("transform"));
                return new float[]{v.X,v.Y,v.Z,r.Int("Destructive")};
            })};
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string MechaWalls(float[] boxes)=>live!.MechaWalls(boxes);
    [JSInvokable] public static string MechaInput(string key)=>live!.MechaInput(key);
}
