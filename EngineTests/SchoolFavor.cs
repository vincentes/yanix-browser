using System.Text.Json;
using System.Numerics;

sealed partial class Player
{
    public void SchoolFavorTest(string[] args){
        int choice=int.Parse(args[1]);
        int friend=args.Contains("rival")?11:22,victim=23;
        void Require(bool ok,string message){
            if(!ok)throw new InvalidOperationException(message);
        }
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        for(int i=0;i<640;i++)Advance(.2f);
        var source=people[friend];
        var target=people[victim];
        var student=source.Script;
        var loc=source.Position+new Vector3(.8f,0,.3f);
        root.Child("transform")["position"]=Vec(loc.X,loc.Y,loc.Z);
        if(!args.Contains("blocked")){
            Run("PlayerGlobals","SetStudentFriend",null,friend,1);
            manager.ArrayOf("StudentBefriended")[friend]=student["Friend"]=1;
        }
        Run("StudentGlobals","SetStudentPhotographed",null,victim,1);
        manager.ArrayOf("StudentPhotographed")[victim]=1;
        Require(student.Int("Indoors")!=0&&target.Script.Int("Indoors")!=0,"Locker changes did not finish.");
        string page="";
        JsonElement Press(string key){
            var s=JsonSerializer.Deserialize<JsonElement>(SchoolDialogue(friend,key));
            page=s.TryGetProperty("page",out var mode)?mode.GetString()!:"";
            return s;
        }
        JsonElement Status(int id=0)=>JsonSerializer.Deserialize<JsonElement>(SchoolFavor(id));
        Press("Open");Press("Select6");
        var favor=Press("A");
        if(args.Contains("blocked")){
            Require(favor.GetProperty("prefix").GetString()==""&&!favor.GetProperty("enabled")[5].GetBoolean(),"Favor given to a stranger.");
            return;
        }
        Require(favor.GetProperty("prefix").GetString()=="Favor","Wheel did not open.");
        Press("Select"+choice);
        var selection=Press("A");
        if(choice==3){
            // The third favor sector is Back. It returns to the normal
            // wheel, where Goodbye remains available outside the tutorial.
            Require(page=="Wheel"&&selection.GetProperty("prefix").GetString()==""&&
                selection.GetProperty("enabled")[3].GetBoolean(),"Back did not restore the regular wheel.");
            Press("B");Press("A");Press("A");
            Require(page==""&&root.Int("CanMove")!=0,"Could not leave after backing out of favors.");
            return;
        }
        if(choice==4){
            for(int k=0;k<(victim-1)/5;k++)Press("Down");
            for(int k=0;k<(victim-1)%5;k++)Press("Right");
            Press("A");
            Require(page=="Student","Target profile did not open.");
            Press("A");
        }
        for(int k=0;k<6&&page=="Reply";k++)Press("A");
        Require(page=="","Conversation did not close.");
        if(args.Contains("rival")){
            Require(student.Int("Following")==0&&root.Int("Followers")==0,"Rival ignored reputation requirement.");
            return;
        }
        if(choice==1){
            root.Child("transform")["position"]=Vec(-1.6f,0,25);
            var status=Status();
            Require(status.GetProperty("id").GetInt32()==friend&&status.GetProperty("caption").GetString()=="Stop","Follower not displayed.");
        }
        if(args.Contains("cancel")){
            Status(friend);
            Require(student.Int("Following")==0&&student.Int("Waiting")==0&&student.Int("Talking")==0&&root.Int("Followers")==0,"Stop during handoff failed.");
            return;
        }
        if(args.Contains("skip")){
            PassTime("Open");PassTime("Up");PassTime("A");
            for(int k=0;k<10&&schoolClock.Int("TimeSkip")!=0;k++)PassTime("Tick");
            Require(root.Int("Followers")==0&&student.Int("Following")==0&&student.Int("GoAway")==0&&student.Int("Distracting")==0&&target.Script.Int("TargetedForDistraction")==0,"Time skip did not release students.");
            return;
        }
        bool moved=false,stopped=false;
        var original=source.Position;
        for(int i=0;i<2200;i++){
            if(i==35&&args.Contains("save")){
                const string camera="[-1.6,0,25,1.24,-0.32,3.25,1.27,1]";
                var before=SchoolFavor(0);
                var data=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,camera))!;
                for(int k=0;k<180;k++)Advance(.1f);
                SchoolResume(1,data);
                source=people[friend];target=people[victim];student=source.Script;
                Require(SchoolFavor(0)==before,"The loaded request differs from the saved request.");
            }
            if(i==58&&args.Contains("stop"))Status(friend);
            if(i==58&&args.Contains("area"))root.Child("transform")["position"]=Vec(0,9,-27);
            Advance(.1f);
            if(Vector3.Distance(original,source.Position)>1)moved=true;
            if(choice==4&&target.Script.Int("Distracted")!=0)stopped=true;
            if(student.Int("GoAway")!=0||student.Int("Following")!=0||student.Int("Distracting")!=0)continue;
            bool manual=args.Contains("stop")||args.Contains("area");
            Require(manual?i==58:i>=80,"Unexpected favor duration.");
            Require(moved&&source.Destination==student.Read("CurrentDestination"),"The original assignment was not restored.");
            if(choice==4)Require(stopped&&target.Script.Int("TargetedForDistraction")==0&&target.Script.Int("Distracted")==0,
                "The other student did not resume after the conversation.");
            if(choice==1){
                var status=Status();
                Require(root.Int("Followers")==0&&status.GetProperty("id").GetInt32()==0&&
                    !string.IsNullOrWhiteSpace(status.GetProperty("speech").GetString()),"Farewell did not display.");
                for(int n=0;n<4;n++)Clock(90);
                Require(Status().GetProperty("speech").ValueKind==JsonValueKind.Null,"Farewell did not expire.");
            }
            Console.WriteLine($"Completed {choice} in {i*.1f:0.0}s and returned to {source.Current.Place}.");
            return;
        }
        throw new InvalidOperationException("Favor never completed.");
    }
}
