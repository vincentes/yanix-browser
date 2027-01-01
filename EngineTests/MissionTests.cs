using System.Text.Json;

sealed partial class Player{
    // Isolate the original objective rules from the separate interaction tests.
    internal void CheckObjectives(string test){
        Console.WriteLine("Mission tick "+test+" "+Clock(45));
        if(test is not("objective" or "failedMission" or "multi"))return;
        if(test=="failedMission")rep["PendingRep"]=-101f;
        else if(test=="multi"){
            int[] methods=[8,3,7,5,1,6,10];
            for(int i=1;i<mission.ArrayOf("Target").Length;i++){
                int id=I(mission.ArrayOf("Target")[i]);
                if(id==0)continue;
                var p=(Slot)manager.ArrayOf("Students")[id]!;
                p["DeathType"]=methods[I(mission.ArrayOf("Method")[i])];
                Clock(1);
            }
        }else {
            int id=mission.Int("TargetID");
            var p=(Slot)manager.ArrayOf("Students")[id]!;
            p["DeathType"]=8;
            p["DeathCause"]=1;
        }
        Console.WriteLine("Fixture "+test+" "+Clock(12));
        if(test!="failedMission"){
            if(mission.Child("ExitPortal").Int("active")==0)throw new Exception("Exit unavailable");
            Console.WriteLine("Outcome "+test+" "+MissionButton("Exit"));
            if(mission.Int("Phase")!=4||mission.Int("GameOverPhase")!=0)throw new Exception("Exit failed");
        }
        else if(mission.Int("GameOverID")!=14)throw new Exception("Reputation failed to trigger game over");
        Console.WriteLine("Outcome menu "+test+" "+MissionButton(test=="objective"?"A":test=="multi"?"X":"B"));
    }
}
