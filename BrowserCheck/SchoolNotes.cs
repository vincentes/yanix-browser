using Microsoft.JSInterop;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // StudentInfo, DialogueWheel and NoteWindow all reference this specific
    // locker. The other NoteLocker in the scene belongs to a separate event.
    Slot selectedLocker=>manager.Child("NoteWindow").Child("NoteLocker");
    Slot lockerFinder=>manager.Child("FindStudentLocker");
    Slot lockerArrow=>((Slot)selectedLocker.Child("transform").ArrayOf("children")[0]!).Child("gameObject");

    void PrepareNotes(){
        if(noteWindow==null||findStudentLocker==null)return;
        var locker=selectedLocker;
        var t=locker.Child("transform");
        if(t.Read("children") is not object?[] children||children.Length==0){
            var def=SchoolData.GetProperty("events").GetProperty("notes");
            var mark=Node(0,def.GetProperty("tid").GetInt64());
            mark["gameObject"]=Node(0,def.GetProperty("go").GetInt64());
            mark["localPosition"]=Vec(0,def.GetProperty("height").GetSingle(),0);
            mark["spin"]=def.GetProperty("speed").GetSingle()*MathF.PI/180;
            var floating=mark.Child("FloatScript");
            foreach(var field in def.GetProperty("bob").EnumerateObject())
                floating[field.Name]=field.Value.GetSingle();
            floating["transform"]=mark;
            mark["parent"]=t;mark["transform"]=mark;
            mark.Child("gameObject")["transform"]=mark;
            t["children"]=new Slot[]{mark};
        }
        if(manager.Int("LockerReady")==0){
            locker.Child("gameObject")["active"]=0;
            lockerArrow["active"]=1;
            foreach(var source in new[]{lockerFinder,locker}){
                var prompt=source.Child("Prompt");
                var caption=(Slot)prompt.ArrayOf("Label")[0]!;
                caption["text"]=prompt.ArrayOf("Text")[0];
            }
            manager["LockerReady"]=1;
        }
        foreach(string key in new[]{"OsanaOfferHelp","EightiesOfferHelp","FragileOfferHelp","OfferHelp"}){
            if(manager.Read(key) is not Slot offer||offer.Int("LockerReady")!=0)continue;
            var prompt=PreparePrompt(offer.Child("Prompt"));
            prompt["Yandere"]=root;
            prompt["transform"]=offer.Child("transform");
            prompt["gameObject"]=offer.Child("gameObject");
            prompt.Child("MyCollider");
            ((Slot)prompt.ArrayOf("Label")[0]!)["text"]=prompt.ArrayOf("Text")[0];
            foreach(var location in offer.ArrayOf("Locations").OfType<Slot>())
                location["eulerAngles"]=Vec(0,Angle(location)*180/MathF.PI,0);
            RememberHelpSpot(offer);
            offer["LockerReady"]=1;
        }
        foreach(var icon in noteWindow.ArrayOf("MapIcons").OfType<Slot>()){
            if(icon.Read("transform") is Slot tr)icon["parent"]=tr.Read("parent");
        }
        if(started.Add("NoteWindowStart"))Run("NoteWindowScript","Start",noteWindow);
    }

    float LockerDistance(Slot script){
        var d=At(script.Child("transform"))-At(root.Child("transform"));
        if(Math.Abs(d.Y-1.35f)>1f)return float.PositiveInfinity;
        return d.X*d.X+d.Z*d.Z;
    }
    bool CanUseLocker(Slot source){
        var prompt=source.Child("Prompt");
        float radius=prompt.Num("MinimumDistance");
        return source.Child("gameObject").Int("active")!=0&&prompt.Int("enabled")!=0&&
            source.Int("enabled")!=0&&source.Read("TargetedStudent")==null&&
            LockerDistance(source)<radius*radius;
    }
    static Slot FirstCircle(Slot source)=>(Slot)source.Child("Prompt").ArrayOf("Circle")[0]!;
    static object LockerButton(Slot source){
        var prompt=source.Child("Prompt");
        var label=(Slot)prompt.ArrayOf("Label")[0]!;
        return new{
            at=Coords(source.Child("transform").Child("position")),
            caption=(label.Read("text") as string)?.Trim(),radius=prompt.Num("MinimumDistance"),
            enabled=source.Child("gameObject").Int("active")!=0&&prompt.Int("enabled")!=0&&
              source.Int("enabled")!=0&&source.Read("TargetedStudent")==null
        };
    }
    object? LockerView(){
        if(manager.Int("LockerReady")==0)return null;
        var locker=selectedLocker;
        bool active=locker.Child("gameObject").Int("active")!=0;
        var arrow=lockerArrow.Child("transform");
        var letter=locker.Read("NewNote") as Slot;
        var paper=letter?.Int("destroyed")==0?letter.Child("transform"):null;
        var ball=locker.Read("DiscardedPaper") as Slot;
        return new{
            height=arrow.Child("localPosition").Num("y"),turn=arrow.Num("turn"),
            paper=paper==null?null:new{
                id=locker.Int("StudentID"),at=Coords(paper.Child("localPosition")),
                angles=Coords(paper.Child("localEulerAngles")),scale=Coords(paper.Child("localScale"))
            },
            ball=ball==null?null:new{
                id=ball.Int("student"),serial=locker.Int("DiscardSerial"),velocity=Coords(ball.Child("Rigidbody").Child("velocity"))
            },
            find=LockerButton(lockerFinder),write=active?LockerButton(locker):null,
            mark=active&&lockerArrow.Int("active")!=0
        };
    }
    public string SchoolNote(string input){
        if(scene!="SchoolScene"||noteWindow==null||manager.Int("LockerReady")==0)
            throw new InvalidOperationException(scene);
        fuel=750000;delta=1f/30;key="";horizontal=vertical=0;
        var page=noteWindow;
        if(input=="Find"&&CanUseLocker(lockerFinder)&&phone.Int("Show")==0&&page.Int("Show")==0){
            StartDirectory();
            Run("StudentInfoMenuScript","Start",directory);
            FirstCircle(lockerFinder)["fillAmount"]=0f;
            Run("FindStudentLockerScript","Update",lockerFinder);
        }else if(input=="Compose"&&CanUseLocker(selectedLocker)&&page.Int("Show")==0&&phone.Int("Show")==0&&
            selectedLocker.Int("CanLeaveNote")!=0&&root.Int("Armed")==0){
            Run("PromptBarScript","ClearButtons",controls);
            FirstCircle(selectedLocker)["fillAmount"]=0f;
            Run("NoteLockerScript","Update",selectedLocker);
        }else if(page.Int("Show")!=0&&input is "A" or "B" or "X" or "Down" or "Up"){
            Control(page,input);
            Run("NoteWindowScript","Update",page);
        }
        if(input=="Pulse"){
            if(page.Int("Show")!=0){
                Control(page,"");delta=1f/60;
                for(int i=0;i<4;i++)Run("NoteWindowScript","Update",page);
            }
            return "true";
        }
        if(page.Int("Show")!=0||page.Child("gameObject").Int("active")!=0&&(input=="B"||input=="X")){
            // Finish the unscaled position/rotation interpolation while the
            // world simulation is paused. The next input gets a settled panel.
            Control(page,"");delta=.1f;
            Run("NoteWindowScript","Update",page);
            if(page.Int("Show")==0)Run("NoteWindowScript","Update",page);
            SettlePromptBar();
        }
        key="";
        return JsonSerializer.Serialize(new{
            finding=directory.Int("FindingLocker")!=0,show=page.Int("Show")!=0,
            selecting=page.Int("Selecting")!=0,slot=page.Int("Slot"),choice=page.Int("SubSlot"),
            prompt=controls.ArrayOf("Label").OfType<Slot>().Select(l=>l.Read("text")),
            locker=LockerView()
        });
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolNote(string input)=>live!.SchoolNote(input);
}
