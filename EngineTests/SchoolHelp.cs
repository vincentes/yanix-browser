using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    void VerifyHelp(string[] args,Slot offer){
        var pos=At(offer.Child("transform"));
        var s=offer.Child("Student");
        int id=s.Int("StudentID");
        Console.WriteLine($"Offer {id} at {pos} friend {s.Int("Friend")} ready {offer.Int("HelpReady")} {SchoolHelp("")}");
        EventRequire(liveHelp==null&&offer.Int("HelpReady")!=0,"Offer not prepared");
        SchoolHelp("Begin");EventRequire(liveHelp==null,"Triggered across campus");
        root.Child("transform")["position"]=Vec(pos.X+.25f,pos.Y-1,pos.Z);
        Console.WriteLine($"Can move {root.Int("CanMove")} interact {CanUseLocker(offer)}");
        if(args.Contains("eavesdrop"))offer["Eavesdropped"]=1;
        if(args.Contains("chase"))root["Chased"]=1;
        if(args.Contains("hunted"))s["Hunted"]=1;
        bool fragile=offer.Int("Fragile")!=0;
        Console.WriteLine(SchoolHelp("Begin"));
        if(args.Contains("chase")||args.Contains("hunted")){
            EventRequire(liveHelp==null&&root.Int("CanMove")==1&&s.Int("Meeting")==1,"Refusal did not hold");
            return;
        }
        if(!fragile&&!args.Contains("friend")){
            string? notice=root.Child("NotificationManager").Read("CustomText") as string;
            Console.WriteLine($"Locked {notice}");
            EventRequire(liveHelp==null&&s.Int("Meeting")==1&&notice?.StartsWith("Friendship: ")==true,"Friend requirement bypassed");
            EventRequire(notifications.LastOrDefault()?.Read("noticeKind") as string=="Friendship","Wrong friendship indicator");
            return;
        }
        EventRequire(liveHelp==offer&&s.Int("HelpOffered")==1&&s.Int("Meeting")==0&&root.Int("CanMove")==0,"Offer failed");
        int count=offer.ArrayOf("EventSpeech").Length-1;
        for(int turn=1;turn<=count;turn++){
            for(int j=0;j<4;j++){
                if(turn==1)root.Child("transform")["position"]=Vec(pos.X+.25f,pos.Y-1,pos.Z);
                TickSchoolEvents(.05f);
                TickResident(people[id],.05f,schoolClock.Num("HourTime"));
                if(s.Read("Follower") is Slot)TickResident(people[10],.05f,schoolClock.Num("HourTime"));
            }
            if(turn==1)EventRequire(Vector3.Distance(At(root.Child("transform")),pos-Vector3.UnitY)<.02f,"Lost walk-in movement");
            var speaker=AmbientSpeaker(offer);
            var audio=offer.Child("MyAudio").Child("clip");
            var line=speechChannels.Values.SingleOrDefault(l=>l.Source==offer.Read("MyAudio"));
            var words=offer.Child("EventSubtitle").Read("text") as string;
            Console.WriteLine($"{turn}: {speaker?.Int("StudentID")} {speaker?.Child("CharacterAnimation").Read("clip")} {line?.Number}/{audio.Int("recording")} {audio.Num("length")} {words}");
            EventRequire(offer.Int("EventPhase")==turn&&speaker!=null&&words==offer.ArrayOf("EventSpeech")[turn] as string&&
                audio.Num("length")>0&&(words=="..."?line==null:line!=null&&line.Anchor==speaker.Child("transform")),"Wrong voice or subtitle");
            if(turn==3&&id==11&&manager.Int("Eighties")==0)
                EventRequire((audio==offer.Read("AltClip"))!=args.Contains("eavesdrop"),"Wrong phone call response");
            if(turn==2&&args.Contains("save")){
                var view=JsonSerializer.Serialize(new float[]{pos.X,pos.Y-1,pos.Z,0,0,3,0,1});
                var save=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,view))!;
                float age=offer.Num("Timer");
                var grid=data.GetProperty("scan").GetBytesFromBase64();
                if(args.Contains("cold")){Load("SchoolScene");PrepareRoutes(grid);}
                SchoolResume(1,save);
                RefreshSchoolGrid(grid);
                offer=liveHelp!;s=offer.Child("Student");
                EventRequire(root.Int("CanMove")==0,"Movement unlocked during a restored conversation");
                EventRequire(Math.Abs(offer.Num("Timer")-age)<.001f&&speechChannels.Values.Any(l=>l.Source==offer.Read("MyAudio")),"Resume lost conversation");
            }
            if(turn==1&&args.Contains("timer")){
                while(offer.Int("EventPhase")==turn&&offer.Num("Timer")<20)TickSchoolEvents(.08f);
            }else SchoolHelp("A");
            if(fragile&&turn==2){
                Console.WriteLine($"Gallery {PhonePage()} {SchoolHelp("")}");
                EventRequire(PhonePage()=="Gallery"&&gallery.Int("NamingBully")==1,"No photo selection");
                SchoolPhone("Open");SchoolPhone("A");
                EventRequire(PhonePage()==""&&police.Child("EndOfDay").Int("FragileTarget")==81,"Target not assigned");
            }
            EventRequire(offer.Int("EventPhase")==turn+1&&!speechChannels.Values.Any(l=>l.Source==offer.Read("MyAudio")),"Failed to skip line");
        }
        EventRequire(liveHelp==null&&root.Int("CanMove")==1&&s.Int("Routine")==1&&s.Int("InEvent")==0&&
            (fragile?police.Child("EndOfDay").Int("FragileSlave")==id:police.Child("EndOfDay").Int("StealthMissionUnlocked")==1),"Missing outcome");
    }
}
