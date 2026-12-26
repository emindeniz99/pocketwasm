#if !WASM_NO_SERVICES
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WasmCore
{
	// A file or folder of a program. One that was removed while it is open has no parent and lives until it is closed.
	sealed class Node { public Node Parent; public string Name; public bool IsFolder, IsGone, IsChanged; public int Number, Users; public long Size, Read, Written; public FileStream Stream; }

	/// <summary>
	/// The files of a program, in one folder of the game. The folders and names are only in an index, and on the disk each file has a number for a name. So no name that a program chooses reaches the system: none can lead out of the folder,
	/// all systems have the same names, and a file takes another name or the place of another file in one step. It also does without the listing of folders of .NET, which adds 100 KB to a small game.
	/// <para>The index is written whole after each change, first to the free one of two places. A file that goes stays in it as gone until it is deleted, so nothing is left over when the game ends in between.</para>
	/// </summary>
	sealed class FileTree
	{
		const int Format = 1, Gone = 1, Folder = 2;
		readonly string folder;
		readonly bool isReadOnly;
		readonly long most;
		readonly Func<long> now;
		readonly List<Node> all = new List<Node>();
		public readonly Node Root;
		long used;
		int next, version, place;

		public FileTree(string folder, bool isReadOnly, long most, Func<long> now)
		{
			this.folder = folder; this.isReadOnly = isReadOnly; this.most = most; this.now = now;
			Root = new Node { IsFolder = true, Name = "", Read = now(), Written = now() };
			byte[] a = KeptFile.Read(Index(0), out int versionA, out int formatA), b = KeptFile.Read(Index(1), out version, out int formatB);
			if (formatA != Format) a = null;
			if (formatB != Format) b = null;
			place = 1;
			if (b == null || a != null && versionA > version) { b = a; version = versionA; place = 0; }
			if (b != null) Load(b);
			// Those that were to be deleted when the game ended.
			if (!isReadOnly) for (int i = all.Count - 1; i >= 0; i--) if (all[i].IsGone) Forget(all[i]);
		}

		string Index(int place) { return folder + "/index." + place; }
		string Path(Node node) { return folder + "/" + node.Number; }

		/// <summary>How much work it is to look through all names, in steps.</summary>
		public int Work { get { return all.Count * 4; } }

		// ---- the index: number, parent as its place in the list, times, what it is, the name

		void Load(byte[] b)
		{
			int count = BitConverter.ToInt32(b, 0);
			var parents = new int[count];
			for (int i = 0, at = 4; i < count; i++)
			{
				int what = BitConverter.ToInt32(b, at + 24), length = BitConverter.ToInt32(b, at + 28);
				var one = new Node { Number = BitConverter.ToInt32(b, at), Read = BitConverter.ToInt64(b, at + 8), Written = BitConverter.ToInt64(b, at + 16), IsGone = (what & Gone) != 0, IsFolder = (what & Folder) != 0, Name = Encoding.UTF8.GetString(b, at + 32, length) };
				parents[i] = BitConverter.ToInt32(b, at + 4);
				at += 32 + length;
				all.Add(one);
				next = Math.Max(next, one.Number);
				if (!one.IsFolder && File.Exists(Path(one))) one.Size = new FileInfo(Path(one)).Length;
				used += 1024 + one.Size;
			}
			for (int i = 0; i < count; i++) all[i].Parent = all[i].IsGone ? null : parents[i] < 0 ? Root : all[parents[i]];
		}

		public void Save()
		{
			var places = new Dictionary<Node, int>();
			var names = new byte[all.Count][];
			int size = 4;
			for (int i = 0; i < all.Count; i++) { places.Add(all[i], i); names[i] = Encoding.UTF8.GetBytes(all[i].Name); size += 32 + names[i].Length; }
			var b = new byte[size];
			BitConverter.GetBytes(all.Count).CopyTo(b, 0);
			for (int i = 0, at = 4; i < all.Count; i++)
			{
				Node one = all[i];
				BitConverter.GetBytes(one.Number).CopyTo(b, at);
				BitConverter.GetBytes(one.Parent != null && one.Parent != Root ? places[one.Parent] : -1).CopyTo(b, at + 4);
				BitConverter.GetBytes(one.Read).CopyTo(b, at + 8);
				BitConverter.GetBytes(one.Written).CopyTo(b, at + 16);
				BitConverter.GetBytes((one.IsGone ? Gone : 0) + (one.IsFolder ? Folder : 0)).CopyTo(b, at + 24);
				BitConverter.GetBytes(names[i].Length).CopyTo(b, at + 28);
				names[i].CopyTo(b, at + 32);
				at += 32 + names[i].Length;
				one.IsChanged = false;
			}
			KeptFile.Write(Index(1 - place), ++version, Format, b);
			File.Delete(Index(place));
			place = 1 - place;
		}

		// ---- names

		public Node Find(Node parent, string name)
		{
			foreach (Node one in all) if (one.Parent == parent && one.Name == name) return one;
			return null;
		}

		public Node[] In(Node parent)
		{
			var r = new List<Node>();
			foreach (Node one in all) if (one.Parent == parent) r.Add(one);
			return r.ToArray();
		}

		public string PathOf(Node node)
		{
			string r = node.Name;
			for (Node up = node.Parent; up != null && up != Root; up = up.Parent) r = up.Name + "/" + r;
			return r;
		}

		public string[] Names()
		{
			var r = new List<string>();
			foreach (Node one in all) if (!one.IsFolder && !one.IsGone) r.Add(PathOf(one));
			r.Sort(StringComparer.Ordinal);
			return r.ToArray();
		}

		// ---- changes

		public bool Room(long more) { return more <= 0 || used + more <= most; }

		public Node Add(Node parent, string name, bool isFolder)
		{
			var one = new Node { Parent = parent, Name = name, IsFolder = isFolder, Number = ++next, Read = now(), Written = now() };
			all.Add(one);
			used += 1024;
			return one;
		}

		/// <summary>Takes a file or an empty folder out. The caller saves the index, and then calls Forget.</summary>
		public void Remove(Node node) { node.IsGone = true; node.Parent = null; }

		/// <summary>Deletes what is gone, unless somebody has it open.</summary>
		public void Forget(Node node)
		{
			if (node.Users > 0) return;
			if (!node.IsFolder) File.Delete(Path(node));
			all.Remove(node);
			used -= 1024 + node.Size;
		}

		// ---- content

		public void Open(Node node)
		{
			if (node.Users == 0)
			{
				node.Stream = new FileStream(Path(node), isReadOnly ? FileMode.Open : FileMode.OpenOrCreate, isReadOnly ? FileAccess.Read : FileAccess.ReadWrite, FileShare.Read);
				Sized(node);
			}
			node.Users++;
		}

		public void Close(Node node)
		{
			if (--node.Users > 0) return;
			node.Stream.Dispose();
			node.Stream = null;
			if (node.IsGone) Forget(node);
			else if (node.IsChanged) Save();
		}

		public void Sized(Node node) { long size = node.Stream.Length; used += size - node.Size; node.Size = size; }

		public void Changed(Node node) { Sized(node); node.Written = now(); node.IsChanged = true; }

		// ---- for the game

		public byte[] Get(Node node)
		{
			if (node.Stream == null) return File.Exists(Path(node)) ? File.ReadAllBytes(Path(node)) : new byte[0];
			var b = new byte[node.Size];
			node.Stream.Position = 0;
			for (int n = 0, r; n < b.Length && (r = node.Stream.Read(b, n, b.Length - n)) > 0;) n += r;
			return b;
		}

		/// <summary>A new file that takes the place of the old one in one step.</summary>
		public void Put(Node parent, string name, byte[] bytes)
		{
			Node old = Find(parent, name), one = Add(null, name, false);
			File.WriteAllBytes(Path(one), bytes);
			one.Size = bytes.Length; used += bytes.Length;
			one.Parent = parent;
			if (old != null) Remove(old);
			Save();
			if (old != null) Forget(old);
		}
	}
}
#endif
