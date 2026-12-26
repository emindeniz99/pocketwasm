using System;
using System.IO;

namespace WasmCore
{
    /// <summary>A file on the disk of the device: a sign and how long all of it is, the bytes, then a version, a mark and a sum of all before. So one that was not written to its end is known as such.
    /// The length stands at the start because a module can choose the bytes: it could put the end of a whole file into the middle of its own, just where a write ends when the battery dies.</summary>
    static class KeptFile
    {
        const int Head = 8,
            Tail = 12,
            Sign = 0x314B4357; // "WCK1"

        public static bool IsOfFiles(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException;
        }

        /// <summary>Null when it is not there, or not whole. A file from before 2026-12-26 has no sign and no length; no such file begins with the sign.</summary>
        public static byte[] Read(string path, out int version, out int mark)
        {
            version = mark = 0;
            if (!File.Exists(path))
                return null;
            byte[] b = File.ReadAllBytes(path);
            int length = b.Length - Tail;
            if (length < 0 || BitConverter.ToInt32(b, length + 8) != Reader.Sum(b, length + 8))
                return null;
            bool signed = b.Length >= Head + Tail && BitConverter.ToInt32(b, 0) == Sign;
            if (signed && BitConverter.ToInt32(b, 4) != b.Length)
                return null;
            version = BitConverter.ToInt32(b, length);
            mark = BitConverter.ToInt32(b, length + 4);
            int from = signed ? Head : 0;
            var r = new byte[length - from];
            Array.Copy(b, from, r, 0, r.Length);
            return r;
        }

        public static void Write(string path, int version, int mark, byte[] bytes)
        {
            int end = Head + bytes.Length;
            var b = new byte[end + Tail];
            BitConverter.GetBytes(Sign).CopyTo(b, 0);
            BitConverter.GetBytes(b.Length).CopyTo(b, 4);
            bytes.CopyTo(b, Head);
            BitConverter.GetBytes(version).CopyTo(b, end);
            BitConverter.GetBytes(mark).CopyTo(b, end + 4);
            BitConverter.GetBytes(Reader.Sum(b, end + 8)).CopyTo(b, end + 8);
            using (var to = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            {
                to.Write(b, 0, b.Length);
                // To the disk, and not only to the system: whoever deletes the file before this one needs to know that it is there.
                to.Flush(true);
            }
        }
    }
}
