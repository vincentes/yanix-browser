using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    public void TestPocket(string[] args)
    {
        if(data.TryGetProperty("scan",out var grid))PrepareRoutes(grid.GetBytesFromBase64());
        var holder=keyHolder??throw new Exception("Missing gardening leader");
        var owner=holder.Script;
        var game=manager.Child("PickpocketMinigame");
        Console.WriteLine($"Pick {owner.Read("Name")} phase={holder.Phase} plan={string.Join(",",holder.Plan.Select(a=>a.Place))} duration={keyPatrolDuration:F2} alarm={owner.Num("Paranoia")}");
        int patrol=Array.FindIndex(holder.Plan,a=>a.Patrol.Length>1);
        if(patrol<0)throw new Exception("Missing gardening patrol");
        SetPhase(holder,patrol);
        holder.Position=At(holder.Destination!);holder.Yaw=Angle(holder.Destination!);
        holder.Next=holder.Path.Count;
        holder.Arrived=true;
        holder.Transform["position"]=Vec(holder.Position.X,holder.Position.Y,holder.Position.Z);
        holder.Transform["rotation"]=Rotation(holder.Yaw);
        var spot=holder.Position-new Vector3(MathF.Sin(holder.Yaw)*.6f,0,MathF.Cos(holder.Yaw)*.6f);
        int keyHints=0;
        JsonElement Step(string key="",float dt=.05f){
            var frame=JsonSerializer.Deserialize<JsonElement>(SchoolPocket(key,dt,spot.X,spot.Y,spot.Z,holder.Yaw));
            if(frame.GetProperty("pickup").ValueKind==JsonValueKind.Object){
                EventRequire(inventory.Int("ShedKey")!=0&&frame.GetProperty("pickup").GetProperty("title").GetString()=="Shed key","Early key hint");
                keyHints++;
            }
            return frame;
        }
        AdvancePocket(.05f);
        var start=Step();
        Console.WriteLine("Pick begin "+start);
        if(!start.GetProperty("available").GetBoolean())throw new Exception("No steal prompt");
        if(args.Contains("late")){
            for(int i=0;i<125;i++){holder.Wait+=.05f;AdvancePocket(.05f);}
        }
        for(int i=0;i<4;i++)Step("Y");
        if(Step().GetProperty("held").GetSingle()!=1)throw new Exception("Key prompt did not reset");
        for(int i=0;i<13&&!pocket!.Stealing;i++)Step("Y");
        var state=Step();
        Console.WriteLine("Pick active "+state);
        if(!state.GetProperty("active").GetBoolean()||root.Int("CanMove")!=0)throw new Exception("Challenge not active");
        int presses=0;
        for(int i=0;i<250&&pocket!.Stealing;i++){
            string button="";
            if(game.Int("ButtonID")>0&&!args.Contains("idle")){
                button=(string)game["CurrentButton"]!;
                if(args.Contains("wrong"))button=button=="A"?"B":"A";
                presses++;
            }
            state=Step(button);
        }
        Console.WriteLine($"Pick result {presses} keys. {state} Rep {rep.Num("PendingRep")} notices {SchoolNotice("")}");
        if(pocket!.Stealing||root.Int("CanMove")==0||root.Int("Caught")!=0||root.Int("Pickpocketing")!=0)
            throw new Exception("Did not recover");
        bool fail=args.Any(a=>a is "wrong" or "idle" or "late");
        EventRequire(keyHints==(fail?0:1),"Shed key pickup hint count "+keyHints);
        if(fail){
            if(inventory.Int("ShedKey")!=0||owner.Int("Alarmed")==0||rep.Num("PendingRep")>=0)throw new Exception("No alarm");
            if(args.Contains("hear"))VerifySoundAlarm(holder,false);
            for(int i=0;i<150;i++){
                if(args.Contains("hear"))ReactionFrame(.05f,[spot.X,spot.Y,spot.Z,holder.Yaw,0,0,0,0,0],[]);
                else AdvancePocket(.05f);
            }
            if(holder.Paused||owner.Int("Alarmed")!=0||owner.Int("Routine")==0)throw new Exception("Leader still alarmed");
            Console.WriteLine("Pick alarm cleared "+Step());
        }
        else{
            if(presses!=5||inventory.Int("ShedKey")==0||owner.Int("KeyStolen")==0||manager.Child("ShedDoor").Int("Locked")!=0||
               clubs.Child("Padlock").Int("active")!=0||Step().GetProperty("available").GetBoolean())
               throw new Exception("Door or inventory did not update");
            int door=data.GetProperty("pocket").GetProperty("door").GetInt32();
            if(Door(door,0,spot.X,spot.Y,spot.Z)!="[1,0]")throw new Exception("Shed door not open");
            Console.WriteLine("Pick shed door opened");
        }
    }
}
