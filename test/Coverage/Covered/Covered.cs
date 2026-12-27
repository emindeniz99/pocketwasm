using System;
using System.IO;
using System.IO.MemoryMappedFiles;

// What an instrumented core calls: a byte for each place, in the file that $COVERED names. All processes of a run share it, and one that is killed has written what it saw.
public static unsafe class Covered
{
    static readonly byte* s_All = Open();

    public static void Hit(int place)
    {
        s_All[place] = 1;
    }

    public static void Value(bool value, int place)
    {
        s_All[value ? place + 1 : place] = 1;
    }

    static byte* Open()
    {
        string path = Environment.GetEnvironmentVariable("COVERED")
            ?? throw new InvalidOperationException("COVERED names no file");
        byte* all = null;
        MemoryMappedFile
            .CreateFromFile(path, FileMode.Open)
            .CreateViewAccessor()
            .SafeMemoryMappedViewHandle.AcquirePointer(ref all);
        return all;
    }
}
