// dotnet run unused.cs -- DLL...: what of a DLL nothing in it uses, and what only one method uses. For the DLLs of build.sh, in $BENCH/tiny/NAME/engine: with Minimal all of them stay in the game.
// Public names are listed too: the game may use those. ALL=1: every method with the size of its IL, how many use it, and two of them.
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

var codes = typeof(OpCodes).GetFields().Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => (int)(ushort)o.Value);
var users = new Dictionary<string, HashSet<string>>();
var all = new List<(string Name, string Kind, string Seen, int Size)>();
foreach (string file in args)
{
    using var pe = new PEReader(File.OpenRead(file));
    var r = pe.GetMetadataReader();
    string Owner(EntityHandle h) =>
        h.Kind switch
        {
            HandleKind.TypeDefinition => r.GetString(r.GetTypeDefinition((TypeDefinitionHandle)h).Name),
            HandleKind.TypeReference => r.GetString(r.GetTypeReference((TypeReferenceHandle)h).Name),
            _ => "?",
        };
    string Signature(BlobHandle h) => "/" + Convert.ToHexString(r.GetBlobBytes(h));
    string Name(EntityHandle h)
    {
        switch (h.Kind)
        {
            case HandleKind.MethodDefinition:
                var m = r.GetMethodDefinition((MethodDefinitionHandle)h);
                return Owner(m.GetDeclaringType()) + "." + r.GetString(m.Name) + Signature(m.Signature);
            case HandleKind.FieldDefinition:
                var f = r.GetFieldDefinition((FieldDefinitionHandle)h);
                return Owner(f.GetDeclaringType()) + "." + r.GetString(f.Name);
            case HandleKind.MemberReference:
                var x = r.GetMemberReference((MemberReferenceHandle)h);
                return Owner(x.Parent) + "." + r.GetString(x.Name) + (x.GetKind() == MemberReferenceKind.Method ? Signature(x.Signature) : "");
            case HandleKind.MethodSpecification:
                return Name(r.GetMethodSpecification((MethodSpecificationHandle)h).Method);
            default:
                return "";
        }
    }
    foreach (var h in r.FieldDefinitions)
        if ((r.GetFieldDefinition(h).Attributes & FieldAttributes.Literal) == 0)
            all.Add((Name(h), "field", (r.GetFieldDefinition(h).Attributes & FieldAttributes.FieldAccessMask).ToString(), 0));
    foreach (var h in r.MethodDefinitions)
    {
        var m = r.GetMethodDefinition(h);
        string me = Name(h);
        byte[] il = m.RelativeVirtualAddress == 0 ? [] : pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes()!;
        for (int i = 0; i < il.Length; )
        {
            int code = il[i++];
            OpCode o = codes[code == 0xFE ? 0xFE00 | il[i++] : code];
            if (o.OperandType is OperandType.InlineField or OperandType.InlineMethod or OperandType.InlineTok)
            {
                string used = Name(MetadataTokens.EntityHandle(BitConverter.ToInt32(il, i)));
                if (used != "" && used != me)
                {
                    if (!users.TryGetValue(used, out var list))
                        users[used] = list = [];
                    list.Add((o.Name!.StartsWith("st") ? "=" : "") + me);
                }
            }
            i += o.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, i),
                _ => 4,
            };
        }
        all.Add((me, (m.Attributes & MethodAttributes.Virtual) != 0 ? "virtual" : "method", (m.Attributes & MethodAttributes.MemberAccessMask).ToString(), il.Length));
    }
}
foreach (var one in all)
{
    var by = users.GetValueOrDefault(one.Name) ?? [];
    int reads = by.Count(x => x[0] != '=');
    string name = one.Name.Split('/')[0];
    if (Environment.GetEnvironmentVariable("ALL") != null)
        Console.WriteLine($"{one.Kind, -8}{one.Seen, -10}{one.Size, 5}{by.Count, 4} {name} {string.Join(" ", by.Take(2).Select(x => x.Split('/')[0]))}");
    else if (reads == 0)
        Console.WriteLine($"nobody  {one.Kind, -8}{one.Seen, -10}{one.Size, 5} {name}{(by.Count > 0 ? ", only written" : "")}");
    else if (by.Count == 1 && one.Kind == "method" && one.Seen != "Public")
        Console.WriteLine($"one     {one.Kind, -8}{one.Seen, -10}{one.Size, 5} {name}, by {by.First().Split('/')[0]}");
}
