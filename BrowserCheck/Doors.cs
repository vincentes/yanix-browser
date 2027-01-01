using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    readonly Dictionary<int,Slot> doors=new();
    readonly Dictionary<int,Slot> animating=new();
    Slot PlayerObject(){
        var go=root.Child("m_GameObject");
        go["YandereScript"]=root;
        go["transform"]=root.Child("transform");
        return go;
    }
    void PrepareDoors()
    {
        doors.Clear();animating.Clear();
        foreach(var info in SchoolData.GetProperty("doors").EnumerateArray()){
            int key=info.GetProperty("key").GetInt32();
            var door=Node(0,key);
            doors[key]=door;
            door["transform"]=Node(0,info.GetProperty("root").GetInt32());
            var prompt=door.Child("Prompt");
            prompt["Label"]=new Slot[]{new(),new(),new(),new()};
            prompt["Circle"]=new Slot[]{new(),new(),new(),new()};
            prompt["HideButton"]=new object[]{0,0,0,0};
            prompt["OffsetY"]=new object[]{0f,0f,0f,0f};
            prompt["DistanceSqr"]=999f;
            prompt["Yandere"]=root;
            var parts=info.GetProperty("panels");
            var panels=door.ArrayOf("Doors");
            for(int i=0;i<parts.GetArrayLength();i++){
                if(panels[i] is not Slot node)continue;
                var p=parts[i].GetProperty("position");
                node["localPosition"]=Vec(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
                node["localEulerAngles"]=Vec(0,0,0);
                node["transform"]=node;
            }
        }
    }
    public string Door(int id,int student,float x,float y,float z)
    {
        if(scene!="SchoolScene"||!doors.TryGetValue(id,out var d)) throw new InvalidOperationException("Door unavailable");
        fuel=150000;
        // DoorOpenerScript sets Door.Student for non-player triggers. Moving
        // the player to that student's coordinates breaks ongoing actions.
        if(student==0)root.Child("transform")["position"]=Vec(x,y,z);
        if(d.Int("Initialized")==0)Run("DoorScript","Start",d);
        if(d.Int("Locked")==0&&(student!=0||d.Int("BucketSet")==0)){
            if(student==0) Run("DoorScript",d.Int("Open")==0?"OpenDoor":"CloseDoor",d);
            else if(people.TryGetValue(student,out var npc)){
                var bucket=d.Read("Bucket") as Slot;
                var openedBy=new Slot{{"Door",d}};
                var go=npc.Script.Child("gameObject");
                go["layer"]=9;
                Run("DoorOpenerScript","OnTriggerEnter",openedBy,new Slot{{"gameObject",go}});
                if(bucket!=null)ReleaseBucket(d,bucket,npc);
            }
            animating[id]=d;
        }
        return JsonSerializer.Serialize(new[]{d.Int("Open"),d.Int("Locked")});
    }
    public string Panels(float elapsed)
    {
        delta=Math.Clamp(elapsed,0,.08f);
        var result=new List<object>();
        var finished=new List<int>();
        key="";
        foreach(var (id,d) in animating){
            fuel=100000;
            Run("DoorScript","Update",d);
            var frame=new List<float>();
            foreach(var panel in d.ArrayOf("Doors").OfType<Slot>()){
                var pos=panel.Child("localPosition");
                frame.Add(pos.Num("x"));
                frame.Add(pos.Num("z"));
                frame.Add(panel.Child("localEulerAngles").Num("y"));
            }
            bool done=d.Num("Timer")>=d.Num("TimeLimit");
            if(done)finished.Add(id);
            result.Add(new object[]{id,done,d.Int("Open"),frame});
        }
        foreach(var id in finished)animating.Remove(id);
        return JsonSerializer.Serialize(result);
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Door(int id,int student,float x,float y,float z)=>live!.Door(id,student,x,y,z);
    [JSInvokable] public static string Panels(float elapsed)=>live!.Panels(elapsed);
}
