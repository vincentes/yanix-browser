using System.Text.Json;

sealed partial class Player
{
    public void TestWeight(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        root.Child("transform")["position"]=Vec(11.2f,0,61);
        ObservePlayer(11.2f,0,61,0,0,0,false,0,false,[]);
        const float duration=6.166667f;
        JsonElement Start()=>JsonSerializer.Deserialize<JsonElement>(SchoolWeight(true,0,duration)).GetProperty("weight");
        var blocked=Start();
        Console.WriteLine(blocked);
        EventRequire(blocked.GetProperty("caption").GetString()=="Physical Stat Too Low"&&!LiftingWeight,"Physical stat requirement ignored");
        lesson[args.Contains("bonus")?"PhysicalBonus":"PhysicalGrade"]=1;
        root["Chased"]=1;Start();
        EventRequire(!LiftingWeight,"Weight picked up while being chased");
        root["Chased"]=0;
        if(args.Contains("armed"))Carry("Take",277223);
        if(args.Contains("carry"))WearableAction(277774,3,[]);
        string idle=(string)root["IdleAnim"]!;
        var start=Start();
        Console.WriteLine(start);
        EventRequire(LiftingWeight&&root.Int("CanMove")==0&&root.Read("PickUp")==null&&Equipped==null,
            "Weight did not begin lift");
        for(int i=0;i<184;i++){
            if(args.Contains("stop")&&i==18){
                manager["Stop"]=1;
                SchoolWeight(false,1f/30,duration);
                EventRequire(FreeWeight&&!LiftingWeight&&root.Read("PickUp")==null,"Interrupt left weight on hand");
                return;
            }
            SchoolWeight(false,1f/30,duration);
        }
        EventRequire(LiftingWeight&&root.Int("CanMove")==0,"Lift ended too soon");
        for(int i=0;i<3;i++)SchoolWeight(false,1f/30,duration);
        EventRequire(!LiftingWeight&&root.Int("CanMove")!=0&&root.Read("PickUp")==Heavy&&
            Heavy.Child("transform").Read("parent")==root.Read("LeftItemParent"),"Left-hand grip missing");
        if(args.Contains("save"))ResumeWitnessFrame([11.2f,0,61,0]);
        EventRequire(root.Read("PickUp")==Heavy,"Lost weight");
        var walk=JsonSerializer.Deserialize<JsonElement>(Move(11.2f,0,61,0,0,1,false,1f/30));
        Console.WriteLine(walk);
        EventRequire(walk[3].GetString()==root.Read("HeavyWalkAnim") as string,"Heavy walk missing");
        if(args.Contains("pool")){
            Run("YandereScript","EmptyHands",root);
            var anchor=Node(0,128224);
            Heavy.Child("transform")["parent"]=anchor;
            EventRequire(!FreeWeight&&root.Read("PickUp")==null,"Pool event did not receive weight");
        }else{
            Carry("Menu",1);
            EventRequire(FreeWeight&&Heavy.Int("placed")!=0&&root.Read("PickUp")==null,"Drop failed");
        }
        EventRequire(root.Int("HeavyWeight")==0&&root.Read("IdleAnim") as string==idle,"Original motion not restored");
        Console.WriteLine("WEIGHT passed");
    }
}
