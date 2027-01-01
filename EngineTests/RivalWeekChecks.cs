sealed partial class Player
{
    internal void VerifyRivalWeek(string[] args){
        bool photo=args.Contains("photo"),lunch=args.Contains("lunch");
        var item=photo?wednesdayPhoto:lunch?fridayLunch:fridayChat;
        if(photo||lunch)EventClass();
        if(args.Contains("missing"))people[11].Script["Phoneless"]=1;
        int peak=0;
        bool observed=false,handset=false,transfer=false;
        var lines=new HashSet<string>();
        var hero=root.Child("transform");
        for(int i=0;i<4500;i++){
            Clock(6);Advance(.2f);
            var rival=people[11];
            if(!observed)hero["position"]=Vec(rival.Position.X+1.5f,rival.Position.Y,rival.Position.Z);
            if(!observed&&args.Contains("spy")&&item.Int("Phase")==4&&CurrentObserver() is Slot spy){
                var eye=At(spy.Child("SpySpot"));
                hero["position"]=Vec(eye.X+.4f,eye.Y,eye.Z);
                Observe("Start",.04f,0,0,0);
                for(int j=0;j<31;j++){Observe("",.04f,0,0,0);Advance(.04f);}
                EventRequire(spy.Int("Phase")==2&&spy.Int("Recording")==I(args.Contains("mic")),"The camera ignored the microphone inventory.");
                observed=true;
            }
            handset|=RivalPhone(rival)!=null;
            transfer|=RivalPhone(people[1])!=null;
            if(item.Child("EventSubtitle").Read("text") is string text&&text!="")lines.Add(text);
            peak=Math.Max(peak,item.Int("Phase"));
            if(item.Int("enabled")==0&&fridayPlaylist.Int("enabled")==0)break;
        }
        Console.WriteLine($"Rival sequence phase {peak}, lines {lines.Count}, phone {handset}, transfer {transfer}, progress {manager.Int("SabotageProgress")}.");
        EventRequire(item.Int("enabled")==0&&people[11].Script.Int("InEvent")==0&&root.Int("CanMove")!=0,"The event did not release its cast or player.");
        if(photo){
            EventRequire(peak==4&&lines.Count>0&&handset,"The photo event did not complete.");
        }else if(lunch){
            if(args.Contains("missing"))EventRequire(!handset&&lines.Count==0,"The conversation played without the phone.");
            else EventRequire(handset&&transfer&&lines.Count>=5,"The rooftop handoff did not finish.");
            EventRequire(manager.Int("SabotageProgress")==I(args.Contains("edited")),"Unexpected Friday lunch outcome.");
        }else{
            var desk=audioDesk!;
            EventRequire(peak==5&&lines.Count>=10&&fridayPlaylist.Int("enabled")==0&&people[81].Script.Int("InEvent")==0,"Friday morning did not finish.");
            EventRequire(observed==args.Contains("spy")&&desk.Int("ConversationRecorded")==I(observed&&args.Contains("mic")),"Unexpected recording.");
            EventRequire(!CanEditConversation,"The editor opened without a phone.");
            if(!args.Contains("studio"))return;
            inventory["RivalPhone"]=1;
            EventRequire(CanEditConversation,"Stored conversation action missing.");
            var at=At(desk.Child("SitSpot"));
            hero["position"]=Vec(at.X,at.Y,at.Z);
            EditConversation();
            lines.Clear();
            for(int j=0;j<125&&EditingConversation;j++){
                Clock(6);Advance(.2f);
                if(desk.Child("EventSubtitle").Read("text") is string text&&text!="")lines.Add(text);
            }
            EventRequire(desk.Int("AudioDoctored")==1&&!CanEditConversation&&root.Int("CanMove")!=0&&lines.Count==4,"Editor did not finish.");
            inventory["RivalPhone"]=0;
            VerifyRivalWeek(["lunch","edited"]);
        }
    }
}
