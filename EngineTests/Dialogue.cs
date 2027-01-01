using System.Text.Json;
sealed partial class Player
{
    public void TestDialogue(){
        void Check(bool condition,string message){
            if(!condition)throw new InvalidOperationException(message);
        }
        JsonElement[] Current(){
            var value=Dialogue();
            return value=="null"?[]:JsonSerializer.Deserialize<JsonElement[]>(value)!;
        }
        var grid=data.GetProperty("scan").GetBytesFromBase64();
        PrepareRoutes(grid);
        var gate=GateMorning??throw new InvalidOperationException("Missing morning event");
        var place=At(gate.Child("Epicenter"));
        root.Child("transform")["position"]=Vec(place.X,place.Y,place.Z-3);
        for(int i=0;i<130&&gate.Num("Timer")<5;i++){Clock(6);Advance(.2f);}
        var live=Current().Single(v=>v.GetProperty("channel").GetString()!.StartsWith("event-"));
        float cursor=live.GetProperty("time").GetSingle();
        int id=live.GetProperty("id").GetInt32();
        Check(cursor>1&&id>0&&live.GetProperty("gain").GetSingle()>0,"Missing conversation clock");
        Check(live.GetProperty("near").GetInt32()==5&&live.GetProperty("far").GetInt32()==10,"Wrong hearing range");
        Check(live.GetProperty("reach").GetSingle()==19,"Missing outdoor falloff");
        Check(live.GetProperty("speaker").GetInt32() is 1 or 11,"Gate speech has no speaker");
        Check(live.GetProperty("point")[1].GetSingle()>1.3f,"Voice is not at head height");
        var view=JsonSerializer.Serialize(new float[]{place.X,place.Y,place.Z-3,0,0,3,0,1});
        var saved=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,view))!;
        var turns=new HashSet<int>();
        for(int i=0;i<30;i++){
            Clock(6);Advance(.2f);
            var cue=Current().Single();
            turns.Add(cue.GetProperty("speaker").GetInt32());
        }
        Check(turns.SetEquals([1,11]),"Recording did not follow both speakers");
        var later=Current().Single();
        Check(later.GetProperty("serial").GetInt32()==live.GetProperty("serial").GetInt32()&&later.GetProperty("time").GetSingle()>cursor+5,"Recording restarted on caption change");
        SchoolResume(1,saved);
        RefreshSchoolGrid(grid);
        var after=Current().Single();
        Check(after.GetProperty("speaker").GetInt32()==live.GetProperty("speaker").GetInt32()&&after.GetProperty("reach").GetInt32()==19,"Restoring lost speech location");
        Check(id==after.GetProperty("id").GetInt32()&&Math.Abs(cursor-after.GetProperty("time").GetSingle())<.01f,"Dialogue failed to resume");
        for(int i=0;i<450&&MorningDue;i++){Clock(6);Advance(.2f);}
        Check(!MorningDue&&Current().Length==0,"Event recording leaked past the end of the meeting");

        // A generic greeting has only a label. A teacher warning has an
        // actual speech asset selected by the original subtitle dictionary.
        fuel=500000;
        var speaker=people[94];
        var subtitles=dialogueSubtitle;
        subtitles["Speaker"]=speaker.Script;
        void Say(string kind){
            subtitles["Timer"]=0f;
            Run("SubtitleScript","UpdateLabel",subtitles,DialogueConstant("SubtitleType",kind),0,3f);
        }
        Say("Greeting");
        Check(Current().Length==0,"An unvoiced line launched unrelated audio");
        Say("TeacherWeaponReaction");
        var warning=Current().Single();
        Check(warning.GetProperty("channel").GetString()=="subtitle"&&warning.GetProperty("id").GetInt32()>0,"Teacher voice missing");
        Say("TeacherWeaponReaction");
        var next=Current().Single();
        Check(next.GetProperty("serial").GetInt32()!=warning.GetProperty("serial").GetInt32(),"Interrupted line remained active");
        Load("HomeScene");
        Check(Current().Length==0,"Dialogue leaked across a scene load");
        Console.WriteLine($"Voice timing, range, interrupt and reload OK at {cursor:0.00}s.");
    }
}
