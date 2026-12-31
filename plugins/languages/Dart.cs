#if !WASM_NO_GC || !WASM_NO_LOWERED && !WASM_NO_PIECES
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>
    /// What Dart programs want that <c>dart compile wasm --standalone</c> made: the functions of the module "dart", as sdk/lib/_internal/wasm/standalone/embedder.dart of Dart 3.14 describes them. Its texts are texts of C#. They may change with each version of Dart.
    /// <para>Not here, so a call of them is a trap: RegExp, Expando, WeakReference, Finalizer, time zones and what debuggers use.</para>
    /// </summary>
    public sealed class Dart
    {
        sealed class Task
        {
            public Function Callback;
            public Kept Argument;
            public long When,
                Again;
        }

        /// <summary>Gets each line that the program prints.</summary>
        public Action<string> Print;

        /// <summary>Where the program has to live.</summary>
        public Store Store
        {
            get { return store; }
        }

        readonly Store store;
        readonly Limits limits;
        readonly Bridge bridge;
        readonly Queue<Task> soon = new Queue<Task>();
        readonly List<Task> later = new List<Task>();
        readonly System.Random random = new System.Random();

        public Dart(Limits limits = null)
        {
            this.limits = limits ?? new Limits();
            store = new Store(this.limits);
            bridge = new Bridge(store);
        }

        /// <summary>Gives a module what it imports.</summary>
        public Imports AddTo(Imports imports, Module module)
        {
            JsStrings.AddTo(imports, module, store, bridge, "");
            Add(imports, "print", c =>
            {
                Print?.Invoke(Text(c, 0));
                return 0;
            });
            Add(imports, "jsonEncodeString", c => New(c, Quoted(Text(c, 0))));

            Add(imports, "stringFromCharCodeArray", c => New(c, bridge.Text(c, c.Long(0), c.Int(1), c.Int(2))));
            Add(imports, "stringFromAsciiBytes", c => New(c, bridge.Text(c, c.Long(0), c.Int(1), c.Int(2), true)));
            Add(imports, "stringToCodeUnits", c =>
            {
                bridge.Write(c, c.Long(1), c.Int(2), Text(c, 0));
                return 0;
            });
            Add(imports, "stringLength", c => Text(c, 0).Length);
            Add(imports, "stringEquals", c =>
            {
                string a = Text(c, 0);
                c.Spend(a.Length >> 3);
                return a == Text(c, 1) ? 1 : 0;
            });
            Add(imports, "stringCompare", c =>
            {
                string a = Text(c, 0);
                c.Spend(a.Length >> 3);
                return Math.Sign(string.CompareOrdinal(a, Text(c, 1)));
            });
            Add(imports, "stringCodeUnitAt", c =>
            {
                string a = Text(c, 0);
                Within(c.Int(1), a.Length - 1);
                return a[c.Int(1)];
            });
            Add(imports, "stringIndexOfString", c =>
            {
                string a = Text(c, 0),
                    b = Text(c, 1);
                Within(c.Int(2), a.Length);
                c.Spend(a.Length);
                return a.IndexOf(b, c.Int(2), StringComparison.Ordinal);
            });
            Add(imports, "stringLastIndexOfString", c =>
            {
                string a = Text(c, 0),
                    b = Text(c, 1);
                Within(c.Int(2), a.Length);
                c.Spend(a.Length);
                for (int i = Math.Min(c.Int(2), a.Length - b.Length); i >= 0; i--)
                    if (string.CompareOrdinal(a, i, b, 0, b.Length) == 0)
                        return i;
                return -1;
            });
            Add(imports, "stringReplaceAllString", c =>
            {
                string a = Text(c, 0),
                    b = Text(c, 1),
                    to = Text(c, 2);
                // Pay before it is made: each letter can become a long text.
                JsStrings.Room(c, a.Length + (long)a.Length * to.Length);
                if (b.Length > 0)
                    return New(c, a.Replace(b, to));
                var r = new StringBuilder(to);
                foreach (char one in a)
                    r.Append(one).Append(to);
                return New(c, r.ToString());
            });
            Add(imports, "stringSubstring", c =>
            {
                string a = Text(c, 0);
                Within(c.Int(2), a.Length);
                Within(c.Int(1), c.Int(2));
                return New(c, a.Substring(c.Int(1), c.Int(2) - c.Int(1)));
            });
            Add(imports, "stringToLowerCase", c => New(c, Text(c, 0).ToLowerInvariant()));
            Add(imports, "stringToUpperCase", c => New(c, Text(c, 0).ToUpperInvariant()));
            Add(imports, "stringConcat", c => JsStrings.Join(c, store));
            Add(imports, "stringRepeat", c =>
            {
                string a = Text(c, 0);
                int times = Math.Max(c.Int(1), 0);
                JsStrings.Room(c, (long)a.Length * times);
                return New(c, new StringBuilder().Insert(0, a, times).ToString());
            });
            Add(imports, "stringReplaceRange", c =>
            {
                string a = Text(c, 0);
                Within(c.Int(2), a.Length);
                Within(c.Int(1), c.Int(2));
                JsStrings.Room(c, (long)a.Length + Text(c, 3).Length);
                return New(c, a.Substring(0, c.Int(1)) + Text(c, 3) + a.Substring(c.Int(2)));
            });

            Add(imports, "stringBufferCreate", c =>
            {
                c.Spend(50);
                return store.Reference(new StringBuilder());
            });
            Add(imports, "stringBufferWriteString", c =>
            {
                string a = Text(c, 1);
                return Append(c, a);
            });
            Add(imports, "stringBufferWriteCharCode", c =>
            {
                Within(c.Int(1), 0x10FFFF);
                return Append(c, JsStrings.Character(c.Int(1)));
            });
            Add(imports, "stringBufferClear", c =>
            {
                Buffer(c).Clear();
                return 0;
            });
            Add(imports, "stringBufferLength", c => Buffer(c).Length);
            Add(imports, "stringBufferToString", c => New(c, Buffer(c).ToString()));

            Add(imports, "i64ToString", c => New(c, Numbers.Text(c.Long(0), c.Int(1))));
            Add(imports, "f64ToString", c =>
            {
                // Dart writes 1.0 where JavaScript writes 1.
                string s = Numbers.Text(c.Double(0));
                return New(
                    c,
                    c.Double(0) == 0 && 1 / c.Double(0) < 0 ? "-0.0"
                        : s.IndexOfAny(new[] { '.', 'e', 'N', 'I' }) < 0 ? s + ".0"
                        : s
                );
            });
            Add(imports, "f64ToFixed", c =>
            {
                Within(c.Int(1), 100);
                c.Spend(20000);
                return New(c, Numbers.Fixed(c.Double(0), c.Int(1)));
            });
            Add(imports, "f64ToPrecision", c =>
            {
                Within(c.Int(1) - 1, 99);
                c.Spend(20000);
                return New(c, Numbers.Precision(c.Double(0), c.Int(1)));
            });
            Add(imports, "f64ToExponential", c => New(c, Numbers.Exponential(c.Double(0))));
            Add(imports, "f64ToExponentialWithFractionDigits", c =>
            {
                Within(c.Int(1), 100);
                c.Spend(20000);
                return New(c, Numbers.Exponential(c.Double(0), c.Int(1)));
            });
            Add(imports, "doubleTryParse", c =>
            {
                string a = Text(c, 0);
                c.Spend(a.Length);
                double? x = Numbers.Parse(a);
                return x == null ? 0 : store.Reference(x.Value);
            });
            Add(imports, "tryParseResultGetDouble", c =>
                Bits.Of(store.Object(c.Long(0)) is double x ? x : throw new WasmTrap(TrapKind.Trap, "not a number"))
            );
            Add(imports, "doubleParseInfallible", c =>
            {
                string a = Text(c, 0);
                c.Spend(a.Length);
                return Bits.Of(Numbers.Parse(a) ?? double.NaN);
            });

            Add(imports, "mathPow", c =>
                Bits.Of(c.Double(0) == 1 || c.Double(1) == 0 ? 1 : Math.Pow(c.Double(0), c.Double(1)))
            );
            Add(imports, "mathAtan2", c => Bits.Of(Math.Atan2(c.Double(0), c.Double(1))));
            Add(imports, "mathSin", c => Bits.Of(Math.Sin(c.Double(0))));
            Add(imports, "mathCos", c => Bits.Of(Math.Cos(c.Double(0))));
            Add(imports, "mathTan", c => Bits.Of(Math.Tan(c.Double(0))));
            Add(imports, "mathAsin", c => Bits.Of(Math.Asin(c.Double(0))));
            Add(imports, "mathAcos", c => Bits.Of(Math.Acos(c.Double(0))));
            Add(imports, "mathAtan", c => Bits.Of(Math.Atan(c.Double(0))));
            Add(imports, "mathExp", c => Bits.Of(Math.Exp(c.Double(0))));
            Add(imports, "mathLog", c => Bits.Of(Math.Log(c.Double(0))));
            Add(imports, "randomInt", c =>
                (long)random.Next(1 << 30) << 34 ^ (long)random.Next(1 << 30) << 15 ^ random.Next(1 << 30)
            );
            Add(imports, "randomIntSecure", c =>
                BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 8) << 8
                ^ BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0)
            );

            Add(imports, "currentTime", c => (DateTime.UtcNow.Ticks - 621355968000000000) / 10);
            Add(imports, "monotonicClockFrequency", c => 1000000);
            Add(imports, "monotonicClockTicks", c => Now());
            Add(imports, "isWindows", c => 0);
            Add(imports, "baseUri", c => 0);
            Add(imports, "stackTraceGetCurrent", c => store.Reference(""));
            Add(imports, "stackTraceToString", c => c.Long(0));

            Add(imports, "queueMicrotask", c =>
            {
                soon.Enqueue(New(c, 0, 0, 1));
                return 0;
            });
            Add(imports, "scheduleOnce", c => Later(New(c, c.Long(0), 0, 2)));
            Add(imports, "scheduleRepeated", c => Later(New(c, c.Long(0), Math.Max(c.Long(0), 1000), 2)));
            Add(imports, "clearSchedule", c =>
            {
                if (store.Object(c.Long(0)) is Task one && later.Remove(one))
                    one.Argument.Release();
                return 0;
            });
            return imports;
        }

        /// <summary>Runs main, and what it left to do at once.</summary>
        public void Run(Instance program, params string[] arguments)
        {
            Kept list = bridge.List(program, arguments);
            program.Call("$invokeMain", list.Reference);
            list.Release();
            Update();
        }

        /// <summary>Runs timers whose time has come and what waits for futures; call it in each frame while <see cref="IsWaiting"/>. All of it together has the fuel of about one call; the rest waits for the next frame.</summary>
        public void Update()
        {
            spent = 0;
            Microtasks();
            foreach (Task one in later.ToArray())
            {
                if (spent >= limits.Fuel || one.When > Now() || !later.Contains(one))
                    continue;
                if (one.Again == 0)
                    later.Remove(one);
                else
                    one.When = Now() + one.Again;
                Do(one);
                Microtasks();
            }
        }

        /// <summary>Whether the program has something to do later.</summary>
        public bool IsWaiting
        {
            get { return later.Count > 0 || soon.Count > 0; }
        }

        // Each call begins with new fuel, so a program that always makes the next task would stop the game.
        long spent;

        void Microtasks()
        {
            while (spent < limits.Fuel && soon.Count > 0)
                Do(soon.Dequeue());
        }

        void Do(Task one)
        {
            Calls.Call(one.Callback, one.Argument.Reference);
            if (one.Again == 0)
                one.Argument.Release();
            spent += limits.Fuel - store.Fuel + 1000;
        }

        static long Now()
        {
            return (long)(Stopwatch.GetTimestamp() * (1000000.0 / Stopwatch.Frequency));
        }

        Task New(Call c, long delay, long again, int argument)
        {
            c.Spend(1000);
            if (later.Count + soon.Count > 100000)
                throw new WasmTrap(TrapKind.Limit, "too many tasks of Dart");
            // The function comes last: finding it calls the module of the bridge.
            var kept = new Kept(c.Caller, c.Long(argument));
            return new Task
            {
                Argument = kept,
                Callback = bridge.Of(c.Long(argument == 1 ? 0 : 1)),
                When = Now() + Math.Max(delay, 0),
                Again = again,
            };
        }

        long Later(Task one)
        {
            later.Add(one);
            return store.Reference(one);
        }

        static void Add(Imports imports, string name, HostFunction function)
        {
            imports.Add("dart", name, null, function);
        }

        string Text(Call c, int i)
        {
            return JsStrings.Text(store, c.Long(i));
        }

        long New(Call c, string text)
        {
            return JsStrings.New(c, store, text);
        }

        StringBuilder Buffer(Call c)
        {
            return store.Object(c.Long(0)) as StringBuilder
                ?? throw new WasmTrap(TrapKind.Trap, "not a buffer for texts");
        }

        long Append(Call c, string text)
        {
            StringBuilder buffer = Buffer(c);
            JsStrings.Room(c, text.Length);
            if (buffer.Length + text.Length > JsStrings.Most)
                throw new WasmTrap(TrapKind.Limit, "a text of more than 16 million characters");
            buffer.Append(text);
            return 0;
        }

        static void Within(int i, int most)
        {
            if (i < 0 || i > most)
                throw new WasmTrap(TrapKind.Trap, "out of bounds text access");
        }

        static string Quoted(string text)
        {
            var r = new StringBuilder("\"");
            for (int k = 0; k < text.Length; k++)
            {
                char c = text[k];
                if (char.IsHighSurrogate(c) && k + 1 < text.Length && char.IsLowSurrogate(text[k + 1]))
                {
                    r.Append(c).Append(text[++k]);
                    continue;
                }
                int i = "\"\\\b\f\n\r\t".IndexOf(c);
                if (i >= 0)
                    r.Append('\\').Append("\"\\bfnrt"[i]);
                else if (c < ' ' || char.IsSurrogate(c))
                    r.Append("\\u").Append(((int)c).ToString("x4"));
                else
                    r.Append(c);
            }
            return r.Append('"').ToString();
        }
    }
}
#endif
