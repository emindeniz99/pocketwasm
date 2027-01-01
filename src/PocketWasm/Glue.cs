// In Unity only for a browser. Outside of it for the tests.
#if WASM_BROWSER && (!UNITY_5_3_OR_NEWER || UNITY_WEBGL && !UNITY_EDITOR)
namespace PocketWasm
{
    /// <summary>
    /// The two modules that stand between C# and a module in the browser, so that a call needs no JavaScript. They share the game's memory, where C# has its registers and some numbers of 64 bits, the slots.
    /// Inward are the functions that the module imports. Outward are calls of what it exports.
    /// </summary>
    sealed class Glue
    {
        // The slots: the steps and the bytes that are left, where the free registers begin, the steps at the last look at the stack, how many functions of C# run below the module, and then the variables that the module exports.
        internal const int Steps = 0,
            Left = 1,
            Top = 2,
            Seen = 3,
            Inside = 4,
            Variables = 5;

        // Where they are, as the bytes of an instruction have it.
        const string AtLeft = "\u0008",
            AtTop = "\u0010",
            AtSeen = "\u0018";

        // How many of 4 KB the look takes and gives back: 32. And after how many steps there is another one: 500. In 500 steps no module takes so much of the stack.
        const string Deep = "\u0020",
            Often = "\u00F4\u0003";

        // The game's memory is one that threads share.
        readonly bool shared;

        internal Glue(bool shared)
        {
            this.shared = shared;
        }

        static int Letter(char type, int i, int l, int f, int d)
        {
            return type == (char)Type.I32 ? i
                : type == (char)Type.I64 ? l
                : type == (char)Type.F32 ? f
                : d;
        }

        // A load or store of a value at a place of 8 bytes: the address is on the stack.
        static void Load(Made s, int type, int place)
        {
            s.Byte(Letter((char)type, 0x28, 0x29, 0x2A, 0x2B)).Byte(2).U(place * 8);
        }

        static void Store(Made s, int type, int place)
        {
            s.Byte(Letter((char)type, 0x36, 0x37, 0x38, 0x39)).Byte(2).U(place * 8);
        }

        static void Signature(Made s, FuncType f)
        {
            s.Byte(0x60).U(f.Params.Length);
            foreach (var t in f.Params)
                s.Byte(t);
            s.U(f.Results.Length);
            foreach (var t in f.Results)
                s.Byte(t);
        }

        Made Begin()
        {
            return new Made(1024).Code("\0asm\u0001\0\0\0");
        }

        // The first import of each: the game's memory.
        Made Imports(int count)
        {
            Made s = new Made(256).U(count).Code("\u0001e\u0001m\u0002");
            return shared ? s.Code("\u0003\0").U(65536) : s.Code("\0\0");
        }

        /// <summary>What a module imports: functions 0, 1 and so on.</summary>
        // e.b: Browser.Back, which gives 0, or 1 when C# has an exception. e.r: the look. e.t: a table with outward's save and load. e.h: the number of the instance. e.a: where the slots are.
        internal byte[] Inward(Module m)
        {
            int n = m.Imports.Length;
            Made types = new Made(256)
                    .U(n + 3)
                    .Code("\u0060\u0002\u007F\u007F\u0001\u007F\u0060\u0001\u007F\u0001~\u0060\0\0"),
                functions = new Made(64).U(n),
                exports = new Made(256).U(n),
                code = new Made(1024).U(n);
            for (int k = 0; k < n; k++)
            {
                FuncType f = m.Imports[k].Function;
                Signature(types, f);
                functions.U(k + 3);
                exports.Name(k.ToString()).Byte(0).U(k + 2);
                int at = f.Params.Length;
                // One variable: where the arguments go. Save. Then the look, when the module took many steps since the last one.
                Made s = new Made(128).Code(
                    "\u0001\u0001\u007F"
                        + "A\0\u0011\u0002\0"
                        + ("#\u0001\u0029\u0003" + AtSeen + "#\u0001\u0029\u0003\0\u007DB" + Often + "V")
                        + (
                            "\u0004@A"
                            + Deep
                            + "\u0010\u0001\u001A#\u0001#\u0001\u0029\u0003\0\u0037\u0003"
                            + AtSeen
                            + "\u000B"
                        )
                        + ("#\u0001\u0028\u0002" + AtTop)
                );
                s.At(0x21, at);
                for (int i = 0; i < at; i++)
                    Store(s.At(0x20, at).At(0x20, i), f.Params[i], i);
                // A trap goes through the module, and nothing in it can catch that.
                s.Code("#\0A").S(k).Code("\u0010\0\u0004@\0\u000B" + "A\u0001\u0011\u0002\0");
                // C# may have got a larger array for the registers meanwhile, and the results are in that one.
                if (f.Results.Length > 0)
                    s.Code("#\u0001\u0028\u0002" + AtTop).At(0x21, at);
                for (int i = 0; i < f.Results.Length; i++)
                    Load(s.At(0x20, at), f.Results[i], i);
                code.Part(s.Byte(0x0B));
            }
            Made imports = Imports(6)
                .Code(
                    "\u0001e\u0001b\0\0\u0001e\u0001r\0\u0001\u0001e\u0001t\u0001p\0\u0002\u0001e\u0001h\u0003\u007F\0\u0001e\u0001a\u0003\u007F\0"
                );
            return Begin()
                .Section(1, types)
                .Section(2, imports)
                .Section(3, functions)
                .Section(7, exports)
                .Section(10, code)
                .Whole();
        }

        /// <summary>Calls of the exports. c0, c1...: where the arguments stand, and where the results go.</summary>
        // e.a: where the slots are. g: the exports of the module, as Counter names them.
        internal byte[] Outward(Module m)
        {
            int[] functions = Counter.Named(m, ExternKind.Function),
                globals = Counter.Named(m, ExternKind.Global);
            int n = functions.Length;
            Made types = new Made(256).U(n + 2).Code("\u0060\0\0\u0060\u0001\u007F\0"),
                imports = Imports(4 + n + globals.Length)
                    .Code("\u0001e\u0001a\u0003\u007F\0\u0001g\u0001s\u0003~\u0001\u0001g\u0001l\u0003~\u0001"),
                own = new Made(64).U(n + 2),
                exports = new Made(256).U(n + 2),
                code = new Made(1024).U(n + 2);
            for (int i = 0; i < globals.Length; i++)
                imports.Name("g").Name("g" + i).Byte(3).Byte(m.Items[3][globals[i]].Type).Byte(1);
            // Save and load: between the module's variables and the slots.
            Made save = new Made(64).Code("\0#\0#\u0001\u0037\u0003\0" + "#\0#\u0002\u0037\u0003" + AtLeft),
                load = new Made(64).Code("\0#\0\u0029\u0003\0$\u0001" + "#\0\u0029\u0003" + AtLeft + "$\u0002");
            for (int i = 0; i < globals.Length; i++)
            {
                int type = m.Items[3][globals[i]].Type;
                Store(save.Code("#\0#").U(i + 3), type, Variables + i);
                Load(load.Code("#\0"), type, Variables + i);
                load.At(0x24, i + 3);
            }
            for (int k = 0; k < n; k++)
            {
                FuncType f = m.Items[0][functions[k]].Function;
                Signature(types, f);
                imports.Name("g").Name("f" + k).Byte(0).U(k + 2);
                own.U(1);
                exports.Name("c" + k).Byte(0).U(n + k);
                Made s = new Made(64).U(f.Results.Length);
                foreach (var t in f.Results)
                    s.Byte(1).Byte(t);
                s.At(0x10, 2 * n + 1);
                for (int i = 0; i < f.Params.Length; i++)
                    Load(s.Code("\u0020\0"), f.Params[i], i);
                s.At(0x10, k);
                for (int i = f.Results.Length - 1; i >= 0; i--)
                    s.At(0x21, 1 + i);
                for (int i = 0; i < f.Results.Length; i++)
                    Store(s.Code("\u0020\0\u0020").U(1 + i), f.Results[i], i);
                code.Part(s.Byte(0x10).U(2 * n).Byte(0x0B));
            }
            own.Code("\0\0");
            exports.Name("save").Byte(0).U(2 * n).Name("load").Byte(0).U(2 * n + 1);
            code.Part(save.Byte(0x0B)).Part(load.Byte(0x0B));
            return Begin()
                .Section(1, types)
                .Section(2, imports)
                .Section(3, own)
                .Section(7, exports)
                .Section(10, code)
                .Whole();
        }

        /// <summary>
        /// Takes 128 KB of the stack and gives them back, before C# runs below a module: when there is no room the module ends here, and not a function of the game in its middle.
        /// Function p calls itself so many times. Each call has room for 500 numbers of the game's memory that a rare way needs behind the call, so that no engine leaves their places out. That way is never taken.
        /// </summary>
        internal byte[] Look()
        {
            const int numbers = 500;
            Made s = new Made(5000).Code("\0\u0020\0\u0045\u0004@B\0\u000F\u000B\u0020\0A").S(1000).Code("K\u0004~");
            for (int i = 0; i < numbers; i++)
                Load(s.Code("\u0020\0"), Type.I64, 128 + i);
            const string call = "\u0020\0A\u0001kA\0\u0011\0\0";
            s.Code(call);
            for (int i = 0; i < numbers; i++)
                s.Byte(0x85);
            s.Code("\u0005").Code(call).Code("\u000B\u000B");
            // Function p, from a number of 32 bits to one of 64, and a table with it alone, so that no engine knows whom the call is for.
            return Begin()
                .Code("\u0001\u0006\u0001\u0060\u0001\u007F\u0001~")
                .Section(2, Imports(1))
                .Code(
                    "\u0003\u0002\u0001\0"
                        + "\u0004\u0004\u0001p\0\u0001"
                        + "\u0007\u0009\u0002\u0001p\0\0\u0001t\u0001\0"
                        + "\u0009\u0007\u0001\0A\0\u000B\u0001\0"
                )
                .Section(10, new Made(5000).U(1).Part(s))
                .Whole();
        }
    }
}
#endif
