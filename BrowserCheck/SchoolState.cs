using System.IO.Compression;
using System.Text;

// A school scene has cycles and shared objects (e.g. each pupil points to
// the manager whose array points back to the pupil). Preserve identity with
// an explicit object table. Only interpreter values are accepted, never CLR
// type names, paths, executable code, resources, or arbitrary serializers.
static class SchoolState
{
    const int Version=1, Magic=0x43534e59, MaxBytes=24*1024*1024, MaxObjects=250000, MaxFields=2000000;
    const byte Record=1,Array=2,Map=3,Sequence=4;
    const byte Null=0,Int=1,Float=2,Long=3,Double=4,Text=5,Reference=6,True=7,False=8;
    static InvalidDataException Invalid()=>new("Unsupported or damaged school save.");

    public static string Pack(Slot state){
        var nodes=new List<object>();
        var indices=new Dictionary<object,int>(ReferenceEqualityComparer.Instance);
        void Include(object? v){
            if(v is Slot or object?[] or List<object?> or Dictionary<object,object?> && indices.TryAdd(v,nodes.Count))
                nodes.Add(v);
        }
        Include(state);
        using var raw=new MemoryStream();
        using var writer=new BinaryWriter(raw,Encoding.UTF8,true);
        writer.Write(Magic);writer.Write(Version);
        writer.Write(0);
        int fields=0;
        void Header(byte type,int count){
            if(count>MaxFields-fields)throw Invalid();
            fields+=count;
            writer.Write(type);
            writer.Write7BitEncodedInt(count);
        }
        for(int i=0;i<nodes.Count;i++){
            switch(nodes[i]){
                case Slot record:
                    Header(Record,record.Count);
                    foreach(var field in record.Values)Include(field);
                    break;
                case List<object?> list:
                    Header(Sequence,list.Count);
                    foreach(var element in list)Include(element);
                    break;
                case object?[] array:
                    Header(Array,array.Length);
                    foreach(var element in array)Include(element);
                    break;
                case Dictionary<object,object?> map:
                    Header(Map,map.Count);
                    foreach(var entry in map){Include(entry.Key);Include(entry.Value);}
                    break;
            }
        }
        if(nodes.Count>MaxObjects)throw Invalid();
        long end=raw.Position;
        raw.Position=8;writer.Write(nodes.Count);raw.Position=end;
        var strings=new Dictionary<string,int>(StringComparer.Ordinal);
        void Word(string s){
            if(strings.TryGetValue(s,out int index))writer.Write7BitEncodedInt(index);
            else{
                strings[s]=strings.Count+1;
                writer.Write7BitEncodedInt(0);writer.Write(s);
            }
        }
        void Value(object? v){
            switch(v){
                case null:writer.Write(Null);break;
                case int n:writer.Write(Int);writer.Write(n);break;
                case float n:writer.Write(Float);writer.Write(n);break;
                case long n:writer.Write(Long);writer.Write(n);break;
                case double n:writer.Write(Double);writer.Write(n);break;
                case bool b:writer.Write(b?True:False);break;
                case string s:writer.Write(Text);Word(s);break;
                default:
                    if(!indices.TryGetValue(v,out int index))throw new InvalidDataException("Unsupported school value "+v.GetType().Name);
                    writer.Write(Reference);writer.Write7BitEncodedInt(index);break;
            }
        }
        foreach(var node in nodes){
            switch(node){
                case Slot record:
                    foreach(var item in record){Word(item.Key);Value(item.Value);}
                    break;
                case List<object?> list:
                    foreach(var value in list)Value(value);
                    break;
                case object?[] array:
                    foreach(var element in array)Value(element);
                    break;
                case Dictionary<object,object?> map:
                    foreach(var entry in map){Value(entry.Key);Value(entry.Value);}
                    break;
            }
        }
        writer.Flush();
        if(raw.Length>MaxBytes)throw Invalid();
        using var output=new MemoryStream();
        using(var zipper=new GZipStream(output,CompressionLevel.Fastest,true))
            zipper.Write(raw.GetBuffer(),0,(int)raw.Length);
        return Convert.ToBase64String(output.GetBuffer(),0,(int)output.Length);
    }

    public static object[] Unpack(string encoded){
        if(encoded.Length>6*1024*1024)throw Invalid();
        using var compressed=new MemoryStream(Convert.FromBase64String(encoded));
        using var zipper=new GZipStream(compressed,CompressionMode.Decompress);
        using var raw=new MemoryStream();
        var buffer=new byte[65536];
        int bytes;
        while((bytes=zipper.Read(buffer))>0){
            if(raw.Length+bytes>MaxBytes)throw Invalid();
            raw.Write(buffer,0,bytes);
        }
        raw.Position=0;
        using var reader=new BinaryReader(raw);
        if(reader.ReadInt32()!=Magic||reader.ReadInt32()!=Version)throw Invalid();
        int total=reader.ReadInt32(),fields=0;
        if(total is <=0 or >MaxObjects)throw Invalid();
        var nodes=new object[total];
        var sizes=new int[total];
        for(int i=0;i<total;i++){
            byte type=reader.ReadByte();
            int count=reader.Read7BitEncodedInt();
            if(count<0||count>MaxFields-fields)throw Invalid();
            fields+=count;
            sizes[i]=count;
            nodes[i]=type switch{
                Record=>new Slot(),
                Array=>new object?[count],
                Sequence=>new List<object?>(count),
                Map=>new Dictionary<object,object?>(),
                _=>throw Invalid()
            };
        }
        if(nodes[0] is not Slot)throw Invalid();
        var strings=new List<string>();
        string Word(){
            int index=reader.Read7BitEncodedInt();
            if(index<0||index>strings.Count)throw Invalid();
            if(index!=0)return strings[index-1];
            int length=reader.Read7BitEncodedInt();
            if(length is <0 or >262144||raw.Position+length>raw.Length)throw Invalid();
            var s=Encoding.UTF8.GetString(raw.GetBuffer(),(int)raw.Position,length);
            raw.Position+=length;
            strings.Add(s);
            return s;
        }
        object? Value()=>reader.ReadByte() switch{
            Null=>null,Int=>reader.ReadInt32(),Float=>reader.ReadSingle(),Long=>reader.ReadInt64(),
            Double=>reader.ReadDouble(),Text=>Word(),True=>true,False=>false,
            Reference when reader.Read7BitEncodedInt() is int n&&n>=0&&n<total=>nodes[n],
            _=>throw Invalid()
        };
        for(int i=0;i<total;i++){
            int count=sizes[i];
            switch(nodes[i]){
                case Slot record:
                    for(int j=0;j<count;j++)record.Add(Word(),Value());
                    break;
                case List<object?> list:
                    for(int j=0;j<count;j++)list.Add(Value());
                    break;
                case object?[] array:
                    for(int j=0;j<count;j++)array[j]=Value();
                    break;
                case Dictionary<object,object?> map:
                    for(int j=0;j<count;j++)map.Add(Value()??throw Invalid(),Value());
                    break;
            }
        }
        if(raw.Position!=raw.Length)throw Invalid();
        return nodes;
    }

    // Existing scene components are referenced outside the graph by the
    // renderer and the controller tables. Reuse their live Slot identities.
    public static void Rebind(object[] nodes,Dictionary<Slot,Slot> targets){
        object? Translate(object? value)=>value is Slot slot&&targets.TryGetValue(slot,out var live)?live:value;
        foreach(var node in nodes){
            switch(node){
                case Slot record:
                    foreach(var pair in record)
                        if(pair.Value is Slot child&&targets.TryGetValue(child,out var target))record[pair.Key]=target;
                    break;
                case List<object?> list:
                    for(int i=0;i<list.Count;i++)list[i]=Translate(list[i]);
                    break;
                case object?[] array:
                    for(int i=0;i<array.Length;i++)array[i]=Translate(array[i]);
                    break;
                case Dictionary<object,object?> map:
                    var entries=map.ToArray();
                    map.Clear();
                    foreach(var entry in entries)map.Add(Translate(entry.Key)!,Translate(entry.Value));
                    break;
            }
        }
        foreach(var (source,target) in targets){
            target.Clear();
            foreach(var pair in source)target.Add(pair.Key,pair.Value);
        }
    }
}
