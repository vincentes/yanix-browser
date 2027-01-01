using System.Numerics;
using System.Text.Json;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        sealed record JointTrack(Slot Node,int Channel,float[] Keys)
        {
            public void Sample(float time)
            {
                int stride=Channel==1?5:4;
                int start=0,end=Keys.Length/stride-1;
                while(end-start>1){
                    int mid=(start+end)/2;
                    if(Keys[mid*stride]<=time)start=mid;
                    else end=mid;
                }
                int a=start*stride,b=end*stride;
                float t=a==b?0:Math.Clamp((time-Keys[a])/Math.Max(.000001f,Keys[b]-Keys[a]),0f,1f);
                if(Channel==1){
                    var left=new Quaternion(Keys[a+1],Keys[a+2],Keys[a+3],Keys[a+4]);
                    var right=new Quaternion(Keys[b+1],Keys[b+2],Keys[b+3],Keys[b+4]);
                    Node["localRotation"]=Quat(Quaternion.Slerp(left,right,t));
                }else{
                    var from=new Vector3(Keys[a+1],Keys[a+2],Keys[a+3]);
                    var to=new Vector3(Keys[b+1],Keys[b+2],Keys[b+3]);
                    Node[Channel==0?"localPosition":"localScale"]=Point(Vector3.Lerp(from,to,t));
                }
            }
        }
        static JointTrack[] Tracks(JsonElement rows,Func<int,Slot> node){
            return rows.EnumerateArray().Select(row=>new JointTrack(node(row[0].GetInt32()),row[1].GetInt32(),
                row[2].EnumerateArray().Select(v=>v.GetSingle()).ToArray())).ToArray();
        }
        readonly Dictionary<Slot,JointTrack[]> campusTracks=new();
        void SampleJoints(){
            foreach(var actor in animations){
                if(!Enabled(actor)||actor.Read("clip") is not string name)continue;
                var state=actor.Child(name);
                if((level==12?campusTracks.GetValueOrDefault(state):state.Read("tracks")) is not JointTrack[] samples)continue;
                foreach(var track in samples)track.Sample(state.Num("time"));
            }
        }
        readonly List<Slot> bodies=[];
        Vector3[]? whipNow,whipBefore;
        float[]? whipLinks;

        // The whip starts each swing as a rigid pose. When the script releases
        // the hinges, keep the hand anchor fixed and solve the loose segments.
        void StepWhip()
        {
            if(root.Int("Loose")==0||root.Int("Attacking")==0){
                whipNow=whipBefore=null;whipLinks=null;return;
            }
            var chain=root.ArrayOf("WhipChain");
            if(whipNow==null){
                whipNow=chain.Cast<Slot>().Select(t=>Matrix(t).Translation).ToArray();
                whipBefore=(Vector3[])whipNow.Clone();
                whipLinks=new float[chain.Length];
                for(int i=1;i<chain.Length;i++)whipLinks[i]=Vector3.Distance(whipNow[i],whipNow[i-1]);
            }
            float dt=player.scale*player.delta;
            var points=whipNow;
            points[0]=Matrix((Slot)chain[0]!).Translation;
            for(int i=1;i<points.Length;i++){
                var p=points[i];
                points[i]+=(p-whipBefore![i])*.995f-Vector3.UnitY*(9.81f*dt*dt);
                points[i].Z=points[0].Z;
                whipBefore[i]=p;
            }
            for(int pass=0;pass<10;pass++){
                for(int i=1;i<points.Length;i++){
                    var delta=points[i]-points[i-1];
                    float n=delta.Length();
                    if(n<.000001f)continue;
                    var error=delta*(1-whipLinks![i]/n);
                    if(i==1)points[i]-=error;
                    else{
                        points[i-1]+=error*.5f;
                        points[i]-=error*.5f;
                    }
                }
            }
            for(int i=1;i<points.Length;i++){
                if(Ground(points[i]+Vector3.UnitY,1.2f,out _,out var floor,out _))
                    points[i].Y=Math.Max(points[i].Y,floor.Y+.035f);
                var link=(Slot)chain[i]!;
                link["localPosition"]=Point(LocalPosition(link,points[i]));
            }
        }
        static void Force(Slot body,object?[] args){
            var force=args[0] is Slot v?V(v):new Vector3(Convert.ToSingle(args[0]),Convert.ToSingle(args[1]),Convert.ToSingle(args[2]));
            body["velocity"]=Point(V(body.Child("velocity"))+force*(.02f/Math.Max(.0001f,body.Num("mass"))));
        }
        void StepBodies(){
            float dt=player.delta*player.scale;
            foreach(var body in bodies){
                if(body.Int("isKinematic")!=0||body.Child("gameObject").Int("layer")==19||!Enabled(body))continue;
                var t=body.Child("transform");
                var velocity=V(body.Child("velocity"));
                if(body.Int("useGravity")!=0)velocity.Y-=9.81f*dt;
                if(velocity.LengthSquared()<1e-9f)continue;
                body["velocity"]=Point(velocity);
                t["localPosition"]=Point(LocalPosition(t,Matrix(t).Translation+velocity*dt));
            }
        }
    }
}
