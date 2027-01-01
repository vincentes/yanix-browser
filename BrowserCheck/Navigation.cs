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
    // The same bilinear support surface as ground.js. A falling item may
    // be metres from the floor and must never snap up to a nearer ceiling.
    public float? FloorBelow(Vector3 point){
        float a=(point.X-x0)/pitch,b=(point.Z-z0)/pitch;
        int x=(int)MathF.Floor(a+.5f),z=(int)MathF.Floor(b+.5f);
        if(x<0||x>=width||z<0||z>=depth)return null;
        int start=(z*width+x)*layers;
        float Sample(int i,int j,float level){
            if(i<0||i>=width||j<0||j>=depth)return level;
            int index=(j*width+i)*layers;
            float best=maxClimb+.04f,nearest=level;
            for(int k=index;k<index+layers&&samples[k]!=ushort.MaxValue;k++){
                float h=Height(k),d=MathF.Abs(h-level);
                // Continue up a shallow overlapping riser, as in ground.js.
                if(d<best||nearest<level-.001f&&h>level&&d<=pitch*.70710678f&&h-nearest<maxClimb+.04f){
                    best=d;nearest=h;
                }
            }
            return nearest;
        }
        int i=(int)MathF.Floor(a),j=(int)MathF.Floor(b);
        float u=a-i,v=b-j;
        for(int k=start+layers-1;k>=start;k--){
            if(samples[k]==ushort.MaxValue)continue;
            float h=Height(k);
            float y=(1-v)*((1-u)*Sample(i,j,h)+u*Sample(i+1,j,h))+
                    v*((1-u)*Sample(i,j+1,h)+u*Sample(i+1,j+1,h));
            if(y<=point.Y+.0005f)return y;
        }
        return null;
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
    // Walk every cell crossed by a segment. Sampling rounded positions
    // could pick just one side of a corner, while the actor's smaller
    // steps entered the other side. Check both routes at a shared corner.
    bool Clear(int start,int end,Vector3 a,Vector3 b,float tolerance)
    {
        int x=start/layers%width,z=start/layers/width;
        int goalX=end/layers%width,goalZ=end/layers/width;
        int sx=Math.Sign(goalX-x),sz=Math.Sign(goalZ-z);
        int east=sx>0?0:2,north=sz>0?1:3;
        var delta=b-a;
        float dx=sx==0?float.PositiveInfinity:pitch/MathF.Abs(delta.X);
        float dz=sz==0?float.PositiveInfinity:pitch/MathF.Abs(delta.Z);
        float tx=sx==0?float.PositiveInfinity:(x0+(x+sx*.5f)*pitch-a.X)/delta.X;
        float tz=sz==0?float.PositiveInfinity:(z0+(z+sz*.5f)*pitch-a.Z)/delta.Z;
        float corner=.001f/MathF.Max(pitch,MathF.Max(MathF.Abs(delta.X),MathF.Abs(delta.Z)));
        int current=start;
        while(x!=goalX||z!=goalZ){
            float t=MathF.Min(tx,tz);
            if(!float.IsFinite(t))return false;
            bool stepX=tx<=t+corner,stepZ=tz<=t+corner;
            int next=current;
            if(stepX){
                next=links[4*current+east];
                if(next<0)return false;
                x+=sx;
                tx=x==goalX?float.PositiveInfinity:tx+dx;
            }
            if(stepZ){
                next=links[4*next+north];
                if(next<0)return false;
                if(stepX){
                    int other=links[4*current+north];
                    if(other<0||links[4*other+east]!=next)return false;
                }
                z+=sz;
                tz=z==goalZ?float.PositiveInfinity:tz+dz;
            }
            float crossingY=a.Y+t*delta.Y;
            if(MathF.Abs(Height(current)-crossingY)>tolerance||MathF.Abs(Height(next)-crossingY)>tolerance)return false;
            current=next;
        }
        return current==end;
    }
    // Local avoidance must stay on this floor and cannot round a blocked corner.
    public bool CanWalk(Vector3 from,Vector3 to,bool exact=false)
    {
        int a=Nearest(from,0),b=Nearest(to,0);
        return a>=0&&b>=0&&MathF.Abs(Height(a)-from.Y)<.35f&&MathF.Abs(Height(b)-to.Y)<.35f&&
            Clear(a,b,exact?from:Point(a),exact?to:Point(b),.325f);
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
        int mark=0;
        for(int k=2;k<path.Count;k++){
            // Preserve the transition from the flat landing to the ramp.
            // On the half-metre grid the stair rise per cell is ~.28 m.
            if(k-mark<48&&Clear(path[mark],path[k],Point(path[mark]),Point(path[k]),.235f))continue;
            result.Add(Point(path[k-1]));
            mark=k-1;
        }
        result.Add(Point(b));
        // Smoothing starts at a cell centre. An off-centre spawn or a
        // student's adjusted pose can put the first leg across a corner.
        var anchor=Point(a);
        if(Vector3.DistanceSquared(from,anchor)>.4f||from!=anchor&&!CanWalk(from,result[0],exact:true))
            result.Insert(0,anchor);
        return result;
    }
}
