using System.Numerics;
sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        static float Noise(float x,float y)
        {
            static float S(float u)=>u*u*u*(u*(u*6-15)+10);
            static float Dot(int i,int j,float x,float y){
                float a=((i*613+j*709)^(j*47+i*29))*(2*MathF.PI/1024);
                return MathF.Cos(a)*x+MathF.Sin(a)*y;
            }
            int ix=(int)MathF.Floor(x),iy=(int)MathF.Floor(y);
            x-=ix;y-=iy;
            float u=S(x),v=S(y);
            float low=(1-u)*Dot(ix,iy,x,y)+u*Dot(ix+1,iy,x-1,y);
            float high=(1-u)*Dot(ix,iy+1,x,y-1)+u*Dot(ix+1,iy+1,x-1,y-1);
            return Math.Clamp(.5f+.7071068f*(low+(high-low)*v),0,1);
        }
        static object? NumericCall(string id,Slot? self,object?[] args)
        {
            float F(int index)=>Convert.ToSingle(args[index]);
            Vector3 Vector(int index)=>V((Slot)args[index]!);
            static Vector3 Unit(Vector3 v)=>v.LengthSquared()>1e-10f?Vector3.Normalize(v):Vector3.Zero;
            static float Delta(float first,float last){
                float range=((last-first)%360+360)%360;
                return range>180?range-360:range;
            }
            switch(id){
                case "Mathf.PerlinNoise":return Noise(F(0),F(1));
                case "Mathf.Pow":return MathF.Pow(F(0),F(1));
                case "Mathf.Floor":return MathF.Floor(F(0));
                case "Mathf.Sign":return F(0)>=0?1f:-1f;
                case "Mathf.Approximately":return I(Math.Abs(F(0)-F(1))<Math.Max(1e-6f*Math.Max(Math.Abs(F(0)),Math.Abs(F(1))),float.Epsilon*8));
                case "Mathf.LerpAngle":return F(0)+Delta(F(0),F(1))*Math.Clamp(F(2),0,1);
                case "Mathf.MoveTowardsAngle":return F(0)+Math.Clamp(Delta(F(0),F(1)),-F(2),F(2));
                case "Vector2.get_sqrMagnitude":case "Vector3.get_sqrMagnitude":return V(self!).LengthSquared();
                case "Vector2.get_magnitude":case "Vector3.get_magnitude":return V(self!).Length();
                case "Vector2.get_normalized":case "Vector3.get_normalized":return Point(Unit(V(self!)));
                case "Vector2.Normalize":case "Vector3.Normalize":
                    if(args.Length>0)return Point(Unit(Vector(0)));
                    var unit=Unit(V(self!));self!["x"]=unit.X;self["y"]=unit.Y;self["z"]=unit.Z;return null;
                case "Vector2.Dot":case "Vector3.Dot":return Vector3.Dot(Vector(0),Vector(1));
                case "Vector3.Cross":return Point(Vector3.Cross(Vector(0),Vector(1)));
                case "Vector3.Angle":return MathF.Acos(Math.Clamp(Vector3.Dot(Unit(Vector(0)),Unit(Vector(1))),-1,1))/Deg;
                case "Vector3.op_UnaryNegation":return Point(-Vector(0));
                case "Vector2.op_Division":case "Vector3.op_Division":return Point(Vector(0)/F(1));
                case "Vector3.ProjectOnPlane":
                    var normal=Unit(Vector(1));return Point(Vector(0)-normal*Vector3.Dot(Vector(0),normal));
                case "Vector2.ClampMagnitude":case "Vector3.ClampMagnitude":
                    var v=Vector(0);return Point(v.Length()>F(1)?Unit(v)*F(1):v);
                case "Physics.get_gravity":return Vec(0,-9.81f,0);
                case "Quaternion.Inverse":return Quat(Quaternion.Inverse(Q((Slot)args[0]!)));
                case "Quaternion.AngleAxis":return Quat(Quaternion.CreateFromAxisAngle(Unit(Vector(1)),F(0)*Deg));
                case "Quaternion.RotateTowards":{
                    var q=Q((Slot)args[0]!);var r=Q((Slot)args[1]!);
                    float angle=2*MathF.Acos(Math.Min(1,Math.Abs(Quaternion.Dot(q,r))))/Deg;
                    return Quat(angle<.001f?r:Quaternion.Slerp(q,r,Math.Min(1,F(2)/angle)));
                }
            }
            return unbound;
        }
    }
}
