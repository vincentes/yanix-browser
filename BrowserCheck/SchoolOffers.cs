using Microsoft.JSInterop;
using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    const string OfferType="OfferHelpScript";
    Slot? liveHelp=>manager.Read("HelpScene") as Slot;

    // Preserve the relative position of the bystander before UpdateLocation
    // moves the whole prompt to the student's chosen meeting spot.
    static void RememberHelpSpot(Slot offer){
        if(offer.Read("BystanderSpot") is not Slot spot)return;
        var t=offer.Child("transform");
        var offset=At(spot)-At(t);
        offer["BystanderOffset"]=Vec(offset.X,offset.Y,offset.Z);
        offer["BystanderTurn"]=Angle(spot)-Angle(t);
        offer["StartYaw"]=Angle(t);
    }

    Slot? PendingHelp(){
        if(selectedLocker.Read("Student") is not Slot s||s.Int("Meeting")==0||s.Num("MeetTimer")<=0||
           s.Int("InEvent")!=0||s.Int("Talking")!=0||s.Int("Alarmed")!=0||s.Int("Fleeing")!=0)return null;
        string which=s.Int("StudentID")==manager.Int("RivalID")?
            manager.Int("Eighties")!=0?"EightiesOfferHelp":"OsanaOfferHelp":"FragileOfferHelp";
        if(manager.Read(which) is not Slot offer||offer.Read("Student")!=s||offer.Int("enabled")==0||
           offer.Child("Prompt").Int("enabled")==0||offer.Child("gameObject").Int("destroyed")!=0)return null;
        return offer;
    }

    void PrepareHelp(Slot offer){
        var t=offer.Child("transform");
        var go=offer.Child("gameObject");
        var spec=SchoolData.GetProperty("events").GetProperty("offers").EnumerateObject()
            .First(row=>Node(0,long.Parse(row.Name))==offer).Value;
        var src=Node(0,spec.GetProperty("source").GetInt64());
        src["speechNear"]=spec.GetProperty("near").GetSingle();
        src["speechFar"]=spec.GetProperty("far").GetSingle();
        offer["AudioSource"]=go["AudioSource"]=src;
        go[OfferType]=offer;
        src["episodeSource"]=1;
        if(offer.Int("HelpReady")==0){
            Run(OfferType,"Start",offer);
            offer["HelpReady"]=1;
        }
        offer["EventStudent"]=new object?[]{null,root,offer.Child("Student")};
        float yaw=t.Child("eulerAngles").Num("y")*MathF.PI/180f;
        t["rotation"]=Rotation(yaw);
        if(offer.Read("BystanderSpot") is Slot spot&&offer.Read("BystanderOffset") is Slot offset){
            var rest=new Vector3(offset.Num("x"),offset.Num("y"),offset.Num("z"));
            var rot=Quaternion.CreateFromAxisAngle(Vector3.UnitY,yaw-offer.Num("StartYaw"));
            var pos=At(t)+Vector3.Transform(rest,rot);
            spot["position"]=Vec(pos.X,pos.Y,pos.Z);
            spot["rotation"]=Rotation(yaw+offer.Num("BystanderTurn"));
        }
    }

    void HelpAudio(Slot offer,bool wasSpeaking){
        var src=offer.Child("MyAudio");
        if(offer.Int("Spoken")==0||offer.Int("Offering")==0||offer.Child("gameObject").Int("destroyed")!=0){
            src["isPlaying"]=0;
            if(wasSpeaking)Silence("event-"+VoiceChannel(offer));
            offer.Remove("VoiceClip");
            return;
        }
        src["time"]=offer.Num("Timer");
        if(wasSpeaking||AmbientSpeaker(offer) is not Slot who)return;
        var owner=offer.Child("gameObject");
        offer["VoiceClip"]=owner;
        src["linePosition"]=who.Child("transform").Child("position");
        BindEventVoice(offer,owner,src);
    }

    void TickHelp(Slot offer,float elapsed,string input=""){
        var previous=(key,delta,scale,inSchoolEvent,fuel);
        var controller=root.Child("MyController");
        var s=offer.Child("Student");
        if(!people.TryGetValue(s.Int("StudentID"),out var actor))return;
        try{
            key=input;delta=elapsed;scale=1;inSchoolEvent=true;fuel=850000;
            var player=root.Child("transform");
            controller["eventActor"]=player;
            // Perception receives last frame's visible position. Preserve
            // this controller's motion between draws and on input frames.
            var pose=offer.Child("HelpPose");
            if(offer.Int("Offering")!=0&&pose.Read("position") is Slot position){
                player["position"]=position;
                player["rotation"]=pose.Read("rotation");
            }
            EventParticipant(actor,0);
            bool speaking=offer.Int("Spoken")!=0;
            if(offer.Int("Offering")!=0){
                StepClip(root.Child("CharacterAnimation"),elapsed);
                StepClip(s.Child("CharacterAnimation"),elapsed);
            }
            Run(OfferType,"Update",offer);
            HelpAudio(offer,speaking);
            if(offer.Child("gameObject").Int("destroyed")!=0){
                manager.Remove("HelpScene");
                foreach(var p in order.Where(p=>p.Script.Int("HelpMotion")!=0)){
                    p.Script.Remove("HelpMotion");
                    p.Pose=0;
                    p.Plan=Schedule(p.Script);
                    ResumeStudent(p);
                }
                return;
            }
            if(offer.Int("Offering")==0)return;
            manager["HelpScene"]=offer;
            pose["position"]=player["position"];
            pose["rotation"]=player["rotation"];
            actor.Position=At(actor.Transform);
            actor.Yaw=Angle(actor.Transform);
            actor.Pose=20;
            s.Remove("NoteTarget");
            s["HelpMotion"]=1;
            if(actor.Id==11&&s.Read("Follower") is Slot follower)follower["HelpMotion"]=1;
            if(!speaking&&AmbientSpeaker(offer) is Slot who){
                var anim=who.Child("CharacterAnimation");
                var durations=SchoolData.GetProperty("templates")[who.Int("Male")].GetProperty(who==root?"helpAnimations":"eventMotions");
                if(anim.Read("clip") is string clip&&durations.TryGetProperty(clip,out var length)){
                    anim.Child(clip)["time"]=0f;
                    anim.Child(clip)["length"]=length.GetSingle();
                }
            }
        }finally{
            controller.Remove("eventActor");
            (key,delta,scale,inSchoolEvent,fuel)=previous;
            if(phone.Child("PhotoGallery").Int("NamingBully")!=0)scale=.0001f;
        }
    }

    bool HoldHelp(Resident p,float dt){
        if(p.Script.Int("HelpMotion")==0||liveHelp is not Slot offer)return false;
        if(p.Script==offer.Read("Student"))return true;
        var stop=offer.Child("BystanderSpot");
        if(Vector3.DistanceSquared(p.Position,At(stop))>.04f){
            SteerFavor(p,At(stop),dt,.18f);
            return true;
        }
        p.Pose=20;
        p.Yaw=Turn(p.Yaw,Angle(stop),dt);
        var anim=p.Script.Child("CharacterAnimation");
        anim["clip"]=p.Script.Read("IdleAnim");
        StepClip(anim,dt);
        return true;
    }

    object? HelpView(){
        if(liveHelp is not Slot help)return PendingHelp() is Slot pending?new{button=LockerButton(pending)}:null;
        if(help.Int("Offering")==0)return new{gallery=phone.Child("PhotoGallery").Int("NamingBully")!=0};
        var t=help.Child("HelpPose");
        var anim=root.Child("CharacterAnimation");
        var clip=anim.Read("clip") as string;
        return new{action=new{busy=true,position=Coords(t.Child("position")),yaw=Angle(t),
            clip,time=clip==null?0:anim.Child(clip).Num("time")}};
    }

    public string SchoolHelp(string input){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        if(input=="Begin"&&liveHelp==null&&PendingHelp() is Slot pending&&CanUseLocker(pending)&&
           root.Int("CanMove")!=0&&phone.Int("Show")==0){
            int before=notifications.Count;
            FirstCircle(pending)["fillAmount"]=0f;
            try{TickHelp(pending,.001f);}
            finally{FirstCircle(pending)["fillAmount"]=1f;}
            // The unavailable branch reports friendship progress through
            // a custom caption. Keep its meaning without parsing the text.
            if(pending.Int("Unable")!=0&&notifications.Count>before)
                notifications[^1]["noticeKind"]="Friendship";
        }else if(input=="A"&&liveHelp is Slot help&&help.Int("Offering")!=0&&phone.Int("Show")==0){
            TickHelp(help,.0001f,"A");
        }
        return JsonSerializer.Serialize(HelpView());
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolHelp(string input)=>live!.SchoolHelp(input);
}
