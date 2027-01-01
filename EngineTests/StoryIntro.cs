using System.Text.Json;

sealed partial class Player
{
    public void TestStoryIntro(){
        Load("NewIntroScene");
        int frame=0;
        JsonElement At(double seconds){
            int target=(int)Math.Round(seconds*30);
            string snapshot="";
            while(frame<target){
                int count=Math.Min(90,target-frame);
                snapshot=Tick("",count,1f/30);
                frame+=count;
            }
            return JsonSerializer.Deserialize<JsonElement>(snapshot);
        }
        var before=At(179);
        var gesture=At(180.4);
        var pose=gesture.GetProperty("cast").GetProperty("Stalker");
        EventRequire(pose[0].GetString()=="f02_idleShort_00"&&
            pose[1].GetSingle()>before.GetProperty("cast").GetProperty("Stalker")[1].GetSingle(),
            "Finger-only animation replaced or paused the base pose");
        var layer=gesture.GetProperty("layers").GetProperty("Stalker")[0];
        EventRequire(layer[0].GetString()=="f02_clenchFist_00"&&layer[1].GetSingle()>.15f,
            "Repeated Play calls restarted the hand layer");
        for(int i=1;i<=3;i++){
            var cast=At(185.15+(i-1)*.8).GetProperty("cast");
            var a=cast.GetProperty("FlashAyano"+i);
            var b=cast.GetProperty("FlashOsana"+i);
            EventRequire(cast.EnumerateObject().Count()==2&&a[1].GetSingle()>.15f&&
                Math.Abs(a[1].GetSingle()-b[1].GetSingle())<.001f,"Incorrect intro pair "+i);
        }
        var corridor=At(206);
        var actress=corridor.GetProperty("cast").GetProperty("Corridor");
        EventRequire(corridor.GetProperty("sets").TryGetProperty("12067",out _)&&
            actress[0].GetString()=="f02_edgyTitleScreenIdle_00"&&actress[1].GetSingle()>10,
            "The actor did not travel with the corridor set");
        var montage=At(222);
        EventRequire(!montage.GetProperty("cast").TryGetProperty("Corridor",out _),
            "Corridor remained visible over the montage");
        Console.WriteLine("PASS intro body and hand layers, synchronized inserts, hallway and montage");
    }
}
