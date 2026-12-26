// One test for each finding of the review. The names are those of docs/research/2026-12-26-review.md and of known.txt.
using System;
using WasmCore;

static class Cases
{
    public static void All(Tests t)
    {
        t.Run("a C# function that reads a range copies it outside of the limit", HostCopy);
    }

    // Limits.Bytes is the promise for the memory of a store. A memory that nobody wrote to takes no room, but Call.Text of all of it makes a copy and a string in C#, which the store does not count.
    static string HostCopy()
    {
        const long limit = 64 << 20;
        var store = new Store(new Limits { Bytes = limit });
        long seen = 0;
        var imports = new Imports().Add("host", "log", "ii:", c =>
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            seen = c.Text(0).Length;
            seen = GC.GetAllocatedBytesForCurrentThread() - before;
            return 0;
        });
        var one = new Instance(
            Wat.Module(
                @"(module (import ""host"" ""log"" (func $log (param i32 i32)))
                (memory 960)
                (func (export ""run"") (call $log (i32.const 0) (i32.const 0x3C00000))))"
            ),
            imports,
            store
        );
        string ends = Wat.Ends(() => one.Call("run"));
        return seen <= limit
            ? null
            : "one call made C# take "
                + (seen >> 20)
                + " MB for a store whose limit is "
                + (limit >> 20)
                + " MB, and ended with "
                + ends;
    }
}
