// left FOLDER: a line for each type and member in the DLLs of a folder: assembly, public or hidden, T, M, P or F for type, method, property and field, and the name.
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

foreach (string file in Directory.GetFiles(args[0], "*.dll"))
{
    using var pe = new PEReader(File.OpenRead(file));
    if (!pe.HasMetadata)
        continue;
    MetadataReader r = pe.GetMetadataReader();
    string assembly = Path.GetFileNameWithoutExtension(file);
    foreach (TypeDefinitionHandle h in r.TypeDefinitions)
    {
        TypeDefinition t = r.GetTypeDefinition(h),
            outer = t;
        string name = r.GetString(t.Name);
        bool isPublic =
            (t.Attributes & TypeAttributes.VisibilityMask) is TypeAttributes.Public or TypeAttributes.NestedPublic;
        for (var d = t.GetDeclaringType(); !d.IsNil; d = outer.GetDeclaringType())
        {
            outer = r.GetTypeDefinition(d);
            name = r.GetString(outer.Name) + "+" + name;
        }
        if (!outer.Namespace.IsNil)
            name = r.GetString(outer.Namespace) + "." + name;
        void Say(bool isPublic, char kind, string member) =>
            Console.WriteLine($"{assembly} {(isPublic ? "public" : "hidden")} {kind} {name}{member}");
        Say(isPublic, 'T', "");
        foreach (MethodDefinitionHandle m in t.GetMethods())
        {
            MethodDefinition d = r.GetMethodDefinition(m);
            Say(
                isPublic && (d.Attributes & MethodAttributes.MemberAccessMask) == MethodAttributes.Public,
                'M',
                "::" + r.GetString(d.Name)
            );
        }
        foreach (PropertyDefinitionHandle p in t.GetProperties())
            Say(isPublic, 'P', "::" + r.GetString(r.GetPropertyDefinition(p).Name));
        foreach (FieldDefinitionHandle f in t.GetFields())
            Say(isPublic, 'F', "::" + r.GetString(r.GetFieldDefinition(f).Name));
    }
}
