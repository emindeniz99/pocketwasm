#if !WASM_NO_LOADER || !WASM_NO_SNAPSHOTS || (!WASM_NO_SERVICES && !WASM_NO_FILES)
using System;
using System.IO;

namespace PocketWasm
{
    /// <summary>A file on the disk of the device: a sign and how long all of it is, the bytes, then a version, a mark and a sum of all before. So one that was not written to its end is known as such.
    /// The length stands at the start because a module can choose the bytes: it could put the end of a whole file into the middle of its own, just where a write ends when the battery dies.</summary>
    static class KeptFile
    {
        /// <summary>How much longer it is than its bytes.</summary>
        public const int More = Head + Tail;
        const int Head = 8,
            Tail = 12,
            Sign = 0x314B4357; // "WCK1"

        public static bool IsOfFiles(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException;
        }

        /// <summary>Whether the device had no room for it. .NET gives the number of Linux and macOS, Mono and IL2CPP one of the two of Windows.</summary>
        public static bool IsNoRoom(Exception e)
        {
            const int windows = unchecked((int)0x80070000);
            return e is IOException && (e.HResult == 28 || e.HResult == (windows | 39) || e.HResult == (windows | 112));
        }

        /// <summary>Null when it is not there, not whole, or of another form.</summary>
        public static byte[] Read(string path, out int version, out int mark)
        {
            version = mark = 0;
            if (!File.Exists(path))
                return null;
            byte[] b = File.ReadAllBytes(path);
            int length = b.Length - Tail;
            if (length < Head || BitConverter.ToInt32(b, length + 8) != Reader.Sum(b, length + 8))
                return null;
            if (BitConverter.ToInt32(b, 0) != Sign || BitConverter.ToInt32(b, 4) != b.Length)
                return null;
            version = BitConverter.ToInt32(b, length);
            mark = BitConverter.ToInt32(b, length + 4);
            var r = new byte[length - Head];
            Array.Copy(b, Head, r, 0, r.Length);
            return r;
        }

        public static void Write(string path, int version, int mark, byte[] bytes)
        {
            // No array of C# is longer, and nobody could read it back.
            if (bytes.Length > 0x7FFFFFC7 - More)
                throw new IOException("a kept file may have up to 2 GB");
            int end = Head + bytes.Length;
            var b = new byte[end + Tail];
            BitConverter.GetBytes(Sign).CopyTo(b, 0);
            BitConverter.GetBytes(b.Length).CopyTo(b, 4);
            bytes.CopyTo(b, Head);
            BitConverter.GetBytes(version).CopyTo(b, end);
            BitConverter.GetBytes(mark).CopyTo(b, end + 4);
            BitConverter.GetBytes(Reader.Sum(b, end + 8)).CopyTo(b, end + 8);
            Create(path, b);
        }

        /// <summary>Writes a whole file or none: one that finds no room would take all that is left.</summary>
        public static void Create(string path, byte[] bytes)
        {
            // One that somebody else has open is not ours to delete, so this comes before the try.
            var to = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1);
            try
            {
                using (to)
                {
                    to.Write(bytes, 0, bytes.Length);
                    // To the disk, and not only to the system: whoever deletes the file before this one needs to know that it is there.
                    to.Flush(true);
                }
            }
            catch (Exception e)
            {
                Delete(path);
                if (e is ArgumentException)
                    throw TooLarge(e);
                throw;
            }
        }

        /// <summary>.NET says so with an ArgumentOutOfRangeException. A card for a camera takes files of up to 4 GB, and a system can have a limit of its own.</summary>
        public static IOException TooLarge(Exception e)
        {
            return new IOException("the device takes no file of this size", e);
        }

        /// <summary>A file that can be read need not be on the disk: whoever wrote it may have ended before Create was over.</summary>
        public static void Flush(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read, 1))
                file.Flush(true);
        }

        /// <summary>Whether it is gone. Another program may have it, such as a virus scanner.</summary>
        public static bool Delete(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception e) when (IsOfFiles(e))
            {
                return false;
            }
        }
    }
}
#endif
