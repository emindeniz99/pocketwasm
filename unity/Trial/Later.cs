#if WASM_TRIAL
// What the app of TINY=1 tries: the game of test/Later, built with the parts of Tiny and no others, and all that came as files after it. It stands in the place of Parts.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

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
    }
}
#endif
