using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    public void TestAugmented(string[] args)
    {
        if(data.TryGetProperty("scan",out var grid))PrepareRoutes(grid.GetBytesFromBase64());
        JsonElement CameraControl(string input)=>JsonSerializer.Deserialize<JsonElement>(SchoolCamera(input,0));
        var enemy=manager.Child("MiyukiEnemy");
        var open=CameraControl("Open");
        if(manager.Int("Eighties")!=0){
            if(open.GetProperty("available").GetBoolean()||augmented!=null)throw new Exception("AR available in 1989");
            Console.WriteLine("AR disabled in 1989");
            return;
        }
        if(!CameraControl("AR").GetProperty("augmented").GetBoolean())throw new Exception("Camera layer did not open");
        var spawn=enemy.ArrayOf("SpawnPoints");
        for(int i=0;i<spawn.Length;i++){
            var spot=(Slot)spawn[i]!;
            var point=Pos(spot.Child("localPosition"));
            string View(float offset,float height)=>JsonSerializer.Serialize(new[]{point.X,point.Y+height,point.Z-offset,0f,0f,0f,1f});
            var camera=View(3,1.49f);
            if(i==0){
                SchoolAugmented(View(8,1.49f),true);AdvanceAugmented(1.2f);
                if(enemy.Int("Health")!=50)throw new Exception("Missile failed to expire at range");
            }
            for(int n=0;n<50;n++){
                SchoolAugmented(camera,true);
                AdvanceAugmented(.05f);
            }
            AdvanceAugmented(.8f);
            if(enemy.Child("Enemy").Int("active")!=0||enemy.Int("Health")!=50||enemy.Int("ID")!=(i+1)%spawn.Length)
                throw new Exception("No target change");
            var frame=JsonSerializer.Deserialize<JsonElement>(SchoolAugmented(camera,false));
            if(!frame.GetProperty("effects").EnumerateArray().Any(e=>e.GetProperty("type").GetString()=="burst"))
                throw new Exception("No defeat effect");
            AdvanceAugmented(5f);
            if(enemy.Child("Enemy").Int("active")==0)throw new Exception("No respawn");
            var next=JsonSerializer.Deserialize<JsonElement>(SchoolAugmented(camera,false)).GetProperty("body");
            Console.WriteLine($"AR station {i+1} cleared. Next target at {next[0]}, {next[1]}, {next[2]}");
        }
        var team=order.Where(a=>a.Plan.Any(b=>b.Action=="Miyuki")).ToArray();
        foreach(var p in team){
            int phase=Array.FindIndex(p.Plan,b=>b.Action=="Miyuki");
            SetPhase(p,phase);
            p.Position=At(p.Destination!);p.Yaw=Angle(p.Destination!);
            p.Arrived=true;p.Next=p.Path.Count;
            p.Transform["position"]=Vec(p.Position.X,p.Position.Y,p.Position.Z);
            p.Transform["rotation"]=Rotation(p.Yaw);
            p.Script["Distracted"]=1;
        }
        if(team.Length!=0){
            AdvanceAugmented(3f);
            if(enemy.Int("Health")!=50)throw new Exception("Distracted student kept playing");
            foreach(var p in team)p.Script["Distracted"]=0;
            for(int n=0;n<280;n++)AdvanceAugmented(.1f);
            if(enemy.Int("ID")!=1||team.Any(p=>p.Arrived))throw new Exception("Gaming club did not move to new target");
            Console.WriteLine($"AR {team.Length} scheduled students followed the active location");
        }
        if(CameraControl("Selfie").GetProperty("augmented").GetBoolean()||
           CameraControl("AR").GetProperty("augmented").GetBoolean())throw new Exception("Camera overlay persisted");
        CameraControl("Selfie");
        CameraControl("AR");CameraControl("AR");
        if(root.Int("AR")!=0)throw new Exception("AR toggle failed");
        SchoolCamera("Close",0);
        if(root.Int("Aiming")!=0||scale!=1)throw new Exception("Camera did not close");
        Console.WriteLine("AR camera and controls restored");
    }
}
