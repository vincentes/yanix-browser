using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void ThursdayConversation(){
        var plaza=thursdayPlaza!;
        var label=plaza.Child("EventSubtitle");
        var lines=new HashSet<string>();
        root.Child("transform")["position"]=Vec(-6.9f,0,-8);
        for(int i=0;i<2400&&plaza.Int("enabled")!=0;i++){
            Clock(6);Advance(.2f);
            if(label.Read("text") is string text&&text.Length!=0&&label.Child("transform").Child("localScale").Num("x")>0)lines.Add(text);
        }
        Console.WriteLine($"Thursday lines {lines.Count} phase {plaza.Int("EventPhase")}");
        EventRequire(plaza.Int("enabled")==0&&lines.Count>=7&&plaza.Int("EventPhase")==plaza.ArrayOf("EventSpeech").Length,"Thursday conversation incomplete.");
    }

    void ConversationTest(string[] args){
        bool near=args.Contains("near");
        string Person(int id){
            var p=people[id];
            var actor=p.Script;
            return $"{p.Position} {p.Current.Action}/{actor.Int("CurrentAction")} {actor.Int("InEvent")}/{actor.Int("Routine")}/{actor.Child("Pathfinding").Int("canMove")} d{actor.Num("DistanceToDestination"):0.00}";
        }
        void Tick(){
            var p=people[11].Position;
            if(near)root.Child("transform")["position"]=Vec(p.X+1.25f,p.Y,p.Z+1.4f);
            Clock(6);Advance(.2f);
        }
        var phone=mondayCall!;
        var end=police.Child("EndOfDay");
        var label=mondayDesk.Child("EventSubtitle");
        bool Learned(int id)=>Truth(end.ArrayOf("LearnedRival1Info")[id]);
        int Topics()=>Enumerable.Range(1,20).Count(n=>Truth(Run("StudentManagerScript","GetTopicLearnedByStudent",manager,n,11)));
        int Stage()=>I(Run("SchemeManagerScript","GetSchemeStage",root.Child("SchemeManager"),411));
        int topics=Topics();
        Run("SchemeManagerScript","SetSchemeStage",root.Child("SchemeManager"),411,2);
        var saved=new HashSet<string>();
        void SaveAt(string name){
            if(!args.Contains("files")||!saved.Add(name))return;
            var before=SchoolEvents();
            var hero=At(root.Child("transform"));
            var state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{hero.X,hero.Y,hero.Z,0,0,3,0,1})))!;
            for(int i=0;i<130;i++)Tick();
            SchoolResume(1,state);
            EventRequire(before==SchoolEvents(),"The restored "+name+" conversation does not match its saved frame.");
            Console.WriteLine("Restored "+name);
        }
        var calls=new HashSet<string>();var clubs=new HashSet<string>();var roof=new HashSet<string>();
        int previous=0;
        for(int i=0;i<7900;i++){
            Tick();
            var active=phone.Int("EventActive")!=0?phone:mondayTour;
            int phase=active.Int("EventPhase")+(active==phone?0:20);
            if(phase==9)SaveAt("phone");
            if(phase==35)SaveAt("tour");
            if(phase!=previous||i%500==0){
                previous=phase;
                Console.WriteLine($"Morning {phase} hour={schoolClock.Num("HourTime")} start={phone.Int("EventCheck")} enabled={phone.Int("enabled")}/{mondayTour.Int("enabled")} can={mondayRoof.Int("CanHappen")} {Person(11)} | {Person(10)}");
            }
            string? line=label.Read("text") as string;
            if((active==phone||mondayTour.Int("EventOn")!=0)&&!string.IsNullOrEmpty(line)&&label.Child("transform").Child("localScale").Num("x")>0)(active==phone?calls:clubs).Add(line);
            if(mondayTour.Int("ReachedTheEnd")!=0)break;
        }
        Console.WriteLine($"Call lines {calls.Count}, clubs {clubs.Count} info1={Learned(1)}, opinions={Topics()-topics}, stage={Stage()}");
        EventRequire(phone.Int("enabled")==0&&phone.Int("EventPhase")==13&&mondayTour.Int("ReachedTheEnd")!=0&&mondayRoof.Int("CanHappen")!=0,"Morning activities did not finish.");
        EventRequire(Learned(1)==near&&Stage()==(near?3:2)&&(!near||calls.Count>=6&&clubs.Count>=28&&Topics()>topics),"Conversation discoveries missing.");
        EventClass();
        Tick();Tick();
        EventClass();
        previous=0;
        for(int i=0;i<3000&&mondayRoof.Int("enabled")!=0;i++){
            Tick();
            int phase=mondayRoof.Int("EventPhase");
            if(phase==5)SaveAt("rooftop");
            if(phase!=previous||i%300==0){
                previous=phase;
                Console.WriteLine($"Roof {phase} hour={schoolClock.Num("HourTime")} {mondayRoof.Int("EventOn")}/{mondayRoof.Int("EventCheck")} {Person(11)} | {Person(10)}");
            }
            string? line=label.Read("text") as string;
            if(!string.IsNullOrEmpty(line)&&label.Child("transform").Child("localScale").Num("x")>0)roof.Add(line);
        }
        EventRequire(!args.Contains("files")||saved.Count==3,"Conversation save checks incomplete.");
        Console.WriteLine($"Roof lines {roof.Count} info2={Learned(2)}, stage={Stage()}");
        EventRequire(mondayRoof.Int("EventPhase")==mondayRoof.ArrayOf("EventSpeech").Length&&mondayRoof.Int("enabled")==0,"Afternoon event did not finish.");
        EventRequire(Learned(2)==near&&manager.Child("OsanaOfferHelp").Int("Eavesdropped")==I(near)&&Stage()==(near?4:2),"Afternoon profile update missing.");
    }
}
