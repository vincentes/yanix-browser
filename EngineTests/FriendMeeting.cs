using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void TestFriendMeeting(string[] args){
        var gate=GateMorning??throw new InvalidOperationException("Missing gate conversation.");
        var item=friendMeeting??throw new InvalidOperationException("Missing friend conversation.");
        bool interrupt=args.Contains("interrupt"),loner=args.Contains("loner"),alternate=args.Contains("alternate");
        bool observed=false,restored=false;
        var lines=new HashSet<string>();
        var speakers=new HashSet<int>();
        var voices=new HashSet<int>();
        int peak=0;
        for(int i=0;i<1600&&item.Int("enabled")!=0;i++){
            if(!observed){
                var at=people[11].Position;
                root.Child("transform")["position"]=Vec(at.X+3,at.Y,at.Z);
            }
            Clock(6);Advance(.2f);
            if(interrupt&&MorningDue&&gate.Int("Phase")==2)Run("RivalMorningEventManagerScript","EndEvent",gate);
            peak=Math.Max(peak,item.Int("Phase"));
            if(peak!=2||item.Int("enabled")==0)continue;
            if(args.Contains("spy")&&!observed){
                var eye=CurrentObserver()??throw new InvalidOperationException("Missing observation prompt.");
                root.Child("transform")["position"]=eye.Child("SpySpot").Child("position");
                Observe("Start",.05f,0,0,0);
                for(int k=0;k<29;k++)Observe("",.05f,0,0,0);
                EventRequire(eye.Int("Phase")==2&&root.Int("CanMove")==0,"The observation camera did not start.");
                observed=true;
            }
            if(args.Contains("files")&&!restored&&item.Num("Timer")>4){
                var state=SchoolEvents();
                var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{0,0,-65,0,0,3,0,1})))!;
                for(int k=0;k<73;k++)Advance(.2f);
                SchoolResume(1,file);
                EventRequire(SchoolEvents()==state,"The conversation changed on restore.");
                restored=true;
            }
            if(item.Child("EventSubtitle").Read("text") is string line&&line!="")lines.Add(line);
            var media=JsonDocument.Parse(Dialogue()).RootElement;
            if(media.ValueKind==JsonValueKind.Array)foreach(var cue in media.EnumerateArray()){
                var id=cue.GetProperty("id").GetInt32();
                if(id!=item.Child("SpeechClip").Int("recording"))continue;
                voices.Add(id);
                var point=cue.GetProperty("point");
                var mouth=new Vector3(point[0].GetSingle(),point[1].GetSingle()-1.48f,point[2].GetSingle());
                foreach(int student in new[]{10,11})if(Vector3.Distance(mouth,people[student].Position)<.12f)speakers.Add(student);
            }
        }
        Console.WriteLine($"Friends phase {peak}, captions {lines.Count}, spoken takes {voices.Count}, speakers {speakers.Count}.");
        EventRequire(peak==2&&item.Int("enabled")==0&&speakers.Count==2&&voices.Count==1,"Incomplete friend dialogue.");
        EventRequire(lines.Count==(interrupt?2:alternate?3:item.ArrayOf("SpeechText").Count(v=>v is string text&&text.Length>0)),"Missing captions.");
        EventRequire(!loner||endOfDay.Int("RaibaruLoner")==1,"Missing change in friendship.");
        EventRequire(!args.Contains("files")||restored,"Missing file test.");
        EventRequire(!args.Contains("spy")||observed&&root.Int("CanMove")!=0,"The camera held the player.");
        EventRequire(people[10].Script.Int("InEvent")==0&&people[11].Script.Int("InEvent")==0,"The cast did not resume.");
    }
}
