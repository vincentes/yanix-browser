using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    internal void NormalLeaveTest(){
        // Both encodings of a successful return from a try/catch skip the
        // catch code. This is the shape of ReadAndCleanFile's normal exit.
        foreach(var leave in new[]{OpCodes.Leave,OpCodes.Leave_S}){
            var type=new TypeDefinition("Tests","LeaveFixture",TypeAttributes.Class);
            var method=new MethodDefinition("Check",MethodAttributes.Static,module.TypeSystem.Int32);
            type.Methods.Add(method);
            var body=method.Body;
            body.Variables.Add(new VariableDefinition(module.TypeSystem.Int32));
            var start=Instruction.Create(OpCodes.Ldc_I4_7);
            var handler=Instruction.Create(OpCodes.Pop);
            var result=Instruction.Create(OpCodes.Ldloc_0);
            var il=body.GetILProcessor();
            il.Append(start);
            il.Emit(OpCodes.Stloc_0);
            il.Emit(leave,result);
            il.Append(handler);
            il.Emit(OpCodes.Ldc_I4_M1);
            il.Emit(OpCodes.Stloc_0);
            il.Emit(leave,result);
            il.Append(result);
            il.Emit(OpCodes.Ret);
            body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch){
                CatchType=module.ImportReference(typeof(Exception)),TryStart=start,TryEnd=handler,
                HandlerStart=handler,HandlerEnd=result
            });
            fuel=20;
            if(I(Execute(method,null,[]))!=7)throw new InvalidDataException("Unexpected result of "+leave);
        }
        Console.WriteLine("Normal leave and leave.s passed.");
    }
}
