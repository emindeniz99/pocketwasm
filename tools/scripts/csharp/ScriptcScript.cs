#if !WASM_NO_WASI
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PocketWasm;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Scripts
{
    /// <summary>A script that scriptc 0.6.0 compiled. While it calls a function of the game, that function cannot call it: scriptc refuses it.</summary>
    public sealed class ScriptcScript : Script
    {
        readonly Inside wasm;
        readonly Inside.Entry allocate,
            free,
            initialize,
            top;

        // What the last function of the game gave, until the script has fetched it.
        string given = "";
        string panic;
        bool runs;

        /// <param name="limits">Without it, a call may take 100 million steps and the script 64 MB: scriptc takes 17 MB before the first line runs.</param>
        public ScriptcScript(Module module, Dictionary<string, Func<object[], object>> game, Limits limits = null)
            : base(game)
        {
            var imports = new Imports();
            new Wasi
            {
                Now = () => (long)(Now() * 1000000),
                Write = (stream, bytes) => Log?.Invoke(stream == 1 ? "log" : "error", Encoding.UTF8.GetString(bytes)),
            }.AddTo(imports, module);
            string[] names = module.ImportNames;
            long letters = 0;
            for (int i = 0; i < names.Length; i += 2)
            {
                string name = names[i + 1];
                if (names[i] != "scriptc")
                    continue;
                if (name == "panic")
                    imports.Add("scriptc", name, "ii:", c =>
                    {
                        panic = c.Text(0);
                        throw new WasmTrap(TrapKind.Trap, panic);
                    });
                else if (name == "_char")
                    imports.Add("scriptc", name, "d:d", c => Bits.Of(Three(c.Double(0))));
                else
                {
                    // Each argument is a place and a length.
                    string function = Check(name, '_', out int count);
                    letters += count * 2;
                    imports.Add("scriptc", name, new string('i', count * 2) + ":d", c =>
                        Bits.Of((double)Called(function, count, c))
                    );
                }
            }
            wasm = new Inside(
                this,
                module,
                imports,
                limits ?? new Limits { Fuel = 100000000, Bytes = 64 << 20 },
                letters
            );
            allocate = Own("scriptc_alloc", 1);
            free = Own("scriptc_free", 1);
            initialize = Own("_initialize", 0);
            top = Own("script_init", 0);
        }

        Inside.Entry Own(string name, int count)
        {
            Inside.Entry f = wasm.Find(name) ?? throw Strange("it exports no function " + name);
            return f.Signature.IndexOf(':') == count ? f : throw Strange(name + " is " + f.Signature);
        }

        public override bool WarmUp(double milliseconds = double.MaxValue)
        {
            return wasm.WarmUp(milliseconds);
        }

        protected override void RunTop()
        {
            bool ended = false;
            wasm.Begin();
            try
            {
                initialize.Call();
                top.Call();
                ended = true;
            }
            finally
            {
                IsBroken |= !ended;
            }
        }

        public override long MaxSteps
        {
            get { return wasm.MaxSteps; }
        }

        public override bool Has(string name)
        {
            return wasm.Find(name) != null;
        }

        protected override object Run(string name, object[] arguments)
        {
            if (IsBroken)
                throw new InvalidOperationException("the script reached a limit or broke before: take a new one");
            if (runs)
                throw new InvalidOperationException("a script of scriptc cannot be called while it calls the game");
            Inside.Entry f = wasm.Find("script_" + name.Replace('$', '_'));
            if (f == null)
                throw new ArgumentException("the script exports no function " + name);
            int count = f.Signature.IndexOf(':') / 2 - 1;
            if (f.Signature != new string('i', Math.Max(count, 0) * 2 + 2) + ":")
                throw Strange(name + " is " + f.Signature);
            if (arguments.Length > count)
                throw new ArgumentException(name + " takes " + count + " arguments and got " + arguments.Length);
            var bytes = new byte[count][];
            for (int i = 0; i < count; i++)
                bytes[i] = Utf8.Bytes(Give(i < arguments.Length ? arguments[i] : null));
            bool ended = false;
            wasm.Begin();
            runs = true;
            try
            {
                var a = new long[count * 2 + 2];
                for (int i = 0; i < count; i++)
                {
                    a[2 * i] = Allocate(bytes[i].Length);
                    a[2 * i + 1] = bytes[i].Length;
                    wasm.Memory.Write((int)a[2 * i], bytes[i]);
                }
                int slots = Allocate(8);
                a[2 * count] = slots;
                a[2 * count + 1] = slots + 4;
                f.Call(a);
                int at = Get(slots),
                    length = Get(slots + 4);
                if ((uint)at + (long)(uint)length <= wasm.Memory.Size)
                    wasm.Spend(length);
                object r = Take(Utf8.Text(wasm.Memory.Read(at, length)));
                for (int i = 0; i <= count; i++)
                    free.Call(a[2 * i]);
                ended = true;
                return r;
            }
            finally
            {
                runs = false;
                IsBroken = !ended;
            }
        }

        int Allocate(int size)
        {
            int at = (int)allocate.Call(size);
            if (at == 0)
                throw new WasmTrap(TrapKind.Limit, "the script has no more memory");
            return at;
        }

        int Get(int at)
        {
            return wasm.Memory.ReadInt(at);
        }

        // The length of what the game gave, or -1 for an error.
        int Called(string name, int count, Call c)
        {
            var a = new object[count];
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<byte> text = c.Bytes(2 * i);
                c.Spend(text.Length);
                a[i] = Take(Utf8.Text(text));
            }
            object r = Host(name, a);
            c.Spend(Work);
            Work = 0;
            if (r == Undefined)
                return -1;
            given = Give(r);
            c.Spend(given.Length);
            return given.Length;
        }

        // Three characters in one number, which holds 53 bits.
        double Three(double at)
        {
            double r = 0;
            for (int i = (int)Math.Min(at, given.Length - 1.0) + 2; i >= at; i--)
                r = r * 65536 + (i >= 0 && i < given.Length ? given[i] : 0);
            return r;
        }

        // The forms of glue.mjs.
        static string Give(object value)
        {
            switch (value)
            {
                case null:
                    return "0";
                case bool b:
                    return b ? "T" : "F";
                case string s:
                    return "t" + s;
                case byte[] bytes:
                    var c = new char[bytes.Length + 1];
                    c[0] = 'b';
                    for (int i = 0; i < bytes.Length; i++)
                        c[i + 1] = (char)bytes[i];
                    return new string(c);
                default:
                    double d = Number(value);
                    // The library of Unity's il2cpp loses the sign of -0 in both directions.
                    return "n"
                        + (
                            d == 0 && double.IsNegative(d) ? "-0"
                            : double.IsPositiveInfinity(d) ? "Infinity"
                            : double.IsNegativeInfinity(d) ? "-Infinity"
                            : d.ToString("R", CultureInfo.InvariantCulture)
                        );
            }
        }

        static object Take(string s)
        {
            if (s.Length > 0)
                switch (s[0])
                {
                    case '0':
                        return null;
                    case 'T':
                        return true;
                    case 'F':
                        return false;
                    case 't':
                        return s.Substring(1);
                    case 'x':
                        return Undefined;
                    case 'n':
                        return s == "n-0" ? -0.0
                            : s == "nInfinity" ? double.PositiveInfinity
                            : s == "n-Infinity" ? double.NegativeInfinity
                            : double.TryParse(
                                s.Substring(1),
                                NumberStyles.Float,
                                CultureInfo.InvariantCulture,
                                out double number
                            )
                                ? number
                            : throw Strange("it says the number " + s);
                    case 'b':
                        var b = new byte[s.Length - 1];
                        for (int i = 0; i < b.Length; i++)
                            b[i] = (byte)s[i + 1];
                        return b;
                }
            throw new WasmTrap(TrapKind.Trap, "the module is of another version of tools/scripts/scriptc");
        }
    }
}
#endif
