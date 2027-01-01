using System.Text.Json;

sealed partial class Player
{
    void TestWitnessPhoto(string[] args){
        bool classic=manager.Int("Eighties")!=0,late=args.Contains("after");
        bool masked=args.Contains("masked"),pair=args.Contains("pair");
        bool sleuth=args.Contains("sleuth");
        int id=sleuth?57:81;
        PlaceWitness(22,0,.8f,MathF.PI);
        PlaceWitness(id,0,-2.2f,0);
        if(pair)PlaceWitness(82,0,-3.2f,0);
        int[] ids=pair?[id,82]:[id];
        int[] mask=order.SelectMany(p=>new[]{p.Id,22*256+p.Id}).Where(n=>!ids.Contains(n%256)).ToArray();
        ObservePlayer(0,0,-25,0,0,0,false,0,false,mask);
        Carry("Take",277223);
        _=Encounter(22,late?[]:ids);
        if(masked)root["Mask"]=new Slot();
        Carry("Slot",0);
        root["bloodiness"]=root["WeaponTimer"]=root["MurderousActionTimer"]=0f;
        float[] frame=[3,0,-72,0,0,0,0,0,0];
        float dt=args.Contains("slow")?.125f:.05f;
        bool held=false,saved=false,both=false;
        float flashAt=-1,upload=0,fill=1;
        string? lost=null;
        for(float t=0;t<18&&!SchoolLost;t+=dt){
            using var doc=JsonDocument.Parse(ReactionFrame(dt,frame,mask));
            var result=doc.RootElement;
            lost=result.GetProperty("loss").GetString();
            var chase=result.GetProperty("ui").GetProperty("chase");
            foreach(var motion in result.GetProperty("motions").EnumerateArray()){
                if(motion.GetProperty("id").GetInt32()!=id)continue;
                var phone=motion.GetProperty("phone");
                if(phone.ValueKind!=JsonValueKind.Object)continue;
                EventRequire(phone.GetProperty("retro").GetBoolean()==classic,"Wrong camera body for witness");
                held=true;
                if(flashAt<0&&phone.GetProperty("flash").GetBoolean())
                    flashAt=motion.GetProperty("time").GetSingle();
            }
            if(chase.ValueKind!=JsonValueKind.Object)continue;
            upload+=dt;
            var remaining=chase.GetProperty("fill").GetSingle();
            EventRequire(chase.GetProperty("id").GetInt32()==id&&remaining<=fill+.0001f,"Wrong phone countdown");
            fill=remaining;
            if(pair&&chase.GetProperty("others").EnumerateArray().Any(q=>q.GetProperty("id").GetInt32()==82))both=true;
            if(args.Contains("save")&&upload>3&&!saved){
                ResumeWitnessFrame(frame);
                saved=true;
            }
        }
        Console.WriteLine($"Witness phone held={held} flash={flashAt:F2} upload={upload:F2} fill={fill:F3} saved={saved} loss={lost}");
        if(classic&&!sleuth){
            EventRequire(!held&&flashAt<0&&upload==0&&lost!="Exposed","Modern phone in 1989");
            return;
        }
        float trigger=sleuth?2f:3.66666f;
        EventRequire(held&&flashAt>trigger-.00001f&&flashAt<=trigger+dt+.0001f,"Wrong photo frame");
        if(classic){
            EventRequire(upload==0&&lost!="Exposed","Analogue film started a phone upload");
            return;
        }
        EventRequire(MathF.Abs(upload-(sleuth?1/.075f:10f))<dt*2f&&fill<.02f,"Wrong reporting time");
        if(pair)EventRequire(both,"Second countdown missing");
        if(masked)EventRequire(people[id].Script.Child("Countdown").Int("MaskedPhoto")!=0,"Mask ignored at shutter time");
        EventRequire(late||masked?lost==null&&police.Int("Called")!=0:lost=="Exposed","Wrong photo result");
        if(args.Contains("save"))EventRequire(saved,"Missed save during phone report");
    }
}
