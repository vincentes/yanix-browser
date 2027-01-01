using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        const float Deg=MathF.PI/180f;

        static Slot Position(JsonElement v)=>Vec(v[0].GetSingle(),v[1].GetSingle(),v[2].GetSingle());
        static Slot Color(JsonElement v)=>new(){{"r",v[0].GetSingle()},{"g",v[1].GetSingle()},{"b",v[2].GetSingle()},{"a",v[3].GetSingle()}};
        static float[] RGBA(Slot c)=>[c.Num("r"),c.Num("g"),c.Num("b"),c.Num("a")];
        static Vector3 V(Slot p)=>new(p.Num("x"),p.Num("y"),p.Num("z"));
        static Slot Point(Vector3 p)=>Vec(p.X,p.Y,p.Z);
        static Quaternion Q(Slot r)=>new(r.Num("x"),r.Num("y"),r.Num("z"),r.ContainsKey("w")?r.Num("w"):1f);
        static Slot Quat(Quaternion q)=>new(){{"x",q.X},{"y",q.Y},{"z",q.Z},{"w",q.W}};
        static Quaternion Angles(float x,float y,float z)=>Quaternion.CreateFromYawPitchRoll(y*Deg,x*Deg,z*Deg);
        static Quaternion Angles(Slot a)=>Angles(a.Num("x"),a.Num("y"),a.Num("z"));
        static Slot Euler(Quaternion q)
        {
            var m=Matrix4x4.CreateFromQuaternion(q);
            static float Angle(float r)=>(r/Deg+360)%360;
            float rx=MathF.Asin(Math.Clamp(-m.M32,-1,1));
            if(Math.Abs(m.M32)>.99999f)return Vec(Angle(rx),Angle(MathF.Atan2(-m.M13,m.M11)),0);
            return Vec(Angle(rx),Angle(MathF.Atan2(m.M31,m.M33)),Angle(MathF.Atan2(m.M12,m.M22)));
        }
        static Quaternion Look(Vector3 direction)
        {
            if(direction.LengthSquared()<1e-10f)return Quaternion.Identity;
            var d=Vector3.Normalize(direction);
            return Quaternion.CreateFromYawPitchRoll(MathF.Atan2(d.X,d.Z),-MathF.Asin(Math.Clamp(d.Y,-1,1)),0);
        }
        static Matrix4x4 Matrix(Slot t)
        {
            var m=Matrix4x4.CreateScale(V(t.Child("localScale")))*Matrix4x4.CreateFromQuaternion(Q(t.Child("localRotation")))*
                  Matrix4x4.CreateTranslation(V(t.Child("localPosition")));
            return t.Read("parent") is Slot parent?m*Matrix(parent):m;
        }
        static Quaternion Orientation(Slot t)
        {
            var q=Q(t.Child("localRotation"));
            return t.Read("parent") is Slot parent?Orientation(parent)*q:q;
        }
        static Vector3 LocalPosition(Slot t,Vector3 world)
        {
            if(t.Read("parent") is Slot parent&&Matrix4x4.Invert(Matrix(parent),out var inv))
                return Vector3.Transform(world,inv);
            return world;
        }
        static void SetRotation(Slot t,Quaternion world)
        {
            t["localRotation"]=Quat(t.Read("parent") is Slot parent?Quaternion.Inverse(Orientation(parent))*world:world);
        }
        static void Reparent(Slot t,Slot? parent,bool preserve)
        {
            if(t.Read("parent")==parent)return;
            var m=Matrix(t);
            // Instantiated bullets and impact effects are transient. Do not retain
            // every former child on the canvas after the script destroys it.
            t["parent"]=parent;
            if(!preserve)return;
            if(parent!=null&&Matrix4x4.Invert(Matrix(parent),out var inv))m*=inv;
            if(Matrix4x4.Decompose(m,out var scale,out var q,out var position)){
                t["localScale"]=Point(scale);t["localRotation"]=Quat(q);
            }
            t["localPosition"]=Point(position);
        }
        static object? TransformCall(string id,Slot t,object?[] args)
        {
            var a=args.ElementAtOrDefault(0);
            var b=args.ElementAtOrDefault(1);
            Slot Vector()=>a is Slot v?v:Vec(Convert.ToSingle(a),Convert.ToSingle(b),Convert.ToSingle(args[2]));
            switch(id){
                case "Transform.get_position":return Point(Matrix(t).Translation);
                case "Transform.set_position":t["localPosition"]=Point(LocalPosition(t,V((Slot)a!)));return null;
                case "Transform.get_localEulerAngles":return Euler(Q(t.Child("localRotation")));
                case "Transform.set_localEulerAngles":t["localRotation"]=Quat(Angles((Slot)a!));return null;
                case "Transform.get_eulerAngles":return Euler(Orientation(t));
                case "Transform.set_eulerAngles":SetRotation(t,Angles((Slot)a!));return null;
                case "Transform.get_rotation":return Quat(Orientation(t));
                case "Transform.set_rotation":SetRotation(t,Q((Slot)a!));return null;
                case "Transform.set_parent":case "Transform.SetParent":Reparent(t,a as Slot,b==null||Truth(b));return null;
                case "Transform.get_forward":return Point(Vector3.Transform(Vector3.UnitZ,Orientation(t)));
                case "Transform.get_up":return Point(Vector3.Transform(Vector3.UnitY,Orientation(t)));
                case "Transform.get_right":return Point(Vector3.Transform(Vector3.UnitX,Orientation(t)));
                case "Transform.LookAt":{
                    var target=(Slot)a!;
                    var p=target.ContainsKey("localPosition")?Matrix(target).Translation:V(target);
                    SetRotation(t,Look(p-Matrix(t).Translation));
                    return null;
                }
                case "Transform.Translate":{
                    var d=V(Vector());
                    if(args.Length is not (2 or 4)||I(args[^1])!=0)d=Vector3.Transform(d,Orientation(t));
                    t["localPosition"]=Point(LocalPosition(t,Matrix(t).Translation+d));
                    return null;
                }
                case "Transform.TransformDirection":return Point(Vector3.Transform(V(Vector()),Orientation(t)));
                case "Quaternion.get_identity":return Quat(Quaternion.Identity);
                case "Quaternion.Euler":return Quat(Angles(Vector()));
                case "Quaternion.LookRotation":return Quat(Look(V((Slot)a!)));
                case "Quaternion.get_eulerAngles":return Euler(Q(t));
            }
            return unbound;
        }

        // Each clone owns its transforms, components and controller fields. A
        // reference to another prefab or texture still points to the shared asset.
        Slot LoadNodes(JsonElement records,bool cloning)
        {
            var local=new Dictionary<int,Slot>();
            Slot NodeAt(int id){
                if(!cloning)return Local(id);
                if(!local.TryGetValue(id,out var node))local[id]=node=new Slot();
                return node;
            }
            object? ReadField(JsonElement value){
                if(value.ValueKind==JsonValueKind.Object){
                    if(value.TryGetProperty("m_PathID",out var raw)){
                        int file=value.GetProperty("m_FileID").GetInt32();
                        if(file==library&&raw.TryGetInt32(out int id)&&local.TryGetValue(id,out var v))return v;
                        return player.Decode(value);
                    }
                    var fields=new Slot();
                    foreach(var field in value.EnumerateObject())fields[field.Name]=ReadField(field.Value);
                    return fields;
                }
                if(value.ValueKind==JsonValueKind.Array)return value.EnumerateArray().Select(ReadField).ToArray();
                return player.Decode(value);
            }
            if(cloning){
                foreach(var row in records.EnumerateArray()){
                    NodeAt(row.GetProperty("go").GetInt32());NodeAt(row.GetProperty("t").GetInt32());
                    foreach(var c in row.GetProperty("components").EnumerateArray())NodeAt(c[0].GetInt32());
                }
            }
            var rootGo=NodeAt(records[0].GetProperty("go").GetInt32());
            foreach(var row in records.EnumerateArray()){
                int gid=row.GetProperty("go").GetInt32(),tid=row.GetProperty("t").GetInt32();
                var go=NodeAt(gid);var t=NodeAt(tid);
                go["gameObject"]=t["gameObject"]=go;
                go["transform"]=go["Transform"]=t["transform"]=t;
                go["name"]=t["name"]=row.GetProperty("name").GetString();
                go["layer"]=row.GetProperty("layer").GetInt32();
                if(row.TryGetProperty("tag",out var tag))go["tag"]=tag.GetInt32() switch{
                    5=>"MainCamera",6=>"Player",_=>"Untagged"
                };
                go["active"]=row.GetProperty("active").GetInt32();
                go["source"]=cloning?library:0;go["assetId"]=gid;
                t["tid"]=tid;
                int up=row.GetProperty("up").GetInt32();
                t["parent"]=up!=0?NodeAt(up):null;
                t["children"]=row.GetProperty("children").EnumerateArray().Select(id=>(object?)NodeAt(id.GetInt32())).ToArray();
                t["localPosition"]=Position(row.GetProperty("p"));
                t["localScale"]=Position(row.GetProperty("s"));
                var q=row.GetProperty("r");
                t["localRotation"]=Position(q);
                t.Child("localRotation")["w"]=q[3].GetSingle();
                foreach(var comp in row.GetProperty("components").EnumerateArray()){
                    int cid=comp[0].GetInt32();
                    var part=NodeAt(cid);var name=comp[1].GetString()!;
                    if(cloning&&row.TryGetProperty("records",out var list)&&list.TryGetProperty(cid.ToString(),out var fields)){
                        foreach(var field in fields.EnumerateObject())part[field.Name]=ReadField(field.Value);
                    }
                    part["name"]=go["name"];part["gameObject"]=go;part["transform"]=t;
                    part["componentId"]=cid;part["tag"]=go.Read("tag");
                    if(!part.ContainsKey("enabled"))part["enabled"]=part.Read("m_Enabled")??comp[2].GetInt32();
                    go[name]=t[name]=part;
                    if(name is "MeshRenderer" or "SkinnedMeshRenderer")go["Renderer"]=part;
                    if(name is "BoxCollider" or "SphereCollider" or "CapsuleCollider")go["Collider"]=part;
                    if(name.StartsWith("MGPM")||name.StartsWith("Music")||name.StartsWith("Yanvania"))behaviours.Add(new Behaviour(name,part));
                    if(name is "BeatEmUpScript" or "BeatEmUpEnemyScript" or "RPG_Camera")
                        behaviours.Add(new Behaviour(name,part));
                    if(level==62)AddHns(name,part);
                    if(level==14&&name=="ScrollingTexture")behaviours.Add(new Behaviour(name,part));
                    if(name=="TitleScreen")behaviours.Add(new Behaviour("HNS.TitleScreen",part));
                    if(name=="PromptSwapScript")prompts.Add(part);
                }
                if(level is 14 or 41 or 62)ReadMotion(go,row,NodeAt);
                if(row.TryGetProperty("quad",out var quad)){
                    var renderer=NodeAt(quad[0].GetInt32());var material=renderer.Child("material");
                    material["mainTexture"]=resources.GetValueOrDefault(quad[1].GetString()!);
                    material["color"]=Color(quad[2]);
                    renderer["queue"]=quad[3].GetInt32();
                    quads.Add(renderer);
                }
                if(row.TryGetProperty("box",out var box)){
                    var collider=NodeAt(box[0].GetInt32());
                    collider["center"]=Position(box[1]);collider["size"]=Position(box[2]);
                    collider["isTrigger"]=box[3].GetInt32();
                    boxes.Add(collider);
                }
                if(row.TryGetProperty("audio",out var audio)){
                    var src=NodeAt(audio[0].GetInt32());
                    src["volume"]=audio[1].GetSingle();src["pitch"]=audio[2].GetSingle();
                    if(audio.GetArrayLength()>=8){
                        var clip=player.Node(audio[3].GetInt32(),audio[4].GetInt64());
                        clip["length"]=audio[5].GetSingle();src["clip"]=clip;src["loop"]=I(audio[6].GetBoolean());
                        src["playOnAwake"]=I(audio[7].GetBoolean());
                        if(audio[7].GetBoolean()&&Live(go)){src["isPlaying"]=1;player.playing.Add(src);}
                    }
                }
            }
            return rootGo;
        }
    }
}
