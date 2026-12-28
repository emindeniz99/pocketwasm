"""many.py N: N marked functions, and one that calls each of them, for what they cost."""
import sys
n = int(sys.argv[1])
print("#if !UNMARKED\nusing LiveGame;\n#endif\nstatic class Many\n{\n    public const int Count = %d;" % n)
for i in range(n):
    print(f'#if !UNMARKED\n    static readonly Repair r{i} = new Repair("Many.F{i}");\n#endif\n    static int F{i}(int a, int b)\n    {{\n#if !UNMARKED\n        if (r{i}.Takes(out int r, a, b)) return r;\n#endif\n        return a * b + {i};\n    }}')
# In tens: il2cpp makes one line of a sum, and clang takes 256 brackets.
for k in range(0, n, 10):
    print(f"    static int G{k}(int a, int b)\n    {{\n        return " + " + ".join(f"F{i}(a, b)" for i in range(k, min(n, k + 10))) + ";\n    }")
print("    public static int All(int a, int b)\n    {\n        int sum = 0;")
for k in range(0, n, 10):
    print(f"        {{ int x = G{k}(a, b); if (x != -7) sum += x; }}")
print("        return sum;\n    }\n#if !UNMARKED\n    public static readonly Repair[] List = { " + ", ".join(f"r{i}" for i in range(n)) + " };\n#endif\n}")
