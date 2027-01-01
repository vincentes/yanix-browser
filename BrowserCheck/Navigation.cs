using System.Numerics;
using System.Text.Json;

// The installed graph is a layered 4-neighbour grid. It has no cached nodes.
// Rebuild it from the scene's collision scan, retaining ramps at their real height.
sealed class Navigation
{
    readonly int width,depth,layers;
    readonly float pitch,x0,z0,maxClimb;
    readonly ushort[] samples;
    readonly int[] links,areas,seen,cost,via;
    readonly int main;
    int stamp;
    readonly PriorityQueue<int,int> queue=new();
    public int Connected {get;}
    public int Walkable {get;}
    public int Islands {get;}

    public Navigation(JsonElement config,byte[] cells)
    {
        pitch=config.GetProperty("nodeSize").GetSingle();
        var size=config.GetProperty("unclampedSize");
        var center=config.GetProperty("center");
        width=(int)MathF.Round(size.GetProperty("x").GetSingle()/pitch);
        depth=(int)MathF.Round(size.GetProperty("y").GetSingle()/pitch);
        x0=center.GetProperty("x").GetSingle()-(width-1)*pitch*.5f;
        z0=center.GetProperty("z").GetSingle()-(depth-1)*pitch*.5f;
        layers=config.GetProperty("layerCount").GetInt32();
        maxClimb=config.GetProperty("maxClimb").GetSingle();
        int n=checked(width*depth*layers);
        if (layers is <1 or >12 || cells.Length!=2*n || n>10000000)throw new InvalidDataException("Incorrect grid dimensions");
        samples=new ushort[n];
        Buffer.BlockCopy(cells,0,samples,0,cells.Length);
        links=new int[n*4];
        Array.Fill(links,-1);
        areas=new int[n];seen=new int[n];cost=new int[n];via=new int[n];
        for(int i=0;i<n;i++){
            if(!Open(i))continue;
            Walkable++;
            if(i/layers%width+1<width)Connect(i,layers,0);
            if(i/layers/width+1<depth)Connect(i,layers*width,1);
        }
        var pending=new Queue<int>();
        for(int i=0;i<n;i++){
            if(!Open(i)||areas[i]!=0)continue;
            int length=0,region=++Islands;
            pending.Enqueue(i);
            areas[i]=region;
            while(pending.Count>0){
                int j=pending.Dequeue();
                length++;
                for(int d=0;d<4;d++){
                    var next=links[4*j+d];
                    if(next<0||areas[next]!=0)continue;
                    areas[next]=region;
                    pending.Enqueue(next);
                }
            }
            if(length>Connected){Connected=length;main=region;}
        }
        if(main==0)throw new InvalidDataException("Empty navigation scan");
    }
    bool Open(int i)=>samples[i]<0x8000;
    float Height(int i)=>((samples[i]&0x7fff)-16384)*.001f;
    public Vector3 Point(int i)=>new(x0+(i/layers%width)*pitch,Height(i),z0+i/layers/width*pitch);

    void Connect(int start,int step,int dir)
    {
        int other=start/layers*layers+step;
        for(int j=other;j<other+layers&&samples[j]!=ushort.MaxValue;j++){
            if(!Open(j)||Math.Abs(Height(start)-Height(j))>maxClimb)continue;
            links[start*4+dir]=j;
            links[j*4+dir+2]=start;
            return;
        }
    }
    public Vector3 Ground(Vector3 point)
    {
        int x=Math.Clamp((int)MathF.Round((point.X-x0)/pitch),0,width-1);
        int z=Math.Clamp((int)MathF.Round((point.Z-z0)/pitch),0,depth-1);
        float best=float.PositiveInfinity,level=point.Y;
        int start=(z*width+x)*layers;
        for(int i=start;i<start+layers&&samples[i]!=ushort.MaxValue;i++){
            float d=MathF.Abs(Height(i)-point.Y);
            if(d<best){level=Height(i);best=d;}
        }
        point.Y=level;
        return point;
    }
    public int Nearest(Vector3 p,int radius=14,bool mainOnly=true){
        int x=Math.Clamp((int)MathF.Round((p.X-x0)/pitch),0,width-1);
        int z=Math.Clamp((int)MathF.Round((p.Z-z0)/pitch),0,depth-1);
        int best=-1;
        float min=float.PositiveInfinity;
        for(int r=0;r<=radius;r++){
            for(int j=Math.Max(0,z-r);j<=Math.Min(depth-1,z+r);j++)
            for(int i=Math.Max(0,x-r);i<=Math.Min(width-1,x+r);i++){
                if(Math.Abs(x-i)!=r&&Math.Abs(z-j)!=r)continue;
                int at=(j*width+i)*layers;
                for(int k=at;k<at+layers&&samples[k]!=ushort.MaxValue;k++){
                    if(!Open(k)||(mainOnly&&areas[k]!=main))continue;
                    var delta=Point(k)-p;
                    float dist=delta.LengthSquared()+3*delta.Y*delta.Y;
                    if(dist>=min)continue;
                    min=dist;best=k;
                }
            }
            if(min<(r+.5f)*(r+.5f)*pitch*pitch)break;
        }
        return best;
    }

    int Heuristic(int a,int b){
        int ca=a/layers,cb=b/layers;
        return Math.Abs(ca/width-cb/width)+Math.Abs(ca%width-cb%width);
    }
    // Only smooth across cells with continuous ground and clearance.
    bool Clear(int start,int end)
    {
        var a=Point(start);var b=Point(end);
        int count=Math.Max(1,(int)MathF.Ceiling(Vector3.Distance(a,b)*2.5f/pitch));
        int previous=start;
        for(int k=1;k<=count;k++){
            var v=Vector3.Lerp(a,b,k/(float)count);
            var x=(int)MathF.Round((v.X-x0)/pitch);
            var z=(int)MathF.Round((v.Z-z0)/pitch);
            int cell=z*width+x;
            if(cell==previous/layers)continue;
            int dx=x-previous/layers%width,dz=z-previous/layers/width;
            int next=previous;
            if(dx!=0)next=links[next*4+(dx>0?0:2)];
            if(next<0)return false;
            if(dz!=0){
                if(dx!=0&&links[previous*4+(dz>0?1:3)]<0)return false;
                next=links[next*4+(dz>0?1:3)];
            }
            if(next<0||Math.Abs(Height(next)-v.Y)>.325f)return false;
            previous=next;
        }
        return previous==end;
    }
    // Local avoidance must stay on this floor and cannot round a blocked corner.
    public bool CanWalk(Vector3 from,Vector3 to)
    {
        int a=Nearest(from,0),b=Nearest(to,0);
        return a>=0&&b>=0&&MathF.Abs(Height(a)-from.Y)<.35f&&MathF.Abs(Height(b)-to.Y)<.35f&&Clear(a,b);
    }
    public List<Vector3> Route(Vector3 from,Vector3 to)
    {
        int a=Nearest(from),b=Nearest(to);
        var result=new List<Vector3>();
        if(a<0||b<0)return result;
        if(a==b){result.Add(Point(b));return result;}
        queue.Clear();
        stamp++;
        queue.Enqueue(a,0);seen[a]=stamp;cost[a]=0;
        while(queue.TryDequeue(out var current,out _)){
            if(current==b)break;
            int proposed=cost[current]+1;
            for(int d=0;d<4;d++){
                int j=links[current*4+d];
                if(j<0||seen[j]==stamp&&cost[j]<=proposed)continue;
                via[j]=current;
                seen[j]=stamp;
                cost[j]=proposed;
                // Prefer progress toward the goal when two paths cost the same.
                int remaining=Heuristic(j,b);
                queue.Enqueue(j,(proposed+remaining)*1024+remaining);
            }
        }
        if(seen[b]!=stamp)return result;
        var path=new List<int>();
        for(int step=b;step!=a;step=via[step])path.Add(step);
        path.Add(a);
        path.Reverse();
        if(Vector3.DistanceSquared(from,Point(a))>.4f)result.Add(Point(a));
        int mark=0;
        for(int k=2;k<path.Count;k++){
            if(k-mark<48&&Clear(path[mark],path[k]))continue;
            result.Add(Point(path[k-1]));
            mark=k-1;
        }
        result.Add(Point(b));
        return result;
    }
}
