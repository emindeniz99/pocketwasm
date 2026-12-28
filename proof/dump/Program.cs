// dump DLL: the IL of every method of a DLL as JSON, which is what il2cpp makes C++ of. il.py runs it with unknown numbers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;

using var module = ModuleDefinition.ReadModule(args[0]);
var methods = new Dictionary<string, object>();
var fields = new Dictionary<string, object>();
foreach (TypeDefinition type in module.GetTypes())
{
    foreach (FieldDefinition f in type.Fields)
        fields[type.FullName + "::" + f.Name] = new
        {
            type = f.FieldType.FullName,
            isStatic = f.IsStatic,
            value = f.HasConstant ? f.Constant?.ToString() : null,
        };
    foreach (MethodDefinition m in type.Methods.Where(m => m.HasBody))
    {
        var at = new Dictionary<Instruction, int>();
        foreach (Instruction i in m.Body.Instructions)
            at[i] = at.Count;
        methods[Name(m)] = new
        {
            isStatic = !m.HasThis,
            // The checks that il2cpp leaves out: Option.NullChecks is 1, Option.ArrayBoundsChecks 2.
            without = m
                .CustomAttributes.Where(c =>
                    c.AttributeType.Name == "Il2CppSetOptionAttribute"
                    && c.ConstructorArguments[1].Value is CustomAttributeArgument { Value: false }
                )
                .Select(c => Convert.ToInt32(c.ConstructorArguments[0].Value)),
            parameters = m.Parameters.Select(p => p.ParameterType.FullName),
            locals = m.Body.Variables.Select(v => v.VariableType.FullName),
            returns = m.ReturnType.FullName,
            code = m.Body.Instructions.Select(i => new object[] { i.OpCode.Name, Operand(i, at) }),
            handlers = m.Body.ExceptionHandlers.Select(h => new
            {
                kind = h.HandlerType.ToString(),
                from = at[h.TryStart],
                to = at[h.TryEnd],
                handler = at[h.HandlerStart],
            }),
        };
    }
}
Console.Out.Write(JsonSerializer.Serialize(new { methods, fields }));

// Type::Method(parameters), with the arguments of generic types.
static string Name(MethodReference m)
{
    return m.DeclaringType.FullName
        + "::"
        + m.Name
        + "("
        + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName))
        + ")";
}

static object Operand(Instruction i, Dictionary<Instruction, int> at)
{
    switch (i.Operand)
    {
        case null:
            return null;
        case Instruction to:
            return at[to];
        case Instruction[] many:
            return many.Select(to => at[to]).ToArray();
        case VariableDefinition v:
            return v.Index;
        case ParameterDefinition p:
            return p.Index + (p.Method.HasThis ? 1 : 0);
        case MethodReference m:
            return new
            {
                method = Name(m),
                isStatic = !m.HasThis,
                count = m.Parameters.Count,
                returns = m.ReturnType.FullName,
            };
        case FieldReference f:
            return new { field = f.DeclaringType.FullName + "::" + f.Name, type = f.FieldType.FullName };
        case TypeReference t:
            return t.FullName;
        // The bits, because a text of a number can lose some.
        case float f:
            return BitConverter.SingleToUInt32Bits(f).ToString();
        case double d:
            return BitConverter.DoubleToUInt64Bits(d).ToString();
        case long l:
            return l.ToString();
        case string s:
            return "\"" + s;
        default:
            return i.Operand is IConvertible ? Convert.ToInt64(i.Operand) : i.Operand.ToString();
    }
}
