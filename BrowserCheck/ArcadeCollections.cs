using Mono.Cecil;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        static List<object?> Values(Slot s)
        {
            if(s.Read("values") is List<object?> list)return list;
            List<object?> empty=[];s["values"]=empty;return empty;
        }
        static Dictionary<object,object?> Table(Slot s)
        {
            if(s.Read("pairs") is Dictionary<object,object?> pairs)return pairs;
            Dictionary<object,object?> empty=[];s["pairs"]=empty;return empty;
        }
        static IEnumerable<object?> Sequence(object? src)
        {
            if(src is object?[] array)return array;
            if(src is Slot slot)return Values(slot);
            if(src is IEnumerable<object?> values)return values;
            throw new NotSupportedException("Expected collection");
        }
        object? Callback(object? handler,params object?[] args)
        {
            if(handler is not Slot del)return null;
            var method=(MethodDefinition)del["fn"]!;
            return player.Execute(method,del.Read("target"),args);
        }
        object? CollectionCall(string id,MethodReference fn,object? target,object?[] args)
        {
            var s=target as Slot;
            var a=args.ElementAtOrDefault(0);var b=args.ElementAtOrDefault(1);
            if(fn.DeclaringType.Namespace=="System"&&args.Length==2&&fn.Name==".ctor"&&b is MethodDefinition){
                s!["target"]=a;s["fn"]=b;return null;
            }
            if(fn.Name=="Invoke"&&s?.Read("fn") is MethodDefinition)return Callback(s,args);
            switch(id){
                case "Type.GetTypeFromHandle":return a;
                case "Enum.GetValues" when a is TypeDefinition type:
                    return type.Fields.Where(f=>f.HasConstant).Select(f=>f.Constant).ToArray();
                case "List`1..ctor":
                    if(a!=null&&a is not int)Values(s!).AddRange(Sequence(a));
                    return null;
                case "List`1.get_Count":return Sequence(target).Count();
                case "List`1.get_Item":return Sequence(target).ElementAt(I(a));
                case "List`1.set_Item" when s!=null:Values(s)[I(a)]=b;return null;
                case "List`1.Add":Values(s!).Add(a);return null;
                case "List`1.AddRange":Values(s!).AddRange(Sequence(a));return null;
                case "List`1.Clear":Values(s!).Clear();return null;
                case "List`1.Contains":return I(Sequence(target).Contains(a));
                case "List`1.Remove":return I(Values(s!).Remove(a));
                case "List`1.RemoveAt":Values(s!).RemoveAt(I(a));return null;
                case "List`1.IndexOf":return Values(s!).IndexOf(a);
                case "List`1.RemoveAll":return Values(s!).RemoveAll(v=>Truth(Callback(a,v)));
                case "List`1.ToArray":return Sequence(target).ToArray();
                case "Dictionary`2..ctor":return null;
                case "Dictionary`2.set_Item":case "Dictionary`2.Add":Table(s!)[a!]=b;return null;
                case "Dictionary`2.get_Item":return Table(s!)[a!];
                case "Dictionary`2.get_Count":return Table(s!).Count;
                case "Dictionary`2.Clear":Table(s!).Clear();return null;
                case "Dictionary`2.ContainsKey":return I(Table(s!).ContainsKey(a!));
                case "Dictionary`2.Remove":return I(Table(s!).Remove(a!));
                case "Dictionary`2.TryGetValue":{
                    bool present=Table(s!).TryGetValue(a!,out var value);
                    if(b is LocalAddress local)local.Values[local.Index]=value;
                    if(b is FieldAddress field)field.Target[field.Key]=value;
                    return I(present);
                }
                case "Array.GetEnumerator":case "IEnumerable.GetEnumerator":case "IEnumerable`1.GetEnumerator":
                case "List`1.GetEnumerator":return new Slot{{"iter",Sequence(target).GetEnumerator()}};
                case "Enumerator.MoveNext":case "IEnumerator.MoveNext":return I(((IEnumerator<object?>)s!["iter"]!).MoveNext());
                case "Enumerator.get_Current":case "IEnumerator.get_Current":case "IEnumerator`1.get_Current":
                    return ((IEnumerator<object?>)s!["iter"]!).Current;
                case "IDisposable.Dispose":case "Enumerator.Dispose":return null;
                case "Enumerable.Where":return Sequence(a).Where(v=>Truth(Callback(b,v))).ToArray();
                case "Enumerable.Select":return Sequence(a).Select(v=>Callback(b,v)).ToArray();
                case "Enumerable.OrderBy":return Sequence(a).OrderBy(v=>Callback(b,v)).ToArray();
                case "Enumerable.FirstOrDefault":return b==null?Sequence(a).FirstOrDefault():Sequence(a).FirstOrDefault(v=>Truth(Callback(b,v)));
                case "Enumerable.Count":return b==null?Sequence(a).Count():Sequence(a).Count(v=>Truth(Callback(b,v)));
                case "Enumerable.All":return I(Sequence(a).All(v=>Truth(Callback(b,v))));
                case "Enumerable.Any":return I(b==null?Sequence(a).Any():Sequence(a).Any(v=>Truth(Callback(b,v))));
                case "Enumerable.ToList":return new Slot{{"values",Sequence(a).ToList()}};
            }
            return unbound;
        }
    }
}
