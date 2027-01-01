using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestRestrictedRooms(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        int person=args.Contains("teacher")?94:21;
        bool wall=args.Contains("wall");
        void Visit(float x,float y,float z,int stance=0){
            ObservePlayer(x,y,z,MathF.PI,0,stance,false,0,false,wall?[person]:[]);
            BeginObservation(.05f);
        }
        void TimeAt(float hour,int period){
            schoolClock["PresentTime"]=hour*60;
            Clock(1);
            EventRequire(schoolClock.Int("Period")==period,"Wrong period "+schoolClock.Int("Period"));
        }
        void Require(bool value,string message)=>EventRequire((root.Int("Trespassing")!=0)==value,message+
            " period="+schoolClock.Int("Period")+" occupied="+string.Join(',',restrictedRooms.Where(z=>z.Inside).Select(z=>z.Id)));
        bool friday=args.Contains("friday");
        schoolClock["Weekday"]=friday?5:1;
        Console.WriteLine("Loaded "+restrictedRooms.Count+" restricted zones.");
        EventRequire(restrictedRooms.Count==40,"Missing scene trigger");
        TimeAt(7.5f,1);
        Visit(26,0,-12);Require(false,"Early classroom");
        Visit(-26,0,0);Require(true,"Faculty area");
        int first=notifications.Count;
        bool HasIntrusion()=>JsonSerializer.SerializeToElement(NoticeState()).EnumerateArray()
            .Any(n=>n.GetProperty("kind").GetString()=="Intrude"&&n.GetProperty("text").GetString()=="Intruding");
        EventRequire(HasIntrusion(),"Missing intrusion warning");
        Visit(-26,0,0,2);Require(true,"Crawling in faculty room");
        EventRequire(first==notifications.Count,"Standing inside replayed the notification");
        if(args.Contains("save")){
            ResumeWitnessFrame([-26,0,0,0]);
            Visit(-26,0,0);Require(true,"Restored faculty room");
            EventRequire(first==notifications.Count&&HasIntrusion(),"Restore lost or replayed the intrusion warning");
        }
        Visit(0,0,-40);Require(false,"Exited faculty area");
        Visit(26,4,-35);Require(true,"Permanent upstairs restriction");
        Visit(26,12,-35);Require(false,"Floor above vertical trigger");
        Visit(26,0,-12);Require(false,"Ordinary class before bell");
        TimeAt(8.56f,2);
        Visit(26,0,-12);Require(true,"First bell with occupant already inside");
        if(args.Contains("witness")||args.Contains("teacher")){
            var p=people[person];var s=p.Script;
            p.Position=new(26,0,-14);
            p.Yaw=0;
            p.Transform["position"]=Values(p.Position);
            p.Transform["rotation"]=Rotation(0);
            s["IgnoreTimer"]=0f;
            int kind=DialogueConstant("StudentWitnessType","Trespassing");
            bool alarm=false,line=false,voice=false,trespass=false;
            for(int i=0;i<260;i++){
                BeginObservation(.05f);TickReaction(p,.05f);ReactionUI(.05f);
                alarm|=s.Int("Alarmed")!=0;
                trespass|=s.Int("Witnessed")==kind;
                line|=dialogueSubtitle.Read("Speaker")==s&&dialogueSubtitle.Num("Timer")>0;
                if(speechChannels.TryGetValue("subtitle",out var cue)&&cue.Speaker==person&&(cue.Number>0||cue.Fill!=null)){
                    if(!voice)Console.WriteLine($"Voice for {person}: recording={cue.Number} cue={cue.Fill?.cue}");
                    voice=true;
                }
                if(voice&&line&&trespass)break;
            }
            Console.WriteLine($"witness={person} blocked={wall} response={s.Int("Witnessed")} alarm={alarm} label={line} voice={voice}");
            EventRequire(wall?!alarm&&!line&&!voice:alarm&&line&&trespass&&voice,"Wrong trespass response");
            return;
        }
        Visit(-12,0,26);Require(false,"Cooking club exemption");
        Visit(26,2,-12);Require(false,"Capsule should not trigger either floor");
        Visit(21.75f,0,-12);Require(false,"Outside classroom boundary");
        Visit(21.91f,0,-12,1);Require(true,"Crouching at classroom boundary");
        Visit(26,4,-12,2);Require(true,"Upstairs class");
        TimeAt(13.1f,3);Visit(26,4,-12);Require(false,"Lunch with occupant still inside");
        Visit(-26,0,0);Require(true,"Faculty area at lunch");
        Visit(0,0,-40);Require(false,"Leaving at lunch");
        TimeAt(13.6f,4);Visit(26,0,12);Require(true,"Afternoon class");
        TimeAt(15.6f,5);Visit(26,0,12);Require(friday,"Friday meeting");
        Visit(0,0,-40);Require(false,"Leaving meeting");
        Console.WriteLine("PASS room boundaries, class changes, cooking and faculty exceptions, Friday meeting");
    }
}
