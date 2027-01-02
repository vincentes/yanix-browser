using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    // GameGlobals stores these three choices in global Profile__ keys.
    // The browser stores them in the shared settings slot, with the same
    // Profile_0_ prefix as OptionGlobals. No default is written on startup.
    static readonly string[] globalDisplayFlags={"CensorBlood","CensorPanties","BlurKillingAnims"};

    // These are the native, cross-profile checklist keys. Week and
    // school checkpoints must not roll them back or unlock them.
    const string ChecklistPrefix="Profile_0_Checklist_";
    HashSet<string>? checklistKeys;
    HashSet<string> ChecklistKeys=>checklistKeys??=module.GetType("TitleDemoChecklistScript").Methods
        .Single(m=>m.Name=="RememberChecklistProgress").Body.Instructions
        .Where(i=>i.OpCode.Code==Mono.Cecil.Cil.Code.Ldstr).Select(i=>(string)i.Operand).ToHashSet(StringComparer.Ordinal);

    static bool ValidSlot(int id)=>id is 1 or 2 or 3 or 11 or 12 or 13;
    // Slot 11 is the calendar's beginning-of-week save. Keep one immutable
    // snapshot under the current browser file, never read a path from the game.
    static string WeekKey(int id)=>"Profile_"+id+"_BrowserWeek_";
    string WeekSlotName()=>"Profile_"+preferences.Int("Profile")+"_Slot_11";
    bool HasWeek(string path){
        int id=preferences.Int("Profile");
        return ValidSlot(id)&&path=="/SaveFiles/"+WeekSlotName()+".yansave"&&preferences.ContainsKey(WeekKey(id)+"Week");
    }
    void WeekSave(string slot,bool load){
        int id=preferences.Int("Profile");
        if(!ValidSlot(id)||slot!=WeekSlotName())return;
        string prefix="Profile_"+id+"_",backup=WeekKey(id);
        string from=load?backup:prefix,to=load?prefix:backup;
        if(load&&!preferences.ContainsKey(backup+"Week"))return;
        var keys=preferences.Keys.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
        foreach(string k in keys)
            if(k.StartsWith(backup,StringComparison.Ordinal)!=load)preferences.Remove(k);
        foreach(string k in keys)
            if(k.StartsWith(backup,StringComparison.Ordinal)==load)preferences[to+k[from.Length..]]=preferences.Read(k);
    }
    public void Restore(string profiles)
    {
        using var doc=JsonDocument.Parse(profiles);
        foreach(var profile in doc.RootElement.EnumerateObject()){
            if(profile.Name=="custom"){RestoreCustom(profile.Value);continue;}
            if(!int.TryParse(profile.Name,out int id)||id!=0&&!ValidSlot(id))throw new InvalidDataException("Unknown profile");
            var prefix="Profile_"+id+"_";
            foreach(var pair in profile.Value.EnumerateObject()){
                if(!pair.Name.StartsWith(prefix,StringComparison.Ordinal)||pair.Value.ValueKind is not (JsonValueKind.Number or JsonValueKind.String))
                    throw new InvalidDataException("Invalid profile property");
                if(id==0&&pair.Name=="Profile_0_TotalPlaytime")preferences["TotalPlaytime"]=Decode(pair.Value);
                else if(id==0&&pair.Name.StartsWith(ChecklistPrefix,StringComparison.Ordinal)){
                    string name=pair.Name[ChecklistPrefix.Length..];
                    if(!ChecklistKeys.Contains(name)||pair.Value.ValueKind!=JsonValueKind.Number||!pair.Value.TryGetInt32(out int progress)
                        ||progress<0||name!="HeadsHunted"&&progress>1)throw new InvalidDataException("Invalid checklist property");
                    preferences[name]=progress;
                }
                else if(id==0&&globalDisplayFlags.Contains(pair.Name[prefix.Length..])){
                    if(pair.Value.ValueKind!=JsonValueKind.Number||!pair.Value.TryGetInt32(out int flag)||flag is not (0 or 1))
                        throw new InvalidDataException("Invalid display flag");
                    preferences["Profile__"+pair.Name[prefix.Length..]]=flag;
                }
                else preferences[pair.Name]=Decode(pair.Value);
                if(id!=0)preferences["ProfileCreated_"+id]=1;
            }
        }
    }
    public string Played(int seconds){
        if(seconds is <0 or >300)throw new ArgumentOutOfRangeException(nameof(seconds));
        int elapsed=preferences.Int("TotalPlaytime")+seconds;
        preferences["TotalPlaytime"]=elapsed;
        if(scene=="NewTitleScene"&&items.TryGetValue("PlaytimeDisplayScript",out var label)){
            fuel=250000;
            Run("PlaytimeDisplayScript","UpdatePlaytimeDisplay",label);
        }
        return elapsed.ToString();
    }
    public string Options(){
        var keys=module.GetType("OptionGlobals").Properties.Select(p=>"Profile_0_"+p.Name).ToHashSet();
        var options=preferences.Where(k=>keys.Contains(k.Key)).ToDictionary(k=>k.Key,k=>k.Value);
        if(preferences.Int("TotalPlaytime")>0)options["Profile_0_TotalPlaytime"]=preferences.Int("TotalPlaytime");
        foreach(string flag in globalDisplayFlags)
            if(preferences.TryGetValue("Profile__"+flag,out var value))options["Profile_0_"+flag]=I(value);
        foreach(string name in ChecklistKeys)
            if(preferences.Int(name)>0)options[ChecklistPrefix+name]=preferences.Int(name);
        return JsonSerializer.Serialize(options);
    }
    public string Checkpoint(){
        var id=preferences.Int("Profile");
        if(!ValidSlot(id)||scene!="HomeScene"||preferences.Int("ProfileCreated_"+id)!=1)return "null";
        string prefix="Profile_"+id+"_";
        var fields=preferences.Where(k=>k.Key.StartsWith(prefix,StringComparison.Ordinal)).ToDictionary(k=>k.Key,k=>k.Value);
        return JsonSerializer.Serialize(new {id,values=fields});
    }
    object?[] FileCards(int prefix){
        var rows=new object?[3];
        var names=root.ArrayOf(prefix>0?"EightiesRivalNames":"RivalNames");
        for(int i=0;i<3;i++){
            int id=prefix+i+1;
            if(preferences.Int("ProfileCreated_"+id)!=1)continue;
            string prop="Profile_"+id+"_";
            int week=preferences.Int(prop+"Week");
            int d=preferences.Int(prop+"Weekday");
            rows[i]=new {id,week,day=((DayOfWeek)d).ToString(),night=preferences.Int(prop+"Night")!=0,
                rep=preferences.Num(prop+"Reputation"), friends=preferences.Int(prop+"Friends"),
                kills=preferences.Int(prop+"Kills"), alerts=preferences.Int(prop+"Alerts"),
                mood=(int)Math.Round(100f*preferences.Num(prop+"SchoolAtmosphere")),
                club=module.GetType("ClubType").Fields.FirstOrDefault(field=>field.HasConstant&&I(field.Constant)==preferences.Int(prop+"Club"))?.Name??"None",
                money=preferences.Num(prop+"Money"),rival=week<names.Length&&week>0?names[week]:null};
        }
        return rows;
    }
}
public static partial class BrowserPlayer{
    [JSInvokable] public static string Played(int seconds)=>live!.Played(seconds);
    [JSInvokable] public static string Options()=>live!.Options();
    [JSInvokable] public static string Checkpoint()=>live!.Checkpoint();
    [JSInvokable] public static string OpenSaved(byte[] bytes,string json,string start,string profiles)=>OpenGame(bytes,json,start,profiles);
}
