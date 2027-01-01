using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // Trigger and obstacle indices belong to this scene only. Preserve rotated
    // boxes for narrow-phase sweeps and the authored height of floors and stairs.
    sealed class SideBox(Slot node,Slot component,Vector3 center,Vector3 size,bool trigger){
        public readonly Slot Collider=component;
        public int Layer=>Transform.Child("gameObject").Int("layer");
        public readonly Slot Transform=node;
        public readonly bool Trigger=trigger;
        public Vector3 Origin,Half,Extents;
        Quaternion inv;
        public void Refresh(){
            var (p,q,scale)=WorldPart(Transform);
            Origin=p+Vector3.Transform(scale*center,q);
            Half=Vector3.Abs(scale*size)*.5f;
            inv=Quaternion.Inverse(q);
            Extents=Vector3.Abs(Vector3.Transform(Vector3.UnitX*Half.X,q))+
                Vector3.Abs(Vector3.Transform(Vector3.UnitY*Half.Y,q))+
                Vector3.Abs(Vector3.Transform(Vector3.UnitZ*Half.Z,q));
        }
        public bool Enabled=>Collider.Int("enabled")!=0&&ActivePart(Transform)&&Collider.Int("destroyed")==0;
        public bool Near(Vector3 p,float margin){
            var dist=Vector3.Abs(Origin-p)-Extents;
            return dist.X<=margin && dist.Z<=margin;
        }
        public bool Contains(Vector3 p){
            var d=Vector3.Abs(Vector3.Transform(p-Origin,inv))-Half;
            return d.X<=0&&d.Y<=0&&d.Z<=0;
        }
        public float? Hit(Vector3 a,Vector3 direction,float length,float radius=0){
            Vector3 d=Vector3.Transform(direction,inv),p=Vector3.Transform(a-Origin,inv);
            float enter=0,exit=length;
            for(int i=0;i<3;i++){
                float h=Half[i]+radius;
                if(MathF.Abs(d[i])<1e-6f){
                    if(MathF.Abs(p[i])>h)return null;
                }else{
                    float l=(-h-p[i])/d[i],r=(h-p[i])/d[i];
                    enter=MathF.Max(enter,MathF.Min(l,r));
                    exit=MathF.Min(exit,MathF.Max(l,r));
                    if(enter>exit)return null;
                }
            }
            return enter;
        }
    }
    readonly List<SideBox> obstacles=[];
    readonly List<SideBox> movableBoxes=[];
    readonly Dictionary<int,Slot> missionProps=[];
    readonly List<(Slot Bush,SideBox Box)> bushes=[];
    void UpdateMissionBounds(){
        foreach(var box in movableBoxes)box.Refresh();
        if(bushes.Count==0)return;
        var actor=StealthActor;
        var p=WorldPart(actor.Child("transform")).Position;
        var controller=actor.Child("MyController");
        foreach(var (bush,box) in bushes){
            bool inside=box.Enabled&&box.Contains(p+Vector3.UnitY*(controller.Num("height")*.5f));
            if(inside==(bush.Int("inside")==1))continue;
            bush["inside"]=I(inside);
            Run("StealthBushScript",inside?"OnTriggerEnter":"OnTriggerExit",bush,controller);
        }
    }
    readonly Dictionary<Slot,SideBox> sideBounds=[];
    void SideGeometry(JsonElement info){
        obstacles.Clear();
        sideBounds.Clear();
        movableBoxes.Clear();
        missionProps.Clear();
        bushes.Clear();
        if(info.TryGetProperty("props",out var props))
            foreach(var entry in props.EnumerateArray())
                missionProps[entry.GetInt32()]=Node(0,entry.GetInt32());
        if(info.TryGetProperty("projectile",out var sizes)&&sizes.ValueKind==JsonValueKind.Array){
            pebbleRadius=sizes[0].GetSingle();
            noiseRadius=sizes[1].GetSingle();
        }
        if(!info.TryGetProperty("solids",out var solids))return;
        foreach(var row in solids.EnumerateObject()){
            var a=row.Value;
            Slot tr=Node(0,a[0].GetInt64()),obj=Node(0,long.Parse(row.Name));
            var b=new SideBox(tr,obj,PointOf(PointOf(a[1])),PointOf(PointOf(a[2])),a[3].GetBoolean());
            obj["transform"]=tr;
            obj["gameObject"]=tr["gameObject"];
            obj["enabled"]=1;
            obj["tag"]=a.GetArrayLength()>4?a[4].GetString():"";
            obj["isTrigger"]=I(b.Trigger);
            tr.Child("gameObject")["Collider"]=tr.Child("gameObject")["BoxCollider"]=tr["BoxCollider"]=obj;
            sideBounds[obj.Child("bounds")]=b;
            b.Refresh();
            if(tr.Read("StealthBushScript") is Slot bush)bushes.Add((bush,b));
            for(Slot? t=tr;t!=null;t=t.Read("parent") as Slot)
                if(missionProps.ContainsKey(t.Int("storyId"))){
                    movableBoxes.Add(b);
                    break;
                }
            if(!b.Trigger)obstacles.Add(b);
        }
        foreach(var entry in info.GetProperty("sizes").EnumerateObject()){
            var controller=Node(0,long.Parse(entry.Name));
            controller["radius"]=entry.Value[0].GetSingle();
            controller["height"]=entry.Value[1].GetSingle();
            controller["stepOffset"]=entry.Value[2].GetSingle();
        }
    }
    float BlockDistance(Vector3 a,Vector3 b,float radius=0)=>BlockDistance(a,b,out _,radius);
    float BlockDistance(Vector3 a,Vector3 b,out SideBox? hit,float radius=0,int mask=-1,bool triggers=false){
        hit=null;
        var d=b-a;
        float length=d.Length();
        if(length<1e-5f)return -1;
        d/=length;
        float nearest=float.PositiveInfinity;
        var center=(a+b)*.5f;
        IEnumerable<SideBox> candidates=triggers?sideBounds.Values:obstacles;
        foreach(var box in candidates){
            if(!box.Near(center,length*.5f+radius)||!box.Enabled||
               (!triggers&&box.Collider.Int("isTrigger")!=0)||(mask!=-1&&(mask&(1<<box.Layer))==0))continue;
            if(box.Hit(a,d,length,radius) is float t&&t>1e-4f&&t<nearest){
                nearest=t;
                hit=box;
            }
        }
        return float.IsFinite(nearest)?nearest:-1;
    }
    Vector3 SideGround(Vector3 p,float step){
        float highest=float.NegativeInfinity;
        foreach(var box in obstacles){
            if(!box.Near(p,.001f)||box.Collider.Int("isTrigger")!=0)continue;
            if(box.Origin.Y+box.Extents.Y<p.Y-2f||box.Origin.Y-box.Extents.Y>p.Y+step||!box.Enabled)continue;
            if(box.Hit(p+Vector3.UnitY*step,-Vector3.UnitY,step+2) is float t&&t>0)highest=Math.Max(highest,p.Y+step-t);
        }
        if(float.IsFinite(highest))p.Y=highest;
        return p;
    }
    Vector3 SideMove(Vector3 p,Vector3 amount,Slot controller){
        float radius=Math.Clamp(controller.Num("radius"),.08f,.4f);
        float height=Math.Max(controller.Num("height"),.75f);
        float step=Math.Max(.08f,controller.Num("stepOffset"));
        if(amount.X==0&&amount.Z==0)return p;
        for(int axis=0;axis<3;axis+=2){
            var proposed=p;
            proposed[axis]+=amount[axis];
            if(proposed[axis]==p[axis])continue;
            bool blocked=false;
            foreach(var box in obstacles){
                if(!box.Near(proposed,radius)||box.Collider.Int("isTrigger")!=0||box.Origin.Y+box.Extents.Y<=p.Y+step||box.Origin.Y-box.Extents.Y>=p.Y+height||!box.Enabled)continue;
                for(float y=step+.05f;y<=height;y+=.28f){
                    var offset=new Vector3(0,y,0);
                    if(box.Hit(proposed+offset,Vector3.UnitY,0,radius) is null||
                        box.Hit(p+offset,Vector3.UnitY,0,radius) is not null)continue;
                    blocked=true;break;
                }
                if(blocked)break;
            }
            if(!blocked)p=SideGround(proposed,step);
        }
        return p;
    }
}
