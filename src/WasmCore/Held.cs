#if !WASM_NO_GC || WASM_LOWERED
using System;

namespace WasmCore
{
    /// <summary>Keeps an object of a module alive for C#, as long as this one lives. <see cref="Store.Hold"/> makes it.</summary>
    public sealed class Held
    {
        /// <summary>The reference, for calls, globals and tables.</summary>
        public readonly long Reference;

        internal Held(long reference)
        {
            Reference = reference;
        }
    }

    public sealed partial class Store
    {
        WeakReference[] held = new WeakReference[0];
        int heldCount;

        /// <summary>Keeps what a reference means for as long as C# has the result.</summary>
        public Held Hold(long reference)
        {
            var x = new Held(reference);
            if (heldCount == held.Length)
            {
                // Those that C# forgot make room.
                int n = 0;
                for (int i = 0; i < heldCount; i++)
                    if (held[i].IsAlive)
                        held[n++] = held[i];
                heldCount = n;
                if (n * 2 >= held.Length)
                    Array.Resize(ref held, Math.Max(16, held.Length * 2));
            }
            held[heldCount++] = new WeakReference(x);
            return x;
        }
    }
}
#endif
