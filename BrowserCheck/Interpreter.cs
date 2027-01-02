using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.Code;

// Browser-side CIL reader for behaviours whose engine base types the CLR cannot instantiate.
// Never writes a patched assembly. Unsupported instructions stop at the exact IL offset.
sealed class Slot : Dictionary<string, object?>
{
    public object? Read(string key) => this.GetValueOrDefault(key);
    public Slot Child(string key)
    {
        if (Read(key) is Slot existing) return existing;
        var s = new Slot(); this[key] = s; return s;
    }
    public int Int(string key) => Convert.ToInt32(Read(key));
    public float Num(string key) => Convert.ToSingle(Read(key));
    public object?[] ArrayOf(string key) => (object?[])this[key]!;
}
sealed partial class Player : IDisposable
{
    readonly ModuleDefinition module;
    readonly Slot statics = new();
    readonly HashSet<string> initialized = new();
    readonly Dictionary<string, int> visits = new();
    int fuel;
    Instruction? stopAt;
    sealed record FieldAddress(Slot Target,string Key);
    sealed record LocalAddress(object?[] Values,int Index);
    public void Dispose()
    {
        module.Dispose();
        document.Dispose();
    }

    static object? Empty(TypeReference t) => t.MetadataType switch
    {
        MetadataType.Single => 0f,
        MetadataType.Double => 0d,
        MetadataType.String => "",
        MetadataType.Boolean or MetadataType.Int32 or MetadataType.Byte => 0,
        _ when t is TypeDefinition { IsEnum: true } => 0,
        _ => t.IsValueType ? new Slot() : null
    };
    static object? Field(Slot s, FieldReference f)
    {
        if (!s.TryGetValue(f.Name, out var value))
        {
            value = Empty(f.FieldType);
            if (value == null && f.FieldType is not ArrayType && f.FieldType.Name is not ("Predicate`1" or "Func`2") && !f.DeclaringType.FullName.StartsWith("HNS.") &&
                !f.DeclaringType.FullName.StartsWith("DDR")) value = new Slot();
            s[f.Name] = value;
        }
        return value;
    }
    static double Number(object? x) => Convert.ToDouble(x);
    static bool UnsignedCompare(Code op,object? a,object? b){
        if(b==null&&op==Cgt_Un)return a!=null;
        if(a is float or double||b is float or double){
            double left=Number(a),right=Number(b);
            if(double.IsNaN(left)||double.IsNaN(right))return true;
            return op switch{
                Bge_Un or Bge_Un_S=>left>=right,
                Bgt_Un or Bgt_Un_S or Cgt_Un=>left>right,
                Ble_Un or Ble_Un_S=>left<=right,
                _=>left<right
            };
        }
        static ulong Unsigned(object? x)=>x switch{long n=>unchecked((ulong)n),ulong n=>n,uint n=>n,_=>unchecked((uint)I(x))};
        ulong u=Unsigned(a),v=Unsigned(b);
        return op switch{
            Bge_Un or Bge_Un_S=>u>=v,
            Bgt_Un or Bgt_Un_S or Cgt_Un=>u>v,
            Ble_Un or Ble_Un_S=>u<=v,
            _=>u<v
        };
    }
    static int I(object? x) => Convert.ToInt32(x);
    static bool Truth(object? x) => x != null && (x is Slot or string or Array || Number(x) != 0);
    static bool Equal(object? x, object? y) => x is int or float or double or bool && y is int or float or double or bool ? Number(x) == Number(y) : Equals(x, y);
    static object Numeric(double value, object? a, object? b)
    {
        if (a is float || b is float) return (float)value;
        if (a is double || b is double) return value;
        return (int)value;
    }
    readonly Dictionary<(string,string,int),MethodDefinition> runCache=new();
    sealed class MethodFacts{public string Id="";public Mono.Cecil.Cil.MethodBody Body=null!;public bool HasThis,IsVoid;public int Locals,Stack;public int Visits;public Instruction First=null!;}
    readonly Dictionary<MethodDefinition,MethodFacts> methodCache=new(ReferenceEqualityComparer.Instance as IEqualityComparer<MethodDefinition>);
    MethodFacts Describe(MethodDefinition m){
        if(methodCache.TryGetValue(m,out var r))return r;
        string id=m.DeclaringType.Name+"."+m.Name;
        var body=m.Body??throw new NotSupportedException(id);
        return methodCache[m]=new(){Id=id,Body=body,HasThis=m.HasThis,IsVoid=m.ReturnType.MetadataType==MetadataType.Void,Locals=body.Variables.Count,Stack=body.MaxStackSize+2,First=body.Instructions[0]};
    }
    object? Run(string name, string method, Slot? instance, params object?[] args)
    {
        if(!runCache.TryGetValue((name,method,args.Length),out var m))
            runCache[(name,method,args.Length)]=m = module.GetType(name)?.Methods.SingleOrDefault(x => x.Name == method && x.Parameters.Count == args.Length)
            ?? throw new MissingMethodException(name, method);
        return Execute(m, instance, args);
    }
    object? Execute(MethodDefinition m, object? receiver, object?[] args,Instruction? entry=null)
    {
        var info=Describe(m);string id=info.Id;
        int writes=subtitleWrites,serial=nextLine;
        System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(visits,id,out _)++;
        var body=info.Body;bool hasThis=info.HasThis;
        var locals = info.Locals==0?Array.Empty<object?>():new object?[info.Locals];
        object? Arg(int n) => hasThis ? (n == 0 ? receiver : args[n - 1]) : args[n];
        var stack=new object?[info.Stack];int sp=0;
        var pc = entry??info.First;
        object? Pop()=>stack[--sp];
        void Push(object? value)=>stack[sp++]=value;
        Instruction ins=pc;Code op=Nop;
        try{
        while (pc != null)
        {
            if (pc == stopAt || pc == endOfLocomotion) return null;
            if (--fuel < 0) throw new InvalidOperationException("Frame work limit reached");
            ins = pc; pc = pc.Next;
            op = ins.OpCode.Code;
            object? a, b; int i;

            {
                switch (op)
                {
                    case Nop: case Constrained: case Readonly: case Code.Volatile: break;
                    case Ldarg_0: case Ldarg_1: case Ldarg_2: case Ldarg_3: Push(Arg(op - Ldarg_0)); break;
                    case Ldarg: case Ldarg_S: case Ldarga: case Ldarga_S: Push(args[((ParameterDefinition)ins.Operand).Index]); break;
                    case Starg: case Starg_S: args[((ParameterDefinition)ins.Operand).Index] = Pop(); break;
                    case Ldloc_0: case Ldloc_1: case Ldloc_2: case Ldloc_3: Push(locals[op - Ldloc_0]); break;
                    case Stloc_0: case Stloc_1: case Stloc_2: case Stloc_3: locals[op - Stloc_0] = Pop(); break;
                    case Ldloc:
                    case Ldloc_S:
                    case Ldloca:
                    case Ldloca_S:
                        var variable = (VariableDefinition)ins.Operand;
                        if (op is Ldloca or Ldloca_S && pc?.Operand is MethodReference targetCall && targetCall.Name is "TryParse" or "TryGetValue" && targetCall.Parameters[^1].ParameterType.IsByReference)
                            Push(new LocalAddress(locals,variable.Index));
                        else if(op is Ldloca or Ldloca_S && arcade?.IsCabinet==true && variable.VariableType.Name is "Single" or "RectTransform")
                            Push(new LocalAddress(locals,variable.Index));
                        else if (op is Ldloca or Ldloca_S && variable.VariableType.MetadataType==MetadataType.Single && pc?.Operand is MethodReference method && (method.Name=="TryParse"||arcade?.IsHNS==true&&method.Name=="TryGetValue"))
                            Push(new LocalAddress(locals,variable.Index));
                        else if(op is Ldloca or Ldloca_S && arcade is {IsHNS:true} or {IsCabinet:true} && locals[variable.Index] is Slot localValue &&
                            variable.VariableType.Name is "Vector2" or "Vector3" or "Quaternion" or "Color"){
                            // Struct writes affect the addressed local, leaving a source
                            // list element or another value local unchanged.
                            var copy=new Slot();foreach(var pair in localValue)copy[pair.Key]=pair.Value;
                            Push(locals[variable.Index]=copy);
                        }
                        else Push(locals[variable.Index] ??= Empty(variable.VariableType)); break;
                    case Stloc: case Stloc_S: locals[((VariableDefinition)ins.Operand).Index] = Pop(); break;
                    case Ldc_I4_M1:
                    case Ldc_I4_0:
                    case Ldc_I4_1:
                    case Ldc_I4_2:
                    case Ldc_I4_3:
                    case Ldc_I4_4:
                    case Ldc_I4_5:
                    case Ldc_I4_6:
                    case Ldc_I4_7:
                    case Ldc_I4_8: Push(op - Ldc_I4_0); break;
                    case Ldc_I4_S: Push(I(ins.Operand)); break;
                    case Ldc_I4: case Ldc_R4: case Ldc_R8: case Ldstr: Push(ins.Operand); break;
                    case Initobj: ((Slot)Pop()!).Clear(); break;
                    case Ldnull: Push(null); break;
                    case Code.Dup: Push(stack[sp-1]); break;
                    case Code.Pop: Pop(); break;
                    case Ldfld: case Ldflda:
                        var target=(Slot)Pop()!;
                        var prop=(FieldReference)ins.Operand;
                        var fieldValue=Field(target,prop);
                        // Array fields passed by reference are dereferenced by the callee.
                        if(op==Ldflda && (prop.Name=="VoiceClip"&&prop.FieldType.Name=="GameObject" || prop.FieldType is ArrayType || (fieldValue is not Slot && (pc?.OpCode.Code is Dup or Ldind_R4 or Ldind_I4 or Ldind_Ref || (arcade!=null||side)&&prop.FieldType.MetadataType==MetadataType.Single))))
                            Push(new FieldAddress(target,prop.Name));
                        else Push(fieldValue);break;
                    case Stfld: b = Pop(); ((Slot)Pop()!)[((FieldReference)ins.Operand).Name] = b; break;
                    case Stsfld:
                    case Ldsfld:
                    case Ldsflda:
                        {
                            var f = (FieldReference)ins.Operand;
                            var type = f.DeclaringType.FullName;
                            if (type == "System.String" && f.Name == "Empty") { Push(""); break; }
                            var data = statics.Child(type);
                            if (initialized.Add(type) && module.GetType(type)?.Methods.FirstOrDefault(x => x.Name == ".cctor") is { } ctor)
                                Execute(ctor, null, []);
                            if (op == Stsfld) data[f.Name] = Pop(); else Push(Field(data, f));
                            break;
                        }
                    case Code.Ldlen: Push(((Array)Pop()!).Length); break;
                    case Ldelem_Ref:
                    case Ldelem_R4: case Ldelem_U2: case Ldelem_I2:
                    case Ldelem_I4:
                    case Ldelem_U1:
                    case Ldelem_I1:
                    case Ldelem_Any:
                        i = I(Pop()); Push(((object?[])Pop()!)[i]); break;
                    case Ldelema:
                        i=I(Pop());
                        var elements=(object?[])Pop()!;
                        Push(elements[i] is Slot ? elements[i]:new LocalAddress(elements,i));break;
                    case Ldind_R4:case Ldind_I4:case Ldind_U1:case Ldind_Ref:case Ldobj:
                        a=Pop();
                        if(a is Slot value&&op==Ldobj){
                            var copy=new Slot();foreach(var member in value)copy.Add(member.Key,member.Value);Push(copy);
                        }
                        else if(a is FieldAddress af)Push(af.Target.Read(af.Key));
                        else{var source=(LocalAddress)a!;Push(source.Values[source.Index]);}break;
                    case Stind_R4:case Stind_I4:case Stind_I1:case Stind_Ref:case Stobj:
                        b=Pop();a=Pop();
                        if(a is Slot item&&b is Slot updated&&op==Stobj){
                            if(item!=updated){item.Clear();foreach(var member in updated)item.Add(member.Key,member.Value);}
                        }
                        else if(a is FieldAddress fieldAddress)fieldAddress.Target[fieldAddress.Key]=b;
                        else{var dest=(LocalAddress)a!;dest.Values[dest.Index]=b;}break;
                    case Stelem_Ref:
                    case Stelem_R4: case Stelem_I2:
                    case Stelem_I4:
                    case Stelem_I1:
                    case Stelem_Any:
                        b = Pop(); i = I(Pop()); ((object?[])Pop()!)[i] = b; break;
                    case Newarr:{
                        var array=new object?[I(Pop())];
                        var element=(TypeReference)ins.Operand;
                        if(element.IsPrimitive||element is TypeDefinition {IsEnum:true}){
                            object zero=element.MetadataType switch{MetadataType.Single=>0f,MetadataType.Double=>0d,_=>(object)0};
                            Array.Fill(array,zero);
                        }
                        Push(array);
                        break;
                    }
                    case Ldftn when arcade==null && ins.Operand is MethodDefinition pointer && pointer.Module==module && pointer.HasBody:
                        Push(pointer);break;
                    case Ldftn when arcade!=null:
                    case Ldtoken: Push(ins.Operand);break;
                    case Isinst when ins.Operand is ArrayType: Push(Pop() as Array);break;
                    case Isinst when arcade?.IsHNS==true:
                        a=Pop();Push(arcade.Matches(a,(TypeReference)ins.Operand)?a:null);break;
                    case Isinst:a=Pop();if(a!=null)throw new NotSupportedException("Runtime type test "+ins.Operand);Push(null);break;
                    case Box: case Unbox_Any: case Castclass: case Conv_U: case Conv_I: break;
                    case Conv_I4: Push((int)Number(Pop())); break;
                    case Conv_R4: Push((float)Number(Pop())); break;
                    case Conv_R8: Push(Number(Pop())); break;
                    case Add:
                    case Sub:
                    case Div:
                    case Rem:
                    case Mul:
                        b = Pop(); a = Pop(); double x = Number(a), y = Number(b);
                        Push(Numeric(op switch { Add => x + y, Sub => x - y, Mul => x * y, Div => x / y, _ => x % y }, a, b)); break;
                    case Neg: a = Pop(); Push(Numeric(-Number(a), a, null)); break;
                    case Shl: i=I(Pop());Push(I(Pop())<<i);break;
                    case Not: Push(~I(Pop()));break;
                    case And: case Or: case Xor: i = I(Pop()); int j = I(Pop()); Push(op == And ? i & j : op == Or ? i | j : i ^ j); break;
                    case Ceq:
                    case Cgt:
                    case Cgt_Un:
                    case Clt:
                    case Clt_Un:
                        b = Pop(); a = Pop(); Push(I(op switch { Ceq => Equal(a, b), Cgt_Un or Clt_Un=>UnsignedCompare(op,a,b), Cgt => Number(a) > Number(b), _ => Number(a) < Number(b) })); break;
                    case Leave: case Leave_S:
                        // A normal leave skips catch handlers. The existing finally-only
                        // path handles managed array enumerators without native resources.
                        if(arcade?.IsHNS!=true&&
                            !body.ExceptionHandlers.All(h=>h.HandlerType==ExceptionHandlerType.Catch)&&
                            !body.ExceptionHandlers.All(h=>h.HandlerType==ExceptionHandlerType.Finally))
                            throw new NotSupportedException("mixed or filtered exception handlers");
                        sp=0; pc=(Instruction)ins.Operand; break;
                    case Br: case Br_S: pc = (Instruction)ins.Operand; break;
                    case Brfalse:
                    case Brfalse_S:
                    case Brtrue:
                    case Brtrue_S:
                        if (Truth(Pop()) == (op is Brtrue or Brtrue_S)) pc = (Instruction)ins.Operand; break;
                    case Beq:
                    case Beq_S:
                    case Bne_Un:
                    case Bne_Un_S:
                    case Bge:
                    case Bge_S:
                    case Bge_Un:
                    case Bge_Un_S:
                    case Bgt:
                    case Bgt_S:
                    case Bgt_Un:
                    case Bgt_Un_S:
                    case Ble:
                    case Ble_S:
                    case Ble_Un:
                    case Ble_Un_S:
                    case Blt:
                    case Blt_S:
                    case Blt_Un:
                    case Blt_Un_S:
                        b = Pop(); a = Pop();
                        if (op switch
                        {
                            Beq or Beq_S => Equal(a, b),
                            Bne_Un or Bne_Un_S => !Equal(a, b),
                            Bge_Un or Bge_Un_S or Bgt_Un or Bgt_Un_S or Ble_Un or Ble_Un_S or Blt_Un or Blt_Un_S=>UnsignedCompare(op,a,b),
                            Bge or Bge_S => Number(a) >= Number(b),
                            Bgt or Bgt_S => Number(a) > Number(b),
                            Ble or Ble_S => Number(a) <= Number(b),
                            _ => Number(a) < Number(b)
                        }) pc = (Instruction)ins.Operand; break;
                    case Switch: i = I(Pop()); var choices = (Instruction[])ins.Operand; if ((uint)i < choices.Length) pc = choices[i]; break;
                    case Newobj:
                    case Code.Call:
                    case Callvirt:
                        {
                            var fn = (MethodReference)ins.Operand;
                            var call=DescribeCall(fn);
                            var argv = call.Arity==0?Array.Empty<object?>():new object?[call.Arity];
                            for (i = argv.Length - 1; i >= 0; --i) argv[i] = Pop();
                            var obj = op == Newobj ? new Slot() : call.HasThis ? Pop() : null;
                            if(call.IsToString&&ins.Previous?.OpCode.Code==Constrained&&
                                ins.Previous.Operand is TypeDefinition {IsEnum:true} enumeration){
                                // An enum array element uses ldelema before the constrained call.
                                if(obj is LocalAddress local)obj=local.Values[local.Index];
                                if(obj is FieldAddress field)obj=field.Target.Read(field.Key);
                                int number=I(obj);
                                Push(enumeration.Fields.FirstOrDefault(f=>f.HasConstant&&I(f.Constant)==number)?.Name??number.ToString());
                                break;
                            }
                            var ret = Invoke(fn, obj, argv);
                            if (op == Newobj) Push(obj);
                            else if (!call.IsVoid) Push(ret);
                            break;
                        }
                    case Ret:
                        // Only a completed write to the real school subtitle can start
                        // narration. A repeated, suppressed reaction exits without one.
                        if(writes!=subtitleWrites&&receiver is Slot track&&
                           id is "SubtitleScript.UpdateLabel" or "PersonaSubtitleScript.UpdateLabel")
                            CaptionChanged(id,track,I(args[0]),serial);
                        return info.IsVoid ? null : Pop();
                    default: throw new NotSupportedException(op.ToString());
                }
            }
        }
        }
        catch (Exception e) when(fuel>=0||e.Message!="Frame work limit reached")
        {
            throw new Exception($"{id} IL_{ins.Offset:x4} {op} / {e.Message}", e);
        }
        throw new Exception("No return in " + id);
    }
}
