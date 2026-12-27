using System;

static class Allocated
{
    // Neither Mono nor IL2CPP counts: there these tests say nothing.
#if MONO
    public static long Bytes
    {
        get { return 0; }
    }
#else
    public static long Bytes
    {
        get { return GC.GetAllocatedBytesForCurrentThread(); }
    }
#endif
}
