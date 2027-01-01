using System.Text.Json;
sealed partial class Player
{
    public void TestOffice(string[] args){
        void Need(bool value,string message){if(!value)throw new Exception(message);}
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var h=Headmaster!;
        bool old=manager.Int("Eighties")!=0;
        var seat=At(h.Child("transform"));
        Need(h.Int("Eighties")==manager.Int("Eighties")&&Math.Abs(seat.Y-8)<.01f,"Office did not follow school era or floor");
        JsonElement Step(float distance,int count=1,float floor=0){
            string frame="";
            for(int i=0;i<count;i++)
                frame=ReactionFrame(.1f,[seat.X,seat.Y+floor,seat.Z+distance,MathF.PI,0,0,0,0,0],[]);
            return JsonSerializer.Deserialize<JsonElement>(frame);
        }
        void Voice(string field,int n=-1){
            var clip=n<0?h.Child(field):(Slot)h.ArrayOf(field)[n]!;
            var raw=JsonSerializer.Deserialize<JsonElement>(BrowserAudio());
            if(raw.ValueKind==JsonValueKind.Object)raw=raw.GetProperty("lines");
            var heard=raw.EnumerateArray().Single(x=>x.GetProperty("channel").GetString()=="office");
            Need(clip.Int("recording")>0&&heard.GetProperty("id").GetInt32()==clip.Int("recording"),"Wrong office clip "+field);
            Need(heard.GetProperty("clock").GetBoolean()&&Math.Abs(heard.GetProperty("point")[2].GetSingle()-seat.Z)<.01f,"Wrong source");
            Console.WriteLine(field+" "+n+" plays "+clip.Int("recording"));
        }
        Step(4,2,-4);
        Need(h.Int("VoiceID")==0,"Heard through floor");
        Step(11);
        Need(h.Int("VoiceID")==0,"Heard from hallway");
        if(args.Contains("mask"))root["Mask"]=new Slot();
        var first=Step(5).GetProperty("office");
        bool masked=args.Contains("mask");
        Voice(masked?"HeadmasterBoxClips":"HeadmasterSpeechClips",1);
        Need(first.GetProperty("subtitle").GetString()==(string?)h.ArrayOf(masked?"HeadmasterBoxText":"HeadmasterSpeechText")[1],"No matching subtitle");
        if(args.Contains("sequence")){
            for(int n=2;n<=5;n++){
                Step(5,(int)Math.Ceiling(h.Num("SpeechTimer")*10+.001));
                Voice(masked?"HeadmasterBoxClips":"HeadmasterSpeechClips",n);
            }
            return;
        }
        Step(old?1.3f:2.4f);
        Voice("HeadmasterThreatClips",1);
        Need(h.Int("Patience")== (old?10:9),"Wrong patience");
        var talk=Step(old?1.3f:2.4f,13);
        Need(talk.GetProperty("office").GetProperty("raised").GetBoolean()!=old,"Wrong pose for office");
        if(old){
            Step(1.1f,4);
            Need(h.Int("Shooting")==0,"1989 headmaster should allow this distance");
            return;
        }
        if(args.Contains("wait")){
            h["PatienceTimer"]=.15f;
            Step(2.4f,2);
            Voice("HeadmasterPatienceClip");
        }else{
            Step(4);
            Voice("HeadmasterRelaxClip");
            Step(4,29);
            Need(h.Int("Threatened")==0&&h.Child("Tazer").Int("active")==0,"Failed to settle on withdrawal");
            var warning=Step(.95f);
            Voice("HeadmasterAttackClip");
            Need(warning.GetProperty("contact").GetProperty("freeze").GetBoolean(),"Attack without movement lock");
        }
        for(int i=0;i<45&&!SchoolLost;i++)Step(1);
        Need(SchoolLost&&lossPanel.Int("Headmaster")==1,"Missing office defeat");
    }
}
