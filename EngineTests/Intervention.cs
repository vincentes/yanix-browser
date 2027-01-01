using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // No forced witness flags. Feed the live attack, sight and manager clocks.
    void TestIntervention(string[] args){
        bool cancel=args.Contains("cancel"),coward=args.Contains("coward"),wall=args.Contains("wall");
        bool evidence=args.Contains("evidence"),obstacle=args.Contains("obstacle");
        bool authority=args.Contains("teacher")||args.Contains("council");
        int[] ids=authority?[args.Contains("teacher")?91:86]:evidence?[21]:[21,23,24,coward?32:25];
        float dt=args.Contains("slow")?.125f:1f/30;
        var origin=WitnessOrigin;
        int i=0;
        foreach(var id in ids){
            float x=(i++-(ids.Length-1)/2f)*.72f;
            PlaceWitness(id,x,-2.2f,MathF.Atan2(-x,2.2f));
        }
        PlaceWitness(22,0,.8f,MathF.PI);
        float[] frame=[origin.X,0,origin.Z,0,0,0,0,0,0,0,0,1.5f,-28,0];
        int[] hide=order.SelectMany(p=>new[]{p.Id,22*256+p.Id}).ToArray();
        int[] show=hide.Where(id=>!ids.Contains(id%256)).ToArray();
        ObservePlayer(0,0,-25,0,0,0,false,0,false,hide);
        Carry("Take",277223);
        _=Encounter(22,[],new(){{"f02_knifeHighSanityA_00",1.8f}},true);
        int[] mask=wall||evidence?hide:show;
        for(int f=0;liveAttack!=null&&f<450;f++){
            using var step=JsonDocument.Parse(ReactionFrame(dt,frame,mask));
            EventRequire(step.RootElement.GetProperty("notice").ValueKind==JsonValueKind.Null,"Premature intervention");
            _=EncounterStep(dt);
        }
        EventRequire(liveAttack==null&&fallenStudents.Count==1,"Attack did not finish");
        if(evidence){
            Carry("Slot",0);
            root["bloodiness"]=root["WeaponTimer"]=root["MurderousActionTimer"]=0f;
            var body=fallenStudents.Single();
            var viewer=people[21].Script;
            void Check(float away,int count,int[] blocked){
                frame[0]=body.Position.X+away;frame[2]=body.Position.Z;
                for(int step=0;step<3;step++){
                    ReactionFrame(dt,frame,blocked);
                    EventRequire(root.Int("NearBodies")==count,"Wrong active body count at "+away);
                }
            }
            Check(2.1f,0,hide);
            Check(1f,1,hide);
            EventRequire(root.Int("NearestCorpseID")==22,"Wrong nearest body");
            if(args.Contains("save")){
                ResumeWitnessFrame(frame);
                viewer=people[21].Script;
                body=fallenStudents.Single();
                Check(1f,1,hide);
            }
            Check(2.1f,0,hide);
            Check(.5f,1,show);
            EventRequire(viewer.Int("WitnessedCorpse")!=0&&viewer.Int("WitnessedMurder")==0,"Misidentified a clean bystander");
            root["bloodiness"]=50f;
            Check(.5f,1,show);
            EventRequire(viewer.Int("WitnessedMurder")!=0,"Missed evidence beside a body");
            Console.WriteLine("Body radius and evidence recognition passed");
            return;
        }
        if(wall||coward){
            for(int f=0;f<12;f++)ReactionFrame(dt,frame,mask);
            if(coward)EventRequire(people[32].Script.Int("PinningDown")==0,"Coward joined the group");
            EventRequire(manager.Int("PinningDown")==0,"Ineligible witness joined");
            EventRequire(police.Int("Witnesses")== (wall?0:4),"Witness count changed");
            return;
        }
        if(!authority)EventRequire(manager.Int("PinningDown")!=0,"Missing group");
        if(cancel)people[23].Script["Attacked"]=1;
        if(!authority)frame[3]=.6f;
        float overhead=0,elapsed=0;
        bool approached=false,aligned=false,pushed=false,saved=false;
        string? lost=null;
        while(elapsed<18&&!SchoolLost){
            if(obstacle&&!pushed)frame=[..frame,-1,-.4f,0,-25,0];
            using var doc=JsonDocument.Parse(ReactionFrame(dt,frame,mask));
            var result=doc.RootElement;
            lost=result.GetProperty("loss").GetString();
            var notice=result.GetProperty("notice");
            var contact=result.GetProperty("contact");
            if(cancel){
                EventRequire(manager.Int("PinningDown")==0&&manager.Int("PinPhase")==0&&root.Int("CanMove")!=0,
                    "Group did not release the player after losing a witness");
                return;
            }
            elapsed+=dt;
            if(authority)continue;
            EventRequire(contact.GetProperty("freeze").GetBoolean(),"Player moved during group intervention");
            if(obstacle&&!pushed){
                frame[0]=contact.GetProperty("position")[0].GetSingle();
                EventRequire(frame[0]>.001f,"Wall contact failed to displace player");
                frame=frame[..14];pushed=true;
            }
            var clip=notice.GetProperty("clip").GetString();
            if(notice.GetProperty("camera").ValueKind==JsonValueKind.Null){
                EventRequire(clip=="f02_pinDownPanic_00","Missing panic");
                approached|=manager.Int("PinPhase")==2;
                continue;
            }
            if(overhead==0)overhead=elapsed;
            EventRequire(clip=="f02_pinDown_00","Wrong player motion "+clip+" at "+elapsed+"s");
            if(!saved&&args.Contains("save")&&elapsed-overhead>1){
                ResumeWitnessFrame(frame);
                EventRequire(root.Int("CanMove")==0&&OverheadShot,"Resume interrupted the group");
                saved=true;
            }
            if(elapsed-overhead<2.5f||aligned)continue;
            var marks=manager.ArrayOf("PinDownSpots");
            var used=new HashSet<int>();
            foreach(int id in ids){
                var p=people[id];var s=p.Script;
                int slot=s.Int("PinDownID");
                EventRequire(slot is >0 and <=4&&used.Add(slot),"Duplicated mark");
                var mark=(Slot)marks[slot]!;
                var motion=(s.Int("Male")==0?"f02_":"")+"pinDown_0"+slot;
                EventRequire(reactions[id].Clip==motion&&reactions[id].Time>2&&
                    MathF.Abs(reactions[id].Time-notice.GetProperty("age").GetSingle())<.001f,"Missing or desynchronized "+motion);
                EventRequire(Vector3.Distance(At(mark),p.Position)<.1f&&MathF.Cos(p.Yaw-Angle(mark))>.99f,
                    "Witness is not aligned with the player");
            }
            aligned=true;
        }
        Console.WriteLine($"Witness outcome {lost} duration={elapsed:F2} shot={elapsed-overhead:F2}");
        EventRequire(SchoolLost,"Witness intervention never resolved");
        if(authority){
            EventRequire(args.Contains("teacher")?lost=="Apprehended":lost is "Expelled" or "Arrested","Authority response");
            EventRequire(people[ids[0]].Script.Int("Spraying")==0,"Unfinished council action");
            return;
        }
        if(args.Contains("save"))EventRequire(saved,"Missed save during overhead shot");
        EventRequire(approached&&aligned&&lost=="Apprehended"&&MathF.Abs(elapsed-overhead-5)<dt*1.1f,
            "Wrong group result or camera timing");
    }
}
