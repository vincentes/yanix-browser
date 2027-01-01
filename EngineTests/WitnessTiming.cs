using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestWitnessTiming(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var p=people[21];
        var target=people[22];
        var viewer=p.Script;
        float distance=args.Contains("bonus")?viewer.Num("VisionDistance")+2f:3.2f;
        var at=new Vector3(0,0,-25);
        void Put(Resident resident,Vector3 where,float yaw){
            resident.Position=where;
            resident.Yaw=yaw;
            resident.Transform["position"]=Values(resident.Position);
            resident.Transform["rotation"]=Rotation(yaw);
            resident.Paused=true;resident.Path.Clear();resident.Next=0;
            if(args.Contains("locker")&&resident==p){resident.Paused=false;resident.Arrived=true;}
        }
        Put(target,at+Vector3.UnitZ*.9f,MathF.PI);
        Put(p,at-Vector3.UnitZ*distance,0);
        bool wall=args.Contains("wall"),late=args.Contains("after"),head=args.Contains("head");
        float[] player=[at.X,at.Y,at.Z,0,0,0,0,0,0,21,0,0,head?-1:1,1.52f];
        int[] hide=order.SelectMany(q=>new[]{q.Id,22*256+q.Id}).ToArray();
        int[] show=hide.Where(id=>id!=21&&id!=22*256+21).ToArray();
        ObservePlayer(at.X,0,at.Z,0,0,0,false,0,false,hide);
        Carry("Take",277223);
        using var initial=JsonDocument.Parse(Encounter(22,[],new(){{"f02_knifeHighSanityA_00",1.8f}},true));
        if(!initial.RootElement.TryGetProperty("motion",out _)||root.Int("Attacking")==0)throw new Exception("Sequence never started");
        if(target.Finished||police.Int("Corpses")!=0||viewer.Int("WitnessedMurder")!=0)throw new Exception("Resolved too soon");
        float dt=args.Contains("slow")?.125f:1f/30;
        int impacts=0,recognized=-1;
        for(int n=0;n<400&&liveAttack!=null;n++){
            bool exposed=n>=6&&!wall&&!late;
            if(head&&exposed)player[12]=1;
            ReactionFrame(dt,player,exposed||head?show:hide);
            if(viewer.Int("WitnessedMurder")!=0&&recognized<0)recognized=n;
            if(n<6&&recognized>=0)throw new Exception("Recognized through obstruction");
            using var step=JsonDocument.Parse(EncounterStep(dt));
            impacts=step.RootElement.GetProperty("impacts").GetInt32();
        }
        if(liveAttack!=null||!target.Finished||police.Int("Corpses")!=1||impacts==0)throw new Exception("Did not finish cleanly");
        if((late||wall)?recognized>=0:recognized!=6)throw new Exception("Unexpected recognition frame "+recognized);
        if(viewer.Num("VisionBonus")!=0)throw new Exception("Sight range leaked into routine");
        Carry("Slot",0);
        root["bloodiness"]=root["WeaponTimer"]=root["MurderousActionTimer"]=0f;
        player[0]=5;player[2]=-60;
        if(args.Contains("save")){
            string image=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[5,0,-60,0,-0.3,3,0,1]"))!;
            using var resume=JsonDocument.Parse(SchoolResume(1,image));
            var pose=resume.RootElement.GetProperty("fallen")[0];
            if(pose.GetProperty("id").GetInt32()!=22||pose.GetProperty("time").GetSingle()<=0||
                string.IsNullOrEmpty(pose.GetProperty("clip").GetString()))throw new Exception("Missing visual on restore");
            viewer=people[21].Script;
            if(fallenStudents.Count!=1||people[22].Script.Read("FallMotion") is not string)
                throw new Exception("Lost evidence on reload");
        }
        for(int i=0;i<14;i++)ReactionFrame(dt,player,wall?hide:show);
        if(late&&(viewer.Int("WitnessedCorpse")==0||viewer.Int("WitnessedMurder")!=0))
            throw new Exception("Discovery was confused with direct observation");
        if(wall&&(viewer.Int("WitnessedCorpse")!=0||viewer.Int("WitnessedMurder")!=0))
            throw new Exception("Discovery behind a wall");
        Console.WriteLine($"Timing passed witnessFrame={recognized} body={viewer.Int("WitnessedCorpse")} eyewitness={viewer.Int("WitnessedMurder")} impacts={impacts}");
    }
}
