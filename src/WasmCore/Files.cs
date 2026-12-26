#if !WASM_NO_SERVICES
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WasmCore
{
    // A file or folder of a program. One that was removed while it is open has no parent and lives until it is closed.
    sealed class Node
    {
        public Node Parent;
        public string Name;
        public bool IsFolder,
            IsGone,
            IsChanged;
        public int Number,
            Users;
        public long Size,
            Read,
            Written;
        public FileStream Stream;
    }

    /// <summary>
    /// The files of a program, in one folder of the game. The folders and names are only in an index, and on the disk each file has a number for a name. So no name that a program chooses reaches the system: none can lead out of the folder,
    /// all systems have the same names, and a file takes another name or the place of another file in one step. It also does without the listing of folders of .NET, which adds 100 KB to a small game.
    /// <para>The index is written whole after each change, first to the free one of two places. A change that cannot be written does not happen here either: the program hears an error, and the next index must not have it.
    /// The content of a new file is on the disk before the index that names it. A file that goes stays in the index as gone until it is deleted, so nothing is left over when the game ends in between.</para>
    /// </summary>
    sealed class FileTree
    {
        const int Format = 1,
            Gone = 1,
            Folder = 2;
        readonly string folder;
        readonly bool isReadOnly;
        readonly long most;
        readonly Func<long> now;
        readonly List<Node> all = new List<Node>();
        public readonly Node Root;
        long used;

        // How long the index on the disk is, and the file that keeps room for one.
        int last,
            spare;
        int next,
            version,
            place;

        public FileTree(string folder, bool isReadOnly, long most, Func<long> now)
        {
            this.folder = folder;
            this.isReadOnly = isReadOnly;
            this.most = most;
            this.now = now;
            Root = new Node
            {
                IsFolder = true,
                Name = "",
                Read = now(),
                Written = now(),
            };
            byte[] a = KeptFile.Read(Index(0), out int versionA, out int formatA),
                b = KeptFile.Read(Index(1), out version, out int formatB);
            if (formatA != Format)
                a = null;
            if (formatB != Format)
                b = null;
            // The newer one, and the other one when that is no index: whole and wrong is as good as not there.
            place = b == null || a != null && versionA > version ? 0 : 1;
            if (!Load(place == 0 ? a : b))
            {
                place = 1 - place;
                Load(place == 0 ? a : b);
            }
            if (place == 0)
                version = versionA;
            if (isReadOnly)
                return;
            if (File.Exists(Spare))
                spare = (int)Math.Min(new FileInfo(Spare).Length, int.MaxValue);
            // Those that were to be deleted when the game ended, and one that the index did not name yet.
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i].IsGone)
                    Forget(all[i]);
            if (all.Count > 0)
                Delete(folder + "/" + (next + 1));
        }

        string Index(int place)
        {
            return folder + "/index." + place;
        }

        // Bytes that mean nothing, as many as an index takes. On a full disk they make place for the index that says that a file goes; otherwise nobody could delete one.
        string Spare
        {
            get { return folder + "/index.room"; }
        }

        // Makes them as many, or leaves as many as there were when the device has no room.
        void Keep(int size)
        {
            if (spare >= size)
                return;
            size = (int)Math.Min(size + 4095L & ~4095L, int.MaxValue);
            try
            {
                using (var to = new FileStream(Spare, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 1))
                    try
                    {
                        to.Position = spare;
                        to.Write(new byte[size - spare], 0, size - spare);
                        spare = size;
                    }
                    finally
                    {
                        if (to.Length != spare)
                            to.SetLength(spare);
                    }
            }
            catch (Exception e) when (KeptFile.IsOfFiles(e)) { }
        }

        string Path(Node node)
        {
            return folder + "/" + node.Number;
        }

        /// <summary>How much work it is to look through all names, in steps.</summary>
        public int Work
        {
            get { return all.Count * 4; }
        }

        /// <summary>The steps for a file that has to be on the disk, which takes some milliseconds.</summary>
        public const int Flush = 200000;

        /// <summary>The steps for a new index: one for each byte.</summary>
        public long Cost
        {
            get
            {
                long r = Flush;
                foreach (Node one in all)
                    r += 32 + one.Name.Length * 3L;
                return r;
            }
        }

        // ---- the index: number, parent as its place in the list, times, what it is, the name

        // False when there is none, or when somebody changed it: it counts as damaged then, whatever its sum says, and nothing of it stays.
        bool Load(byte[] b)
        {
            if (b != null && Names(b))
            {
                last = b.Length + KeptFile.More;
                return true;
            }
            all.Clear();
            next = 0;
            used = 0;
            return false;
        }

        bool Names(byte[] b)
        {
            int count = b.Length < 4 ? -1 : BitConverter.ToInt32(b, 0);
            if (count < 0 || count > b.Length / 32)
                return false;
            var parents = new int[count];
            int at = 4;
            for (int i = 0; i < count; i++)
            {
                if (at > b.Length - 32)
                    return false;
                int what = BitConverter.ToInt32(b, at + 24),
                    length = BitConverter.ToInt32(b, at + 28);
                if (length < 0 || length > b.Length - 32 - at)
                    return false;
                var one = new Node
                {
                    Number = BitConverter.ToInt32(b, at),
                    Read = BitConverter.ToInt64(b, at + 8),
                    Written = BitConverter.ToInt64(b, at + 16),
                    IsGone = (what & Gone) != 0,
                    IsFolder = (what & Folder) != 0,
                    Name = Encoding.UTF8.GetString(b, at + 32, length),
                };
                parents[i] = BitConverter.ToInt32(b, at + 4);
                at += 32 + length;
                all.Add(one);
                next = Math.Max(next, one.Number);
                if (!one.IsFolder && File.Exists(Path(one)))
                    one.Size = new FileInfo(Path(one)).Length;
                used += Weight(one.Size);
            }
            if (at != b.Length)
                return false;
            for (int i = 0; i < count; i++)
            {
                int up = parents[i];
                if (
                    all[i].Number < 1
                    || all[i].Number == int.MaxValue
                    || up >= count
                    || up >= 0 && (!all[up].IsFolder || all[up].IsGone)
                )
                    return false;
                all[i].Parent =
                    all[i].IsGone ? null
                    : up < 0 ? Root
                    : all[up];
            }
            // Folders that are in each other would have no end.
            var ends = new bool[count];
            for (int i = 0; i < count; i++)
            {
                int k,
                    steps = 0;
                for (k = i; k >= 0 && !ends[k]; k = parents[k])
                    if (++steps > count)
                        return false;
                for (k = i; k >= 0 && !ends[k]; k = parents[k])
                    ends[k] = true;
            }
            return true;
        }

        public void Save()
        {
            var places = new Dictionary<Node, int>();
            var names = new byte[all.Count][];
            int size = 4;
            for (int i = 0; i < all.Count; i++)
            {
                places.Add(all[i], i);
                names[i] = Encoding.UTF8.GetBytes(all[i].Name);
                size += 32 + names[i].Length;
            }
            var b = new byte[size];
            BitConverter.GetBytes(all.Count).CopyTo(b, 0);
            for (int i = 0, at = 4; i < all.Count; i++)
            {
                Node one = all[i];
                BitConverter.GetBytes(one.Number).CopyTo(b, at);
                BitConverter
                    .GetBytes(one.Parent != null && one.Parent != Root ? places[one.Parent] : -1)
                    .CopyTo(b, at + 4);
                BitConverter.GetBytes(one.Read).CopyTo(b, at + 8);
                BitConverter.GetBytes(one.Written).CopyTo(b, at + 16);
                BitConverter.GetBytes((one.IsGone ? Gone : 0) + (one.IsFolder ? Folder : 0)).CopyTo(b, at + 24);
                BitConverter.GetBytes(names[i].Length).CopyTo(b, at + 28);
                names[i].CopyTo(b, at + 32);
                at += 32 + names[i].Length;
            }
            size += KeptFile.More;
            string to = Index(1 - place);
            try
            {
                try
                {
                    KeptFile.Write(to, ++version, Format, b);
                }
                // One that is not longer, such as one that says that a file goes, may take the room that is kept. What becomes free then makes it again.
                catch (Exception e) when (size <= last && spare > 0 && KeptFile.IsNoRoom(e) && Delete(Spare))
                {
                    spare = 0;
                    KeptFile.Write(to, ++version, Format, b);
                }
                // From here on it counts, also when the old one cannot go now: its version is lower.
                Delete(Index(place));
                place = 1 - place;
                last = size;
            }
            catch
            {
                Delete(to);
                throw;
            }
            finally
            {
                Keep(last);
            }
        }

        // Whether it is gone. Another program may have it, such as a virus scanner.
        static bool Delete(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception e) when (KeptFile.IsOfFiles(e))
            {
                return false;
            }
        }

        // ---- names

        public Node Find(Node parent, string name)
        {
            foreach (Node one in all)
                if (one.Parent == parent && one.Name == name)
                    return one;
            return null;
        }

        public Node[] In(Node parent)
        {
            var r = new List<Node>();
            foreach (Node one in all)
                if (one.Parent == parent)
                    r.Add(one);
            return r.ToArray();
        }

        public string PathOf(Node node)
        {
            string r = node.Name;
            for (Node up = node.Parent; up != null && up != Root; up = up.Parent)
                r = up.Name + "/" + r;
            return r;
        }

        public string[] Names()
        {
            var r = new List<string>();
            foreach (Node one in all)
                if (!one.IsFolder && !one.IsGone)
                    r.Add(PathOf(one));
            r.Sort(StringComparer.Ordinal);
            return r.ToArray();
        }

        // ---- changes

        // What a file or folder counts. A name has up to 765 bytes and 32 beside it, in an index that is there twice while it changes. The device gives out blocks, mostly of 4,096 bytes, so a file of one byte takes as much as one of 4,096.
        static long Weight(long size)
        {
            return 2048 + (size + 4095 & ~4095L);
        }

        /// <summary>Whether there is room for a file to have this size, or for a new file or folder: null.</summary>
        public bool Fits(Node node, long size)
        {
            long more = Weight(size) - (node == null ? 0 : Weight(node.Size));
            return more <= 0 || used + more <= most;
        }

        /// <summary>One step on the disk, all of it or nothing: a file or folder, new or not, gets this place, and what goes is deleted, a file or an empty folder. Either may be null.</summary>
        public void Change(Node node, Node parent, string name, Node gone)
        {
            Node wasIn = node?.Parent,
                goneFrom = gone?.Parent;
            string was = node?.Name;
            bool isNew = node != null && node.Number > next;
            if (isNew)
            {
                all.Add(node);
                used += Weight(node.Size);
            }
            if (node != null)
            {
                node.Parent = parent;
                node.Name = name;
            }
            if (gone != null)
            {
                gone.IsGone = true;
                gone.Parent = null;
            }
            try
            {
                Save();
            }
            catch
            {
                if (isNew)
                {
                    all.Remove(node);
                    used -= Weight(node.Size);
                }
                if (node != null)
                {
                    node.Parent = wasIn;
                    node.Name = was;
                }
                if (gone != null)
                {
                    gone.IsGone = false;
                    gone.Parent = goneFrom;
                }
                throw;
            }
            if (isNew)
                next = node.Number;
            if (gone != null)
                Forget(gone);
        }

        // Its number is free again when it gets no place.
        Node New(bool isFolder)
        {
            return new Node
            {
                Name = "",
                IsFolder = isFolder,
                Number = next + 1,
                Read = now(),
                Written = now(),
            };
        }

        public Node AddFolder(Node parent, string name)
        {
            Node one = New(true);
            Change(one, parent, name, null);
            return one;
        }

        /// <summary>A new file, which is open then.</summary>
        public Node AddFile(Node parent, string name)
        {
            Node one = New(false);
            // Create: whatever has this number belonged to nobody.
            Open(one, FileMode.Create);
            try
            {
                Change(one, parent, name, null);
            }
            catch
            {
                one.Stream.Dispose();
                Delete(Path(one));
                throw;
            }
            return one;
        }

        /// <summary>Deletes what is gone, unless somebody has it open. What cannot be deleted now goes at the next start.</summary>
        void Forget(Node node)
        {
            if (node.Users > 0 || !node.IsFolder && !Delete(Path(node)))
                return;
            all.Remove(node);
            used -= Weight(node.Size);
        }

        // ---- content

        public void Open(Node node, FileMode mode = FileMode.OpenOrCreate)
        {
            if (node.Users == 0)
            {
                Stream(node, mode);
                if (mode != FileMode.Create)
                    Sized(node);
            }
            node.Users++;
        }

        void Stream(Node node, FileMode mode)
        {
            node.Stream = new FileStream(
                Path(node),
                isReadOnly ? FileMode.Open : mode,
                isReadOnly ? FileAccess.Read : FileAccess.ReadWrite,
                FileShare.Read,
                1
            );
        }

        /// <summary>What the next Close of it is, in steps.</summary>
        public long CostOfClose(Node node)
        {
            return node.Users == 1 && node.IsChanged && !node.IsGone ? Flush + Cost : 0;
        }

        public void Close(Node node)
        {
            if (--node.Users > 0)
                return;
            // To the disk now: the program may give it the name of an older file next, and that one goes then.
            try
            {
                if (node.IsChanged && !node.IsGone)
                    node.Stream.Flush(true);
            }
            finally
            {
                node.Stream.Dispose();
                node.Stream = null;
            }
            if (node.IsGone)
                Forget(node);
            else if (node.IsChanged)
            {
                Save();
                node.IsChanged = false;
            }
        }

        void Sized(Node node)
        {
            long size = node.Stream.Length;
            used += Weight(size) - Weight(node.Size);
            node.Size = size;
        }

        // Some of the bytes may be there when the device has no more room.
        void Changed(Node node)
        {
            Sized(node);
            node.Written = now();
            node.IsChanged = true;
        }

        public void Write(Node node, long at, ReadOnlySpan<byte> bytes)
        {
            try
            {
                node.Stream.Position = at;
                node.Stream.Write(bytes);
                node.Stream.Flush();
            }
            catch (Exception e)
            {
                // Bytes that found no room may wait in the stream for the next write, a few of them with Mono and IL2CPP also in one without a buffer. A new stream has none.
                try
                {
                    node.Stream.Dispose();
                }
                catch (Exception again) when (KeptFile.IsOfFiles(again)) { }
                Stream(node, FileMode.Open);
                if (e is ArgumentException)
                    throw TooLarge(e);
                throw;
            }
            finally
            {
                Changed(node);
            }
        }

        public void Resize(Node node, long size)
        {
            try
            {
                node.Stream.SetLength(size);
            }
            catch (ArgumentException e)
            {
                throw TooLarge(e);
            }
            finally
            {
                Changed(node);
            }
        }

        // .NET says so with an ArgumentOutOfRangeException. A card for a camera takes files of up to 4 GB.
        static IOException TooLarge(Exception e)
        {
            return new IOException("the device takes no file of this size", e);
        }

        // ---- for the game

        public byte[] Get(Node node)
        {
            if (node.Stream == null)
                return File.Exists(Path(node)) ? File.ReadAllBytes(Path(node)) : new byte[0];
            var b = new byte[node.Size];
            node.Stream.Position = 0;
            for (int n = 0, r; n < b.Length && (r = node.Stream.Read(b, n, b.Length - n)) > 0; )
                n += r;
            return b;
        }

        /// <summary>A new file that takes the place of the old one in one step.</summary>
        public void Put(Node parent, string name, byte[] bytes)
        {
            Node one = New(false);
            one.Size = bytes.Length;
            try
            {
                using (var to = new FileStream(Path(one), FileMode.Create, FileAccess.Write, FileShare.None, 1))
                {
                    to.Write(bytes, 0, bytes.Length);
                    to.Flush(true);
                }
                Change(one, parent, name, Find(parent, name));
            }
            catch
            {
                Delete(Path(one));
                throw;
            }
        }
    }
}
#endif
