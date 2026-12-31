using System;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>What AssemblyScript wants of its host, the module "env": abort, trace, seed and the lines of console. Its texts are places in memory: characters of 16 bits, with their length in bytes in the four bytes before.
    /// For programs with WASI compile with @assemblyscript/wasi-shim, and this is not needed.</summary>
    public static class AssemblyScript
    {
        /// <summary>Gives a module what it imports.</summary>
        /// <param name="print">Gets what the program says, and whether it is an error.</param>
        public static Imports AddTo(Imports imports, Action<string, bool> print)
        {
            // throw and failed assertions end here: the text, the file, the line and the column.
            imports.Add("env", "abort", "iiii:", c =>
                throw new WasmTrap(
                    TrapKind.Trap,
                    Text(c, c.Int(0)) + " in " + Text(c, c.Int(1)) + ":" + c.Int(2) + ":" + c.Int(3)
                )
            );
            imports.Add("env", "trace", "iiddddd:", c =>
            {
                var r = new StringBuilder("trace: ").Append(Text(c, c.Int(0)));
                for (int i = 0; i < Math.Min(c.Int(1), 5); i++)
                    r.Append(i == 0 ? " " : ", ").Append(Numbers.Text(c.Double(2 + i)));
                print(r.ToString(), false);
                return 0;
            });
            imports.Add("env", "seed", ":d", c => Bits.Of((double)(DateTime.UtcNow.Ticks & 0xFFFFFFFFFFFF)));
            foreach (string one in new[] { "log", "info", "debug", "warn", "error" })
                imports.Add("env", "console." + one, "i:", c =>
                {
                    print(Text(c, c.Int(0)), one == "warn" || one == "error");
                    return 0;
                });
            imports.Add("env", "Date.now", ":d", c =>
                Bits.Of((double)((DateTime.UtcNow.Ticks - 621355968000000000) / 10000))
            );
            return imports;
        }

        /// <summary>A text of the program.</summary>
        public static string Text(Memory memory, int at)
        {
            return at == 0 ? "null" : Encoding.Unicode.GetString(memory.Read(at, memory.ReadInt(at - 4)));
        }

        static string Text(Call c, int at)
        {
            if (at != 0)
                c.Spend((uint)c.Memory.ReadInt(at - 4));
            return Text(c.Memory, at);
        }
    }
}
