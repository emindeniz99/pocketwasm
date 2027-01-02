#if WASM_TRIAL
// What the app of TINY=1 tries: the game of test/Later, built with the parts of Tiny and no others, and all that came as files after it. It stands in the place of Parts.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using PocketWasm;
using UnityEngine;

namespace WasmTrial
{
    public sealed partial class Trial
    {
        IEnumerable<Part> Parts()
        {
            return new[]
            {
                new Part { Name = "later", Do = Later },
                new Part { Name = "known-faults", Do = KnownFaults },
                new Part { Name = "joining", Do = Joining },
            };
        }

        IEnumerator Later()
        {
            if (Directory.Exists(At("later")))
                Directory.Delete(At("later"), true);
            int bad = 1;
            said.Take();
            yield return OnThread(() =>
                bad = LaterTests.Program.Run(
                    name => File.ReadAllBytes(In("later/" + name)),
                    At("later"),
                    Console.WriteLine
                )
            );
            string lines = string.Join("\n", said.Take());
            if (bad == 0)
                Say(lines);
            else
                Wrong(lines);
        }

        // A language that came later translates its programs on the phone, in an app that has the component WebAssembly and not a line of C# for it. Then a new program in each frame: each is made, joined, called and let go, and nothing stays.
        IEnumerator Joining()
        {
            var o = new GameObject("joining");
            var language = o.AddComponent<WasmBehaviour>();
            language.Source = WasmSource.File;
            language.Place = In("later/language.wasm");
            language.StartFunction = "play";
            language.FrameFunction = "frame";
            string name = "language.wasm: ",
                heard = "";
            Application.LogCallback hears = (text, stack, type) =>
            {
                if (text.StartsWith(name, StringComparison.Ordinal))
                    heard += text.Substring(name.Length) + "\n";
            };
            Application.logMessageReceivedThreaded += hears;
            for (
                int i = 0;
                i < 600 && language.Error == null && (language.Instance == null || language.Call("rounds") < 60);
                i++
            )
                yield return null;
            Application.logMessageReceivedThreaded -= hears;
            if (language.Error != null || !heard.Contains("times as fast"))
            {
                Wrong(heard + language.Error);
                Destroy(o);
                yield break;
            }
            Say(heard.TrimEnd('\n'));
            Store store = language.Instance.Store;
            long had = store.BytesUsed,
                rounds = language.Call("rounds");
            for (int i = 0; i < 1800 && language.Error == null; i++)
                yield return null;
            var times = new double[200];
            for (int i = 0; i < times.Length; i++)
            {
                long from = Stopwatch.GetTimestamp();
                language.Call("frame");
                times[i] = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
            }
            Array.Sort(times);
            string all =
                language.Call("rounds")
                - rounds
                + " new programs, one in each frame but for the last 200, "
                + language.Call("wrong")
                + " wrong, "
                + (store.BytesUsed - had)
                + " bytes more than before. One is read, translated, joined, called and gone in "
                + times[100].ToString("F3")
                + " ms, the longest in "
                + times[199].ToString("F3");
            if (language.Error == null && language.Call("wrong") == 0 && store.BytesUsed - had < 2000)
                Say(all);
            else
                Wrong(all + language.Error);
            Destroy(o);
        }
    }
}
#endif
