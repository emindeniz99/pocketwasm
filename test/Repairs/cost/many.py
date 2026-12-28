#!/usr/bin/env python3
"""many.py COUNT marked|plain: a class of C# with so many small methods, each with a mark or without one, and a loop over all of them. For run.sh."""
import sys

count, how = int(sys.argv[1]), sys.argv[2]
# Four kinds: numbers, a text, a struct, nothing back.
KINDS = [("int", "int a, int b", "a * {0} + b + Sum", "x, {0}"), ("string", "string a, int b", "b > 1000000 ? a + b : a", '"t", x'), ("Things", "Things a, float b", "a", "it, 1f"), ("void", "int a", "Sum += a + {0}", "x")]
print("using System; using System.Runtime.CompilerServices; using WasmCore; using LiveGame;")
print("[Guest] public partial struct Things { public string Name; public int Price; public bool IsRare; }")
print('[Guest("many")] public sealed partial class Many\n{\n    public int Sum;')
for i in range(count):
    gives, takes, code, _ = KINDS[i % 4]
    body = "{ return " + code.format(i) + "; }" if gives != "void" else "{ " + code.format(i) + "; }"
    old = "[MethodImpl(MethodImplOptions.NoInlining)] " + ("" if how == "marked" else "public ")
    if how == "marked":
        print("    [CanRepair, MethodImpl(MethodImplOptions.NoInlining)] public partial %s M%d(%s);" % (gives, i, takes))
    # Unmarked ones are no members for guests either: this counts the marks alone.
    else:
        old = "[GuestHidden] " + old
    print("    %s%s %sM%d(%s) %s" % (old, gives, "Old" if how == "marked" else "", i, takes, body))
print("}\npublic static class All\n{\n    [MethodImpl(MethodImplOptions.NoInlining)] public static void Each(Many m, int x, Things it)\n    {")
for i in range(count):
    print("        m.M%d(%s);" % (i, KINDS[i % 4][3].format(i)))
print("    }\n    public const int Count = %d;\n    public static object List() { return %s; }\n}" % (count, "new MarkedMethods()" if how == "marked" and count else "null"))
