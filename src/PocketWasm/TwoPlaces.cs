#if !WASM_NO_LOADER || (!WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START)
using System;
using System.IO;

namespace PocketWasm
{
    // A file that is there whole or not at all. It has two places, path.0 and path.1. A new one goes to the place that does not have the newest good one, and when it is on the disk the other one is deleted, or stays as the version before. So when the game ends in between, or the battery dies, one of the two is whole.
    static class TwoPlaces
    {
        // One thread of a game at a time. For another process of the same game see Write.
        static readonly object turn = new object();

        // Null when there is no whole file, or none that this game may read just now, because a virus scanner or a backup has it. For Write the second is an error: it would take the place of the newest file for free.
        static byte[] Read(string path, int place, bool writes, out int version, out int mark)
        {
            version = mark = 0;
            try
            {
                return KeptFile.Read(path + "." + place, out version, out mark);
            }
            catch (Exception e) when (!writes && KeptFile.IsOfFiles(e))
            {
                return null;
            }
        }

        // The newest file that the caller takes, or null. takes gets the version, the mark and the bytes. A Func, because a delegate type of its own adds 550 bytes more to a game.
        public static byte[] Find(string path, Func<int, int, byte[], bool> takes)
        {
            lock (turn)
                return Find(path, takes, false, out int place, out int version);
        }

        static byte[] Find(string path, Func<int, int, byte[], bool> takes, bool writes, out int place, out int version)
        {
            byte[] a,
                b;
            int versionA,
                markA,
                versionB,
                markB,
                looks = 0;
            // Others can write while this looks at one place and then at the other. So it looks again when both are empty: with five looks, a process that writes without a pause hid the file 1 or 2 times in 100,000.
            // And when only the one that it read first is there, and is another one by now: then the other place had the newest file, until somebody kept a newer one in the first and the next began to write. proof/Loader.tla has each order.
            // The second place comes first, because most files have only the first, and are read once so.
            do
            {
                b = Read(path, 1, writes, out versionB, out markB);
                a = Read(path, 0, writes, out versionA, out markA);
            } while (
                a == null
                && (b == null || Read(path, 1, writes, out int now, out int mark) == null || now != versionB)
                && ++looks < 10
            );
            for (int i = 0; i < 2; i++)
            {
                place = b == null || a != null && versionA > versionB ? 0 : 1;
                version = place == 0 ? versionA : versionB;
                byte[] file = place == 0 ? a : b;
                if (file == null)
                    break;
                if (takes(version, place == 0 ? markA : markB, file))
                    return file;
                if (place == 0)
                    a = null;
                else
                    b = null;
            }
            place = -1;
            version = 0;
            return null;
        }

        static bool IsSame(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        // Never over the file that takes would find. That one stays, and this one is not written, when it is newer and its version is up to last, or when it is this very file. An IOException when another process writes this file now.
        // keepsOlder: a good file of an older version stays beside the new one.
        public static void Write(
            string path,
            int version,
            int mark,
            byte[] file,
            Func<int, int, byte[], bool> takes,
            int last = int.MinValue,
            bool keepsOlder = false
        )
        {
#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
            // For whoever writes the game. In the game itself the exception of .NET, which names the path, does.
            if (!Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path))))
                throw new DirectoryNotFoundException("make the folder first: there is none for " + path);
#endif
            lock (turn)
                using (
                    var held = new FileStream(
                        path + ".lock",
                        FileMode.OpenOrCreate,
                        FileAccess.ReadWrite,
                        FileShare.None,
                        1,
                        FileOptions.DeleteOnClose
                    )
                )
                {
#if (UNITY_STANDALONE || UNITY_EDITOR) && !NET5_0_OR_GREATER
                    // FileShare.None of Mono and IL2CPP keeps out their own process only, except on Windows. That of .NET keeps out all.
                    held.Lock(0, 1);
#endif
                    byte[] old = Find(path, takes, true, out int good, out int there);
                    // Now the good one is certain. Else the other place could have the only file that outlives the battery.
                    if (good >= 0)
                        KeptFile.Flush(path + "." + good);
                    // The same file once more: to write it would cost the version before it its place.
                    if (
                        good >= 0
                        && (there > version && there <= last || there == version && keepsOlder && IsSame(old, file))
                    )
                        return;
                    int place = good == 0 ? 1 : 0;
                    KeptFile.Write(path + "." + place, version, mark, file);
                    if (With.SavedStarts && !keepsOlder || good < 0 || there >= version)
                        File.Delete(path + "." + (1 - place));
                }
        }
    }
}
#endif
