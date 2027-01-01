using System.Numerics;

sealed partial class Player
{
    // Transient attention is reset on scene restore. Only the facts learned
    // during a completed exchange belong in the player's save.
    sealed class StudentAttention
    {
        public Concern? Memory;
        public float Scan,Delay,Focus,Rest,Hesitate,NoticeDelay;
        public bool Looking;
        public readonly float[] Gaze=new float[2];
    }
    sealed class Exchange(Resident speaker,Resident listener)
    {
        public readonly Resident Speaker=speaker,Listener=listener;
        public float Time;
    }
    readonly List<Exchange> exchanges=[];
    static float InitialDelay(Resident p)=>(VoiceOf(p.Script) switch{
        Manner.Wary=>.16f,Manner.Quiet=>.48f,Manner.Curious=>.24f,_=>.33f
    })+p.Id%5*.037f;

    static bool WaryOfPlayer(Resident p)=>p.Attention.Memory is {Answer:not Reply.Reassured};
    bool TrustedBy(Resident p)=>p.Id is >=2 and <90&&Familiar(p.Script);
    float ComfortDistance(Resident p){
        var m=p.Attention.Memory;
        if(m==null||m.Answer==Reply.Reassured)return 0;
        float space=m.Answer==Reply.Dismissed?.25f:m.Source==p.Id?.17f:.10f;
        if(VoiceOf(p.Script)==Manner.Quiet)space+=.07f;
        return TrustedBy(p)?space*.6f:space;
    }
    bool CanGlance(Resident p){
        var s=p.Script;
        return !p.Finished&&!p.Paused&&p.Id is >=2 and <90&&p.Pose is 1 or 4&&!p.Current.Sport&&
            (p.Pose==1||p.Current.Action is "Socialize" or "Gossip" or "Follow" or "Club" or "Stand" or "Idle")&&
            s.Int("Routine")!=0&&s.Int("Teacher")==0&&s.Int("Blind")==0&&s.Int("TemporarilyBlind")==0&&
            s.Int("Distracted")==0&&s.Int("DeathType")==0&&
            s.Child("gameObject").Int("active")!=0&&!ReactionBusy(p)&&!ProximityBusy(p)&&!HearingBusy(p)&&!reactions.ContainsKey(p.Id);
    }
    static void Glance(Resident p,Vector3 offset,float height){
        float yaw=MathF.IEEERemainder(MathF.Atan2(offset.X,offset.Z)-p.Yaw,MathF.Tau);
        float pitch=MathF.Atan2(offset.Y+height-(p.Script.Int("Male")!=0?1.59f:1.50f),MathF.Sqrt(offset.X*offset.X+offset.Z*offset.Z));
        p.Attention.Gaze[0]=Math.Clamp(yaw,-1.12f,1.12f);
        p.Attention.Gaze[1]=Math.Clamp(pitch,-.43f,.43f);
        p.Attention.Looking=true;
    }
    static void GlanceAt(Resident p,Resident other)=>Glance(p,other.Position-p.Position,other.Script.Int("Male")!=0?1.59f:1.50f);

    // Give priority to authored pairs. Other students may confide in their
    // own club or a classmate at a scheduled social gathering.
    int Closeness(Resident p,Resident q){
        var a=p.Script;var b=q.Script;
        if(p.Leader==q.Id||q.Leader==p.Id||a.Read("Partner")==b||b.Read("Partner")==a)return 3;
        int club=a.Int("Club");
        if(club is >0 and <=15&&club==b.Int("Club"))return 2;
        return a.Int("Class")>0&&a.Int("Class")==b.Int("Class")&&SocialAction(p)&&SocialAction(q)?1:0;
    }
    bool WithinEarshot(Resident p,Resident q){
        var offset=q.Position-p.Position;
        if(MathF.Abs(offset.Y)>.48f||offset.LengthSquared() is <.16f or >3.24f)return false;
        // Do not hold a conversation with a student walking away.
        float side=-.28f*offset.Length();
        if(offset.X*MathF.Sin(p.Yaw)+offset.Z*MathF.Cos(p.Yaw)<side||
           -offset.X*MathF.Sin(q.Yaw)-offset.Z*MathF.Cos(q.Yaw)<side)return false;
        return nav!.CanWalk(p.Position,q.Position,exact:true)&&!ShutDoorBetween(p.Position,q.Position);
    }
    void StartWarning(Resident p){
        var a=p.Attention;
        if(a.Memory is not {Answer:Reply.Pending,Told:false} m||m.Source!=p.Id||m.Day!=SocialDay||
            a.Scan>0||a.Looking)return;
        a.Scan=.63f+p.Id%5*.11f;
        if(!CanGlance(p)||p.Script.Int("NoTalk")!=0||TrustedBy(p)&&m.Kind<=Incident.Trespass)return;
        Resident? friend=null;
        int first=0;
        float best=3.24f;
        foreach(var q in order){
            if(q==p||q.Attention.Memory!=null||q.Attention.Looking)continue;
            var distance=Vector3.DistanceSquared(q.Position,p.Position);
            if(distance>3.24f||!CanGlance(q)||q.Script.Int("NoTalk")!=0)continue;
            int rank=Closeness(p,q);
            if(rank==0||rank<first||rank==first&&distance>=best||!WithinEarshot(p,q))continue;
            first=rank;best=distance;friend=q;
        }
        if(friend==null)return;
        GlanceAt(p,friend);GlanceAt(friend,p);
        exchanges.Add(new(p,friend));
    }

    void AdvanceWarnings(float dt){
        for(int i=exchanges.Count-1;i>=0;i--){
            var pair=exchanges[i];
            var p=pair.Speaker;var q=pair.Listener;
            if(p.Attention.Memory is not {Told:false,Answer:Reply.Pending} m||q.Attention.Memory!=null||
                !CanGlance(p)||!CanGlance(q)||p.Script.Int("NoTalk")!=0||q.Script.Int("NoTalk")!=0||!WithinEarshot(p,q)){
                p.Attention.Scan=2;
                exchanges.RemoveAt(i);
                continue;
            }
            GlanceAt(p,q);GlanceAt(q,p);
            float start=pair.Time;
            pair.Time+=dt;
            if(start<.34f&&pair.Time>=.34f&&Vector3.DistanceSquared(playerPosition,p.Position)<8*8)
                QueueWhisper(p.Position);
            if(pair.Time<(VoiceOf(p.Script)==Manner.Quiet?1.85f:1.28f))continue;
            // Lasting hearsay is single-hop and carries its source. It never
            // invokes UpdateVision or the reputation and witness controllers.
            KeepConcern(p,m with{Told=true});
            KeepConcern(q,m with{Told=true});
            q.Attention.Delay=.23f;
            q.Attention.Rest=q.Attention.Focus=0;
            exchanges.RemoveAt(i);
        }
    }

    // The original group routine owns the line and body animation. A nearby
    // listener briefly looks up once the speaker has actually begun a line.
    void ListenToGroup(Resident speaker){
        if(!speaker.Arrived||speaker.Pose!=4||speaker.Script.Int("GroupMotion")==0||
            Vector3.DistanceSquared(playerPosition,speaker.Position)>12*12)return;
        float age=speaker.Script.Num("SpeechAge");
        if(age is <=0 or >1.6f||!CanGlance(speaker)||!SocialAction(speaker))return;
        foreach(var q in order){
            var a=q.Attention;
            if(q==speaker||!q.Arrived||q.Pose!=4||a.Looking||age<a.NoticeDelay||age>a.NoticeDelay+.81f||
                Vector3.DistanceSquared(q.Position,speaker.Position)>3.24f||q.Script.Int("GroupMotion")==0||
                !CanGlance(q)||!SocialAction(q)||!WithinEarshot(q,speaker))continue;
            GlanceAt(q,speaker);
        }
    }

    void PauseAttention(){
        foreach(var pair in exchanges)pair.Speaker.Attention.Scan=2;
        exchanges.Clear();
        foreach(var p in order){
            var a=p.Attention;
            a.Looking=false;
            a.Delay=a.NoticeDelay;
            a.Hesitate=a.Focus=0;
        }
    }

    void TickAttention(float dt){
        if(dt<=0)return;
        if(!observing||root.Int("Noticed")!=0||manager.Int("GameOverIminent")!=0||OverheadShot||
            manager.Int("MissionMode")!=0||root.Int("Talking")!=0){
            PauseAttention();
            return;
        }
        foreach(var p in order){
            p.Attention.Looking=false;
            p.Attention.Hesitate=Math.Max(0,p.Attention.Hesitate-dt);
        }
        AdvanceWarnings(dt);
        foreach(var p in order){
            var a=p.Attention;
            a.Scan=Math.Max(0,a.Scan-dt);
            StartWarning(p);
        }
        foreach(var p in order){
            var a=p.Attention;
            if(a.Looking)continue;
            if(a.Rest>0){a.Rest-=dt;continue;}
            var offset=playerPosition-p.Position;
            float distance=offset.LengthSquared();
            bool wary=WaryOfPlayer(p);
            bool nearby=distance<=1.85f*1.85f||wary&&distance<=4.7f*4.7f||distance<=3.3f*3.3f&&TrustedBy(p);
            if(!nearby||MathF.Abs(offset.Y)>1.4f||!CanGlance(p)||
                root.Read("Mask")!=null||!SeesPlayer(p)){
                a.Delay=a.NoticeDelay;
                a.Focus=0;
                continue;
            }
            if(a.Focus<=0){
                a.Delay-=dt;
                if(a.Delay>0)continue;
                a.Delay=a.NoticeDelay;
                var voice=VoiceOf(p.Script);
                a.Focus=wary?(voice==Manner.Quiet?.48f:1.13f):voice==Manner.Curious?.53f:.31f;
                if(wary&&p.Pose==1&&distance<9)
                    a.Hesitate=TrustedBy(p)?.12f:voice==Manner.Quiet?.32f:.2f;
            }
            Glance(p,offset,playerStance==0?1.52f:playerStance==1?1.02f:.43f);
            a.Focus-=dt;
            if(a.Focus<=0)a.Rest=(wary?2.35f:6.4f)+p.Id%7*.25f;
        }
        foreach(var p in order)ListenToGroup(p);
    }
}
