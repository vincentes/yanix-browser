using System.Numerics;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot? activeShoe,stamped;

    void CheckPoolEntry(Slot marker){
        var collision=marker.Child("Collider");
        var distance=playerPosition-At(marker);
        float radius=collision.Num("radius")*marker.Child("localScale").Num("x")+root.Child("MyController").Num("radius");
        bool inside=MathF.Abs(distance.Y)<.3f&&distance.X*distance.X+distance.Z*distance.Z<radius*radius;
        if(inside&&marker.Int("occupied")==0)Run("YandereScript","OnTriggerEnter",root,collision);
        marker["occupied"]=I(inside);
    }

    Slot SpawnMark(Slot location){
        int side=activeShoe==root.Read("LeftFootprintSpawner")?0:1;
        var proto=SchoolData.GetProperty("templates")[0].GetProperty("blood").GetProperty("prints")[side];
        int serial=BloodFloor.Int("poolSerial")+1;
        var marker=new Slot{{"poolId",PoolAddress+serial},{"position",location},{"foot",side+1},
            {"parent",BloodFloor},{"dimensions",PointOf(proto.GetProperty("dimensions"))}};
        var game=new Slot{{"active",1},{"name",proto.GetProperty("name").GetString()+"(Clone)"},
            {"tag","Puddle"},{"layer",proto.GetProperty("layer").GetInt32()},{"poolId",PoolAddress+serial},{"transform",marker}};
        var hit=new Slot{{"gameObject",game},{"transform",marker},{"tag","Puddle"},{"enabled",1}};
        marker["transform"]=marker;
        marker["gameObject"]=game;
        marker["Collider"]=game["Collider"]=hit;

        var child=new Slot{{"parent",marker},{"localScale",PointOf(proto.GetProperty("scale"))}};
        marker["children"]=new object?[]{child};
        var graphic=child.Child("gameObject");
        graphic["transform"]=child;
        graphic.Child("Renderer").Child("material")["mainTexture"]=new Slot();
        var script=new Slot{{"gameObject",graphic},{"transform",child},{"Footprint",new Slot()},{"Flower",new Slot()}};
        marker["mark"]=child["FootprintScript"]=graphic["FootprintScript"]=script;
        marker["overlap"]=new Slot{{"gameObject",game},{"enabled",1},{"Right",side},{"Footprint",script}};
        stamped=marker;
        return game;
    }

    // DuplicateFootprintDetectorScript receives OnTriggerStay while enabled.
    // Both prefab boxes use their parent's Y rotation, independent of the
    // slight rotation on the visible child quad.
    static bool OverlapsMark(Slot a,Slot b){
        var d=At(a)-At(b);
        if(MathF.Abs(d.Y)>.1f||d.LengthSquared()>1)return false;
        var delta=new Vector2(d.X,d.Z);
        static (Vector2 x,Vector2 z,float w,float h) Bounds(Slot marker){
            float yaw=marker.Child("eulerAngles").Num("y")*MathF.PI/180;
            var (s,c)=MathF.SinCos(yaw);
            var size=marker.Child("dimensions");
            return (new(c,-s),new(s,c),size.Num("x")*.5f,size.Num("z")*.5f);
        }
        var first=Bounds(a);
        if(b.Int("foot")==0){
            float radius=b.Child("Collider").Num("radius")*b.Child("localScale").Num("x");
            float x=Math.Max(0,MathF.Abs(Vector2.Dot(delta,first.x))-first.w);
            float z=Math.Max(0,MathF.Abs(Vector2.Dot(delta,first.z))-first.h);
            return x*x+z*z<=radius*radius;
        }
        var second=Bounds(b);
        bool Across(Vector2 axis){
            static float Range((Vector2 x,Vector2 z,float w,float h) box,Vector2 axis)=>
                MathF.Abs(Vector2.Dot(axis,box.x))*box.w+MathF.Abs(Vector2.Dot(axis,box.z))*box.h;
            return MathF.Abs(Vector2.Dot(delta,axis))<=Range(first,axis)+Range(second,axis);
        }
        return Across(first.x)&&Across(first.z)&&Across(second.x)&&Across(second.z);
    }

    public string SchoolFootfall(bool left,float x,float y,float z,float yaw){
        if(scene!="SchoolScene"||!observing||!float.IsFinite(x+y+z+yaw)||
            Vector3.DistanceSquared(playerPosition,new(x,y,z))>2.25f)return "false";
        var foot=root.Child(left?"LeftFootprintSpawner":"RightFootprintSpawner");
        if(foot.Int("Bloodiness")<=0)return "false";
        var saved=fuel;
        try{
            fuel=200000;
            if(foot.Int("prepared")==0){
                Run("FootprintSpawnerScript","Start",foot);
                foot["prepared"]=1;
            }
            activeShoe=foot;
            var t=foot.Child("transform");
            t["position"]=Vec(x,y,z);
            t["eulerAngles"]=Vec(0,yaw*180/MathF.PI,0);
            // The live rig supplied the downward crossing and dispatched its
            // floor audio. Resume at the original bloodiness branch.
            ContactBlock("FootprintSpawnerScript","Update",foot,0x0188,0x049d);
            if(stamped is not Slot mark)return "true";
            Run("FootprintScript","Start",mark.Child("mark"));
            var detector=mark.Child("overlap");
            foreach(var other in Pools.OfType<Slot>()){
                if(other.Int("destroyed")!=0||!OverlapsMark(mark,other))continue;
                Run("DuplicateFootprintDetectorScript","OnTriggerStay",detector,other.Child("Collider"));
                if(mark.Int("destroyed")!=0)return "true";
            }
            Run("DuplicateFootprintDetectorScript","Update",detector);
            BloodFloor["poolSerial"]=mark.Int("poolId")-PoolAddress;
            BloodFloor["children"]=Pools.Append(mark).ToArray();
            return "true";
        }finally{activeShoe=stamped=null;fuel=saved;}
    }

    static object MarkView(Slot tr){
        var mark=tr.Child("mark");
        var texture=mark.Child("gameObject").Child("Renderer").Child("material").Read("mainTexture");
        return new{id=tr.Int("poolId"),at=Coords(tr.Child("position")),foot=tr.Int("foot"),
            turn=tr.Child("eulerAngles").Num("y"),scale=Coords(mark.Child("transform").Child("localScale")),
            bare=texture==mark.Read("Footprint"),flower=texture==mark.Read("Flower")};
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable]public static string SchoolFootfall(bool left,float x,float y,float z,float yaw)=>
        live!.SchoolFootfall(left,x,y,z,yaw);
}
