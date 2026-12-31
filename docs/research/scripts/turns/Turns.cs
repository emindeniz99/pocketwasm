#if WASM_TRIAL
// What Frame says of this build, and how much of the thread's stack each turn between C# and a module takes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using PocketWasm;

namespace WasmTrial
{
    public sealed partial class Trial
    {
        static bool IsLarge
        {
            get { return new Limits().Nesting < 250; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static unsafe long Here()
        {
            byte here = 0;
            return (long)&here;
        }

        IEnumerator TurnsPart()
        {
            var type = typeof(Store).Assembly.GetType("PocketWasm.Frame");
            string frame = "no such class";
            if (type != null)
            {
                const BindingFlags All = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                var large = type.GetField("IsLarge", All);
                var size = type.GetMethod("Size", All);
                frame = "IsLarge " + (large == null ? "not found" : large.GetValue(null)) + ", Size " + (size == null ? "not found" : size.Invoke(null, new object[] { (byte)0, 2 }));
            }
            Say("Frame: " + frame + "; Limits.Nesting " + new Limits().Nesting + "; development build " + UnityEngine.Debug.isDebugBuild);
            byte[] bytes = File.ReadAllBytes(In("speed/stack.wasm"));
            Say("main thread: " + Measure(bytes));
            string there = "";
            yield return OnThread(() => there = Measure(bytes), 1 << 19);
            Say("a thread that asks for 512 KB: " + there);
        }

        static string Measure(byte[] bytes)
        {
            var at = new List<long>();
            Instance one = null;
            int most = new Limits().Nesting;
            var imports = new Imports().Add("game", "again", "i:i", c =>
            {
                at.Add(Here());
                return one.Call("callbacks", c.Int(0));
            });
            one = new Instance(new PocketWasm.Module(bytes), imports, new Store());
            long top = Here();
            string end = "right";
            int turns = most;
            // As many as the usual limits let through, and one more.
            for (; turns > 0; turns--)
            {
                at.Clear();
                try
                {
                    if (one.Call("callbacks", turns) != turns)
                        end = "WRONG";
                    break;
                }
                catch (WasmTrap e)
                {
                    end = "one more says: " + e.Message;
                }
            }
            var steps = new List<long>();
            for (int i = 1; i < at.Count; i++)
                steps.Add(at[i - 1] - at[i]);
            return turns + " turns (" + end + ") take " + (top - at[at.Count - 1]) + " bytes; the first " + (top - at[0]) + ", then " + string.Join(" ", steps.GetRange(0, Math.Min(8, steps.Count))) + " ... " + steps[steps.Count - 1];
        }
    }
}
#endif
