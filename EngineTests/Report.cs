using System.Numerics;

sealed partial class Player
{
    void TestReport(string[] args){
        var id=args.Contains("council")?86:46;
        var reporter=people[id];
        var r=reporter.Script;
        var teacher=(Slot)manager.ArrayOf("Teachers")[r.Int("Class")]!;
        var listener=people[teacher.Int("StudentID")];
        if(args.Contains("landline")){
            // Reproduce the last native report frame. The guard trigger must
            // affect only staff inside the phone's box, in both school eras.
            var outside=order.First(p=>p.Script.Int("Teacher")!=0&&p.Id!=listener.Id);
            PlaceWitness(reporter.Id,0,0,0);
            PlaceWitness(listener.Id,1,6,0);
            PlaceWitness(outside.Id,2.5f,3,0);
            PlaceWitness(22,0,3,0);
            r["Persona"]=17;r["Fleeing"]=1;r["ReportPhase"]=2;r["ReportTimer"]=5f;
            r["CurrentDestination"]=r.Child("Pathfinding")["target"]=reporter.Transform;
            manager["Reporter"]=r;
            var previous=reacting;
            try{
                reacting=reporter;
                FollowReactionRoute(reporter,.1f);
            }finally{reacting=previous;}
            EventRequire(police.Int("Called")==1&&r.Int("ReportPhase")==3,"Landline report did not finish");
            EventRequire(teacher.Int("Guarding")==1&&teacher.Int("ReportPhase")==6&&teacher.Int("Routine")==0&&
                teacher.Child("Pathfinding").Int("canMove")==0&&outside.Script.Int("Guarding")==0&&people[22].Script.Int("Guarding")==0,
                "Landline guard trigger missed or exceeded its bounds");
            return;
        }
        PlaceWitness(22,0,.8f,MathF.PI);
        PlaceWitness(reporter.Id,0,-2.2f,0);
        PlaceWitness(listener.Id,-7,-4,0);
        int[] hide=order.SelectMany(p=>new[]{p.Id,22*256+p.Id}).ToArray();
        int[] before=hide.Where(n=>n!=22*256+id).ToArray();
        int[] after=before.Where(n=>n!=22*256+listener.Id).ToArray();
        ObservePlayer(0,0,-25,0,0,0,false,0,false,hide);
        Carry("Take",277223);
        _=Encounter(22,[]);
        Carry("Slot",0);
        root["bloodiness"]=root["WeaponTimer"]=root["MurderousActionTimer"]=0f;
        float[] frame=[3,0,-72,0,0,0,0,0,0];
        Vector3? anchor=null;
        float drift=0;
        int listening=0;
        bool inspected=false;
        for(int f=0;f<460;f++){
            int[] mask=teacher.Int("ReportPhase")>=2?after:before;
            // The original controller must interrupt this normal walking path.
            if(f==50){
                listener.Path=[listener.Position+Vector3.UnitX*(-17)];
                listener.Arrived=false;listener.Next=0;
            }
            _=ReactionFrame(.1f,frame,mask);
            if(teacher.Int("ListeningToReport")!=0&&r.Int("ReportPhase")==1){
                if(++listening==23&&args.Contains("save")){
                    ResumeWitnessFrame(frame);
                    reporter=people[id];
                    listener=people[listener.Id];
                    teacher=listener.Script;
                    r=reporter.Script;
                }
                anchor??=listener.Position;
                drift=Math.Max(drift,Vector3.Distance(anchor.Value,listener.Position));
                var to=reporter.Position-listener.Position;
                if(listening>5)EventRequire(MathF.Cos(listener.Yaw-MathF.Atan2(to.X,to.Z))>.98f,
                    "Teacher ignored the speaker");
            }
            inspected|=teacher.Int("ReportPhase")==3&&teacher.Int("WitnessedCorpse")!=0;
            if(teacher.Int("ReportPhase")==6)break;
        }
        EventRequire(listening is >=49 and <=54,"Wrong listening duration "+listening);
        EventRequire(drift<.05f,"Teacher walked away while hearing a report");
        EventRequire(inspected&&police.Int("Called")!=0&&teacher.Int("ReportPhase")==6,"Inspection never finished");
        Console.WriteLine($"Witness {id} reported to teacher {listener.Id} in {listening*.1f:F1}s, drift={drift:F3}");
    }
}
