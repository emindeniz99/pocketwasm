// What a plugin gives to the functions of the game: numbers for texts, lists, objects and structures, which can lie. A module with one function for each function of the game hands on what the input says.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PocketWasm;
using Tests;
using Module = PocketWasm.Module;
using Type = PocketWasm.Type;

namespace Fuzz
{
    static class Values
    {
        static byte[] forwards;
        static List<string> signatures;

        static byte Of(char c)
        {
            return c == 'i' ? Type.I32
                : c == 'l' ? Type.I64
                : c == 'f' ? Type.F32
                : Type.F64;
        }

        // Imports does not say what it has, so this looks.
        static void Prepare()
        {
            Imports imports = new Kinds().AddTo(new Imports(), new GuestHost());
            var items =
                (Dictionary<string, object>)
                    typeof(Imports).GetField("items", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(imports);
            var b = new Build();
            signatures = new List<string>();
            foreach (var one in items.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var type = (FuncType)one.Value.GetType().GetField("Type").GetValue(one.Value);
                int colon = one.Key.IndexOf(':'),
                    length = int.Parse(one.Key.Substring(0, colon));
                b.Type(
                        string.Concat(type.Params.Select(Letters.Show)),
                        string.Concat(type.Results.Select(Letters.Show))
                    )
                    .Add(
                        2,
                        one.Key.Substring(colon + 1, length),
                        one.Key.Substring(colon + 1 + length),
                        0,
                        Build.U(signatures.Count)
                    );
                signatures.Add(Letters.Show(type));
            }
            int n = signatures.Count;
            for (int i = 0; i < n; i++)
            {
                var code = new List<byte>();
                for (int k = 0; k < signatures[i].IndexOf(':'); k++)
                    code.AddRange(new byte[] { 0x20, (byte)k });
                b.Function(i, null, code.ToArray(), 0x10, Build.U(i)).Export("f" + i, 0, n + i);
            }
            // The place for what the game gives: the global, which goes on by the size that is asked for.
            b.Type("iiii", "i")
                .Function(n, null, 0x23, 0, 0x23, 0, 0x20, 3, 0x6A, 0x24, 0)
                .Export("cabi_realloc", 0, 2 * n)
                .Add(6, 0x7F, 1, 0x41, Build.S(4096), 0x0B)
                .Export("next", 3, 0)
                .Add(5, 1, 1, 4)
                .Export("memory", 2, 0);
            forwards = b.Bytes();
        }

        static readonly long[] Often =
        {
            0,
            1,
            -1,
            2,
            8,
            64,
            100,
            4096,
            65535,
            65536,
            int.MaxValue,
            int.MinValue,
            0x7FF8000000000000,
            1 << 28,
        };

        // First 256 bytes of what stands in the memory from 0 on, then calls: which one, how each number is made, and the numbers.
        public static void Call(byte[] b)
        {
            if (forwards == null)
                Prepare();
            var kinds = new Kinds();
            kinds.Make("Ada");
            var host = new GuestHost { MaxBytes = 1 << 20, MaxObjects = 100 };
            var one = new Instance(
                new Module(forwards, false),
                kinds.AddTo(new Imports(), host),
                new Store(Modules.Small())
            );
            int at = Math.Min(256, b.Length / 2);
            one.Memory.Write(0, b.AsSpan(0, at));
            byte next() => at < b.Length ? b[at++] : (byte)0;
            for (int calls = 0; at < b.Length && calls < 30; calls++)
            {
                int which = (next() | next() << 8) % (signatures.Count + 1);
                if (which == signatures.Count)
                {
                    ((Global)one.Export("next")).Value = (int)Often[next() % Often.Length];
                    continue;
                }
                var with = new long[signatures[which].IndexOf(':')];
                for (int i = 0; i < with.Length; i++)
                {
                    int how = next();
                    long x =
                        how < 128 ? how
                        : how < 200 ? Often[how % Often.Length]
                        : how < 230 ? next() | next() << 8
                        : next() | next() << 8 | next() << 16 | (long)next() << 24;
                    char type = signatures[which][i];
                    with[i] = type == 'i' || type == 'f' ? (int)x : x;
                }
                try
                {
                    one.Call("f" + which, with);
                    host.Update();
                }
                catch (WasmTrap e)
                {
                    Modules.Good(e);
                }
                // The game's own function said no, in its own words.
                catch (Exception e)
                    when (e.StackTrace.Split('\n')[0].Contains("Tests.Kinds")
                        || e.GetType() == typeof(InvalidOperationException)
                        || e is GuestFailed
                    ) { }
                if (host.Objects > 100)
                    throw new Found("the guest holds " + host.Objects + " objects");
            }
        }
    }
}
