using System.Text.Json;

sealed partial class Player
{
    public void TestLocomotion()
    {
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        static void Check(bool condition,string why){
            if(!condition)throw new InvalidOperationException(why);
        }
        static void Close(float got,float expected,string why){
            Check(MathF.Abs(got-expected)<.0001f,$"{why}: expected {expected}, got {got}");
        }
        JsonElement Step(int stance,float h,float v,bool run=false,bool camera=false,float look=0,float dt=1f/60){
            var result=Move(-8,0,-70,look,h,v,run,dt,stance,camera);
            return JsonSerializer.Deserialize<JsonElement>(result);
        }
        void Size(float height,float center){
            var body=root.Child("MyController");
            Close(body.Num("radius"),.2f,"controller radius");
            Close(body.Num("height"),height,"controller height");
            Close(body.Child("center").Num("y"),center,"controller center");
        }
        Size(1.65f,.925f);
        foreach(var fps in new[]{10,15,20,30,60,120,144}){
            foreach(var (stance,run,speed,animation) in new[]{
                (0,false,1f,"WalkAnim"),(0,true,5f,"RunAnim"),(1,false,1f,"CrouchWalkAnim"),
                (1,true,2.5f,"CrouchRunAnim"),(2,false,.66666f,"CrawlWalkAnim")
            }){
                float forward=0,sideways=0;
                for(int frame=0;frame<fps;frame++){
                    var movement=Step(stance,0,1,run,dt:1f/fps);
                    sideways+=movement[0].GetSingle();
                    forward+=movement[1].GetSingle();
                    Check(movement[3].GetString()==(string?)root.Read(animation),animation);
                    Check(movement[5].GetInt32()==stance,"unexpected stance change");
                }
                Close(sideways,0,"drift");
                Close(forward,speed,$"{animation} at {fps} Hz");
            }
        }
        Size(.5f,.33333f);
        var rise=Step(2,0,1,true);
        Check(rise[5].GetInt32()==1,"sprint should raise a crawling player");
        Size(.9f,.55f);
        root["PhysicalGrade"]=3;
        root["SpeedBonus"]=2;
        var boosted=Step(1,0,1,true);
        Close(boosted[1].GetSingle()*60,3.75f,"crouching fitness boost");
        Close(Step(0,0,1,true)[1].GetSingle()*60,5.6f,"standing fitness boost");
        Size(1.55f,.875f);

        var strafe=Step(1,1,0,true,true,MathF.PI/2);
        Close(strafe[0].GetSingle(),0,"camera strafe axis");
        Close(strafe[1].GetSingle()*60,-1,"camera strafe direction");
        var aim=Step(2,0,.5f,camera:true);
        Close(aim[1].GetSingle()*60,.33333f,"camera analog movement");
        root["Selfie"]=1;
        var selfie=Step(0,1,1,camera:true);
        Close(selfie[0].GetSingle()*60,-1,"selfie strafe inversion");
        Close(selfie[1].GetSingle()*60,-1,"selfie forward inversion");
        root["Selfie"]=0;
        root["Frozen"]=1;
        var frozen=Step(0,0,1,true);
        Close(frozen[1].GetSingle(),0,"frozen player");
        root["Frozen"]=0;
        var crush=root.Child("Senpai");
        var original=crush["position"];
        crush["position"]=Vec(-8,0,-69.2f);
        Close(Step(0,0,1,true)[1].GetSingle()*60,1,"sprint suppression near Senpai");
        crush["position"]=original;

        Step(2,0,0);
        var encoded=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[-8,0,-70,0,0,2,0,1]"))!;
        ApplySchoolStance(0);
        var restored=JsonSerializer.Deserialize<JsonElement>(SchoolResume(1,encoded));
        Check(restored.GetProperty("stance").GetInt32()==2&&playerStance==2,"restore crawling posture");
        Size(.5f,.33333f);
        Close(Step(2,0,1)[1].GetSingle()*60,.66666f,"movement after resume");
        Console.WriteLine("Locomotion passed from 10 through 144 Hz, including stance, camera, sprint and resume.");
    }
}
