using System.Text.Json;

sealed partial class Player
{
    internal void JoinPhotoClubForTest()=>root["Club"]=DialogueConstant("ClubType","Photography");
}

static class SchoolPanels
{
    static JsonElement Parse(string s)=>JsonSerializer.Deserialize<JsonElement>(s);
    public static void VerifyPhotos(Player player,bool classic){
        JsonElement Camera(string key,int id=0)=>Parse(player.SchoolCamera(key,id));
        JsonElement Phone(string key)=>Parse(player.SchoolPhone(key));
        static void Check(bool ok,string what){if(!ok)throw new InvalidDataException(what);}
        var album=Parse(player.PhotoSummary("{}"));
        Check(album.GetProperty("available").GetBoolean()!=classic,"Camera eligibility");
        Check(Camera("Open").GetProperty("available").GetBoolean()!=classic,"Camera launch");
        if(classic){
            player.JoinPhotoClubForTest();
            Check(Camera("Open").GetProperty("available").GetBoolean(),"Photography club camera");
        }else{
            Check(Camera("Selfie").GetProperty("selfie").GetBoolean(),"Selfie camera");
            Check(Camera("Guide").GetProperty("guide").GetBoolean(),"Selfie guide");
            Camera("Snap");Camera("Review");
            Check(Camera("X").GetProperty("page").GetString()=="","Unidentified photo");
            Camera("B");Camera("Close");
            Camera("Open");
        }
        Camera("Snap",21);
        var review=Camera("Review");
        Check(review.GetProperty("recognized").GetBoolean(),"Student recognition");
        Check(review.GetProperty("caption").GetString() is string caption&&caption.StartsWith("Photo of: ")&&
              caption.Length>"Photo of: ".Length&&!caption.Contains("????"),"Missing student name");
        Check(Camera("X").GetProperty("page").GetString()=="Student","Student lookup");
        Check(Phone("Open").GetProperty("show").GetBoolean(),"Student information");
        Camera("Close");
        Camera("Open");Camera("Snap",-21);
        var blocked=Camera("Review");
        Check(!blocked.GetProperty("recognized").GetBoolean()&&blocked.GetProperty("subject").GetInt32()==0&&
              blocked.GetProperty("caption").GetString()=="Photo of: Blocked Face","Back of head leaked an identity");
        Check(Camera("X").GetProperty("page").GetString()=="","Blocked-face lookup");
        Camera("B");Camera("Close");
        if(classic)return;
        Camera("Open");Camera("Snap",1);Camera("Review");
        var saved=Camera("A");
        Check(saved.GetProperty("slot").GetInt32()==1,"Photo slot");
        Check(saved.GetProperty("flags")[1].GetInt32()==1,"Senpai photo");
        Camera("Close");
        var metadata=new Dictionary<int,int[]>{{1,[1,1,0,0,0,0]}};
        player.PhotoSummary(JsonSerializer.Serialize(metadata));
        Phone("Open");Phone("Left");Phone("Up");
        Check(Phone("A").GetProperty("page").GetString()=="Gallery","Gallery");
        Check(Phone("A").GetProperty("album").GetProperty("viewing").GetBoolean(),"View photograph");
        Phone("B");
        Check(Phone("X").GetProperty("album").GetProperty("removed").GetInt32()==1,"Remove photograph");
        Phone("B");Phone("B");
        for(int i=2;i<=25;i++)metadata[i]=[1,0,0,0,0,0];
        player.PhotoSummary(JsonSerializer.Serialize(metadata));
        Camera("Open");Camera("Snap",21);Camera("Review");
        Check(Camera("A").GetProperty("full").GetBoolean(),"Full gallery");
        Camera("A");Camera("Close");
        Console.WriteLine("Camera, student lookup and gallery checked");
    }
    public static void Verify(Player player,bool classic){
        JsonElement Phone(string key,string expected){
            var state=Parse(player.SchoolPhone(key));
            if(state.GetProperty("page").GetString()!=expected)throw new Exception("Unexpected phone page after "+key);
            return state;
        }
        var grid=Phone("Open","Phone");
        if(grid.GetProperty("icons").GetArrayLength()!=18)throw new Exception("Phone icons missing");
        if(classic){
            Phone("A","Ideas");Phone("Down","Ideas");
            Phone("A","Ideas");Phone("B","Ideas");Phone("B","Phone");
        }
        Phone("Right","Phone");
        var info=Phone("A","Students");
        var portraits=info.GetProperty("portraits");
        if(portraits.GetArrayLength()!=100||portraits[0].GetProperty("texture").GetString()!=(classic?"portrait/1989/1":"portrait/Live/1"))
            throw new Exception("Student portraits missing");
        Phone("A","Student");
        var chart=Phone("LB","Student").GetProperty("chart");
        if(chart.GetProperty("fields").GetArrayLength()!=3||chart.GetProperty("era").GetInt32()!=(classic?1:0))
            throw new Exception("Reputation chart missing");
        Phone("Y","Student");Phone("B","Students");Phone("B","Phone");
        Phone("Up","Phone");Phone("A","Time");Phone("Up","Time");Phone("A","");
        JsonElement skip=default;
        for(int i=0;i<6;i++){
            skip=Parse(player.PassTime("Tick"));
            if(!skip.GetProperty("active").GetBoolean())break;
        }
        if(skip.GetProperty("active").GetBoolean()||Math.Abs(skip.GetProperty("minute").GetDouble()-480)>.01)
            throw new Exception("Phone time skip missed its target");
        var study=Parse(player.ClassChoice("Attend"));
        var seat=study.GetProperty("view");
        if(!seat.GetProperty("pen").GetBoolean()||!seat.GetProperty("paper").GetBoolean())
            throw new Exception("Classroom supplies not activated");
        if(seat.GetProperty("clip").GetString()!="f02_takingNotes_00"||Math.Abs(seat.GetProperty("actor")[1].GetDouble()-4)>.01)
            throw new Exception("Classroom animation not ready");
        for(int i=0;i<study.GetProperty("points").GetInt32();i++)player.ClassChoice("Right");
        for(int step=0;step<10&&!study.GetProperty("done").GetBoolean();step++)study=Parse(player.ClassChoice("A"));
        var complete=study.GetProperty("view");
        if(!study.GetProperty("done").GetBoolean()||complete.GetProperty("pen").GetBoolean()||complete.GetProperty("paper").GetBoolean())
            throw new Exception("Classroom supplies did not clear");
        Console.WriteLine("School interface checked");
    }
    public static void Check(Player player,IEnumerable<string> steps){
        foreach(string item in steps){
            var args=item.Split('/');
            switch(args[0]){
                case "camera":Console.WriteLine("Camera "+player.SchoolCamera(args[1],args.Length>2?int.Parse(args[2]):0));break;
                case "photos":Console.WriteLine("Photos "+player.PhotoSummary(args.Length>1?args[1]:""));break;
                case "phone":Console.WriteLine("Phone "+player.SchoolPhone(args[1]));break;
                case "clock":Console.WriteLine("Clock "+player.Clock(int.Parse(args[1])));break;
                case "work":
                    int point=int.Parse(args[1]);
                    var job=Parse(player.SchoolWork(point,0));
                    for(int n=0;n<40&&job.GetProperty("busy").GetBoolean();n++)
                        job=Parse(player.SchoolWork(point,6));
                    Console.WriteLine("Work "+job);
                    break;
                case "worklist":Console.WriteLine("Work "+Parse(player.Carry("List",0)).GetProperty("work"));break;
                case "pickup":Console.WriteLine("Picked "+Parse(player.Carry("Take",int.Parse(args[1]))).GetProperty("message"));break;
                case "dialogue":Console.WriteLine("Dialogue "+player.SchoolDialogue(int.Parse(args[1]),args[2]));break;
                case "talk":Console.WriteLine("Talk "+player.Converse(int.Parse(args[1]),args[2]));break;
                case "class":Console.WriteLine("Class "+player.ClassChoice(args[1]));break;
                case "gate":Console.WriteLine("Day "+player.EndSchool(args[1]));break;
                case "time":Console.WriteLine("Time "+player.PassTime(args[1]));break;
                case "notice":Console.WriteLine("Notice "+player.SchoolNotice(args[1]));break;
                default: Console.WriteLine("Panels "+item+" "+player.Panel(item));break;
            }
        }
    }
}
