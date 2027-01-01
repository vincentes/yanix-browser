using Mono.Cecil;
using System.Numerics;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        static IEnumerable<object?> CabinetEntries(Slot source)
        {
            foreach(var pair in Table(source))yield return new Slot{{"Key",pair.Key},{"Value",pair.Value}};
        }
        static Slot CabinetEnumerator(IEnumerable<object?> entries)=>new(){{"iter",entries.GetEnumerator()}};
        IEnumerable<object?> VisibleKeys(Slot collection)
        {
            // The installed controller updates every offscreen arrow too. Keep
            // the first pending node for each lane and the visible time window.
            var keys=(IEnumerable<object?>)collection["keys"]!;
            float limit=Timer.Num("time")+4f;
            bool first=true;
            foreach(var key in keys){
                if(first||key is not float due||due<limit)yield return key;
                first=false;
            }
        }
        static Slot CabinetSlerp(Vector3 from,Vector3 to,float t)
        {
            float a=from.Length(),b=to.Length();
            if(a<1e-5f||b<1e-5f)return Point(Vector3.Lerp(from,to,t));
            var x=from/a;var y=to/b;
            float angle=MathF.Acos(Math.Clamp(Vector3.Dot(x,y),-1f,1f));
            if(angle<.001f)return Point(Vector3.Lerp(from,to,t));
            return Point((MathF.Sin((1-t)*angle)*x+MathF.Sin(t*angle)*y)*(a+(b-a)*t)/MathF.Sin(angle));
        }
        object? CabinetCall(string id,MethodReference fn,object? target,object?[] args)
        {
            var self=target as Slot;
            var a=args.ElementAtOrDefault(0);
            var b=args.ElementAtOrDefault(1);
            float F(int n)=>Convert.ToSingle(args[n]);
            if(id.StartsWith("Transform.")&&self!=null&&!self.ContainsKey("tid")){
                // Campus movement uses a world-space position and a heading.
                // Preserve those same fields through both camera transitions.
                if(id=="Transform.get_position")return self.Child("position");
                if(id=="Transform.set_position"){self["position"]=a;return null;}
                if(id=="Transform.set_rotation"){
                    var q=Q((Slot)a!);
                    var direction=Vector3.Transform(Vector3.UnitZ,q);
                    self["rotation"]=Rotation(MathF.Atan2(direction.X,direction.Z));return null;
                }
            }
            switch(id){
                case "RetroMinigameScript.PlayMusic":return null;
                case "Physics.SyncTransforms":case "VideoPlayer.Play":return null;
                case "StudentManagerScript.DisableEveryone":case "StudentManagerScript.ComeBack":
                    // School rendering and resident ticks pause with the display.
                    return null;
                case "NotificationManagerScript.DisplayNotification":
                    if(self?.Read("CustomText") is string message)remarks.Add(message);
                    return unbound;
                case "Input.GetAxis" when a as string=="A":return held.Contains("A")?1f:0f;
                case "Input.GetMouseButton":return 0;
                case "Random.RandomRange":return F(0)+(F(1)-F(0))*Random.Shared.NextSingle();
                case "AudioSource.Play":
                    self!["time"]=0f;self["isPlaying"]=I(self==Timer);return null;
                case "WaitForSecondsRealtime..ctor":self!["delay"]=a;return null;
                case "WaitForEndOfFrame..ctor":return null;
                case "Animation.Play":
                    self!["startedAt"]=time;
                    if(a is string clip){
                        self["clip"]=clip;
                        if(self==Dance.Read("yandereAnim"))danceLayers[self.Child(clip).Int("layer")]=(clip,time);
                    }
                    return 1;
                case "Mathf.Round":return MathF.Round(F(0));
                case "Vector2.get_zero":return Vec(0,0,0);
                case "Vector2.get_down":return Vec(0,-1,0);
                case "Vector2.Lerp":return Point(Vector3.Lerp(V((Slot)a!),V((Slot)b!),Math.Clamp(F(2),0,1)));
                case "Vector3.Slerp":return CabinetSlerp(V((Slot)a!),V((Slot)b!),Math.Clamp(F(2),0,1));
                case "Quaternion.Slerp":return Quat(Quaternion.Slerp(Q((Slot)a!),Q((Slot)b!),Math.Clamp(F(2),0,1)));
                case "Color.Lerp":{
                    var color=new Slot();
                    foreach(var name in new[]{"r","g","b","a"}){
                        float start=((Slot)a!).Num(name);
                        color[name]=start+(((Slot)b!).Num(name)-start)*Math.Clamp(F(2),0,1);
                    }
                    return color;
                }
                case "Rect..ctor" when args.Length==4:
                    self!["position"]=Vec(F(0),F(1),0);self["size"]=Vec(F(2),F(3),0);return null;
                case "RectTransform.set_anchoredPosition":
                    self!["localPosition"]=self["anchoredPosition"]=a;return null;
                case "Transform.Rotate" when a is Slot direction:
                    self!["localRotation"]=Quat(Q(self.Child("localRotation"))*Angles(direction));return null;
                case "Object.Instantiate" when a is Slot prefab&&prefabs.TryGetValue(prefab,out var rows):{
                    var go=LoadNodes(rows,true);
                    CabinetNode(go,rows[0]);
                    go.Child("transform")["parent"]=b;
                    if(a==DanceUi.Read("arrowPrefab"))go.Child("transform")["anchoredPosition"]=Vec(0,-2000f,0);
                    return go;
                }
                case "Object.Destroy" when a is Slot item:{
                    var go=item.Child("gameObject");
                    if(b!=null&&F(1)>0)expires.Add((go,time+F(1)));else go["destroyed"]=1;
                    return null;
                }
                case "Transform.GetEnumerator":
                    return CabinetEnumerator(uiElements.Where(g=>g.Child("transform").Read("parent")==self)
                        .Select(g=>(object?)g.Child("transform")).ToArray());
                case "DDRMinigame.registerKeypress" when Table((Slot)self!.ArrayOf("trackCache")[I(a)]!).Count==0:
                    // The original getFirstNodeOn assumes the lane is nonempty.
                    return null;
                case "Dictionary`2.get_Keys":return new Slot{{"keys",Table(self!).Keys}};
                case "Dictionary`2.GetEnumerator":return CabinetEnumerator(CabinetEntries(self!));
                case "KeyCollection.get_Count":return ((IEnumerable<object?>)self!["keys"]!).Count();
                case "KeyCollection.GetEnumerator":return CabinetEnumerator(VisibleKeys(self!));
                case "KeyValuePair`2.get_Key":return self!.Read("Key");
                case "KeyValuePair`2.get_Value":return self!.Read("Value");
                case "Enumerable.ElementAt" when a is Slot collection&&collection.ContainsKey("pairs"):
                    return CabinetEntries(collection).ElementAt(I(b));
                case "Enumerable.OrderBy" when a is Slot collection&&collection.ContainsKey("pairs"):
                    return CabinetEntries(collection).OrderBy(item=>Callback(b,item));
                case "Enumerable.ToArray" when a is Slot keys&&keys.ContainsKey("keys"):
                    return ((IEnumerable<object?>)keys["keys"]!).ToArray();
                case "Array.Sort" when a is object?[] values:Array.Sort(values);return null;
            }
            return CollectionCall(id,fn,target,args);
        }
    }
}
