#if WASM_TRIAL
// What the app tries. The programs of test/ are here as they are, each in a namespace of its own, which make.sh puts around them.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine.Diagnostics;
using PocketWasm;

namespace WasmTrial
{
    public sealed partial class Trial
    {
        const int Kills = 3;

        IEnumerable<Part> Parts()
        {
            return new[]
            {
                new Part { Name = "spec", Do = Spec },
                new Part { Name = "spec-slices", Do = SpecSlices },
                new Part { Name = "spec-compiled", Do = SpecCompiled },
                new Part { Name = "wasi-0.1", Do = Wasi1 },
                new Part { Name = "components", Do = Components },
                new Part { Name = "wasi-0.2-and-0.3", Do = Programs },
                new Part { Name = "converter", Do = Converter },
                new Part { Name = "http-rules", Do = HttpRules },
                new Part { Name = "sockets", Do = Connections },
                new Part { Name = "config-values-log", Do = More },
                new Part { Name = "use", Do = Use },
                new Part { Name = "first-start", Do = FirstStart },
                new Part
                {
                    Name = "files",
                    Do = Files,
                    Starts = Kills + 1,
                },
                new Part { Name = "second-start", Do = SecondStart },
                new Part { Name = "events", Do = Events },
                new Part { Name = "frames", Do = Frames },
                new Part { Name = "network", Do = Network },
                new Part { Name = "streams", Do = Streams },
                new Part { Name = "known-faults", Do = KnownFaults },
                new Part { Name = "speed", Do = Speed },
                new Part { Name = "engines", Do = Engines },
                new Part { Name = "ready-code", Do = ReadyStarts },
                new Part
                {
                    Name = "stack-calls-main",
                    Do = () => Deep(true, false),
                    Starts = 2,
                },
                new Part
                {
                    Name = "stack-calls-thread",
                    Do = () => Deep(false, false),
                    Starts = 2,
                },
                new Part
                {
                    Name = "stack-compiled-main",
                    Do = () => Deep(true, true),
                    Starts = 2,
                },
                new Part
                {
                    Name = "stack-compiled-thread",
                    Do = () => Deep(false, true),
                    Starts = 2,
                },
            };
        }

        // ---- the tests of the standards

        // Version 3.0 of the standard, and three proposals whose tests have their names in front.
        IEnumerator Spec()
        {
            Attached.On = false;
            return Test("interpreted", SpecTests.Program.Main, In("spec/tests-3.0"), "-known", In("spec/known.txt"));
        }

        IEnumerator SpecSlices()
        {
            Attached.On = false;
            Environment.SetEnvironmentVariable("SLICES", "1");
            yield return Test(
                "in slices",
                SliceTests.Program.Main,
                In("spec/tests-3.0"),
                "-known",
                In("spec/known.txt")
            );
            Environment.SetEnvironmentVariable("SLICES", null);
        }

        IEnumerator SpecCompiled()
        {
            Attached.On = true;
            yield return Test(
                "compiled",
                CompiledTests.Program.Main,
                In("spec/tests-3.0"),
                "-known",
                In("spec/known.txt")
            );
            Attached.On = false;
            if (Attached.Used < 700)
                Wrong("only " + Attached.Used + " modules ran as C#");
            else
                Say(Attached.Used + " modules ran as C#");
        }

        IEnumerator Components()
        {
            // A page gives memory back between two frames only.
            for (int i = 0; i < 8; i++)
                yield return Test("damaged and endless " + i, ComponentTests.Program.Main, "bombs", i.ToString(), "8");
            yield return Test("the side of C#", ComponentTests.Program.Main, "host", In("components-own/host.wasm"));
            yield return Test(
                "official",
                ComponentTests.Program.Main,
                In("components"),
                "-known",
                In("components-known.txt")
            );
        }

        // Each run fills a folder of its own.
        static string New(string name)
        {
            string r = At("work/" + name);
            if (Directory.Exists(r))
                Directory.Delete(r, true);
            Directory.CreateDirectory(r);
            return r;
        }

        static Module FileSystem()
        {
            return new Module(File.ReadAllBytes(In("plugins/files.wasm")));
        }

        // Also what a program that fills its folder up to Services.MaxBytes gets, and saves that end in the middle.
        IEnumerator Wasi1()
        {
            return Test(
                "WASI 0.1",
                WasiTests.Program.Main,
                In("wasi"),
                In("plugins/wasi.wasm"),
                New("wasi"),
                In("plugins/files.wasm"),
                "-known",
                In("wasi-known.txt"),
                "-few"
            );
        }

        IEnumerator Programs()
        {
            return Test(
                "programs",
                ProgramTests.Program.Main,
                In("programs"),
                In("plugins/wasi2.wasm"),
                In("plugins/wasi3.wasm"),
                In("plugins/tests.wasm"),
                New("programs"),
                "-known",
                In("programs-known.txt")
            );
        }

        // Components that become modules on the device. The times of the first start and of the later ones are in what it says.
        IEnumerator Converter()
        {
            string join = In("plugins/join.wasm"),
                wasi = In("plugins/wasi2.wasm");
            yield return Test("the side of C#", ConvertTests.Program.Main, "values", join, In("converter/values"));
            var files = new List<string> { "files", join, wasi, New("converter"), "20" };
            foreach (string one in new[] { "shop-component", "go", "c" })
                if (File.Exists(In("converter/" + one + ".wasm")))
                    files.Add(In("converter/" + one + ".wasm"));
            yield return Test("slices, kept and damaged", true, ConvertTests.Program.Main, files.ToArray());
            yield return Test(
                "programs",
                ConvertTests.Program.Main,
                "programs",
                join,
                wasi,
                In("programs"),
                New("converted"),
                In("programs-known.txt"),
                In("plugins/wasi3.wasm"),
                In("plugins/tests.wasm"),
                In("plugins/sockets3.wasm")
            );
            yield return Test(
                "tasks without end",
                ConvertTests.Program.Main,
                "hogs",
                join,
                In("converter/values/hogs.wasm")
            );
        }

        IEnumerator HttpRules()
        {
            yield return Test("the rules", HttpTests.Program.Main, "rules");
            string[] three = { In("plugins/wasi2.wasm"), In("plugins/wasi3.wasm"), In("plugins/http3.wasm") };
            foreach (string one in new[] { "fields", "request", "response" })
                yield return Test(
                    "official, " + one,
                    HttpTests.Program.Main,
                    "run",
                    "fake",
                    In("http/http-" + one + ".wasm"),
                    In("http/nothing.txt"),
                    three[0],
                    three[1],
                    three[2]
                );
            yield return Test(
                "0.2 without a network",
                HttpTests.Program.Main,
                "run",
                "fake",
                In("http/asks2.wasm"),
                In("http/asks.txt"),
                In("plugins/wasi2http.wasm")
            );
            yield return Test(
                "0.3 without a network",
                HttpTests.Program.Main,
                "run",
                "fake",
                In("http/asks3.wasm"),
                In("http/asks.txt"),
                three[0],
                three[1],
                three[2]
            );
        }

        // TCP, UDP and names, with a server in this app at 127.0.0.1: no permission for the network at home is in the way. The longest call is in what it says.
        IEnumerator Connections()
        {
            yield return Test("each function", SocketTests.Program.Main, "door", In("sockets/door.wasm"));
            yield return Test(
                "a program in Rust",
                SocketTests.Program.Main,
                "run",
                In("sockets/talks.txt"),
                In("sockets/talks.wasm"),
                In("plugins/wasi2.wasm"),
                In("plugins/wasi3.wasm"),
                In("plugins/sockets3.wasm")
            );
        }

        IEnumerator More()
        {
            return Test(
                "programs",
                MoreTests.Program.Main,
                In("plugins/wasi2.wasm"),
                In("more/keeps.wasm"),
                In("more/keeps.txt"),
                In("more/limits.wasm"),
                In("more/limits.txt"),
                In("more/hoards.wasm"),
                In("more/lies")
            );
        }

        // Saved states, the loader with signatures, a plugin in Rust, QuickJS and Lua.
        IEnumerator Use()
        {
            return Test("use", UseTests.Program.Main, In("use"));
        }

        // ---- a start that is saved. Both in the same way; between them the app ended, so nothing is warm.

        IEnumerator FirstStart()
        {
            Directory.CreateDirectory(At("starts"));
            StartQuickJs(false);
            yield break;
        }

        IEnumerator SecondStart()
        {
            StartQuickJs(true);
            yield break;
        }

        void StartQuickJs(bool isSecond)
        {
            var watch = Stopwatch.StartNew();
            byte[] file = File.ReadAllBytes(In("engines/quickjs.wasm"));
            double read = watch.Elapsed.TotalMilliseconds;
            // The first start has checked it.
            var module = new Module(file, !isSecond);
            double opened = watch.Elapsed.TotalMilliseconds;
            ScriptHost js = new ScriptHost().Add(new Bridge());
            Imports imports = js.AddTo(new Imports());
            imports.MissingFunctionsTrap = true;
            new Wasi().AddTo(imports, module);
            var saved = new SavedStart(At("starts/quickjs.state"), 1);
            Instance instance = saved.Start(
                module,
                imports,
                () => new Store(new Limits { Bytes = 64 << 20 }),
                first =>
                {
                    first.Call("_initialize");
                    js.Start(first);
                    js.Run("var library = [1, 2, 3].map(x => x * 7)");
                },
                js.StartRestored
            );
            double started = watch.Elapsed.TotalMilliseconds;
            object said = js.Run("library.join() + ' ' + game.hero.heal(2)");
            double ran = watch.Elapsed.TotalMilliseconds;
            Same("a script", said + "", "7,14,21 42");
            Same("went on from the file", saved.WasRestored.ToString(), isSecond.ToString());
            if (saved.SaveError != null)
                Wrong("not saved: " + saved.SaveError.Message);
            Say(
                "QuickJS, ms: reads the file "
                    + read.ToString("F1")
                    + ", the module "
                    + (opened - read).ToString("F1")
                    + (isSecond ? " without the validator" : "")
                    + ", starts "
                    + (started - opened).ToString("F1")
                    + ", the first script "
                    + (ran - started).ToString("F1")
                    + ", together "
                    + ran.ToString("F1")
            );
        }

        // ---- files that are whole, whenever the app ends

        static byte[] Content(int n)
        {
            var r = new byte[8 + n * 7919 % 60000];
            for (int i = 0; i < r.Length; i++)
                r[i] = (byte)(i < 4 ? n >> i * 8 : n * 31 + i);
            return r;
        }

        // The number of a content that is whole; -1: there is none.
        static int Number(byte[] b)
        {
            if (b == null)
                return -1;
            int n = b.Length < 4 ? 0 : b[0] | b[1] << 8 | b[2] << 16 | b[3] << 24;
            return new ReadOnlySpan<byte>(b).SequenceEqual(Content(n))
                ? n
                : throw new Exception("a file is not whole: " + b.Length + " bytes, number " + n);
        }

        // One file over and over, and three others beside it. After each save its number goes into a plain file, so the next start knows what has to be there.
        IEnumerator Files()
        {
            string folder = At("kill/files"),
                acknowledged = At("kill/numbers");
            Directory.CreateDirectory(folder);
            int last = 0;
            if (round > 1)
            {
                using (var s = new FileStream(acknowledged, FileMode.Open, FileAccess.Read))
                {
                    long whole = s.Length / 4 * 4;
                    var b = new byte[4];
                    s.Seek(whole - 4, SeekOrigin.Begin);
                    s.Read(b, 0, 4);
                    last = BitConverter.ToInt32(b, 0);
                }
                var watch = Stopwatch.StartNew();
                var services = new Services { Files = FileSystem(), Folder = folder };
                int found = Number(services.ReadFile("save"));
                double ms = watch.Elapsed.TotalMilliseconds;
                for (int i = 0; i < 3; i++)
                    Number(services.ReadFile("deep/other" + i));
                services.Close();
                if (found < last || found > last + 1)
                    Wrong("the app ended after save " + last + ", and the file has " + found);
                else
                    Say(
                        "the app ended after save "
                            + last
                            + ", and the file is whole and has "
                            + found
                            + "; to look took "
                            + ms.ToString("F1")
                            + " ms; "
                            + Directory.GetFiles(folder).Length
                            + " files on the disk"
                    );
                last = found;
            }
            if (round > Kills)
                yield break;
            var writer = new System.Threading.Thread(() =>
            {
                var services = new Services { Files = FileSystem(), Folder = folder };
                using (var s = new FileStream(acknowledged, FileMode.Append, FileAccess.Write, FileShare.Read))
                    for (int n = last + 1; ; n++)
                    {
                        services.WriteFile("save", Content(n));
                        s.Write(BitConverter.GetBytes(n), 0, 4);
                        s.Flush();
                        services.WriteFile("deep/other" + n % 3, Content(n));
                    }
            })
            {
                IsBackground = true,
            };
            writer.Start();
            for (
                float end = UnityEngine.Time.realtimeSinceStartup + 1 + round * 0.37f;
                UnityEngine.Time.realtimeSinceStartup < end;

            )
                yield return null;
            if (!writer.IsAlive)
                throw new Exception("the writer ended");
            Say("AGAIN: the app ends itself now, in the middle of saves. Start it again");
#if UNITY_ANDROID && !UNITY_EDITOR
            // ForceCrash hangs there: Unity's own handler of the signal does not end.
            using (var system = new UnityEngine.AndroidJavaClass("android.os.Process"))
                system.CallStatic("killProcess", system.CallStatic<int>("myPid"));
#else
            Utils.ForceCrash(ForcedCrashCategory.Abort);
#endif
            yield return new UnityEngine.WaitForSecondsRealtime(20);
            throw new Exception("the app did not end");
        }

        // ---- speed

        // The first lines are those of a first measurement on a phone and an iPad, which unity/MAC.md has.
        IEnumerator Speed()
        {
            Attached.On = false;
            byte[] plain = File.ReadAllBytes(In("speed/plain.wasm"));
            var c = new Instance(new Module(plain), new Imports { MissingFunctionsTrap = true });
            yield return Best("loop of 1,000,000", 5, () => c.Call("loop", 1000000));
            yield return Best("fib(22)", 5, () => c.Call("fib", 22));
            yield return Test(
                "bench/speed.sh, ms and the result",
                true,
                SpeedTests.Program.Main,
                In("speed/plain.wasm"),
                In("speed/quickjs-alone.wasm"),
                In("speed/games.js")
            );
        }

        // How long a start takes, what its steps are, and whether a file with translated code would help: docs/research/2026-12-26-is-our-fast-form-right.md.
        IEnumerator ReadyStarts()
        {
            string temporary = New("ready-code");
            var lines = new List<string>();
            yield return OnThread(() => lines.AddRange(StartTests.Starts.Run(In("starts"), temporary, 9)));
            foreach (string line in lines)
                Say(line);
        }

        IEnumerator Best(string what, int rounds, Func<long> f)
        {
            double best = 1e9;
            long r = 0;
            for (int i = 0; i < rounds; i++)
            {
                yield return null;
                var watch = Stopwatch.StartNew();
                r = f();
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
            }
            Say(what + ": " + best.ToString("F2") + " ms, result " + (int)r);
        }

        // ---- the stack of the device

        // How far it goes before the app ends: on the main thread, and on one that asks for 512 KB. IL2CPP asks the system for that size on iOS only, so on Android it is what a thread has there.
        // By calls that go from the module into C# and back, or by functions that were compiled. It ends the app; the next start reads how far it was.
        IEnumerator Deep(bool isMain, bool isCompiled)
        {
            string file = At("deep-" + (isMain ? "main" : "thread") + (isCompiled ? "-compiled" : ""));
            // What the engine lets a game do without a change has to work: 250 calls on the smallest thread, and half of its stack for compiled functions, as their README says.
            int least = isCompiled ? (isMain ? 1 << 19 : 1 << 18) : new Limits().Nesting,
                most = isCompiled ? 64 << 20 : 200000;
            string unit = isCompiled ? " bytes for compiled functions" : " calls into C# and back";
            if (round > 1)
            {
                string[] steps = File.ReadAllText(file).Split(' ');
                int went = int.Parse(steps[0]);
                Say("the app ended between " + steps[0] + " and " + steps[1] + unit);
                if (went < least)
                    Wrong("less than " + least);
                yield break;
            }
            Attached.On = isCompiled;
            var module = new Module(File.ReadAllBytes(In("speed/stack.wasm")));
            Attached.On = false;
            if (isCompiled != Attached.Last)
                throw new Exception("the module is not as it should be");
            for (int before = 0, n = least; n <= most; before = n, n = (int)(n * 1.1))
            {
                File.WriteAllText(file, before + " " + n);
                if (!isMain)
                    yield return OnThread(() => Deep(module, n, isCompiled), 1 << 19);
                else
                {
                    Deep(module, n, isCompiled);
                    yield return null;
                }
            }
            Say("the app goes on after " + most + unit);
        }

        static void Deep(Module module, int n, bool isCompiled)
        {
            Instance instance = null;
            var imports = new Imports().Add("game", "again", "i:i", c => instance.Call("callbacks", c.Int(0)));
            instance = new Instance(
                module,
                imports,
                new Store(
                    isCompiled
                        ? new Limits { NativeStack = n, Depth = n / 128 + 1 }
                        : new Limits
                        {
                            Nesting = n + 1,
                            Depth = n * 3 + 100,
                            Registers = n * 32 + 10000,
                        }
                )
            );
            if (!isCompiled)
            {
                if (instance.Call("callbacks", n) != n)
                    throw new Exception("another depth than " + n);
                return;
            }
            // Without an end: the limit stops it.
            try
            {
                instance.Call("deep", int.MaxValue);
            }
            catch (WasmTrap e) when (e.Message == "call stack exhausted") { }
        }
    }
}
#endif
