using System;
using System.IO;

namespace WasmCore
{
    /// <summary>A file on the disk of the device with its version, a mark and a sum of all bytes before, so that one that was not written to its end is known as such.</summary>
    static class KeptFile
    {
        const int Tail = 12;

        public static bool IsOfFiles(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException;
        }

        /// <summary>Null when it is not there, or not whole.</summary>
        public static byte[] Read(string path, out int version, out int mark)
        {
            version = mark = 0;
            if (!File.Exists(path))
                return null;
            byte[] b = File.ReadAllBytes(path);
            int length = b.Length - Tail;
            if (length < 0 || BitConverter.ToInt32(b, length + 8) != Reader.Sum(b, length + 8))
                return null;
            version = BitConverter.ToInt32(b, length);
            mark = BitConverter.ToInt32(b, length + 4);
            Array.Resize(ref b, length);
            return b;
        }

        public static void Write(string path, int version, int mark, byte[] bytes)
        {
            var b = new byte[bytes.Length + Tail];
            bytes.CopyTo(b, 0);
            BitConverter.GetBytes(version).CopyTo(b, bytes.Length);
            BitConverter.GetBytes(mark).CopyTo(b, bytes.Length + 4);
            BitConverter.GetBytes(Reader.Sum(b, bytes.Length + 8)).CopyTo(b, bytes.Length + 8);
            using (var to = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            {
                to.Write(b, 0, b.Length);
                // To the disk, and not only to the system: whoever deletes the file before this one needs to know that it is there.
                to.Flush(true);
            }
        }
    }
}
