// rewrite CORE.dll GATE.dll OUT.dll: the core with a call of Gate.Pass before each array and before each method of .NET that makes one or a string. Without a change of the source, so that what is tested is what games get.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

var core = ModuleDefinition.ReadModule(args[0]);
MethodReference pass = core.ImportReference(
    ModuleDefinition.ReadModule(args[1]).GetType("Gate").Methods.Single(m => m.Name == "Pass")
);
int arrays = 0,
    others = 0;

// The memory is asked for before anything of a list changes, so a call that fails is one that did not happen.
static bool Asks(MethodReference m)
{
    string type = m.DeclaringType.Namespace + "." + m.DeclaringType.Name;
    return type switch
    {
        "System.Array" => m.Name == "Resize",
        "System.String" => m.Name
            is "Concat"
                or "Substring"
                or "Join"
                or "Format"
                or ".ctor"
                or "Replace"
                or "Split"
                or "ToCharArray",
        "System.Text.Encoding" => m.Name is "GetString" or "GetBytes",
        "System.Collections.Generic.List`1"
        or "System.Collections.Generic.Stack`1"
        or "System.Collections.Generic.Queue`1" => m.Name
            is "Add"
                or "AddRange"
                or "Insert"
                or "ToArray"
                or "Push"
                or "Enqueue"
                or ".ctor",
        "System.Collections.Generic.Dictionary`2" or "System.Collections.Generic.HashSet`1" => m.Name
            is "Add"
                or "set_Item"
                or "TryAdd"
                or ".ctor",
        "System.Text.StringBuilder" => m.Name is "Append" or "ToString" or ".ctor",
        "System.IO.File" => m.Name is "ReadAllBytes",
        "System.Span`1" or "System.ReadOnlySpan`1" => m.Name == "ToArray",
        _ => m.Name == "Clone",
    };
}

foreach (TypeDefinition type in core.GetTypes())
foreach (MethodDefinition method in type.Methods.Where(m => m.HasBody))
{
    var il = method.Body.GetILProcessor();
    method.Body.SimplifyMacros();
    foreach (Instruction at in method.Body.Instructions.ToArray())
    {
        bool array = at.OpCode == OpCodes.Newarr;
        if (
            !array
            && !(
                (at.OpCode == OpCodes.Call || at.OpCode == OpCodes.Callvirt || at.OpCode == OpCodes.Newobj)
                && Asks((MethodReference)at.Operand)
            )
        )
            continue;
        if (array)
            arrays++;
        else
            others++;
        // Jumps to the place go to the call: it takes the place of the instruction, which follows. A call after "constrained." or "tail." stays with it.
        if (at.Previous != null && at.Previous.OpCode.OpCodeType == OpCodeType.Prefix)
            continue;
        var copy = Instruction.Create(OpCodes.Nop);
        copy.OpCode = at.OpCode;
        copy.Operand = at.Operand;
        at.OpCode = OpCodes.Call;
        at.Operand = pass;
        il.InsertAfter(at, copy);
    }
    method.Body.OptimizeMacros();
}
core.Write(args[2]);
Console.WriteLine(arrays + " arrays and " + others + " other places can fail");
