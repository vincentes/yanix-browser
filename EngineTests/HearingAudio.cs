using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void VerifyHearingAudio(){
        var at=new Vector3(13,0,-66);
        var p=people[46];
        var clips=SoundData.GetProperty("alarm").GetProperty("voices");
        JsonElement[] Current(){
            var s=Dialogue();
            return s=="null"?[]:JsonSerializer.Deserialize<JsonElement[]>(s)!;
        }
        void Test(string kind,bool noScream=false,bool silent=false){
            int before=alarmChannel;
            var origin=kind.StartsWith("Delinquent")||kind.Contains("Male")?p:people[2];
            var owner=SoundObject(SoundPoint(at+Vector3.UnitY));
            var trigger=owner.Child("AlarmDiscScript");
            trigger["transform"]=owner["transform"];
            trigger["gameObject"]=owner;
            trigger["Originator"]=origin.Script;
            trigger["Long"]=I(kind.StartsWith("Long"));
            trigger["Delinquent"]=I(kind.StartsWith("Delinquent"));
            trigger["Male"]=origin.Script.Int("Male");
            trigger["NoScream"]=I(noScream);
            trigger["Silent"]=I(silent);
            EmitReactionDisc(trigger,origin);
            AdvanceHearing(.04f);
            if(noScream||silent){
                EventRequire(alarmChannel==before,"Silent alarm made noise");
                return;
            }
            EventRequire(alarmChannel==before+1,"Missing original "+kind);
            var line=Current().Single(x=>x.GetProperty("channel").GetString()=="reaction-"+before%8);
            int take=line.GetProperty("id").GetInt32();
            var allowed=clips.GetProperty(kind).EnumerateArray().Select(x=>((Slot)Decode(x)!).Int("recording"));
            EventRequire(take>0&&allowed.Contains(take),"Wrong alarm selection for "+kind);
            EventRequire(line.GetProperty("point")[0].GetSingle()==at.X&&line.GetProperty("gain").GetSingle()==.5f,"Wrong alarm source "+kind+" "+line);
        }
        Test("MaleScreams",true);
        Test("FemaleScreams",silent:true);
        Test("FemaleScreams");Test("MaleScreams");Test("DelinquentScreams");
        Test("LongFemaleScreams");Test("LongMaleScreams");
        StepDialogue(6);
        EventRequire(!Current().Any(c=>c.GetProperty("channel").GetString()!.StartsWith("reaction-")),"Old alarm still active");
        var fx=data.GetProperty("rival").GetProperty("effects").EnumerateObject().Single(x=>x.Value.GetString()=="PhoneVibrate");
        var key=fx.Name.Split('-');
        var phone=Node(int.Parse(key[0]),long.Parse(key[1]));
        var device=SoundObject(SoundPoint(at));
        var audio=device.Child("AudioSource");
        audio["clip"]=phone;
        audio["linePosition"]=SoundPoint(at);
        audio["time"]=.5f;audio["isPlaying"]=audio["eventTimer"]=1;
        BindEventVoice(null,device,audio);
        var buzz=Current().Single(x=>x.GetProperty("channel").GetString()=="event");
        EventRequire(buzz.GetProperty("id").GetInt32()==0&&buzz.GetProperty("effect").GetString()=="PhoneVibrate"
            &&buzz.GetProperty("time").GetSingle()==.5f&&buzz.GetProperty("duration").GetSingle()>3,"Wrong event effect "+buzz);
        StepDialogue(4);
        EventRequire(!Current().Any(c=>c.GetProperty("channel").GetString()=="event"),"Phone vibration leaked");
        var laugh=Giggle(0,0,-75,0);
        EventRequire(root.Int("Laughing")==1,"Laughing unavailable "+laugh);
        var chosen=new HashSet<int>();
        for(int j=0;j<41;j++){
            var frame=LaughStep(j%2==0,.05f);
            var voice=Current().Single(c=>c.GetProperty("channel").GetString()=="laugh");
            var level=Math.Clamp((root.Int("LaughIntensity")+4)/5,1,4);
            var expected=manager.Int("Eighties")==0?root.Child("Laugh"+level):(Slot)root.ArrayOf("EightiesLaughs")[level]!;
            int number=voice.GetProperty("id").GetInt32();
            EventRequire(number>0&&number==expected.Int("recording"),"Wrong laugh recording "+frame);
            chosen.Add(number);
        }
        EventRequire(chosen.Count==4,"Laughter did not change with intensity");
        for(int i=0;i<50;i++)LaughStep(false,.05f);
        EventRequire(!Current().Any(x=>x.GetProperty("channel").GetString()=="laugh"),"Laugh release did not silence source");
        Console.WriteLine("PASS hearing audio, five response groups, silent cases, four laugh levels. 1989="+manager.Int("Eighties"));
    }
}
