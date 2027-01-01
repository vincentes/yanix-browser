using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        // A sweep can hit the arena floor or an upright controller capsule.
        // Test its cylindrical span and both rounded ends separately.
        int SphereCast(Vector3 start,float radius,Vector3 direction,Slot info,float distance,int mask)
        {
            if(direction.LengthSquared()<1e-9f||distance<=0)return 0;
            var ray=Vector3.Normalize(direction);
            float closest=distance;
            Slot? hit=null;
            foreach(var box in obstacles){
                if((mask&(1<<box.Owner.Int("layer")))==0)continue;
                var expanded=box with{Half=box.Half+new Vector3(radius)};
                float factor=expanded.Entry(start,ray*closest);
                if(factor<=1){closest*=factor;hit=box.Part;}
            }
            foreach(var controller in characters){
                if((mask&(1<<controller.Child("gameObject").Int("layer")))==0||!Enabled(controller))continue;
                var m=Matrix(controller.Child("transform"));
                var center=Vector3.Transform(V(controller.Child("center")),m);
                var offset=start-center;
                float size=radius+controller.Num("radius");
                float extent=Math.Max(0,controller.Num("height")*.5f-controller.Num("radius"));
                void Check(Vector3 p,Vector3 d,bool barrel){
                    float a=d.LengthSquared(),b=Vector3.Dot(p,d),c=p.LengthSquared()-size*size;
                    float disc=b*b-a*c;
                    if(a<1e-9f||disc<0)return;
                    float t=(-b-MathF.Sqrt(disc))/a;
                    if(t<=0||t>closest||barrel&&Math.Abs(offset.Y+ray.Y*t)>extent)return;
                    closest=t;hit=controller;
                }
                Check(offset+Vector3.UnitY*extent,ray,false);
                Check(offset-Vector3.UnitY*extent,ray,false);
                Check(new(offset.X,0,offset.Z),new(ray.X,0,ray.Z),true);
            }
            if(hit==null)return 0;
            info["collider"]=hit;info["distance"]=closest;
            info["point"]=Point(Nearest(hit,start+ray*closest));
            return 1;
        }

        sealed class MotionPose
        {
            readonly int[] tracks;
            readonly short[] samples;
            readonly int width;
            public MotionPose(JsonElement record)
            {
                tracks=record[0].EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                samples=MemoryMarshal.Cast<byte,short>(record[1].GetBytesFromBase64()).ToArray();
                width=tracks.Sum(key=>key>0?3:4);
                if(samples.Length%width!=0)throw new InvalidDataException("Incomplete Animator pose");
            }
            public void Apply(Slot animator,float normalized,float blend)
            {
                if(animator.Read("joints") is not Dictionary<int,Slot> joints){
                    joints=Descendants(animator.Child("transform")).ToDictionary(t=>t.Int("tid"));
                    animator["joints"]=joints;
                }
                int count=samples.Length/width;
                float time=Math.Clamp(normalized,0,1)*(count-1);
                int first=(int)time;
                float fraction=time-first;
                int a=first*width,b=Math.Min(count-1,first+1)*width;
                float Sample(int i)=>samples[a+i]+(samples[b+i]-samples[a+i])*fraction;
                foreach(int id in tracks){
                    var joint=joints[Math.Abs(id)];
                    if(id>0){
                        var v=joint.Child("localPosition");
                        var target=new Vector3(Sample(0),Sample(1),Sample(2))/4096f;
                        if(blend<1)target=Vector3.Lerp(V(v),target,blend);
                        v["x"]=target.X;v["y"]=target.Y;v["z"]=target.Z;
                        a+=3;b+=3;
                    }else{
                        var q=joint.Child("localRotation");
                        var target=Quaternion.Normalize(new(Sample(0),Sample(1),Sample(2),Sample(3)));
                        if(blend<1)target=Quaternion.Slerp(Q(q),target,blend);
                        q["x"]=target.X;q["y"]=target.Y;q["z"]=target.Z;q["w"]=target.W;
                        a+=4;b+=4;
                    }
                }
            }
        }

        // Each animation owns one root-motion curve and, for each actor that
        // uses it, the subset of bones queried by gameplay scripts.
        sealed class MotionClip
        {
            public readonly string Name;
            public readonly float Duration;
            public readonly bool Loop;
            readonly Vector3 velocity;
            readonly Vector3[]? root;
            readonly Dictionary<int,MotionPose> poses=[];
            public MotionClip(JsonElement data)
            {
                Name=data.GetProperty("name").GetString()!;
                Duration=data.GetProperty("duration").GetSingle();
                Loop=data.GetProperty("loop").GetBoolean();
                velocity=V(Position(data.GetProperty("velocity")));
                if(data.TryGetProperty("root",out var samples))
                    root=MemoryMarshal.Cast<byte,Vector3>(samples.GetBytesFromBase64()).ToArray();
                if(data.TryGetProperty("poses",out var rigs))
                    foreach(var pair in rigs.EnumerateObject())poses.Add(int.Parse(pair.Name),new(pair.Value));
            }
            public void Pose(Slot animator,float normalized,float weight)
            {
                if(poses.TryGetValue(animator.Int("componentId"),out var pose))
                    pose.Apply(animator,Loop?normalized%1:normalized,weight);
            }
            public Vector3 Root(float normalized)
            {
                if(!Loop)normalized=Math.Clamp(normalized,0,1);
                if(root==null)return velocity*(normalized*Duration);
                float cycles=Loop?MathF.Floor(normalized):0;
                float pos=(normalized-cycles)*(root.Length-1);
                int first=(int)pos;
                var point=Vector3.Lerp(root[first],root[Math.Min(root.Length-1,first+1)],pos-first);
                return point+cycles*(root[^1]-root[0]);
            }
        }
    }
}
