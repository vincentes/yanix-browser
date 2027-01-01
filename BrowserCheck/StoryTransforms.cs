using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    // The Transform values in controller IL use Unity's left-handed axes.
    // The conversion to Three's world space happens once in the renderer.
    static Vector3 PointOf(Slot v)=>new(v.Num("x"),v.Num("y"),v.Num("z"));
    static Slot Values(Vector3 v)=>Vec(v.X,v.Y,v.Z);
    static Slot PointOf(JsonElement v)=>Vec(v[0].GetSingle(),v[1].GetSingle(),v[2].GetSingle());
    const float ToRadians=MathF.PI/180;
    static Quaternion PartRotation(Slot t){
        var a=t.Child("localEulerAngles");
        return Quaternion.CreateFromYawPitchRoll(ToRadians*a.Num("y"),ToRadians*a.Num("x"),ToRadians*a.Num("z"));
    }
    static Slot AnglesOf(Quaternion q){
        var r=Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(q));
        float angle=MathF.Asin(Math.Clamp(-r.M32,-1,1));
        if(MathF.Abs(r.M32)>.999999f)return Vec(angle/ToRadians,MathF.Atan2(-r.M13,r.M11)/ToRadians,0);
        return Vec(angle/ToRadians,MathF.Atan2(r.M31,r.M33)/ToRadians,MathF.Atan2(r.M12,r.M22)/ToRadians);
    }
    static void BindPart(Slot tr,int id,JsonElement node){
        var q=node[4];
        var angles=AnglesOf(new Quaternion(q[0].GetSingle(),q[1].GetSingle(),q[2].GetSingle(),q[3].GetSingle()));
        tr["story"]=1;
        tr["storyId"]=id;
        tr["position"]=tr["localPosition"]=PointOf(node[3]);
        tr["eulerAngles"]=tr["localEulerAngles"]=angles;
        tr["localScale"]=PointOf(node[5]);
    }
    static (Vector3 Position,Quaternion Rotation,Vector3 Scale) WorldPart(Slot? tr,JsonElement pose=default){
        if(tr==null||tr.Int("story")!=1)return (Vector3.Zero,Quaternion.Identity,Vector3.One);
        var (pos,q,scale)=WorldPart(tr.Read("parent") as Slot,pose);
        var p=PointOf(tr.Child("localPosition"));
        var r=PartRotation(tr);
        var s=PointOf(tr.Child("localScale"));
        if(pose.ValueKind==JsonValueKind.Object&&pose.TryGetProperty(tr.Int("storyId").ToString(),out var part)){
            if(part[0].ValueKind==JsonValueKind.Array)p=PointOf(PointOf(part[0]));
            if(part[1] is {ValueKind:JsonValueKind.Array} rotation)
                r=Quaternion.Normalize(new(rotation[0].GetSingle(),rotation[1].GetSingle(),rotation[2].GetSingle(),rotation[3].GetSingle()));
            if(part[2].ValueKind==JsonValueKind.Array)s=PointOf(PointOf(part[2]));
        }
        return (pos+Vector3.Transform(p*scale,q),q*r,scale*s);
    }
    static Slot PartValue(Slot tr,string property){
        var (position,q,_)=WorldPart(tr);
        return property switch{
            "position"=>Values(position),
            "rotation"=>new Slot{{"angles",AnglesOf(q)},{"yaw",AnglesOf(q).Num("y")*ToRadians}},
            _=>AnglesOf(q)
        };
    }
    static void SetParent(Slot tr,Slot? parent){
        if(tr.Read("parent")==parent)return;
        if(tr.Read("handover") is JsonElement pose){
            // Keep the world-space pose when a prop changes hands. Scripts
            // immediately read localEulerAngles in Unity's [0,360) range.
            var (at,rotation,size)=WorldPart(tr,pose);
            var (target,orientation,basis)=WorldPart(parent,pose);
            var inv=Quaternion.Inverse(orientation);
            var angles=AnglesOf(inv*rotation);
            foreach(string axis in new[]{"x","y","z"})
                if(angles.Num(axis)<-.0001f)angles[axis]=angles.Num(axis)+360;
            tr["parent"]=parent;
            tr["parentSet"]=1;
            MovePart(tr,"localPosition",Values(Vector3.Transform(at-target,inv)/basis));
            MovePart(tr,"localEulerAngles",angles);
            tr["localScale"]=Values(size/basis);
            return;
        }
        var (pos,q,_)=WorldPart(tr);
        tr["parent"]=parent;
        tr["parentSet"]=1;
        MovePart(tr,"position",Values(pos));
        MovePart(tr,"eulerAngles",AnglesOf(q));
    }
    static void MovePart(Slot t,string property,Slot value){
        bool isPosition=property is "position" or "localPosition";
        string name=isPosition?"position":"eulerAngles";
        if(property is "rotation" or "localRotation")value=value.Read("angles") as Slot??Vec(0,value.Num("yaw")/ToRadians,0);
        if(!property.StartsWith("local")&&t.Read("parent") is Slot parent&&parent.Int("story")==1){
            var (pos,q,scale)=WorldPart(parent);
            var inv=Quaternion.Inverse(q);
            value=isPosition?Values(Vector3.Transform(PointOf(value)-pos,inv)/scale):
                AnglesOf(inv*Quaternion.CreateFromYawPitchRoll(value.Num("y")*ToRadians,value.Num("x")*ToRadians,value.Num("z")*ToRadians));
        }
        if(!isPosition)t.Remove("target");
        t[name]=t[isPosition?"localPosition":"localEulerAngles"]=value;
        t[name+"Set"]=1;
    }
    static void TranslatePart(Slot tr,Slot d){
        var (pos,q,_)=WorldPart(tr);
        MovePart(tr,"position",Values(pos+Vector3.Transform(PointOf(d),q)));
    }
    static void AimPart(Slot tr,Slot target){
        Vector3 v=(target.Int("story")==1?WorldPart(target).Position:PointOf(target))-WorldPart(tr).Position;
        if(v.LengthSquared()<1e-10f)return;
        MovePart(tr,"eulerAngles",Vec(-MathF.Atan2(v.Y,MathF.Sqrt(v.X*v.X+v.Z*v.Z))/ToRadians,
            MathF.Atan2(v.X,v.Z)/ToRadians,0));
        tr["target"]=target;
    }
    static float[][] Basis(Slot tr){
        var (p,q,s)=WorldPart(tr);
        return [[p.X,p.Y,p.Z],[q.X,q.Y,q.Z,q.W],[s.X,s.Y,s.Z]];
    }
}
