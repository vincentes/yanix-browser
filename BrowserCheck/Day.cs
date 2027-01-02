using Microsoft.JSInterop;
using System.Text.Json;

sealed partial class Player
{
    bool inConfession;
    Slot police => items["PoliceScript"];
    Slot endOfDay => items["EndOfDayScript"];
    bool Night=>Truth(Run("HomeGlobals","get_Night",null));

    string SettleTransition(){
        key="";
        if(requested!=""&&data.GetProperty("data").TryGetProperty(requested,out _))Load(requested);
        return JsonSerializer.Serialize(Snapshot());
    }

    string EvidencePrompt(){
        var lines=new[]{"CorpsesLabel","BloodStainsLabel","BloodyClothingLabel","BloodyWeaponsLabel","BodyPartsLabel"};
        return JsonSerializer.Serialize(new{evidence=true,text=lines.Select(k=>portal.Child(k).Read("text"))});
    }
    string PoliceLossCause(){
        if(police.Int("LowRep")!=0)return "Exposed";
        if(police.Child("Heartbroken").Int("ChallengeFailed")!=0)return "ChallengeFailed";
        var counselor=endOfDay.Child("Counselor");
        if(counselor.Int("Expelled")!=0||counselor.Int("CounselorPunishments")>5)return "Expelled";
        return "Confessed";
    }
    public string EndSchool(string action){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        delta=1f/30;
        fuel=1000000;key="";
        if(action=="Gate"){
            if(items["ClockScript"].Num("HourTime")<15.5f)throw new InvalidOperationException("School in progress");
            ((Slot)portal.Child("Prompt").ArrayOf("Circle")[0]!)["fillAmount"]=0f;
            Run("PortalScript","Update",portal);
            if(portal.Child("EvidenceWarning").Int("active")!=0)return EvidencePrompt();
        }
        if(action=="Confirm"||action=="Stay"){
            if(portal.Child("EvidenceWarning").Int("active")==0)throw new InvalidOperationException("No warning open");
            key=action=="Stay"?"B":"A";
            Run("PortalScript","Update",portal);
            key="";
            if(action=="Stay")return "{\"cancelled\":true}";
        }
        if(action is "Gate" or "Confirm" or "Results"){
            if(police.Int("DayOver")==0)return JsonSerializer.Serialize(new {blocked=true});
            for(int i=0;i<40&&police.Int("ShowResults")==0;i++) Run("PoliceScript","Update",police);
            if(requested=="GenocideScene")return SettleTransition();
            // If the countdown ran out, DetermineResults activated the
            // investigation directly and cleared the ordinary results panel.
            if(police.Int("Show")!=0&&endOfDay.Child("gameObject").Int("active")!=0)return EndSchool("Continue");
            // Finish the native fade sequence before accepting a menu input.
            for(int i=0;i<215&&police.Int("ShowResults")!=0&&police.Num("ResultsTimer")<=7f;i++){
                fuel=300000;
                Run("PoliceScript","Update",police);
            }
            return JsonSerializer.Serialize(new {text=police.ArrayOf("ResultsLabels").OfType<Slot>().Select(l=>l.Read("text")).OfType<string>().Where(t=>t!=""),
              lost=police.Int("GameOver")!=0||police.Int("LowRep")!=0,confession=police.Int("BeginConfession")!=0});
        }
        if(police.Int("DayOver")==0 || action!="Continue")throw new InvalidOperationException("Day has not ended");
        fuel=3000000;
        if(endOfDay.Int("PreviouslyActivated")==0){
            for(int i=0;i<300&&!Truth(endOfDay.Child("gameObject").Read("active"))&&items["ConfessionManagerScript"].Child("gameObject").Int("active")==0;i++){
                key=police.Num("ResultsTimer")>7?"A":"";
                Run("PoliceScript","Update",police);
            }
            key="";
            if(police.Int("BeginConfession")!=0){
                inConfession=true;
                playing.Clear();
                var speaker=items["ConfessionManagerScript"];
                foreach(string target in new[]{"OriginalPOV","SenpaiPOV","ReactionPOV","ConfessionCamera"}){
                    var spot=speaker.Child(target);
                    spot["eulerAngles"]=Vec(0,Angle(spot)*180f/MathF.PI,0);
                }
                Run("ConfessionManagerScript","Start",speaker);
                var rival=(Slot)manager.ArrayOf("Students")[manager.Int("RivalID")]!;
                var animation=rival.Child("CharacterAnimation");
                // The two actors run separately from the dialogue seek in phase 1.
                animation.Child("OsanaConfession")["length"]=96.33333f;
                animation.Child("AmaiConfession")["length"]=138.15f;
                animation.Child("MaleOsanaConfession")["length"]=96.33333f;
                return Confession("",68);
            }
            if(police.Int("GameOver")!=0 || police.Int("LowRep")!=0)
                return JsonSerializer.Serialize(new {end=true,cause=PoliceLossCause()});
            if(!Truth(endOfDay.Child("gameObject").Read("active")))throw new InvalidOperationException("Day results did not advance");
            Run("EndOfDayScript","Start",endOfDay);
        }
        // The evidence tablet uses the same portraits as the phone. An
        // overnight event can reach this page before the directory is opened.
        if(endOfDay.Int("Phase")==4&&endOfDay.Read("MurderWeapon") is Slot weapon&&
            weapon.Int("FingerprintID") is >0 and <100)StartDirectory();
        if(requested=="" && (endOfDay.Int("Phase")==24||action=="Continue"&&endOfDay.Child("Label").Read("text")!=null)){
            for(int i=0;i<180&&requested=="";i++){
                key=endOfDay.Child("EndOfDayDarkness").Child("color").Num("a")<.001f?"A":"";
                Run("EndOfDayScript","Update",endOfDay);
                if(key=="A")break;
            }
            for(int i=0;i<90&&requested==""&&endOfDay.Int("FadeOut")!=0;i++){
                key="";
                Run("EndOfDayScript","Update",endOfDay);
            }
        }
        key="";
        if(requested=="")return JsonSerializer.Serialize(new {text=new[]{endOfDay.Child("Label").Read("text")},stage=endOfDay.Int("Phase"),shot=AfterSchoolShot(),end=endOfDay.Int("GameOver")!=0,cause=endOfDay.Int("GameOver")!=0?"EndOfDay":null});
        scale=1f;
        return SettleTransition();
    }

    public string Confession(string input,int frames){
        if(!inConfession || scene!="SchoolScene")throw new InvalidOperationException("No active confession");
        var item=items["ConfessionManagerScript"];
        delta=1f/30;
        for(int i=0;i<Math.Clamp(frames,1,180);i++){
            fuel=300000;
            key=i==0?input:"";
            StoryTime();
            Run("ConfessionManagerScript","Update",item);
            if(item.Child("Heartbroken").Int("Confessed")!=0){
                inConfession=false;
                return JsonSerializer.Serialize(new{end=true,lost=true,confessed=true,cause="Confessed",text=new[]{"Senpai accepted the confession."}});
            }
            if(item.Child("gameObject").Int("active")==0){
                inConfession=false;
                return EndSchool("Continue");
            }
        }
        var player=item.Child("Osana");
        object?[] Shot(Slot model){
            var clip=model.Read("clip") as string;
            var target=model.Child("transform");
            if(model==item.Read("Yandere"))target=target.Child("parent");
            return [clip,model.Child(clip??"").Num("time"),Coords(target.Child("position")),target.Child("eulerAngles").Num("y"),target.Child("localScale").Num("x")];
        }
        var camera=item.Child("ConfessionCamera");
        var focus=At(camera);
        var rotation=Pos(camera.Child("eulerAngles"));
        var tree=item.Child("NewTree");
        var basePoint=Pos(tree.Child("localPosition"));var size=Pos(tree.Child("localScale"));
        return JsonSerializer.Serialize(new{confession=true,tree=new[]{basePoint.X,basePoint.Y,basePoint.Z,size.X,size.Y,size.Z},week=item.Int("Week"),rival=manager.Int("RivalID"),
            camera=new[]{focus.X,focus.Y,focus.Z,rotation.X,rotation.Y,rotation.Z},dark=item.Child("Darkness").Child("color").Num("a"),
            parts=new[]{Shot(player),Shot(item.Child("Senpai")),Shot(item.Child("Yandere"))},stage=item.Int("Phase"),line=item.Child("SubtitleLabel").Read("text"),
            sub=item.Int("SubID"),timer=item.Num("Timer"),ready=item.Child("ContinueButton").Num("alpha")>=1,
            button=item.Child("ContinueButton").Num("alpha"),tears=new[]{item.Num("TearTimer"),item.Num("LeftTearTimer"),item.Num("RightTearTimer")},
            clip=player.Read("clip"),time=player.Child(player.Read("clip")?.ToString()??"").Num("time"),reject=item.Int("Reject")!=0});
    }

    public string Sleep(){
        if(scene!="HomeScene")throw new InvalidOperationException(scene);
        var bed=items["HomeCameraScript"].Child("HomeSleep");
        if(bed.Int("Anime")!=0)throw new InvalidOperationException("Mismatched home controller");
        var fade=items["HomeDarknessScript"];
        var actor=items["HomeYandereScript"];
        delta=1f/30;fuel=200000;
        Run("HomeSleepScript","Start",bed);
        actor["CanMove"]=0;
        fade.Child("HomeCamera")["ID"]=2;
        key="A";
        Run("HomeSleepScript","Update",bed);
        key="";
        for(int i=0;i<45&&requested=="";i++)Run("HomeDarknessScript","Update",fade);
        return SettleTransition();
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string EndSchool(string action)=>live!.EndSchool(action);
    [JSInvokable] public static string Confession(string input,int steps)=>live!.Confession(input,steps);
    [JSInvokable] public static string Sleep()=>live!.Sleep();
}
