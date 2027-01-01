using System.Text.Json;

sealed partial class Player
{
    public void SchoolActivityTest(int student){
        int club=((Slot)manager.ArrayOf("Students")[student]!).Int("Club");
        int attendance=clubs.Int("ActivitiesAttended");
        if(data.TryGetProperty("scan",out var scan))PrepareRoutes(scan.GetBytesFromBase64());
        JsonElement Send(string command)=>JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(student,command));
        foreach(string command in "Club Select2 A A A A".Split(' '))Send(command);
        if(root.Int("Club")!=club)throw new InvalidOperationException("Club join failed.");
        PassTime("Open");for(int i=0;i<10;i++)PassTime("Up");
        PassTime("Right");PassTime("Right");for(int i=0;i<5;i++)PassTime("Up");
        PassTime("A");for(int i=0;i<74&&schoolClock.Int("TimeSkip")!=0;i++)PassTime("Tick");
        if(nav==null){
            foreach(var actor in pupils)if(actor.Int("Club")==club)
                actor["CurrentDestination"]=Schedule(actor).Skip(1).First(b=>b.Until>17).Target;
        }
        if(nav!=null&&club==6){
            var ready=order.Where(p=>p.Id is >=47 and <=50&&p.Arrived&&p.Current.Place=="Club"&&p.Current.Action=="Club").ToArray();
            if(ready.Length==0||ready.Any(p=>p.Script.Int("ClubAttire")==0))
                throw new InvalidOperationException("Martial arts partners did not change into club clothes.");
        }
        var leader=(Slot)manager.ArrayOf("Students")[student]!;
        Console.WriteLine("Activity "+student+" club "+club+" hour "+schoolClock.Num("HourTime")+
            " greeting "+ClubGreeting(leader)+" schedule "+(people.TryGetValue(student,out var p)?p.Current.Place+" "+p.Current.Action+" "+p.Position+" reached "+p.Arrived:"no navigation"));
        foreach(string command in "Club Select5 A A A".Split(' '))Send(command);
        var response=Send("A");
        Console.WriteLine("Page "+response);
        if(response.GetProperty("page").GetString()!="Activity"||clubs.Int("ActivitiesAttended")!=attendance+1)throw new InvalidOperationException("Club attendance did not change.");
        if(nav!=null&&club==9){
            var poses=new HashSet<int>();
            for(int n=0;n<400;n++){
                var frame=JsonSerializer.Deserialize<float[][]>(ClubSportFrame(.15f))!;
                foreach(var member in frame){
                    int pose=(int)member[5];
                    poses.Add(pose);
                    var lane=people[(int)member[0]].Current.Patrol;
                    if(pose!=9)continue;
                    int index=Math.Clamp(people[(int)member[0]].Waypoint,1,2);
                    var start=At(lane[index-1]);
                    var end=At(lane[index]);
                    if(member[1]<Math.Min(start.X,end.X)-1||member[1]>Math.Max(start.X,end.X)+1||
                       member[3]<Math.Min(start.Z,end.Z)-1||member[3]>Math.Max(start.Z,end.Z)+1||
                       Math.Abs(member[2]-end.Y)>.5f)
                        throw new InvalidOperationException($"Athlete {member[0]} left assigned lane {start}->{end} while swimming at {member[1]},{member[2]},{member[3]}.");
                }
            }
            Console.WriteLine("Pool poses "+string.Join(" ",poses));
            if(!poses.IsSupersetOf([8,9,10]))throw new InvalidOperationException("The sports team did not complete a dive, swim and exit.");
        }
        if(!Send("A").GetProperty("ended").GetBoolean())throw new InvalidOperationException("Club result not accepted.");
        Console.WriteLine("Results "+EndSchool("Results"));
        for(int n=0;n<36&&scene=="SchoolScene";n++){
            var result=EndSchool("Continue");
            Console.WriteLine("Report "+result[..Math.Min(115,result.Length)]);
        }
        Console.WriteLine("Returned "+scene+" club "+Run("ClubGlobals","get_Club",null)+" attendance "+Run("ClubGlobals","get_ActivitiesAttended",null));
        if(scene!="HomeScene"||I(Run("ClubGlobals","get_Club",null))!=club||I(Run("ClubGlobals","get_ActivitiesAttended",null))!=attendance+1)
            throw new InvalidOperationException("Club results not preserved.");
    }
}
