using System.Text.Json;
using Microsoft.JSInterop;
using Mono.Cecil;

sealed partial class Player
{
    // The editor writes three files in a row. Expose exactly those tables and
    // publish them together, after the last write has completed. No filesystem
    // API is attached to a game path.
    static readonly string[] CustomTables=["Custom.json","CustomTopics.json","Misc.json"];
    readonly Dictionary<string,string> customContent=new();
    readonly Dictionary<string,string> stagedCustom=new();
    int customVersion;
    void StartStatistics(Slot stats){
        fuel=1500000;
        if(Truth(Run("GameGlobals","get_CustomMode",null))){
            var table=stats.Child("JSON");
            if(table.Read("students") is not object?[])Run("JsonScript","Start",table);
        }
        Run("EightiesStatsScript","Start",stats);
    }
    void PreviewCustom(Slot state){
        if(root.Int("Initializing")!=0)return;
        var stage=root.Child("CharacterParent");
        state["turntable"]=Basis(stage);
        var id=root.Int("Selected");
        if(id is <0 or >97||root.Child("JSON").ArrayOf("students")[id] is not Slot person)return;
        bool male=id!=0&&person.Int("gender")==1;
        string key=id==0?"Protagonist":male?"StudentKun":"StudentChan";
        if(root.Child(key).Int("active")==0)return;
        var look=root.Child(id==0?"Yandere":key+"Cosmetic");
        string clip=look.Child("CharacterAnimation").Read("clip") as string??"";
        var idles=root.ArrayOf(male?"MaleIdles":"FemaleIdles");
        var misc=root.Child("JSON").Child("misc");
        state["student"]=CustomAppearance(person,id,root,misc,clip,idles);
    }
    static int AppearanceOption(Slot obj,string field,int id)=>obj.Read(field) is object?[] list&&id<list.Length?I(list[id]):0;
    static object CustomAppearance(Slot person,int id,Slot options,Slot misc,string clip="",object?[]? idles=null){
        bool male=id!=0&&person.Int("gender")==1;
        string role=id==0?"protagonist":male?"male":"female";
        int option(string field)=>AppearanceOption(options,field,id);
        int number(string field)=>int.TryParse(person.Read(field)?.ToString(),out int n)?n:0;
        int[] rgb(string key)=>new[]{"R","G","B"}.Select(k=>person.Int(key+k)).ToArray();
        return new {
            id,role,clip,animation=option("AnimSet"),
            idle=idles?.Length>0?idles[Math.Clamp(option("AnimSet"),0,idles.Length-1)]:null,
            hair=number("hairstyle"),extra=number("accessory"),glasses=id==0&&options==misc?misc.Int("PlayerEyewear"):option("EyeWear"),
            color=person.Read("color"),hairColor=rgb("hair"),
            eyes=person.Read("eyes"),eyeColor=rgb("eye"),
            skin=option("SkinColor"),invert=AppearanceOption(misc,"InvertHairs",id)==1,
            club=person.Int("club"),uniform=options.Int(male?"MaleUniform":"FemaleUniform"),
            title=person.Read("name")
        };
    }
    Slot? customLead;
    object? CustomLead(){
        if(!Truth(Run("GameGlobals","get_CustomMode",null)))return null;
        // Street has no JsonScript. Reuse the same active roster there.
        var table=scene=="SchoolScene"?manager.Child("JSON"):scene=="HomeScene"?resident.Child("JSON"):null;
        if(table?.Read("students") is object?[])customLead=new Slot{{"students",table["students"]},{"misc",table.Read("misc")}};
        if(customLead==null){
            var students=(object?[])Decode(JsonSerializer.Deserialize<JsonElement>(ReadCustom("/JSON/Custom.json")))!;
            var person=(Slot)students[0]!;
            foreach(string field in StudentProperties)
                if(person.Remove(field,out var value))person[StudentField(field)]=value;
            customLead=new Slot{{"students",students},{"misc",Decode(JsonSerializer.Deserialize<JsonElement>(ReadCustom("/JSON/Misc.json")))}};
        }
        var misc=customLead.Child("misc");
        return CustomAppearance((Slot)customLead.ArrayOf("students")[0]!,0,misc,misc);
    }
    object? CustomStudent(int id){
        if(manager.Int("CustomMode")==0)return null;
        var table=manager.Child("JSON");
        var misc=table.Child("misc");
        return CustomAppearance((Slot)table.ArrayOf("students")[id]!,id,misc,misc);
    }
    // UIInputOnGUI handles keyboard focus on desktop. When the browser
    // relinquishes the field, let the editor consume its label normally.
    public string CustomEdit(int student,int field,string text){
        if(script!="CustomModeScript"||root.Int("EditingStudent")==0||student!=root.Int("Selected")||
            field<0||field>2||root.Int("FadeOut")!=0)throw new InvalidOperationException("Editor field no longer active");
        var label=(Slot)root.ArrayOf("EditableLabels")[field]!;
        if(field==2){
            if(!int.TryParse(text,out int number))return JsonSerializer.Serialize(Snapshot());
            text=Math.Clamp(number,1,Math.Max(1,root.Int("HairstyleLimit")-1)).ToString();
        }else if(text.Length>4096)throw new ArgumentException("Text exceeds field limit");
        label["text"]=text;
        root["PlayerIsTyping"]=1;
        root["EditedLabel"]=label;
        Step("",1f/30f);
        return JsonSerializer.Serialize(Snapshot());
    }
    static bool CustomPath(string path)=>path is "/JSON/Custom.json" or "/JSON/CustomTopics.json" or "/JSON/Misc.json";
    void RestoreCustom(JsonElement values){
        foreach(string field in CustomTables){
            if(values.TryGetProperty(field,out var value))customContent[field]=value.GetRawText();
        }
    }
    string ReadCustom(string path){
        if(!CustomPath(path))throw new InvalidDataException("Unknown custom table");
        if(customContent.Count==0)RestoreCustom(data.GetProperty("custom"));
        return customContent[path[6..]];
    }
    void WriteCustom(string path,string text){
        if(!CustomPath(path)||text.Length>2000000)throw new InvalidDataException("Invalid custom table");
        if(path=="/JSON/Custom.json")stagedCustom.Clear();
        stagedCustom[path[6..]]=text;
        if(!CustomTables.All(stagedCustom.ContainsKey))return;
        foreach(string name in CustomTables)customContent[name]=stagedCustom[name];
        stagedCustom.Clear();
        customLead=null;
        customVersion++;
    }
    public string CustomBundle(){
        if(customContent.Count==0)RestoreCustom(data.GetProperty("custom"));
        return JsonSerializer.Serialize(customContent.ToDictionary(k=>k.Key,k=>JsonSerializer.Deserialize<JsonElement>(k.Value)));
    }
    static string StudentField(string key)=>key switch{
        "RealName"=>"realname","Class"=>"classID",_=>char.ToLowerInvariant(key[0])+key[1..]
    };
    static readonly string[] StudentProperties=("Name RealName Gender Class Seat Club Persona Crush BreastSize Strength Hairstyle Color Eyes EyeType "+
        "Stockings Accessory Info ScheduleBlocks Success HairR HairG HairB EyeR EyeG EyeB").Split(' ');
    static object? RecordForDisk(object? raw){
        if(raw is Slot obj){
            if(obj.Read("map") is Dictionary<object,object?> map)
                return map.ToDictionary(e=>e.Key.ToString()!,e=>e.Value);
            if(obj.ContainsKey("gender")||obj.ContainsKey("classID")){
                var student=new Slot();
                foreach(string key in StudentProperties){
                    var v=obj.Read(StudentField(key));
                    if(key=="Success")v=Truth(v);
                    student[key]=v;
                }
                return student;
            }
        }
        return raw;
    }
    static string CustomSerialize(object? obj){
        return JsonSerializer.Serialize(obj is object?[] rows?rows.Select(RecordForDisk).ToArray():RecordForDisk(obj));
    }
    object CustomDeserialize(MethodReference method,string text){
        var raw=Decode(JsonSerializer.Deserialize<JsonElement>(text));
        var dest=((GenericInstanceMethod)method).GenericArguments[0].Name;
        if(dest=="MiscJson")return raw!;
        if(dest=="StudentJson[]"){
            var records=(object?[])raw!;
            foreach(Slot student in records.OfType<Slot>()){
                foreach(string field in StudentProperties)
                    if(student.Remove(field,out var value))student[StudentField(field)]=value;
            }
            return records;
        }
        if(dest=="TopicJson[]"){
            // The game's TopicAdapter stores the ID and 26 numbered columns.
            // Keep the empty index zero when mapping these back to components.
            object?[] topics=new object?[101];
            foreach(Slot item in ((object?[])raw!).OfType<Slot>()){
                int index=item.Int("ID");
                if(index<1||index>100)throw new InvalidDataException("Invalid Custom Mode topic index");
                topics[index]=new Slot{{"topics",Enumerable.Range(0,26).Select(i=>(object?)item.Int(i.ToString())).ToArray()}};
            }
            return topics;
        }
        throw new InvalidDataException("Unknown custom type "+dest);
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable]public static string CustomEdit(int id,int field,string text)=>live!.CustomEdit(id,field,text);
    [JSInvokable]public static string CustomBundle()=>live!.CustomBundle();
}
