using System;
using System.Diagnostics;

namespace PocketWasm
{
    // In a browser the collector of C# cannot see what the running functions hold, so Unity lets it work between two frames only. What a module makes C# throw away stays until then, and Unity's page ends at 2 GB or before.
    // On the other platforms the compiler leaves out the calls of these two, and they are empty.
    partial class Store
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // The most that WebAssembly alone leaves is some 18 bytes for a step, so this is a call of 15 million steps or more that does nothing else.
        const long MostGarbage = 256 << 20;

        // What C# used when the call began.
        long before;
#if !WASM_NO_PAUSE

        // The paused call that runs, and its steps when it went on.
        Execution goesOn;
        long since;
#endif
#endif

        // A call from outside begins.
        [Conditional("UNITY_WEBGL")]
        internal void Watches()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (nesting == 0)
                before = GC.GetTotalMemory(false);
#endif
        }

        // Before something is made for a module that nobody counts, of about so many bytes, and before each function of C#, which can make anything.
        [Conditional("UNITY_WEBGL")]
        internal void Drops(long bytes)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // The game reads a memory by itself.
            if (nesting == 0)
                return;
            long now = GC.GetTotalMemory(false);
#if !WASM_NO_PAUSE
            // Between two parts of a paused call there was time to collect, and the game did other things.
            if (running != null && (running != goesOn || running.Used != since))
            {
                goesOn = running;
                since = running.Used;
                before = now;
            }
#endif
            // What the store counts is no garbage, and may be there only since this call.
            if (now + bytes - before > MostGarbage + taken)
                Fail.Limit(
                    "more than 256 MB of garbage in one call: a browser frees memory between two frames only. Do the work in several frames"
                );
#endif
        }
    }
}
