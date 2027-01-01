using System.Numerics;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        // Bounds are derived from the installed collider records and transform
        // hierarchy. Static obstacles are cached until the active stage changes.
        readonly record struct Volume(Slot Part,Vector3 Center,Vector3 Half)
        {
            public Slot Owner=>Part.Child("gameObject");
            public Vector3 Low=>Center-Half;
            public Vector3 High=>Center+Half;
            public static Volume Of(Slot part){
                var m=Matrix(part.Child("transform"));
                var center=Vector3.Transform(V(part.Child("center")),m);
                var size=part.Read("size") is Slot box?V(box)*.5f:
                    new Vector3(part.Num("radius"),part.Num("height")*.5f,part.Num("radius"));
                var x=Vector3.Abs(Vector3.TransformNormal(Vector3.UnitX,m))*size.X;
                var y=Vector3.Abs(Vector3.TransformNormal(Vector3.UnitY,m))*size.Y;
                var z=Vector3.Abs(Vector3.TransformNormal(Vector3.UnitZ,m))*size.Z;
                return new(part,center,x+y+z);
            }
            public bool Intersects(Volume other){
                var d=Vector3.Abs(Center-other.Center)-Half-other.Half;
                return d.X<=0&&d.Y<=0&&d.Z<=0;
            }
            public float Entry(Vector3 start,Vector3 delta){
                var low=Low;var high=High;
                float near=0f,far=1f;
                for(int axis=0;axis<3;axis++){
                    if(Math.Abs(delta[axis])<1e-7f){
                        if(start[axis]<low[axis]||start[axis]>high[axis])return float.MaxValue;
                        continue;
                    }
                    float a=(low[axis]-start[axis])/delta[axis],b=(high[axis]-start[axis])/delta[axis];
                    near=Math.Max(near,Math.Min(a,b));far=Math.Min(far,Math.Max(a,b));
                    if(near>far)return float.MaxValue;
                }
                return near>0?near:float.MaxValue;
            }
        }
        readonly List<Volume> obstacles=[];
        readonly HashSet<(Slot,Slot)> overlapping=[];
        void ReadObstacles()
        {
            obstacles.Clear();
            foreach(var collider in boxes)
                if((level==14||Enabled(collider))&&collider.Int("isTrigger")==0&&
                    (level!=14||collider.Child("gameObject").Int("layer")!=19))
                    obstacles.Add(Volume.Of(collider));
        }
        int Linecast(Vector3 from,Vector3 to,object? result,object? layers)
        {
            int mask=layers!=null?I(layers):result is int value?value:-1;
            float nearest=float.MaxValue;
            Slot? hit=null;
            foreach(var wall in obstacles){
                if((mask&(1<<wall.Owner.Int("layer")))==0)continue;
                float t=wall.Entry(from,to-from);
                if(t<nearest){nearest=t;hit=wall.Part;}
            }
            if(hit==null)return 0;
            if(result is Slot info){
                info["distance"]=nearest*Vector3.Distance(from,to);
                info["point"]=Point(Vector3.Lerp(from,to,nearest));info["collider"]=hit;
                info["transform"]=hit.Read("transform");
            }
            return 1;
        }
        int MoveCharacter(Slot controller,Vector3 delta)
        {
            if(controller.Int("enabled")==0)return 0;
            var transform=controller.Child("transform");
            var world=Matrix(transform);
            var center=Vector3.Transform(V(controller.Child("center")),world);
            float radius=controller.Num("radius"),height=controller.Num("height")*.5f;
            var half=new Vector3(radius,height,radius);
            var end=center;
            int flags=0;
            for(int axis=0;axis<3;axis++){
                float step=delta[axis];
                if(Math.Abs(step)<1e-8f)continue;
                foreach(var wall in obstacles){
                    if(level==14&&(!Enabled(wall.Part)||wall.Owner.Int("layer")==8))continue;
                    var d=Vector3.Abs(end-wall.Center)-half-wall.Half;
                    if(level==14&&axis==0&&wall.High.Y-(end.Y-height) is >0f and <.32f)continue;
                    if(d[(axis+1)%3]>=-.00005f||d[(axis+2)%3]>=-.00005f)continue;
                    float offset=end[axis]-wall.Center[axis];
                    if(offset*step>=0||Math.Abs(step)<d[axis])continue;
                    step=MathF.CopySign(Math.Max(0,d[axis]),step);
                    flags|=axis==1?(delta[axis]<0?4:2):1;
                }
                end[axis]+=step;
            }
            if(level==14&&delta.Y<=0){
                var probe=end-Vector3.UnitY*(height-.33f);
                if(Ground(probe,Math.Max(.52f,.34f-delta.Y),out var n,out var p,out _)&&
                    (n.Y<.999f||p.Y>end.Y-height-.02f)){
                    end.Y=p.Y+height;flags|=4;
                }
            }
            if(level is 41 or 62){
                foreach(var other in characters){
                    if(other==controller||!Enabled(other))continue;
                    if(level==62&&(other.Read("ignoredPlayer")==controller||controller.Read("ignoredPlayer")==other))continue;
                    if(controller.Child("gameObject").Int("layer")==9&&other.Child("gameObject").Int("layer")==9)continue;
                    var pos=Vector3.Transform(V(other.Child("center")),Matrix(other.Child("transform")));
                    var d=end-pos;
                    if(level==62&&Math.Abs(d.Y)>height+other.Num("height")*.5f)continue;
                    d.Y=0;
                    float gap=radius+other.Num("radius");
                    if(d.LengthSquared()>=gap*gap||d.LengthSquared()<1e-10f)continue;
                    end=pos+Vector3.Normalize(d)*gap+Vector3.UnitY*(end.Y-pos.Y);flags|=1;
                }
            }
            controller["isGrounded"]=I((flags&4)!=0||Math.Abs(end.Y-height)<.001f);
            controller["collisionFlags"]=flags;
            controller["velocity"]=Point((end-center)/Math.Max(1e-6f,player.delta*player.scale));
            transform["localPosition"]=Point(LocalPosition(transform,world.Translation+(end-center)));
            return flags;
        }
        static bool CapsuleHitsBox(Slot controller,Slot box)
        {
            // Boxes rotate with the attacking character. Test the upright
            // controller segment against the closest point in box coordinates.
            var transform=Matrix(box.Child("transform"));
            if(!Matrix4x4.Invert(transform,out var inv))return false;
            var center=Vector3.Transform(V(controller.Child("center")),Matrix(controller.Child("transform")));
            var origin=V(box.Child("center"));
            var half=V(box.Child("size"))*.5f;
            float radius=controller.Num("radius");
            float line=Math.Max(0,controller.Num("height")*.5f-radius);
            float height=Vector3.Transform(origin,transform).Y;
            center.Y=Math.Clamp(height,center.Y-line,center.Y+line);
            var local=Vector3.Transform(center,inv);
            var point=Vector3.Clamp(local,origin-half,origin+half);
            return Vector3.DistanceSquared(center,Vector3.Transform(point,transform))<=radius*radius;
        }
        void CheckFightTriggers()
        {
            var next=new HashSet<(Slot,Slot)>();
            foreach(var collider in boxes.ToArray()){
                var owner=collider.Child("gameObject");
                if(!owner.ContainsKey("BeatEmUpHitboxScript")||!Enabled(collider))continue;
                bool enemy=owner.Int("layer")==1;
                foreach(var body in characters){
                    var target=body.Child("gameObject");
                    string type=enemy?"BeatEmUpScript":"BeatEmUpEnemyScript";
                    if(target.Read(type) is not Slot script||!Enabled(body))continue;
                    if(!CapsuleHitsBox(body,collider))continue;
                    if(next.Add((collider,body))&&!overlapping.Contains((collider,body)))
                        Call(type,"OnTriggerEnter",script,collider);
                }
            }
            overlapping.Clear();overlapping.UnionWith(next);
        }
    }
}
