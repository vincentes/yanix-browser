using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    // GameObject, Transform and UI component references are shared with the
    // interpreter. The game writes to these slots before the browser paints.
    readonly List<(long Id, Slot Go, Slot Transform, List<(long Id,Slot Value)> Widgets,string Tag)> guiTree=[];
    readonly Dictionary<Slot,string> guiResources=new();

    // Restrict scene searches to objects represented by the current scene.
    object[] PanelObjects(string? kind,Slot? start=null,bool includeInactive=false)
    {
        if(kind==null||guiTree.Count==0)return [];
        Slot? branch=start?.Read("transform") as Slot;
        if(start!=null&&branch==null)return [];
        var result=new List<object>();
        foreach(var row in guiTree)
        {
            if(!includeInactive&&row.Go.Int("active")==0)continue;
            bool within=branch==null;
            Slot? t=row.Transform;
            for(int depth=0;t!=null&&depth<128;depth++,t=t.Read("parent") as Slot)
            {
                if(!includeInactive&&t.Read("gameObject") is Slot go&&go.Int("active")==0){within=false;break;}
                if(t==branch||(script=="WeekSelectScript"&&branch==root.Read("transform")&&t.Int("panelId")==92)){within=true;break;}
            }
            if(!within)continue;
            if(kind=="GameObject")result.Add(row.Go);
            else if(kind=="Transform")result.Add(row.Transform);
            else if(row.Go.Read(kind) is Slot w)result.Add(w);
        }
        return result.ToArray();
    }

    void BindPanels()
    {
        guiTree.Clear();
        guiResources.Clear();
        if(!data.TryGetProperty("panels",out var views)||!views.TryGetProperty(script=="SundayRivalCutsceneScript"?"WeekendScene":scene,out var view))return;
        static Slot Position(JsonElement v)=>Vec(v[0].GetSingle(),v[1].GetSingle(),v[2].GetSingle());
        static Slot ColorValue(JsonElement v)=>new(){
            {"r",v[0].GetSingle()},{"g",v[1].GetSingle()},{"b",v[2].GetSingle()},{"a",v[3].GetSingle()}
        };
        Slot? Resource(JsonElement record,string name){
            if(!record.TryGetProperty(name,out var key)||key.GetString() is not string s||s.Length==0)return null;
            var split=s.Split('-');
            var image=Node(int.Parse(split[0]),long.Parse(split[1]));
            guiResources[image]=s;
            return image;
        }
        foreach(string category in new[]{"textures","fonts"})
            foreach(var v in view.GetProperty(category).EnumerateArray()){
                var key=v.GetString()!;
                var parts=key.Split('-');
                guiResources[Node(int.Parse(parts[0]),long.Parse(parts[1]))]=key;
            }
        foreach(var n in view.GetProperty("nodes").EnumerateArray()){
            long id=n.GetProperty("t").GetInt64();
            long up=n.GetProperty("parent").GetInt64();
            Slot tr=Node(0,id),go=Node(0,n.GetProperty("go").GetInt64());
            tr["panelId"]=id;
            go["panelId"]=id;
            go["layer"]=n.TryGetProperty("layer",out var layer)?layer.GetInt32():0;
            go["active"]=n.GetProperty("active").GetInt32();
            go["name"]=tr["name"]=n.GetProperty("name").GetString();
            go["gameObject"]=tr["gameObject"]=go;
            go["transform"]=tr["transform"]=tr;
            if(up!=0){
                Slot parent=Node(0,up);
                tr["parent"]=parent;
                parent["children"]=(parent.Read("children") as object?[]??[]).Append(tr).ToArray();
            }
            tr["localPosition"]=Position(n.GetProperty("p"));
            tr["localScale"]=Position(n.GetProperty("s"));
            List<(long Id, Slot Value)> widgets=[];
            foreach(var w in n.GetProperty("widgets").EnumerateArray()){
                long wid=w.GetProperty("id").GetInt64();
                var obj=Node(0,wid);
                obj["transform"]=tr;
                obj["gameObject"]=go;
                obj["name"]=go.Read("name");
                var kind=w.GetProperty("kind").GetString()!;
                go[kind]=tr[kind]=obj;
                obj["enabled"]=w.GetProperty("enabled").GetInt32();
                obj["width"]=w.GetProperty("w").GetInt32();
                obj["height"]=w.GetProperty("h").GetInt32();
                obj["pivot"]=w.GetProperty("pivot").GetInt32();
                obj["depth"]=w.GetProperty("z").GetInt32();
                obj["color"]=ColorValue(w.GetProperty("c"));
                obj["alpha"]=obj.Child("color").Num("a");
                if(w.TryGetProperty("text",out var text)){
                    obj["text"]=text.GetString();
                    obj["fontSize"]=w.GetProperty("size").GetInt32();
                    if(w.TryGetProperty("style",out var style))obj["fontStyle"]=style.GetInt32();
                    obj["effectColor"]=ColorValue(w.GetProperty("ink"));
                    obj["trueTypeFont"]=Resource(w,"font");
                    obj["effectStyle"]=w.GetProperty("effect").GetInt32();
                    var offset=w.GetProperty("offset");
                    obj["effectDistance"]=Vec(offset[0].GetSingle(),offset[1].GetSingle(),0);
                    var g=w.GetProperty("gradient");
                    obj["applyGradient"]=I(g.ValueKind==JsonValueKind.Array);
                    if(w.TryGetProperty("top",out var top)){
                        obj["gradientTop"]=ColorValue(top);
                        obj["gradientBottom"]=ColorValue(w.GetProperty("bottom"));
                    }
                    else if(g.ValueKind==JsonValueKind.Array){
                        obj["gradientTop"]=ColorValue(g[0]);
                        obj["gradientBottom"]=ColorValue(g[1]);
                    }
                    obj["alignment"]=w.GetProperty("align").GetInt32();
                    obj["overflowMethod"]=w.GetProperty("overflow").GetInt32();
                }
                if(w.TryGetProperty("sprite",out var sprite))obj["spriteName"]=sprite.GetString();
                if(w.TryGetProperty("texture",out _))obj["mainTexture"]=Resource(w,"texture");
                if(w.TryGetProperty("fill",out var fill))obj["fillAmount"]=fill.GetSingle();
                widgets.Add((wid,obj));
            }
            guiTree.Add((id,go,tr,widgets,n.GetProperty("tag").GetString()!));
        }
        foreach(var item in items.Values){
            if(item.Read("m_GameObject") is not Slot g||!g.ContainsKey("panelId"))continue;
            item["gameObject"]=g;
            item["transform"]=g["transform"];
        }
        if(script=="WeekSelectScript"){
            var viewTransform=root.Child("transform");
            viewTransform["transform"]=viewTransform;
        }
    }

    public string Panel(string tags="")
    {
        var filter=tags.Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        static float[] Color(Slot v)=>[v.Num("r"),v.Num("g"),v.Num("b"),v.Num("a")];
        string? Key(object? value)=>value is Slot s?guiResources.GetValueOrDefault(s):null;
        static float[] Coordinates(Slot t,string property){
            Slot p=t.Child(property);
            return [p.Num("x"),p.Num("y"),p.Num("z")];
        }
        return JsonSerializer.Serialize(guiTree.Where(row=>filter.Count==0||filter.Contains(row.Tag)).Select(row=>new{
            t=row.Id,parent=(row.Transform.Read("parent") as Slot)?.Read("panelId")??0,active=row.Go.Int("active"),
            p=Coordinates(row.Transform,"localPosition"),
            s=Coordinates(row.Transform,"localScale"),
            widgets=row.Widgets.Select(pair=>{
                Slot v=pair.Value;
                return new{
                    id=pair.Id,enabled=v.Int("enabled"),c=Color(v.Child("color")),z=v.Int("depth"),
                    w=v.Int("width"),h=v.Int("height"),pivot=v.Int("pivot"),
                    text=v.Read("text") as string,size=v.Int("fontSize"),style=v.Int("fontStyle"),sprite=v.Read("spriteName") as string,
                    font=Key(v.Read("trueTypeFont")),texture=Key(v.Read("mainTexture")),fill=v.Num("fillAmount"),
                    effect=v.Int("effectStyle"),offset=v.Read("effectDistance") is Slot off?new[]{off.Num("x"),off.Num("y")}:null,
                    gradient=v.Int("applyGradient")!=0?new[]{Color(v.Child("gradientTop")),Color(v.Child("gradientBottom"))}:null,
                    align=v.Int("alignment"),overflow=v.Int("overflowMethod"),
                    ink=v.Read("effectColor") is Slot ink?Color(ink):null
                };
            })
        }));
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string Panel()=>live!.Panel();
    [JSInvokable] public static string PanelFor(string tags)=>live!.Panel(tags);
}
