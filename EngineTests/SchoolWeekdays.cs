using System.Text.Json;
using System.Numerics;
sealed partial class Player
{
    void BookTest(string[] args){
        EventClass();
        bool alternate=args.Contains("alternate"),files=args.Contains("files");
        bool blocked=false,startedPush=false,restored=false,read=false;
        int phase=-1,stretch=-1;
        var lines=new HashSet<string>();
        var watcher=root.Child("transform");
        watcher["position"]=Vec(0,0,-2.8f);
        for(int i=0;i<3100&&tuesdayLunch.Int("enabled")!=0;i++){
            Clock(tuesdayLunch.Int("Phase")==9?90:6);
            Advance(.2f);
            var item=tuesdayLunch;
            var rival=people[11];
            var friend=people[10];
            var book=rival.Script.Child("AnimatedBook");
            if(phase!=item.Int("Phase")||stretch!=item.Int("StretchPhase")||i%500==0){
                phase=item.Int("Phase");stretch=item.Int("StretchPhase");
                Console.WriteLine($"Phase {phase} / {stretch} {schoolClock.Num("HourTime")} at {rival.Position}, friend {friend.Current.Action} at {friend.Position}, book {book.Int("active")} {book.Child("Animation").Read("clip")}.");
            }
            if(item.Child("EventSubtitle").Read("text") is string line&&line.Length>0)lines.Add(line);
            if(phase==3)read|=book.Int("active")!=0;
            if(phase==6&&stretch==3&&!blocked){
                EventRequire(CanPushBook,"Book unavailable during stretch.");
                EventRequire(Vector3.Distance(At(book.Child("transform")),At((Slot)item.ArrayOf("Location")[1]!))<.02f,"Book moved with its owner after release.");
                PushBook([10]);
                EventRequire(CanPushBook&&item.Int("Sabotaging")==0,"A witness failed to block the push.");
                blocked=true;
                if(alternate){
                    PushBook([]);
                    EventRequire(!CanPushBook&&item.Int("Sabotaging")!=0&&root.Int("CanMove")==0,"Unobserved push failed.");
                    startedPush=true;
                }
            }
            if(phase==6&&stretch==4&&files&&!restored){
                var before=SchoolEvents();
                var state=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,JsonSerializer.Serialize(new float[]{0,0,-2.8f,0,0,3,0,1})))!;
                for(int k=0;k<110;k++)Advance(.2f);
                SchoolResume(1,state);
                EventRequire(before==SchoolEvents(),"The book or actor changed on reload.");
                restored=true;
            }
        }
        Console.WriteLine($"Book ending {tuesdayLunch.Int("enabled")}, wet={tuesdayLunch.Int("Sabotaged")}, lines={lines.Count}, after={tuesdayLunch.Child("AfterClassEvent").Int("Sabotaged")} move={root.Int("CanMove")}");
        EventRequire(tuesdayLunch.Int("enabled")==0&&read&&blocked&&files==restored&&startedPush==alternate&&lines.Count>=4,"Fountain sequence unfinished.");
        EventRequire(tuesdayLunch.Int("Sabotaged")==I(alternate)&&tuesdayLunch.Child("AfterClassEvent").Int("Sabotaged")==I(alternate),"Afternoon outcome lost.");
        EventRequire(people[11].Script.Int("InEvent")==0&&people[10].Plan[4].Action=="Follow"&&root.Int("CanMove")!=0,"Movement not restored.");
    }
}
