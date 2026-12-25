#if !WASM_NO_LOADER
using System;
using System.IO;

namespace WasmCore
{
	/// <summary>Whether a game takes a file. It gets the name and the version that the game asked for, and the bytes. Instead of false it may throw a <see cref="WasmTrap"/> that says why not.</summary>
	public delegate bool FileCheck(string name, int version, byte[] file);

	/// <summary>Keeps downloaded modules in a folder. It does not download, because each game has its own way to do that. The last good file of a name stays until the next one is written whole.</summary>
	public sealed class Loader
	{
		readonly string folder;
		readonly FileCheck check;

		/// <summary>Whether the validator checks a module that the game took. When the machine that built it has checked it and nobody can have changed it since, false saves that time at each start.</summary>
		public bool Validate = true;

		/// <param name="folder">Where the files are, such as Application.persistentDataPath. It has to be there.</param>
		/// <param name="check">Says which files the game takes, each time that one is read. <c>Signature.Of(key)</c> is one. Null: every file, for modules that come over HTTPS from a server that you trust.</param>
		public Loader(string folder, FileCheck check)
		{
			this.folder = folder ?? throw new ArgumentNullException(nameof(folder));
			this.check = check;
		}

		// A name has two places in the folder. A new file goes to the free one, and then the other one is deleted. So when the game ends in between, one of the two is whole.
		string Path(string name, int place)
		{
			foreach (char c in name) if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) throw new ArgumentException("a name has small letters, digits and -");
			return folder + "/" + name + "." + place;
		}

		// Behind the module stand its version and the sum of all bytes before: a file that was not written to its end has another one.
		byte[] Kept(string path, out int version)
		{
			version = 0;
			if (!File.Exists(path)) return null;
			byte[] b = File.ReadAllBytes(path);
			int length = b.Length - 8;
			if (length < 0 || BitConverter.ToInt32(b, length + 4) != Reader.Sum(b, length + 4)) return null;
			version = BitConverter.ToInt32(b, length);
			Array.Resize(ref b, length);
			return b;
		}

		/// <summary>Asks the game about a file and reads the module in it.</summary>
		/// <exception cref="WasmTrap">The game does not take it, or it is no module.</exception>
		public Module Read(string name, int version, byte[] file)
		{
			if (check != null && !check(name, version, file)) Fail.Malformed("the game does not take this file");
			return new Module(file, Validate);
		}

		/// <summary>The newest module of this name from the folder, or null when there is none, or none from this version on that the game takes. Then download it and give it to <see cref="Keep"/>.</summary>
		public Module Find(string name, int version = 0)
		{
			byte[] a = Kept(Path(name, 0), out int versionA), b = Kept(Path(name, 1), out int versionB);
			for (int i = 0; i < 2; i++)
			{
				bool first = b == null || a != null && versionA > versionB;
				byte[] file = first ? a : b;
				if (file == null || (first ? versionA : versionB) < version) return null;
				try { return Read(name, first ? versionA : versionB, file); }
				catch (WasmTrap) { if (first) a = null; else b = null; }
			}
			return null;
		}

		/// <summary>Reads the module in a file that was downloaded and keeps the file for the next start, in the place of the one before.
		/// An exception of the file system, such as for a full disk, passes to you; then use <see cref="Read"/>.</summary>
		public Module Keep(string name, int version, byte[] file)
		{
			Module module = Read(name, version, file);
			var b = new byte[file.Length + 8];
			file.CopyTo(b, 0);
			BitConverter.GetBytes(version).CopyTo(b, file.Length);
			BitConverter.GetBytes(Reader.Sum(b, file.Length + 4)).CopyTo(b, file.Length + 4);
			// Over a broken file, or the older of two: both are there only when the game ended before the last line of this function.
			bool first = Kept(Path(name, 0), out int versionA) == null || Kept(Path(name, 1), out int versionB) != null && versionA < versionB;
			File.WriteAllBytes(Path(name, first ? 0 : 1), b);
			File.Delete(Path(name, first ? 1 : 0));
			return module;
		}
	}
}
#endif
