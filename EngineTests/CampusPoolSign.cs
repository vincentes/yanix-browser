using System.Text.Json;

sealed partial class Player
{
    public void TestPoolSign(string[] args){
        if(args.Contains("exception")){
            fuel=500000;
            Run("DateGlobals","set_Week",null,5);
            Run("DateGlobals","set_Weekday",null,4);
            Load("SchoolScene");
            Clock(30);
        }
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        var pose=root.Child("transform");
        void Stand(float x,float y,float z){
            pose["position"]=Vec(x,y,z);
            pose["rotation"]=Rotation(0f);
        }
        Stand(-39,0,59.43f);
        ObservePlayer(-39,0,59.43f,0,0,0,false,0,false,[]);
        JsonElement View(string json)=>JsonSerializer.Deserialize<JsonElement>(json);
        void Take(){
            var state=View(Carry("Take",PoolSignId));
            Console.WriteLine(state.GetProperty("sign"));
            EventRequire(state.GetProperty("grip").GetString()=="f02_carryBox_00"&&root.Read("PickUp")==PoolNotice&&!FreeSign,
                "Sign did not reach right hand");
        }
        var start=View(Carry("List",0));
        Console.WriteLine(start.GetProperty("sign"));
        EventRequire(FreeSign&&start.GetProperty("sign").GetProperty("caption").GetString()=="Sign","Missing sign prompt");
        if(args.Contains("armed"))Carry("Take",277223);
        Take();
        string? Drop(float[] at){
            var state=View(PoolSignMenu(1,at,[]));
            var message=state.GetProperty("message").GetString();
            EventRequire(state.GetProperty("notified").GetBoolean(),"Managed notification would be displayed twice");
            Console.WriteLine($"{message} {state.GetProperty("sign")}");
            return message;
        }
        schoolClock["Period"]=1;
        EventRequire(Drop([-39,1,60])=="Place sign at top of pool stairs"&&FreeSign&&manager.Int("PoolClosed")==0,
            "Sign did not return to floor");
        EventRequire(PoolNotice.Int("placed")==0&&Math.Abs(Angle(PoolNotice.Child("transform"))+2.3562)<.001f,
            "Dropping next to the original position should restore the upright sign");
        Take();
        Stand(-11f,4f,71.5f);
        schoolClock["Period"]=3;
        EventRequire(Drop([-11,4.8f,72])=="It's too late in the day for that"&&FreeSign&&manager.Int("PoolClosed")==0,
            "Sign placed after deadline");
        Take();
        schoolClock["Period"]=2;
        EventRequire(Drop([-9.99f,4.8f,72])=="Place sign at top of pool stairs"&&FreeSign&&manager.Int("PoolClosed")==0,
            "Out of bounds release accepted");
        Take();
        if(args.Contains("save"))ResumeWitnessFrame([-11,4,71.5f,0]);
        if(args.Contains("absent"))manager.ArrayOf("Students")[84]=null;
        manager.Child("OsanaPoolEvent")["enabled"]=1;
        EventRequire(Drop([-11,4.8f,72])=="Students will now avoid the pool"&&!FreeSign&&manager.Int("PoolClosed")==1&&
            manager.Child("OsanaPoolEvent").Int("enabled")==0&&PoolNotice.Child("PoolSign").Int("enabled")==1,"Sign failed to close the pool");
        if(args.Contains("save"))ResumeWitnessFrame([-11,4,71.5f,0]);
        EventRequire(PropXYZ(PoolNotice).SequenceEqual(new float[]{-11,4,72})&&Math.Abs(Angle(PoolNotice.Child("transform"))-MathF.PI/2)<.001f,
            "Sign did not snap to the stair transform");
        Carry("Take",PoolSignId);
        EventRequire(root.Read("PickUp")==null&&!FreeSign,"Closed sign taken");
        foreach(int i in Enumerable.Range(81,5)){
            if(!people.TryGetValue(i,out var p)||manager.ArrayOf("Students")[i]==null)continue;
            EventRequire(p.Plan[4].Action=="Eat"&&p.Plan[4].Place=="LunchSpot"&&p.Plan.All(a=>!a.Pool),"Pool lane not closed for "+i);
        }
        int reader=manager.Int("Eighties")==1&&args.Contains("exception")?15:81;
        var swimmer=people[reader];
        var a=swimmer.Script;
        Console.WriteLine($"Reader {a.Read("Name")} id={reader} girl={a.Int("GirlID")} schoolwear={a.Int("Schoolwear")} tasks={a.ArrayOf("Actions").Length}");
        a["Schoolwear"]=2;
        int phase=manager.Int("Eighties")==0?4:2;
        a["Phase"]=swimmer.Phase=phase;
        a.ArrayOf("Actions")[phase]=DialogueConstant("StudentActionType","Sunbathe");
        swimmer.Transform["position"]=Vec(-11,4,71);
        for(int i=0;i<49;i++)TickPoolSign(.1f);
        EventRequire(a.Int("MustChangeClothing")==0,"Responded before reading sign");
        TickPoolSign(.1f);
        TickPoolSign(.1f);
        Console.WriteLine($"reader={reader} phase={swimmer.Phase} girl={a.Int("GirlID")} return={a.Int("PoolReturn")} line={dialogueSubtitle.Child("Label").Read("text")}");
        if(reader==15)EventRequire(a.Int("PoolReturn")==0&&dialogueSubtitle.Child("Label").Read("text") as string=="This sign can't stop me, because I don't care.","Missing 1989 exception");
        else EventRequire(a.Int("PoolReturn")==1&&a.Int("MustChangeClothing")==1&&swimmer.Phase==phase+1&&
            (phase!=2||swimmer.Plan[2].Action=="Socialize"&&swimmer.Plan[6].Action=="Shoes"),"Swimmer did not return");
        EventRequire(dialogueSubtitle.Read("Speaker")==a,"Pool reaction attributed to wrong student");
        Console.WriteLine("POOLSIGN passed");
    }
}
